using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using ModularBlazor.Module.ERP.EInvoicing.Web.Configurations;

namespace ModularBlazor.Module.ERP.EInvoicing.Web;

public sealed class EInvoicingModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("erp-einvoicing", "EInvoicing", "0.1.0", "erp-einvoicing")
    {
        Description = "ERP e-invoicing (Egypt, ETA): the company's ETA credentials and signing certificate, and the submission of Finance's invoices to the tax authority.",
        DefaultSettings = new Dictionary<string, string?> { ["EInvoicing:ApiBaseUrl"] = "" },
        Permissions = EInvoicingPermissions.All,
        Subscriptions = EInvoicingEvents.Subscriptions
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
