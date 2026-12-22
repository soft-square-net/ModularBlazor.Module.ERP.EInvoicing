using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;

namespace ModularBlazor.Module.ERP.EInvoicing.UseCases.Eta;

public static class EtaLinks
{
    /// <summary>The address of the document on ETA's portal, the one ETA's QR code holds. Null while ETA has not given the long id.</summary>
    public static string? ShareUrl(EtaEnvironment environment, string? uuid, string? longId) =>
        string.IsNullOrWhiteSpace(uuid) || string.IsNullOrWhiteSpace(longId) ? null
            : $"https://{(environment == EtaEnvironment.Production ? "" : "preprod.")}invoicing.eta.gov.eg/documents/{uuid}/share/{longId}";
}
