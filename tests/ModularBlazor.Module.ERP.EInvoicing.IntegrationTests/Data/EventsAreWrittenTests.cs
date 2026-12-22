using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Data.Messaging;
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

/// <summary>
/// With the platform's real integration events: the repositories save on add and update, and the outbox row is written by that save, so the processor must publish BEFORE it saves.
/// A processor that publishes after its save leaves the event unwritten (nothing saves again), and Finance never hears of it. The other tests use a recording fake and cannot see this.
/// </summary>
public sealed class EventsAreWrittenTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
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

    /// <summary>ETA accepts every document it is sent; what it then says about a document is decided per document number.</summary>
    private sealed class Eta : IEtaGateway
    {
        public HashSet<string> Invalid { get; } = [];

        public Task<EtaSubmitResult> SubmitAsync(EtaCredentials credentials, string documentsJson, CancellationToken ct)
        {
            var id = JsonNode.Parse(documentsJson)!["documents"]![0]!["internalID"]!.GetValue<string>();
            return Task.FromResult(new EtaSubmitResult("sub-" + id, [new EtaAccepted(id, "uuid-" + id, null)], []));
        }

        public Task<EtaDocumentStatus> GetStatusAsync(EtaCredentials credentials, string uuid, CancellationToken ct) =>
            Task.FromResult(Invalid.Contains(uuid["uuid-".Length..])
                ? new EtaDocumentStatus(EtaDocumentState.Invalid, null, ["Bad total"])
                : new EtaDocumentStatus(EtaDocumentState.Valid, "long-" + uuid, []));

        public Task<EtaCancelResult> CancelAsync(EtaCredentials credentials, string uuid, string reason, CancellationToken ct) => Task.FromResult(new EtaCancelResult(true, null));
    }

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private readonly Eta _eta = new();
    private readonly Clock _clock = new();

    private static IntegrationEnvelope Envelope(string type, object data) =>
        new(Guid.NewGuid(), type, "acme", "doc", DateTimeOffset.UnixEpoch, "test", "erp-x", System.Text.Json.JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions));

    private static SalesPosted Posted(string number) => new(
        "HQ", "invoice", number, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31), "C001", "EGP", 28.5m, 3.99m, 32.49m, "JE-1", null,
        [new SalesPostedLine(1, "PEN", "Pen", 3m, 10m, 5m, "VAT14", 14m, 28.5m, 3.99m)], "Paper Co", "شركة الورق", "987654321", DateTimeOffset.UtcNow.AddMinutes(-5));

    private async Task SeedAsync(string tenant)
    {
        await using var context = database.For(tenant);
        var protector = new Reversible();
        var settings = EInvoicingSettings.Create("HQ", false, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client", protector.Protect("the-secret"),
            "Cairo", "Nasr City", "Road 9", "12");
        settings.SetCertificate(protector.Protect(Convert.ToBase64String(Pfxs.Make(Password))), protector.Protect(Password), new CertificateInfo("CN=Nile Press", "THUMB", DateTimeOffset.UtcNow.AddYears(1)));
        settings.Update(true, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client", null);
        context.Add(settings);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(PartyCopy.Create("C001", "Paper Co", "شركة الورق", "987654321", "EG", true, 1));
        context.Add(ItemCopy.Create("PEN", "Pen", "قلم", "PCS", "GS1", "6221234567890", true, 1));
        context.Add(UnitCopy.Create("PCS", "EA", true, 1));
        await context.SaveChangesAsync(Ct);
    }

    private async Task ArriveAsync(string tenant, string number)
    {
        await using var context = database.For(tenant);
        await new SalesPostedHandler(new EfRepository<SalesDocumentCopy>(context), new EfRepository<Submission>(context), new EfRepository<EInvoicingSettings>(context), _clock)
            .HandleAsync(Envelope(EInvoicingEvents.SalesPosted, Posted(number)), Ct);
        await context.SaveChangesAsync(Ct);
    }

    private static SubmissionProcessor Processor(EInvoicingDbContext c, IIntegrationEvents events, IEtaGateway eta, TimeProvider clock) => new(
        new EfRepository<Submission>(c), new EfRepository<SalesDocumentCopy>(c), new EfRepository<EInvoicingSettings>(c), new EfRepository<CompanyCopy>(c),
        new EfRepository<PartyCopy>(c), new EfRepository<ItemCopy>(c), new EfRepository<UnitCopy>(c), eta, new CmsDocumentSigner(), new Reversible(), events, clock,
        Microsoft.Extensions.Logging.Abstractions.NullLogger<SubmissionProcessor>.Instance);

    private static IntegrationEvents<EInvoicingDbContext> RealEvents(EInvoicingDbContext c) =>
        new(c, new IntegrationEventContext(), new IntegrationEventsSettings<EInvoicingDbContext>(new IntegrationEventsOptions { Source = "erp-einvoicing" }));

    private async Task PassAsync(string tenant)
    {
        await using var c = database.For(tenant);
        await Processor(c, RealEvents(c), _eta, _clock).RunAsync(null, 20, Ct);
    }

    private async Task<List<string>> OutboxTypesAsync(string tenant)
    {
        await using var c = database.For(tenant);
        return await c.Set<OutboxMessage>().Select(m => m.Type).ToListAsync(Ct);
    }

    [Fact]
    public async Task ValidRejectedAndCancelledDocumentsWriteTheirDecisionEventsToTheOutbox()
    {
        const string tenant = "outbox1";
        await SeedAsync(tenant);
        await ArriveAsync(tenant, "INV-1");
        await ArriveAsync(tenant, "INV-2");
        _eta.Invalid.Add("INV-2");

        await PassAsync(tenant); // both sent: not decided yet, nothing to announce
        (await OutboxTypesAsync(tenant)).ShouldBeEmpty();
        _clock.Now = _clock.Now.AddMinutes(2);
        await PassAsync(tenant); // INV-1 valid, INV-2 rejected

        var written = await OutboxTypesAsync(tenant); // a fresh context: what the processor saved, and nothing more
        written.Count(t => t == EInvoicingEvents.DocumentDecided).ShouldBe(2);
        written.Count.ShouldBe(2);

        // and the cancel of the valid one, through the handler's own save
        await using var c = database.For(tenant);
        var version = (await c.Submissions.AsNoTracking().SingleAsync(s => s.DocumentNumber == "INV-1", Ct)).Version;
        var done = await new CancelDocumentHandler(new EfRepository<Submission>(c), new EfRepository<EInvoicingSettings>(c),
                new CompanyDirectory(new EfRepository<CompanyCopy>(c), new NoCompanies()), _eta, new Reversible(), Processor(c, RealEvents(c), _eta, _clock), _clock)
            .Handle(new CancelDocumentCommand("HQ", "INV-1", version, "Wrong customer"), Ct);
        done.IsSuccess.ShouldBeTrue(string.Join(";", done.Errors));

        c.ChangeTracker.Clear(); // no SaveChanges of the test's own
        var all = await c.Set<OutboxMessage>().Select(m => m.Type).ToListAsync(Ct);
        all.Count(t => t == EInvoicingEvents.DocumentDecided).ShouldBe(3);
        all.Count.ShouldBe(3);
    }
}
