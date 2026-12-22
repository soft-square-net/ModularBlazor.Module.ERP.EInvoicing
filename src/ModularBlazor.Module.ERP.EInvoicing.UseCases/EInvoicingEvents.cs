namespace ModularBlazor.Module.ERP.EInvoicing.UseCases;

/// <summary>
/// The module's integration events. Each carries the whole record. Never change a published version's data: add a
/// <c>v2</c> next to it.
/// </summary>
public static class EInvoicingEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged];
}
