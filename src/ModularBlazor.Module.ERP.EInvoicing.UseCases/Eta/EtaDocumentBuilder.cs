using System.Globalization;
using System.Text.Json.Nodes;
using ModularBlazor.Module.ERP.EInvoicing.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.PartyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;

namespace ModularBlazor.Module.ERP.EInvoicing.UseCases.Eta;

/// <summary>What the builder needs besides the document.</summary>
/// <param name="OriginalEtaUuid">For a credit note: ETA's id of the invoice it takes back from.</param>
public sealed record EtaBuildInput(
    SalesDocumentCopy Document, EInvoicingSettings Settings, string IssuerName, string BaseCurrency, PartyCopy? Party,
    IReadOnlyDictionary<string, ItemCopy> Items, IReadOnlyDictionary<string, UnitCopy> Units, string? OriginalEtaUuid);

/// <param name="Document">The ETA document without its signature; null when it cannot be built.</param>
/// <param name="Problems">What is missing or wrong, one sentence each.</param>
/// <param name="Final">True when no later change can fix it (the document is not one ETA can take); false when the data may still arrive or be corrected.</param>
public sealed record EtaBuildResult(JsonObject? Document, IReadOnlyList<string> Problems, bool Final)
{
    public bool IsBuilt => Document is not null;
}

/// <summary>
/// Builds the Egyptian tax authority's document (e-invoice JSON version 1.0) from a posted invoice or credit note: the issuer from the company's
/// settings, the receiver from the customer, every line with the item's and unit's ETA codes, the totals and taxes. Amounts are in Egyptian pounds.
/// Taxes: a line with a rate is VAT (T1, subtype V009 at 14 percent, V010 at any other rate); a line without one is exempt (T1, V003).
/// </summary>
public static class EtaDocumentBuilder
{
    public const string DocumentTypeVersion = "1.0";

