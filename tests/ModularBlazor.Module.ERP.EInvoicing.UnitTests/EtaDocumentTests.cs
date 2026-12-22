using System.Text.Json.Nodes;
using ModularBlazor.Module.ERP.EInvoicing.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.PartyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Eta;

namespace ModularBlazor.Module.ERP.EInvoicing.UnitTests;

public sealed class EtaDocumentTests
{
    private static readonly DateTimeOffset Posted = new(2027, 3, 1, 10, 0, 0, TimeSpan.Zero);

    private static EInvoicingSettings Settings(bool address = true) => EInvoicingSettings.Create(
        "hq", false, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client", "secret",
        address ? "Cairo" : null, address ? "Nasr City" : null, address ? "Road 9" : null, address ? "12" : null);

    private static SalesDocumentCopy Document(string kind = "invoice", string currency = "EGP", string? original = null, bool lines = true) =>
        SalesDocumentCopy.Create("HQ", kind, kind == "invoice" ? "INV-1" : "CN-1", new DateOnly(2027, 3, 1), currency, "C001", "Paper Co", "شركة الورق", "987654321",
            original, 28.5m, 3.99m, 32.49m, Posted,
            lines
                ? [new SalesDocumentLine(1, "PEN", "Pen", 3m, 10m, 5m, "VAT14", 14m, 28.5m, 3.99m)]
                : []);

    private static EtaBuildInput Input(SalesDocumentCopy? document = null, EInvoicingSettings? settings = null, bool party = true, string? original = null, string baseCurrency = "EGP",
        string? etaCode = "6221234567890", string? unit = "EA") => new(
        document ?? Document(), settings ?? Settings(), "Nile Press", baseCurrency,
        party ? PartyCopy.Create("C001", "Paper Co", "شركة الورق", "987654321", "EG", true, 1) : null,
        new Dictionary<string, ItemCopy> { ["PEN"] = ItemCopy.Create("PEN", "Pen", "قلم", "PCS", etaCode is null ? null : "GS1", etaCode, true, 1) },
        new Dictionary<string, UnitCopy> { ["PCS"] = UnitCopy.Create("PCS", unit, true, 1) },
        original);

    [Fact]
    public void AnInvoiceBecomesETAsDocumentWithItsLinesTotalsAndTaxes()
    {
        var built = EtaDocumentBuilder.Build(Input());

        built.IsBuilt.ShouldBeTrue(string.Join(" ", built.Problems));
        var d = built.Document!;
        (d["documentType"]!.GetValue<string>(), d["documentTypeVersion"]!.GetValue<string>(), d["internalID"]!.GetValue<string>(), d["dateTimeIssued"]!.GetValue<string>())
            .ShouldBe(("i", "1.0", "INV-1", "2027-03-01T10:00:00Z"));
        (d["issuer"]!["id"]!.GetValue<string>(), d["issuer"]!["address"]!["governate"]!.GetValue<string>(), d["issuer"]!["address"]!["branchID"]!.GetValue<string>())
            .ShouldBe(("123456789", "Cairo", "0"));
        (d["receiver"]!["type"]!.GetValue<string>(), d["receiver"]!["id"]!.GetValue<string>()).ShouldBe(("B", "987654321"));
        d["taxpayerActivityCode"]!.GetValue<string>().ShouldBe("4690");

        var line = d["invoiceLines"]![0]!;
        (line["itemType"]!.GetValue<string>(), line["itemCode"]!.GetValue<string>(), line["unitType"]!.GetValue<string>(), line["internalCode"]!.GetValue<string>())
            .ShouldBe(("GS1", "6221234567890", "EA", "PEN"));
        (line["salesTotal"]!.GetValue<decimal>(), line["netTotal"]!.GetValue<decimal>(), line["itemsDiscount"]!.GetValue<decimal>(), line["total"]!.GetValue<decimal>())
            .ShouldBe((30m, 28.5m, 1.5m, 32.49m));
        var tax = line["taxableItems"]![0]!;
        (tax["taxType"]!.GetValue<string>(), tax["subType"]!.GetValue<string>(), tax["rate"]!.GetValue<decimal>(), tax["amount"]!.GetValue<decimal>())
            .ShouldBe(("T1", "V009", 14m, 3.99m));
        (d["totalSalesAmount"]!.GetValue<decimal>(), d["netAmount"]!.GetValue<decimal>(), d["totalAmount"]!.GetValue<decimal>(), d["totalDiscountAmount"]!.GetValue<decimal>())
            .ShouldBe((30m, 28.5m, 32.49m, 1.5m));
        d["taxTotals"]![0]!["amount"]!.GetValue<decimal>().ShouldBe(3.99m);
    }

