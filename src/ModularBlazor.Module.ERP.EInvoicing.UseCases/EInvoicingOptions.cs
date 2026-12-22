namespace ModularBlazor.Module.ERP.EInvoicing.UseCases;

/// <summary>Module settings (section <c>EInvoicing</c>; defaults in the manifest, changed on the Host Modules page).</summary>
public sealed class EInvoicingOptions
{
    /// <summary>The gateway's address, to ask MasterData about a company this module has not heard of yet.</summary>
    public string ApiBaseUrl { get; set; } = "";

    /// <summary>How often the queue looks for documents to send or to ask ETA about, in seconds.</summary>
    public int PollSeconds { get; set; } = 30;

    /// <summary>How many documents one pass takes per tenant.</summary>
    public int BatchSize { get; set; } = 20;
}