    public static EtaBuildResult Build(EtaBuildInput input)
    {
        var (d, s) = (input.Document, input.Settings);
        var problems = new List<string>();

        if (!string.Equals(input.BaseCurrency, "EGP", StringComparison.OrdinalIgnoreCase) || !string.Equals(d.Currency, "EGP", StringComparison.OrdinalIgnoreCase))
            return new EtaBuildResult(null, [$"ETA takes documents in Egyptian pounds; this one is in {d.Currency}."], Final: true);
        if (!d.HasLines) return new EtaBuildResult(null, ["The document came without lines (from an older Finance), so there is nothing to send."], Final: true);

        if (!s.HasAddress) problems.Add("Enter the issuing branch's address (governorate, city, street, building number) in the e-invoicing settings.");
        if (s.IssuerRegistrationNumber.Length == 0 || s.ActivityCode.Length == 0) problems.Add("Enter the tax registration number and activity code in the e-invoicing settings.");
        if (input.Party is null) problems.Add($"The customer {d.PartyCode} has not come from MasterData yet.");
        if (d.Kind == "credit-note" && input.OriginalEtaUuid is null) problems.Add("The invoice this credit note takes back from has no ETA id yet.");

        var lines = new JsonArray();
        decimal sales = 0, discount = 0, net = 0, tax = 0;
        foreach (var line in d.Lines)
        {
            var at = $"Line {line.LineNumber}: ";
            if (line.ItemCode is null) { problems.Add(at + "name the item sold; ETA wants an item code on every line."); continue; }
            if (!input.Items.TryGetValue(line.ItemCode, out var item)) { problems.Add(at + $"the item {line.ItemCode} has not come from MasterData yet."); continue; }
            if (!item.HasEtaCode) { problems.Add(at + $"give the item {item.Code} its ETA code (GS1 or EGS) in MasterData."); continue; }
            if (!input.Units.TryGetValue(item.UnitCode, out var unit) || unit.EtaUnitCode is null) { problems.Add(at + $"give the unit {item.UnitCode} its ETA unit code in MasterData."); continue; }

            var salesTotal = Round(line.Quantity * line.UnitPrice);
            var itemsDiscount = Round(salesTotal - line.Net);
            var (taxType, subType) = line.TaxRate == 0 ? ("T1", "V003") : ("T1", line.TaxRate == 14m ? "V009" : "V010");
            lines.Add(new JsonObject
            {
                ["description"] = line.Description,
                ["itemType"] = item.EtaCodeType,
                ["itemCode"] = item.EtaCode,
                ["unitType"] = unit.EtaUnitCode,
                ["quantity"] = Num(line.Quantity),
                ["internalCode"] = item.Code,
                ["salesTotal"] = Num(salesTotal),
                ["total"] = Num(line.Net + line.Tax),
                ["valueDifference"] = Num(0),
                ["totalTaxableFees"] = Num(0),
                ["netTotal"] = Num(line.Net),
                ["itemsDiscount"] = Num(itemsDiscount),
                ["unitValue"] = new JsonObject { ["currencySold"] = "EGP", ["amountEGP"] = Num(line.UnitPrice) },
                ["discount"] = new JsonObject { ["rate"] = Num(line.DiscountPercent), ["amount"] = Num(itemsDiscount) },
                ["taxableItems"] = new JsonArray(new JsonObject
                {
                    ["taxType"] = taxType, ["amount"] = Num(line.Tax), ["subType"] = subType, ["rate"] = Num(line.TaxRate)
                })
            });
            (sales, discount, net, tax) = (sales + salesTotal, discount + itemsDiscount, net + line.Net, tax + line.Tax);
        }
        if (problems.Count > 0) return new EtaBuildResult(null, problems, Final: false);

        var party = input.Party!;
        var isBusiness = !string.IsNullOrWhiteSpace(party.TaxRegistrationNumber);
        var foreign = !string.Equals(party.Country, "EG", StringComparison.OrdinalIgnoreCase);
        var receiver = new JsonObject
        {
            ["address"] = new JsonObject
            {
                ["country"] = party.Country.ToUpperInvariant(), ["governate"] = "-", ["regionCity"] = "-", ["street"] = "-", ["buildingNumber"] = "-"
            },
            ["type"] = foreign ? "F" : isBusiness ? "B" : "P",
            ["name"] = party.NameAr.Length > 0 ? party.NameAr : party.NameEn
        };
        if (isBusiness) receiver["id"] = party.TaxRegistrationNumber!.Trim();

        var issued = (d.PostedAt ?? new DateTimeOffset(d.Date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)).ToUniversalTime();
        var document = new JsonObject
        {
            ["issuer"] = new JsonObject
            {
                ["address"] = new JsonObject
                {
                    ["branchID"] = s.BranchCode, ["country"] = "EG", ["governate"] = s.Governorate, ["regionCity"] = s.City, ["street"] = s.Street,
                    ["buildingNumber"] = s.BuildingNumber
                },
                ["type"] = "B",
                ["id"] = s.IssuerRegistrationNumber,
                ["name"] = input.IssuerName
            },
            ["receiver"] = receiver,
            ["documentType"] = d.Kind == "credit-note" ? "c" : "i",
            ["documentTypeVersion"] = DocumentTypeVersion,
            ["dateTimeIssued"] = issued.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            ["taxpayerActivityCode"] = s.ActivityCode,
            ["internalID"] = d.Number
        };
        if (d.Kind == "credit-note") document["references"] = new JsonArray(input.OriginalEtaUuid);
        document["invoiceLines"] = lines;
        document["totalDiscountAmount"] = Num(discount);
        document["totalSalesAmount"] = Num(sales);
        document["netAmount"] = Num(net);
        document["taxTotals"] = new JsonArray(new JsonObject { ["taxType"] = "T1", ["amount"] = Num(tax) });
        document["totalAmount"] = Num(net + tax);
        document["extraDiscountAmount"] = Num(0);
        document["totalItemsDiscountAmount"] = Num(discount);
        return new EtaBuildResult(document, [], Final: false);
    }

    private static decimal Round(decimal value) => decimal.Round(value, 5, MidpointRounding.AwayFromZero);

    /// <summary>A number without trailing zeros, so the JSON and the text that is signed agree.</summary>
    private static JsonNode Num(decimal value) => JsonValue.Create(value / 1.0000000000000000000000000000m)!;
}
