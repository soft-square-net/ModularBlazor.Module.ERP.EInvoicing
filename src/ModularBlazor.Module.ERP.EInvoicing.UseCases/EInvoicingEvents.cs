namespace ModularBlazor.Module.ERP.EInvoicing.UseCases;

/// <summary>
/// The module's integration events. Each carries the whole record. Never change a published version's data: add a
/// <c>v2</c> next to it. This module publishes none yet (its submissions come with G15).
/// </summary>
public static class EInvoicingEvents
{
    /// <summary>MasterData's companies, items, units and parties, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";
    public const string ItemChanged = "erp-masterdata.item-changed.v1";
    public const string UnitChanged = "erp-masterdata.unit-changed.v1";
    public const string PartyChanged = "erp-masterdata.party-changed.v1";

    /// <summary>Finance's posted sales invoices and credit notes: what is to be sent to the tax authority.</summary>
    public const string SalesPosted = "erp-finance.sales-posted.v1";

    /// <summary>Published when ETA has decided a document: valid, rejected, or cancelled (see <see cref="DocumentDecided"/>). Finance keeps it on the document.</summary>
    public const string DocumentDecided = "erp-einvoicing.document-decided.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, ItemChanged, UnitChanged, PartyChanged, SalesPosted];
}