    [Fact]
    public void ACreditNoteReferencesTheInvoiceETAKnows()
    {
        var built = EtaDocumentBuilder.Build(Input(Document("credit-note", original: "INV-1"), original: "uuid-of-invoice"));

        built.Document!["documentType"]!.GetValue<string>().ShouldBe("c");
        built.Document["references"]![0]!.GetValue<string>().ShouldBe("uuid-of-invoice");
    }

    [Fact]
    public void ACustomerWithoutATaxNumberIsAPerson()
    {
        var input = Input() with { Party = PartyCopy.Create("C001", "Ali", "علي", null, "EG", true, 1) };

        var receiver = EtaDocumentBuilder.Build(input).Document!["receiver"]!;

        receiver["type"]!.GetValue<string>().ShouldBe("P");
        receiver["id"].ShouldBeNull();
    }

    [Fact]
    public void WhatCanStillBeFixedIsReportedAndNotFinal()
    {
        var built = EtaDocumentBuilder.Build(Input(Document("credit-note", original: "INV-1"), Settings(address: false), party: false, etaCode: null));

        built.IsBuilt.ShouldBeFalse();
        built.Final.ShouldBeFalse();
        built.Problems.ShouldContain(p => p.Contains("address"));
        built.Problems.ShouldContain(p => p.Contains("customer C001"));
        built.Problems.ShouldContain(p => p.Contains("no ETA id"));
        built.Problems.ShouldContain(p => p.Contains("ETA code (GS1 or EGS)"));
        EtaDocumentBuilder.Build(Input(unit: null)).Problems.ShouldContain(p => p.Contains("ETA unit code"));
    }

    [Fact]
    public void ALineWithoutAnItemIsReported()
    {
        var document = SalesDocumentCopy.Create("HQ", "invoice", "INV-1", new DateOnly(2027, 3, 1), "EGP", "C001", null, null, null, null, 10m, 1.4m, 11.4m, Posted,
            [new SalesDocumentLine(1, null, "Delivery", 1m, 10m, 0m, "VAT14", 14m, 10m, 1.4m)]);

        EtaDocumentBuilder.Build(Input(document)).Problems.ShouldContain(p => p.StartsWith("Line 1:") && p.Contains("item"));
    }

    [Fact]
    public void WhatETACanNeverTakeIsFinal()
    {
        var foreign = EtaDocumentBuilder.Build(Input(Document(currency: "USD"), baseCurrency: "USD"));
        var empty = EtaDocumentBuilder.Build(Input(Document(lines: false)));

        (foreign.Final, foreign.IsBuilt, empty.Final).ShouldBe((true, false, true));
        foreign.Problems.Single().ShouldContain("Egyptian pounds");
    }

    [Fact]
    public void ATaxLineWithoutARateIsExemptAndOtherRatesAreOtherVat()
    {
        SalesDocumentCopy Doc(decimal rate) => SalesDocumentCopy.Create("HQ", "invoice", "INV-1", new DateOnly(2027, 3, 1), "EGP", "C001", null, null, null, null, 10m, 0m, 10m, Posted,
            [new SalesDocumentLine(1, "PEN", "Pen", 1m, 10m, 0m, "X", rate, 10m, 0m)]);

        string Sub(decimal rate) => EtaDocumentBuilder.Build(Input(Doc(rate))).Document!["invoiceLines"]![0]!["taxableItems"]![0]!["subType"]!.GetValue<string>();

        (Sub(0m), Sub(5m), Sub(14m)).ShouldBe(("V003", "V010", "V009"));
    }

    [Fact]
    public void TheSerializedTextHasCapitalNamesQuotedValuesAndRepeatsAnArrayNameBeforeEachItem()
    {
        var document = new JsonObject
        {
            ["issuer"] = new JsonObject { ["id"] = "123", ["type"] = "B" },
            ["internalID"] = "INV-1",
            ["lines"] = new JsonArray(new JsonObject { ["qty"] = 2.5m }, new JsonObject { ["qty"] = 1m }),
            ["signatures"] = new JsonArray(new JsonObject { ["value"] = "left out" })
        };

        EtaSerializer.Canonical(document).ShouldBe("\"ISSUER\"\"ID\"\"123\"\"TYPE\"\"B\"\"INTERNALID\"\"INV-1\"\"LINES\"\"LINES\"\"QTY\"\"2.5\"\"LINES\"\"QTY\"\"1\"");
    }

    [Fact]
    public void NumbersCarryNoTrailingZerosSoTheJsonAndTheSignedTextAgree()
    {
        var built = EtaDocumentBuilder.Build(Input());

        var json = built.Document!.ToJsonString();
        var canonical = EtaSerializer.Canonical(built.Document);

        json.ShouldContain("\"netAmount\":28.5,");
        json.ShouldNotContain("28.50");
        canonical.ShouldContain("\"NETAMOUNT\"\"28.5\"");
    }
}
