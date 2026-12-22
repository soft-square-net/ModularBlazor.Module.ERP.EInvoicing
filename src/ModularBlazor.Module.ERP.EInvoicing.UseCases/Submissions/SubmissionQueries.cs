using ModularBlazor.Module.ERP.EInvoicing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SubmissionAggregate;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Companies;

namespace ModularBlazor.Module.ERP.EInvoicing.UseCases.Submissions;

/// <param name="CanCancel">ETA still cancels it (valid, inside the 72 hours).</param>
/// <param name="CancelUntil">When that ends.</param>
public sealed record SubmissionDto(
    string DocumentNumber, string Kind, SubmissionStatus Status, int Attempts, DateTimeOffset CreatedAt, DateTimeOffset NextAttemptAt, DateTimeOffset? LastAttemptAt,
    string? LastError, string? Reasons, string? EtaUuid, string? EtaLongId, DateTimeOffset? SubmittedAt, DateTimeOffset? DecidedAt, bool CanCancel = false,
    DateTimeOffset? CancelUntil = null, string? ShareUrl = null, int Version = 0)
{
    public static SubmissionDto From(Submission s, DateTimeOffset now, Core.SettingsAggregate.EtaEnvironment environment = Core.SettingsAggregate.EtaEnvironment.Preproduction) => new(
        s.DocumentNumber, s.Kind, s.Status, s.Attempts, s.CreatedAt, s.NextAttemptAt, s.LastAttemptAt, s.LastError, s.Reasons, s.EtaUuid, s.EtaLongId, s.SubmittedAt, s.DecidedAt,
        s.CanCancel(now), s.Status == SubmissionStatus.Valid ? s.SubmittedAt + Submission.CancelWindow : null,
        s.Status == SubmissionStatus.Valid ? Eta.EtaLinks.ShareUrl(environment, s.EtaUuid, s.EtaLongId) : null, s.Version);
}

/// <summary>A company's submissions, newest first, optionally of one status.</summary>
public sealed record ListSubmissionsQuery(string Company, SubmissionStatus? Status = null, int Skip = 0, int Take = 50) : IQuery<Result<IReadOnlyList<SubmissionDto>>>;

public sealed class ListSubmissionsHandler(IReadRepository<Submission> submissions, IReadRepository<Core.SettingsAggregate.EInvoicingSettings> settings, CompanyDirectory companies, TimeProvider clock)
    : IQueryHandler<ListSubmissionsQuery, Result<IReadOnlyList<SubmissionDto>>>
{
    public async ValueTask<Result<IReadOnlyList<SubmissionDto>>> Handle(ListSubmissionsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<SubmissionDto>>();
        var list = await submissions.ListAsync(new SubmissionsPageSpec(company.Value.Code, query.Status, Math.Max(query.Skip, 0), Math.Clamp(query.Take, 1, 200)), ct);
        var environment = (await settings.FirstOrDefaultAsync(new Core.SettingsAggregate.EInvoicingSettingsSpec(company.Value.Code), ct))?.Environment ?? Core.SettingsAggregate.EtaEnvironment.Preproduction;
        var now = clock.GetUtcNow();
        return Result<IReadOnlyList<SubmissionDto>>.Success([.. list.Select(s => SubmissionDto.From(s, now, environment))]);
    }
}

/// <summary>Works the company's waiting documents now instead of at the next pass (to try ETA's preproduction portal, say).</summary>
public sealed record SendNowCommand(string Company) : ICommand<Result<ProcessSummary>>;

public sealed class SendNowHandler(SubmissionProcessor processor, CompanyDirectory companies, Microsoft.Extensions.Options.IOptions<EInvoicingOptions> options)
    : ICommandHandler<SendNowCommand, Result<ProcessSummary>>
{
    public async ValueTask<Result<ProcessSummary>> Handle(SendNowCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ProcessSummary>();
        return await processor.RunAsync(company.Value.Code, Math.Clamp(options.Value.BatchSize, 1, 200), ct);
    }
}

/// <summary>Sends one waiting document at once instead of at its planned time. Only a pending document can be sent again.</summary>
public sealed record SendDocumentNowCommand(string Company, string Number, int Version) : ICommand<Result<SubmissionDto>>;

