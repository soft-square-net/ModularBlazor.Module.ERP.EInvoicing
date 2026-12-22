using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.EInvoicing.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.PartyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SubmissionAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data;
using ModularBlazor.Module.ERP.EInvoicing.UseCases;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Documents;

namespace ModularBlazor.Module.ERP.EInvoicing.IntegrationTests.Data;

/// <summary>What arrives from MasterData and Finance: the copies this module signs and sends from.</summary>
public sealed class PostedDocumentTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    internal static SalesPostedHandler Handler(EInvoicingDbContext context, bool enabled = false) =>
        new(new EfRepository<SalesDocumentCopy>(context), new EfRepository<Submission>(context), new EfRepository<EInvoicingSettings>(context), TimeProvider.System);

    private static IntegrationEnvelope Envelope(string type, object data) =>
        new(Guid.NewGuid(), type, "acme", "doc", DateTimeOffset.UnixEpoch, "test", "erp-x", System.Text.Json.JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions));

    private static SalesPosted Posted(string number = "INV-2027-000001", bool withLines = true) => new(
        "HQ", "invoice", number, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31), "C001", "EGP", 30m, 4.2m, 34.2m, "JE-1", null,
        withLines ? [new SalesPostedLine(1, "PEN", "Pen", 4m, 5m, 0m, "VAT14", 14m, 20m, 2.8m), new SalesPostedLine(2, null, "Delivery", 1m, 10m, 0m, "VAT14", 14m, 10m, 1.4m)] : null,
        "Paper Co", "شركة الورق", "123456789", new DateTimeOffset(2027, 3, 1, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task APostedDocumentIsKeptWithItsLinesAndPartyAndAnEchoIsKeptOnce()
    {
        await using (var context = database.For("p1"))
        {
            var handler = Handler(context);
            await handler.HandleAsync(Envelope(EInvoicingEvents.SalesPosted, Posted()), Ct);
            await context.SaveChangesAsync(Ct);
        }
        await using (var context = database.For("p1"))
        {
            var handler = Handler(context);
            await handler.HandleAsync(Envelope(EInvoicingEvents.SalesPosted, Posted()), Ct); // delivered again
            await context.SaveChangesAsync(Ct);
        }

        await using var read = database.For("p1");
        var document = await read.Documents.AsNoTracking().Include(d => d.Lines).SingleAsync(Ct);
        (document.Number, document.Kind, document.Gross, document.PartyTaxNumber, document.HasLines).ShouldBe(("INV-2027-000001", "invoice", 34.2m, "123456789", true));
        document.Lines.Select(l => (l.LineNumber, l.ItemCode, l.Net)).ShouldBe([(1, "PEN", 20m), (2, (string?)null, 10m)]);
    }

    [Fact]
    public async Task ADocumentFromAnOlderFinanceWithoutLinesIsKeptAndSaysItHasNone()
    {
        await using (var context = database.For("p2"))
        {
            await Handler(context).HandleAsync(Envelope(EInvoicingEvents.SalesPosted, Posted(withLines: false)), Ct);
            await context.SaveChangesAsync(Ct);
        }

        await using var read = database.For("p2");
        (await read.Documents.AsNoTracking().Include(d => d.Lines).SingleAsync(Ct)).HasLines.ShouldBeFalse();
    }

    [Fact]
    public async Task ItemsUnitsAndPartiesAreAddedAndBroughtUpAnOlderVersionChangesNothing()
    {
        await using (var context = database.For("p3"))
        {
            await new ItemChangedHandler(new EfRepository<ItemCopy>(context)).HandleAsync(Envelope(EInvoicingEvents.ItemChanged, new ItemChanged("PEN", "Pen", "قلم", "PCS", true, 2, "GS1", "6221234567890")), Ct);
            await new UnitChangedHandler(new EfRepository<UnitCopy>(context)).HandleAsync(Envelope(EInvoicingEvents.UnitChanged, new UnitChanged("PCS", true, 1, "EA")), Ct);
            await new PartyChangedHandler(new EfRepository<PartyCopy>(context)).HandleAsync(Envelope(EInvoicingEvents.PartyChanged, new PartyChanged("C001", "Paper Co", "شركة الورق", true, "123456789", "EG", 3)), Ct);
            await context.SaveChangesAsync(Ct);
        }
        await using (var context = database.For("p3"))
        {
            await new ItemChangedHandler(new EfRepository<ItemCopy>(context)).HandleAsync(Envelope(EInvoicingEvents.ItemChanged, new ItemChanged("PEN", "Old", "قديم", "PCS", true, 1)), Ct); // older
            await context.SaveChangesAsync(Ct);
        }

        await using var read = database.For("p3");
        var item = await read.Items.AsNoTracking().SingleAsync(Ct);
        (item.NameEn, item.EtaCodeType, item.EtaCode, item.HasEtaCode).ShouldBe(("Pen", "GS1", "6221234567890", true));
        (await read.Units.AsNoTracking().SingleAsync(Ct)).EtaUnitCode.ShouldBe("EA");
        (await read.Parties.AsNoTracking().SingleAsync(Ct)).TaxRegistrationNumber.ShouldBe("123456789");
    }

    [Fact]
    public async Task TheListShowsOnlyTheCompanysDocumentsOfTheTenantNewestFirst()
    {
        await using (var context = database.For("p4"))
        {
            context.Add(CompanyCopy());
            var handler = Handler(context);
            await handler.HandleAsync(Envelope(EInvoicingEvents.SalesPosted, Posted("INV-2027-000001")), Ct);
            await handler.HandleAsync(Envelope(EInvoicingEvents.SalesPosted, Posted("INV-2027-000002") with { Date = new DateOnly(2027, 4, 1) }), Ct);
            await context.SaveChangesAsync(Ct);
        }
        await using (var other = database.For("p4b"))
        {
            other.Add(CompanyCopy());
            await other.SaveChangesAsync(Ct);
        }

        await using var read = database.For("p4");
        var list = await new ListDocumentsHandler(new EfRepository<SalesDocumentCopy>(read), new(new EfRepository<Core.CompanyAggregate.CompanyCopy>(read), new NoCompanies()))
            .Handle(new ListDocumentsQuery("hq"), Ct);
        list.Value.Select(d => d.Number).ShouldBe(["INV-2027-000002", "INV-2027-000001"]);
        await using var elsewhere = database.For("p4b");
        (await new ListDocumentsHandler(new EfRepository<SalesDocumentCopy>(elsewhere), new(new EfRepository<Core.CompanyAggregate.CompanyCopy>(elsewhere), new NoCompanies()))
            .Handle(new ListDocumentsQuery("hq"), Ct)).Value.ShouldBeEmpty();
    }

    private static Core.CompanyAggregate.CompanyCopy CompanyCopy() => Core.CompanyAggregate.CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1);

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }
}
