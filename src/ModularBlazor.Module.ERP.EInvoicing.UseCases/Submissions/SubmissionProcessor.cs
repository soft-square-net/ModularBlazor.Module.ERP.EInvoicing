using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Documents;
using ModularBlazor.Module.ERP.EInvoicing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.PartyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SubmissionAggregate;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Eta;

namespace ModularBlazor.Module.ERP.EInvoicing.UseCases.Submissions;

/// <param name="Sent">Documents ETA took.</param>
/// <param name="Decided">Documents ETA has now called valid, invalid or withdrawn.</param>
/// <param name="Waiting">Documents left for a later try (ETA down, something missing, ETA still checking).</param>
/// <param name="Rejected">Documents that can never be sent, or that ETA refused.</param>
public sealed record ProcessSummary(int Sent, int Decided, int Waiting, int Rejected);

/// <summary>
/// Works the queue of one tenant: every open submission whose time has come is built, signed and sent, or, once ETA has it, asked about.
/// A document that cannot go through now stays pending and is tried again later, further apart each time; one that can never go through
/// is rejected with the reason. A failure of one document never stops the others. Called by the background worker and by "send now".
/// </summary>
public sealed class SubmissionProcessor(
    IRepository<Submission> submissions, IReadRepository<SalesDocumentCopy> documents, IReadRepository<EInvoicingSettings> settings,
    IReadRepository<CompanyCopy> companies, IReadRepository<PartyCopy> parties, IReadRepository<ItemCopy> items, IReadRepository<UnitCopy> units,
    IEtaGateway eta, IDocumentSigner signer, ISecretProtector protector, IIntegrationEvents events, TimeProvider clock, ILogger<SubmissionProcessor> log)
{
    public async Task<ProcessSummary> RunAsync(string? company, int batchSize, CancellationToken ct)
    {
        var due = await submissions.ListAsync(new DueSubmissionsSpec(company, clock.GetUtcNow(), batchSize), ct);
        int sent = 0, decided = 0, waiting = 0, rejected = 0;
        foreach (var submission in due)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var before = submission.Status;
                var environment = await WorkAsync(submission, ct);
                if (submission.Status != before) Decided(submission, environment);
                await submissions.UpdateAsync(submission, ct);
                switch (submission.Status)
                {
                    case SubmissionStatus.Rejected: rejected++; break;
                    case SubmissionStatus.Valid or SubmissionStatus.Cancelled: decided++; break;
                    case SubmissionStatus.Submitted when before == SubmissionStatus.Pending: sent++; break;
                    default: waiting++; break;
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "E-invoicing submission {Company}/{Number} failed unexpectedly", submission.CompanyCode, submission.DocumentNumber);
                waiting++;
            }
        }
        return new ProcessSummary(sent, decided, waiting, rejected);
    }

    /// <summary>Tells Finance where the document ended up, in the same save as the new status.</summary>
    public void Decided(Submission s, EtaEnvironment environment)
    {
        if (s.Status is not (SubmissionStatus.Valid or SubmissionStatus.Rejected or SubmissionStatus.Cancelled)) return;
        events.Publish(EInvoicingEvents.DocumentDecided,
            new DocumentDecided(s.CompanyCode, s.DocumentNumber, s.Kind, s.Status.ToString().ToLowerInvariant(), s.EtaUuid, s.EtaLongId,
                s.Status == SubmissionStatus.Valid ? EtaLinks.ShareUrl(environment, s.EtaUuid, s.EtaLongId) : null, s.Reasons, s.DecidedAt ?? clock.GetUtcNow()),
            $"einvoice:{s.CompanyCode}:{s.DocumentNumber}:{s.Status.ToString().ToLowerInvariant()}");
    }

    private async Task<EtaEnvironment> WorkAsync(Submission submission, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var config = await settings.FirstOrDefaultAsync(new EInvoicingSettingsSpec(submission.CompanyCode), ct);
        if (config is not { Enabled: true })
        {
            submission.Failed("E-invoicing is off for this company; turn it on to send.", now);
            return EtaEnvironment.Preproduction;
        }
        if (config.CertificateNotAfter is { } until && until <= now)
        {
            submission.Failed($"The signing certificate expired on {until:yyyy-MM-dd}; upload a new one.", now);
            return config.Environment;
        }

        try
        {
            var credentials = new EtaCredentials(config.Environment, config.ClientId, protector.Unprotect(config.ProtectedClientSecret));
            if (submission.Status == SubmissionStatus.Submitted) await CheckAsync(submission, credentials, now, ct);
            else await SendAsync(submission, config, credentials, now, ct);
        }
        catch (EtaUnavailableException e)
        {
            submission.Failed("ETA could not be reached: " + e.Message, now);
        }
        catch (System.Security.Cryptography.CryptographicException e)
        {
            submission.Failed("The stored secrets or the certificate could not be opened: " + e.Message, now);
        }
        return config.Environment;
    }

    private async Task SendAsync(Submission submission, EInvoicingSettings config, EtaCredentials credentials, DateTimeOffset now, CancellationToken ct)
    {
        var document = await documents.FirstOrDefaultAsync(new SalesDocumentCopyByNumberSpec(submission.CompanyCode, submission.DocumentNumber), ct);
        if (document is null)
        {
            submission.Rejected(["The posted document is not in this module."], now);
            return;
        }
        var company = await companies.FirstOrDefaultAsync(new CompanyByCodeSpec(submission.CompanyCode), ct);
        if (company is null)
        {
            submission.Failed($"The company {submission.CompanyCode} has not come from MasterData yet.", now);
            return;
        }

        string? originalUuid = null;
        if (document.Kind == "credit-note")
        {
            var original = document.OriginalNumber is null ? null
                : await submissions.FirstOrDefaultAsync(new SubmissionByNumberSpec(submission.CompanyCode, document.OriginalNumber), ct);
            switch (original?.Status)
            {
                case null:
                    submission.Rejected([$"The invoice {document.OriginalNumber} was never sent to ETA, so a credit note cannot refer to it."], now);
                    return;
                case SubmissionStatus.Rejected or SubmissionStatus.Cancelled:
                    submission.Rejected([$"The invoice {document.OriginalNumber} is {original.Status.ToString().ToLowerInvariant()} at ETA, so a credit note cannot refer to it."], now);
                    return;
                case SubmissionStatus.Valid: originalUuid = original.EtaUuid; break;
                default:
                    submission.Failed($"Waiting for ETA to accept the invoice {document.OriginalNumber}.", now);
                    return;
            }
        }

        var party = await parties.FirstOrDefaultAsync(new PartyCopyByCodeSpec(document.PartyCode), ct);
        var codes = document.Lines.Select(l => l.ItemCode).OfType<string>().Distinct().ToList();
        var itemCopies = (await items.ListAsync(new ItemCopiesByCodesSpec(codes), ct)).ToDictionary(i => i.Code);
        var unitCodes = itemCopies.Values.Select(i => i.UnitCode).Distinct().ToList();
        var unitCopies = (await units.ListAsync(new UnitCopiesByCodesSpec(unitCodes), ct)).ToDictionary(u => u.Code);

        var built = EtaDocumentBuilder.Build(new EtaBuildInput(
            document, config, company.NameAr.Length > 0 ? company.NameAr : company.NameEn, company.BaseCurrency, party, itemCopies, unitCopies, originalUuid));
        if (!built.IsBuilt)
        {
            if (built.Final) submission.Rejected(built.Problems, now);
            else submission.Failed(string.Join(" ", built.Problems), now);
            return;
        }

        var json = built.Document!;
        var signature = signer.Sign(Convert.FromBase64String(protector.Unprotect(config.ProtectedCertificate)), protector.Unprotect(config.ProtectedCertificatePassword),
            EtaSerializer.Canonical(json));
        json["signatures"] = new JsonArray(new JsonObject { ["signatureType"] = "I", ["value"] = signature });
        var body = new JsonObject { ["documents"] = new JsonArray(json) }.ToJsonString();

        var result = await eta.SubmitAsync(credentials, body, ct);
        if (result.Accepted.FirstOrDefault(a => a.InternalId == document.Number) is { } accepted)
            submission.Sent(body, result.SubmissionUuid ?? "", accepted.Uuid, accepted.LongId, now);
        else if (result.Refused.FirstOrDefault(r => r.InternalId == document.Number) is { } refused)
            submission.Rejected(refused.Errors, now);
        else
            submission.Failed("ETA answered without a result for this document.", now);
    }

    private async Task CheckAsync(Submission submission, EtaCredentials credentials, DateTimeOffset now, CancellationToken ct)
    {
        var status = await eta.GetStatusAsync(credentials, submission.EtaUuid ?? "", ct);
        switch (status.State)
        {
            case EtaDocumentState.Valid: submission.Accepted(status.LongId, now); break;
            case EtaDocumentState.Invalid: submission.Rejected(status.Errors, now); break;
            case EtaDocumentState.Cancelled: submission.Withdrawn(now); break;
            case EtaDocumentState.Unknown: submission.SendAgain("ETA does not know the document; sending it again.", now); break;
            default: submission.StillChecking(now); break;
        }
    }
}
