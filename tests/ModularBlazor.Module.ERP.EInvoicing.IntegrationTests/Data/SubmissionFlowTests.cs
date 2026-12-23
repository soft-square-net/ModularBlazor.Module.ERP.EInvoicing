using System.Text;
using Ardalis.Result;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.EInvoicing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.PartyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SubmissionAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data;
using ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Eta;
using ModularBlazor.Module.ERP.EInvoicing.UseCases;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Companies;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Documents;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Submissions;

namespace ModularBlazor.Module.ERP.EInvoicing.IntegrationTests.Data;

/// <summary>A posted document's way to the tax authority, against a fake ETA: queued, built, signed with a real certificate, sent, checked.</summary>
public sealed class SubmissionFlowTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private const string Password = "pfx-pass";

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Reversible : ISecretProtector
    {
        public string Protect(string clear) => "P:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(clear));
        public string Unprotect(string protectedText) => Encoding.UTF8.GetString(Convert.FromBase64String(protectedText[2..]));
    }

    /// <summary>The tax authority, as the tests want it to behave.</summary>
    private sealed class FakeEta : IEtaGateway
    {
        public bool Down { get; set; }
        public List<string> Refuse { get; } = [];
        public EtaDocumentState Verdict { get; set; } = EtaDocumentState.Valid;
        public List<string> Errors { get; } = [];
        public List<JsonNode> Sent { get; } = [];
        public List<string> Asked { get; } = [];
        public EtaCredentials? LastCredentials { get; private set; }
        public EtaCancelResult CancelAnswer { get; set; } = new(true, null);
        public List<(string Uuid, string Reason)> Cancelled { get; } = [];

        public Task<EtaCancelResult> CancelAsync(EtaCredentials credentials, string uuid, string reason, CancellationToken ct)
        {
            if (Down) throw new EtaUnavailableException("503");
            Cancelled.Add((uuid, reason));
            return Task.FromResult(CancelAnswer);
        }

        public Task<EtaSubmitResult> SubmitAsync(EtaCredentials credentials, string documentsJson, CancellationToken ct)
        {
            LastCredentials = credentials;
            if (Down) throw new EtaUnavailableException("503");
            var document = JsonNode.Parse(documentsJson)!["documents"]![0]!;
            Sent.Add(document);
            var id = document["internalID"]!.GetValue<string>();
            return Task.FromResult(Refuse.Count > 0
                ? new EtaSubmitResult(null, [], [new EtaRefused(id, Refuse)])
                : new EtaSubmitResult("sub-" + id, [new EtaAccepted(id, "uuid-" + id, null)], []));
        }

        public Task<EtaDocumentStatus> GetStatusAsync(EtaCredentials credentials, string uuid, CancellationToken ct)
        {
            Asked.Add(uuid);
            if (Down) throw new EtaUnavailableException("503");
            return Task.FromResult(new EtaDocumentStatus(Verdict, Verdict == EtaDocumentState.Valid ? "long-" + uuid : null, Errors));
        }
    }

    private sealed class Events : IIntegrationEvents
    {
        public List<(string Type, object Data)> Published { get; } = [];

        public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null, string? orgId = null)
        {
            Published.Add((type, data));
            return null!;
        }
    }

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private readonly Events _events = new();
    private readonly FakeEta _eta = new();
    private readonly Clock _clock = new();

    private static IntegrationEnvelope Envelope(string type, object data) =>
        new(Guid.NewGuid(), type, "acme", "doc", DateTimeOffset.UnixEpoch, "test", "erp-x", System.Text.Json.JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions));

    private static SalesPosted Posted(string number = "INV-1", string kind = "invoice", string? original = null, string? item = "PEN") => new(
        "HQ", kind, number, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31), "C001", "EGP", 28.5m, 3.99m, 32.49m, "JE-1", original,
        [new SalesPostedLine(1, item, "Pen", 3m, 10m, 5m, "VAT14", 14m, 28.5m, 3.99m)], "Paper Co", "شركة الورق", "987654321", DateTimeOffset.UtcNow.AddMinutes(-5));

    /// <summary>A company with e-invoicing on, its certificate, the customer, the item and its unit.</summary>
    private async Task SeedAsync(string tenant, bool enabled = true, string? etaCode = "6221234567890")
    {
        await using var context = database.For(tenant);
        var protector = new Reversible();
        var settings = EInvoicingSettings.Create("HQ", false, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client", protector.Protect("the-secret"),
            "Cairo", "Nasr City", "Road 9", "12");
        settings.SetCertificate(protector.Protect(Convert.ToBase64String(Pfxs.Make(Password))), protector.Protect(Password), new CertificateInfo("CN=Nile Press", "THUMB", DateTimeOffset.UtcNow.AddYears(1)));
        if (enabled) settings.Update(true, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client", null);
        context.Add(settings);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(PartyCopy.Create("C001", "Paper Co", "شركة الورق", "987654321", "EG", true, 1));
        context.Add(ItemCopy.Create("PEN", "Pen", "قلم", "PCS", etaCode is null ? null : "GS1", etaCode, true, 1));
        context.Add(UnitCopy.Create("PCS", "EA", true, 1));
        await context.SaveChangesAsync(Ct);
    }

    private async Task ArriveAsync(string tenant, SalesPosted document)
    {
        await using var context = database.For(tenant);
        await new SalesPostedHandler(new EfRepository<SalesDocumentCopy>(context), new EfRepository<Submission>(context), new EfRepository<EInvoicingSettings>(context), _clock)
            .HandleAsync(Envelope(EInvoicingEvents.SalesPosted, document), Ct);
        await context.SaveChangesAsync(Ct);
    }

    private async Task<ProcessSummary> PassAsync(string tenant)
    {
        await using var c = database.For(tenant);
        return await Processor(c).RunAsync(null, 20, Ct);
    }

    private SubmissionProcessor Processor(EInvoicingDbContext c) => new(
        new EfRepository<Submission>(c), new EfRepository<SalesDocumentCopy>(c), new EfRepository<EInvoicingSettings>(c), new EfRepository<CompanyCopy>(c),
        new EfRepository<PartyCopy>(c), new EfRepository<ItemCopy>(c), new EfRepository<UnitCopy>(c), _eta, new CmsDocumentSigner(), new Reversible(), _events, _clock,
        Microsoft.Extensions.Logging.Abstractions.NullLogger<SubmissionProcessor>.Instance);

    private CompanyDirectory Companies(EInvoicingDbContext c) => new(new EfRepository<CompanyCopy>(c), new NoCompanies());

    private async Task<Result<SubmissionDto>> CancelAsync(string tenant, string number, string reason, int? version = null)
    {
        await using var c = database.For(tenant);
        var current = version ?? (await c.Submissions.AsNoTracking().SingleAsync(s => s.DocumentNumber == number, Ct)).Version;
        return await new CancelDocumentHandler(new EfRepository<Submission>(c), new EfRepository<EInvoicingSettings>(c), Companies(c), _eta, new Reversible(), Processor(c), _clock)
            .Handle(new CancelDocumentCommand("HQ", number, current, reason), Ct);
    }

    [Fact]
    public async Task AnInvoiceSentAgainByFinancesReplayIsKeptButNeverQueuedForEta()
    {
        await SeedAsync("rp1");
        await ArriveAsync("rp1", Posted("INV-OLD") with { Replayed = true });
        await ArriveAsync("rp1", Posted("INV-NEW"));

        await using var c = database.For("rp1");
        (await c.Documents.AsNoTracking().Select(d => d.Number).OrderBy(n => n).ToListAsync(Ct)).ShouldBe(["INV-NEW", "INV-OLD"]);
        (await c.Submissions.AsNoTracking().Select(s => s.DocumentNumber).ToListAsync(Ct)).ShouldBe(["INV-NEW"]);
    }

    [Fact]
    public async Task ValidAndRejectedDocumentsAreAnnouncedToFinanceWithTheShareAddress()
    {
        await SeedAsync("g1");
        await ArriveAsync("g1", Posted("INV-1"));
        await ArriveAsync("g1", Posted("INV-2"));
        await PassAsync("g1");
        _events.Published.ShouldBeEmpty(); // sent is not decided
        _eta.Verdict = EtaDocumentState.Invalid;
        _eta.Errors.Add("Bad total");
        _clock.Now = _clock.Now.AddMinutes(2);
        await PassAsync("g1");
        _eta.Verdict = EtaDocumentState.Valid;

        _events.Published.Select(e => e.Type).Distinct().ShouldBe([EInvoicingEvents.DocumentDecided]);
        var rejected = (DocumentDecided)_events.Published[0].Data;
        (rejected.Status, rejected.Reasons, rejected.ShareUrl).ShouldBe(("rejected", "Bad total", null));

        await ArriveAsync("g1", Posted("INV-3"));
        await PassAsync("g1");
        _clock.Now = _clock.Now.AddMinutes(2);
        await PassAsync("g1");
        var valid = _events.Published.Select(e => (DocumentDecided)e.Data).Single(d => d.DocumentNumber == "INV-3");
        (valid.Status, valid.EtaUuid, valid.ShareUrl).ShouldBe(("valid", "uuid-INV-3", "https://preprod.invoicing.eta.gov.eg/documents/uuid-INV-3/share/long-uuid-INV-3"));
    }

    [Fact]
    public async Task AWaitingDocumentCanBeSentNowAndOnlyAWaitingOne()
    {
        await SeedAsync("g2");
        await ArriveAsync("g2", Posted());
        _eta.Down = true;
        await PassAsync("g2");
        _eta.Down = false;

        await using (var c = database.For("g2"))
        {
            var version = (await c.Submissions.AsNoTracking().SingleAsync(Ct)).Version;
            var handler = new SendDocumentNowHandler(new EfRepository<Submission>(c), Processor(c), new EfRepository<EInvoicingSettings>(c), Companies(c), _clock);

            (await handler.Handle(new SendDocumentNowCommand("HQ", "INV-1", version + 7), Ct)).Status.ShouldBe(ResultStatus.Conflict);
            var sent = await handler.Handle(new SendDocumentNowCommand("HQ", "INV-1", version), Ct);
            sent.IsSuccess.ShouldBeTrue();
            sent.Value.Status.ShouldBe(SubmissionStatus.Submitted); // no waiting for the minute
        }
        await using var again = database.For("g2");
        var second = await new SendDocumentNowHandler(new EfRepository<Submission>(again), Processor(again), new EfRepository<EInvoicingSettings>(again), Companies(again), _clock)
            .Handle(new SendDocumentNowCommand("HQ", "INV-1", (await again.Submissions.AsNoTracking().SingleAsync(Ct)).Version), Ct);
        second.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task AValidDocumentIsCancelledAtETAWithinThe72HoursAndFinanceIsTold()
    {
        await SeedAsync("g3");
        await ArriveAsync("g3", Posted());
        await PassAsync("g3");
        _clock.Now = _clock.Now.AddMinutes(2);
        await PassAsync("g3");
        _events.Published.Clear();

        var done = await CancelAsync("g3", "INV-1", " Wrong customer ");

        done.IsSuccess.ShouldBeTrue(string.Join(";", done.Errors));
        (done.Value.Status, done.Value.Reasons, done.Value.CanCancel).ShouldBe((SubmissionStatus.Cancelled, "Wrong customer", false));
        _eta.Cancelled.ShouldBe([("uuid-INV-1", "Wrong customer")]);
        var announced = (DocumentDecided)_events.Published.Single().Data;
        (announced.Status, announced.Reasons).ShouldBe(("cancelled", "Wrong customer"));
    }

    [Fact]
    public async Task CancellingNeedsAReasonAValidDocumentAndTheWindow()
    {
        await SeedAsync("g4");
        await ArriveAsync("g4", Posted());
        (await CancelAsync("g4", "INV-1", "x")).Status.ShouldBe(ResultStatus.Conflict); // still pending
        await PassAsync("g4");
        _clock.Now = _clock.Now.AddMinutes(2);
        await PassAsync("g4");

        (await CancelAsync("g4", "INV-1", "  ")).Status.ShouldBe(ResultStatus.Invalid);
        (await CancelAsync("g4", "INV-1", "x", version: 99)).Status.ShouldBe(ResultStatus.Conflict);
        _clock.Now = _clock.Now.AddHours(73);
        var late = await CancelAsync("g4", "INV-1", "too late");
        (late.Status, late.Errors.Single()).ShouldBe((ResultStatus.Conflict, "ETA no longer cancels this document (72 hours have passed); issue a credit note instead."));
        _eta.Cancelled.ShouldBeEmpty();
    }

    [Fact]
    public async Task WhenETARefusesTheCancellationNothingChanges()
    {
        await SeedAsync("g5");
        await ArriveAsync("g5", Posted());
        await PassAsync("g5");
        _clock.Now = _clock.Now.AddMinutes(2);
        await PassAsync("g5");
        _eta.CancelAnswer = new EtaCancelResult(false, "A credit note exists");

        var refused = await CancelAsync("g5", "INV-1", "why");

        (refused.Status, refused.Errors.Single()).ShouldBe((ResultStatus.Conflict, "ETA did not cancel it: A credit note exists"));
        (await SubmissionAsync("g5", "INV-1")).Status.ShouldBe(SubmissionStatus.Valid);
        _eta.Down = true;
        (await CancelAsync("g5", "INV-1", "why")).Status.ShouldBe(ResultStatus.Unavailable);
    }


    private async Task<Submission> SubmissionAsync(string tenant, string number)
    {
        await using var c = database.For(tenant);
        return await c.Submissions.AsNoTracking().SingleAsync(s => s.DocumentNumber == number, Ct);
    }

    [Fact]
    public async Task AnInvoiceIsQueuedSignedSentAndThenCalledValid()
    {
        await SeedAsync("f1");
        await ArriveAsync("f1", Posted());
        (await SubmissionAsync("f1", "INV-1")).Status.ShouldBe(SubmissionStatus.Pending);

        (await PassAsync("f1")).ShouldBe(new ProcessSummary(1, 0, 0, 0));

        var sent = await SubmissionAsync("f1", "INV-1");
        (sent.Status, sent.EtaUuid, sent.SubmissionUuid, sent.Attempts, sent.LastError).ShouldBe((SubmissionStatus.Submitted, "uuid-INV-1", "sub-INV-1", 1, null));
        var document = _eta.Sent.Single();
        (document["documentType"]!.GetValue<string>(), document["issuer"]!["id"]!.GetValue<string>(), document["invoiceLines"]![0]!["unitType"]!.GetValue<string>())
            .ShouldBe(("i", "123456789", "EA"));
        var signature = document["signatures"]![0]!;
        (signature["signatureType"]!.GetValue<string>(), signature["value"]!.GetValue<string>().Length > 100).ShouldBe(("I", true));
        _eta.LastCredentials!.ClientSecret.ShouldBe("the-secret");
        sent.SignedDocument.ShouldContain("signatures");

        (await PassAsync("f1")).ShouldBe(new ProcessSummary(0, 0, 0, 0)); // not due yet: ETA is asked a minute later
        _clock.Now = _clock.Now.AddMinutes(2);
        (await PassAsync("f1")).ShouldBe(new ProcessSummary(0, 1, 0, 0));

        var valid = await SubmissionAsync("f1", "INV-1");
        (valid.Status, valid.EtaLongId, valid.IsOpen).ShouldBe((SubmissionStatus.Valid, "long-uuid-INV-1", false));
    }

    [Fact]
    public async Task WhenETAIsDownTheDocumentStaysPendingAndGoesThroughWhenItIsBack()
    {
        await SeedAsync("f2");
        await ArriveAsync("f2", Posted());
        _eta.Down = true;

        (await PassAsync("f2")).ShouldBe(new ProcessSummary(0, 0, 1, 0));
        var waiting = await SubmissionAsync("f2", "INV-1");
        (waiting.Status, waiting.Attempts, waiting.LastError!.Contains("could not be reached")).ShouldBe((SubmissionStatus.Pending, 1, true));

        (await PassAsync("f2")).ShouldBe(new ProcessSummary(0, 0, 0, 0)); // too early
        _eta.Down = false;
        _clock.Now = _clock.Now.AddMinutes(2);
        (await PassAsync("f2")).ShouldBe(new ProcessSummary(1, 0, 0, 0));
        (await SubmissionAsync("f2", "INV-1")).Status.ShouldBe(SubmissionStatus.Submitted);
    }

    [Fact]
    public async Task ADocumentETARefusesIsRejectedWithItsReasons()
    {
        await SeedAsync("f3");
        await ArriveAsync("f3", Posted());
        _eta.Refuse.AddRange(["The issuer is not active", "Bad item code (itemCode)"]);

        (await PassAsync("f3")).ShouldBe(new ProcessSummary(0, 0, 0, 1));

        var rejected = await SubmissionAsync("f3", "INV-1");
        (rejected.Status, rejected.Reasons, rejected.IsOpen).ShouldBe((SubmissionStatus.Rejected, "The issuer is not active\nBad item code (itemCode)", false));
        _clock.Now = _clock.Now.AddHours(2);
        (await PassAsync("f3")).ShouldBe(new ProcessSummary(0, 0, 0, 0)); // final: never tried again
    }

    [Fact]
    public async Task ADocumentETAFindsInvalidAfterTheCheckIsRejectedWithItsReasons()
    {
        await SeedAsync("f4");
        await ArriveAsync("f4", Posted());
        await PassAsync("f4");
        _eta.Verdict = EtaDocumentState.Invalid;
        _eta.Errors.Add("The tax total does not match (taxTotals)");
        _clock.Now = _clock.Now.AddMinutes(2);

        (await PassAsync("f4")).ShouldBe(new ProcessSummary(0, 0, 0, 1));

        (await SubmissionAsync("f4", "INV-1")).Reasons.ShouldBe("The tax total does not match (taxTotals)");
    }

    [Fact]
    public async Task ADocumentStillBeingCheckedIsAskedAboutAgainLater()
    {
        await SeedAsync("f5");
        await ArriveAsync("f5", Posted());
        await PassAsync("f5");
        _eta.Verdict = EtaDocumentState.Submitted;
        _clock.Now = _clock.Now.AddMinutes(2);

        (await PassAsync("f5")).ShouldBe(new ProcessSummary(0, 0, 1, 0));

        (await SubmissionAsync("f5", "INV-1")).Status.ShouldBe(SubmissionStatus.Submitted);
        _eta.Asked.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AMissingEtaCodeKeepsTheDocumentPendingWithTheReasonAndItGoesOnceTheCodeArrives()
    {
        await SeedAsync("f6", etaCode: null);
        await ArriveAsync("f6", Posted());

        (await PassAsync("f6")).ShouldBe(new ProcessSummary(0, 0, 1, 0));
        (await SubmissionAsync("f6", "INV-1")).LastError.ShouldContain("ETA code (GS1 or EGS)");
        _eta.Sent.ShouldBeEmpty();

        await using (var context = database.For("f6"))
        {
            await new ItemChangedHandler(new EfRepository<ItemCopy>(context)).HandleAsync(
                Envelope(EInvoicingEvents.ItemChanged, new ItemChanged("PEN", "Pen", "قلم", "PCS", true, 2, "GS1", "6221234567890")), Ct);
            await context.SaveChangesAsync(Ct);
        }
        _clock.Now = _clock.Now.AddMinutes(2);
        (await PassAsync("f6")).ShouldBe(new ProcessSummary(1, 0, 0, 0));
    }

    [Fact]
    public async Task ACreditNoteWaitsForTheInvoiceToBeValidAndThenReferencesItsEtaId()
    {
        await SeedAsync("f7");
        await ArriveAsync("f7", Posted("INV-1"));
        await ArriveAsync("f7", Posted("CN-1", "credit-note", "INV-1"));

        (await PassAsync("f7")).ShouldBe(new ProcessSummary(1, 0, 1, 0)); // the invoice goes; the credit note waits
        (await SubmissionAsync("f7", "CN-1")).LastError.ShouldContain("Waiting for ETA to accept the invoice INV-1");

        _clock.Now = _clock.Now.AddMinutes(2);
        (await PassAsync("f7")).ShouldBe(new ProcessSummary(1, 1, 0, 0)); // the invoice is found valid, and the credit note goes in the same pass

        var credit = _eta.Sent.Single(d => d["internalID"]!.GetValue<string>() == "CN-1");
        (credit["documentType"]!.GetValue<string>(), credit["references"]![0]!.GetValue<string>()).ShouldBe(("c", "uuid-INV-1"));
    }

    [Fact]
    public async Task ACreditNoteForAnInvoiceThatWasNeverSentIsRejected()
    {
        await SeedAsync("f8");
        await ArriveAsync("f8", Posted("CN-1", "credit-note", "INV-OLD"));

        (await PassAsync("f8")).ShouldBe(new ProcessSummary(0, 0, 0, 1));

        (await SubmissionAsync("f8", "CN-1")).Reasons.ShouldContain("never sent to ETA");
    }

    [Fact]
    public async Task WithETurnedOffADocumentIsNotQueuedAndAQueuedOneWaits()
    {
        await SeedAsync("f9", enabled: false);
        await ArriveAsync("f9", Posted());

        await using (var read = database.For("f9"))
        {
            (await read.Submissions.CountAsync(Ct)).ShouldBe(0); // never sent behind the owner's back
            (await read.Documents.CountAsync(Ct)).ShouldBe(1);   // but kept
        }

        await SeedAsync("f9b");
        await ArriveAsync("f9b", Posted());
        await using (var context = database.For("f9b"))
        {
            var settings = await context.Settings.SingleAsync(Ct);
            settings.Update(false, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client", null);
            await context.SaveChangesAsync(Ct);
        }
        (await PassAsync("f9b")).ShouldBe(new ProcessSummary(0, 0, 1, 0));
        (await SubmissionAsync("f9b", "INV-1")).LastError.ShouldContain("off");
        _eta.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task AnExpiredCertificateStopsTheSending()
    {
        await SeedAsync("f10");
        await ArriveAsync("f10", Posted());
        _clock.Now = DateTimeOffset.UtcNow.AddYears(2);

        (await PassAsync("f10")).ShouldBe(new ProcessSummary(0, 0, 1, 0));

        (await SubmissionAsync("f10", "INV-1")).LastError.ShouldContain("expired");
    }

    [Fact]
    public async Task ADocumentETAForgotIsSentAgain()
    {
        await SeedAsync("f11");
        await ArriveAsync("f11", Posted());
        await PassAsync("f11");
        _eta.Verdict = EtaDocumentState.Unknown;
        _clock.Now = _clock.Now.AddMinutes(2);

        await PassAsync("f11");

        (await SubmissionAsync("f11", "INV-1")).Status.ShouldBe(SubmissionStatus.Pending);
    }
}
