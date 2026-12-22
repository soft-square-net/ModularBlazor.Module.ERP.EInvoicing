using ModularBlazor.Module.ERP.EInvoicing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SubmissionAggregate;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Companies;

namespace ModularBlazor.Module.ERP.EInvoicing.UseCases.Submissions;

public sealed record SubmissionDto(
    string DocumentNumber, string Kind, SubmissionStatus Status, int Attempts, DateTimeOffset CreatedAt, DateTimeOffset NextAttemptAt, DateTimeOffset? LastAttemptAt,
    string? LastError, string? Reasons, string? EtaUuid, string? EtaLongId, DateTimeOffset? SubmittedAt, DateTimeOffset? DecidedAt)
{
    public static SubmissionDto From(Submission s) => new(
        s.DocumentNumber, s.Kind, s.Status, s.Attempts, s.CreatedAt, s.NextAttemptAt, s.LastAttemptAt, s.LastError, s.Reasons, s.EtaUuid, s.EtaLongId, s.SubmittedAt, s.DecidedAt);
}

/// <summary>A company's submissions, newest first, optionally of one status.</summary>
public sealed record ListSubmissionsQuery(string Company, SubmissionStatus? Status = null, int Skip = 0, int Take = 50) : IQuery<Result<IReadOnlyList<SubmissionDto>>>;

public sealed class ListSubmissionsHandler(IReadRepository<Submission> submissions, CompanyDirectory companies)
    : IQueryHandler<ListSubmissionsQuery, Result<IReadOnlyList<SubmissionDto>>>
{
    public async ValueTask<Result<IReadOnlyList<SubmissionDto>>> Handle(ListSubmissionsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<SubmissionDto>>();
        var list = await submissions.ListAsync(new SubmissionsPageSpec(company.Value.Code, query.Status, Math.Max(query.Skip, 0), Math.Clamp(query.Take, 1, 200)), ct);
        return Result<IReadOnlyList<SubmissionDto>>.Success([.. list.Select(SubmissionDto.From)]);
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