public sealed class SendDocumentNowHandler(
    IRepository<Submission> submissions, SubmissionProcessor processor, IReadRepository<Core.SettingsAggregate.EInvoicingSettings> settings, CompanyDirectory companies, TimeProvider clock)
    : ICommandHandler<SendDocumentNowCommand, Result<SubmissionDto>>
{
    public async ValueTask<Result<SubmissionDto>> Handle(SendDocumentNowCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SubmissionDto>();
        if (await submissions.FirstOrDefaultAsync(new SubmissionByNumberSpec(company.Value.Code, command.Number), ct) is not { } submission)
            return Result<SubmissionDto>.NotFound("There is no such document.");
        if (submission.Version != command.Version) return Result<SubmissionDto>.Conflict(Stale.Message("The document"));
        if (submission.Status != SubmissionStatus.Pending) return Result<SubmissionDto>.Conflict("Only a waiting document can be sent again. A document ETA refused is fixed by a credit note and a new invoice.");

        submission.RetryNow(clock.GetUtcNow());
        await submissions.UpdateAsync(submission, ct);
        await processor.RunAsync(company.Value.Code, 200, ct);
        var after = (await submissions.FirstOrDefaultAsync(new SubmissionByNumberSpec(company.Value.Code, command.Number), ct))!;
        var environment = (await settings.FirstOrDefaultAsync(new Core.SettingsAggregate.EInvoicingSettingsSpec(company.Value.Code), ct))?.Environment ?? Core.SettingsAggregate.EtaEnvironment.Preproduction;
        return SubmissionDto.From(after, clock.GetUtcNow(), environment);
    }
}

/// <summary>Cancels a valid document at ETA, within ETA's 72 hours. The reason goes to ETA.</summary>
public sealed record CancelDocumentCommand(string Company, string Number, int Version, string Reason) : ICommand<Result<SubmissionDto>>;

public sealed class CancelDocumentHandler(
    IRepository<Submission> submissions, IReadRepository<Core.SettingsAggregate.EInvoicingSettings> settings, CompanyDirectory companies, IEtaGateway eta,
    ISecretProtector protector, SubmissionProcessor processor, TimeProvider clock) : ICommandHandler<CancelDocumentCommand, Result<SubmissionDto>>
{
    public async ValueTask<Result<SubmissionDto>> Handle(CancelDocumentCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SubmissionDto>();
        if (await submissions.FirstOrDefaultAsync(new SubmissionByNumberSpec(company.Value.Code, command.Number), ct) is not { } submission)
            return Result<SubmissionDto>.NotFound("There is no such document.");
        if (submission.Version != command.Version) return Result<SubmissionDto>.Conflict(Stale.Message("The document"));
        var now = clock.GetUtcNow();
        if (string.IsNullOrWhiteSpace(command.Reason)) return Result<SubmissionDto>.Invalid(new ValidationError("reason", "Say why the document is cancelled."));
        if (!submission.CanCancel(now))
            return Result<SubmissionDto>.Conflict(submission.Status == SubmissionStatus.Valid
                ? "ETA no longer cancels this document (72 hours have passed); issue a credit note instead."
                : "Only a document ETA accepted can be cancelled.");

        var config = await settings.FirstOrDefaultAsync(new Core.SettingsAggregate.EInvoicingSettingsSpec(company.Value.Code), ct);
        if (config is not { HasClientSecret: true }) return Result<SubmissionDto>.Conflict("The company's ETA credentials are not set.");
        EtaCancelResult answer;
        try
        {
            answer = await eta.CancelAsync(new EtaCredentials(config.Environment, config.ClientId, protector.Unprotect(config.ProtectedClientSecret)), submission.EtaUuid ?? "", command.Reason.Trim(), ct);
        }
        catch (EtaUnavailableException e)
        {
            return Result<SubmissionDto>.Unavailable("ETA could not be reached, so nothing was cancelled: " + e.Message);
        }
        if (!answer.Done) return Result<SubmissionDto>.Conflict("ETA did not cancel it: " + (answer.Error ?? "no reason given"));

        submission.Cancel(command.Reason, now);
        processor.Decided(submission, config.Environment);
        await submissions.UpdateAsync(submission, ct);
        return SubmissionDto.From(submission, now, config.Environment);
    }
}
