using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.EInvoicing.Infrastructure;
using ModularBlazor.Module.ERP.EInvoicing.UseCases;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Companies;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Documents;

namespace ModularBlazor.Module.ERP.EInvoicing.Web.Configurations;

public static class ServiceConfigs
{
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<EInvoicingOptions>(settings.GetSection("EInvoicing"));
        services.AddInfrastructureServices();
        services.AddScoped<CompanyDirectory>();
        services.TryAddSingleton(TimeProvider.System);

        // Integration event handlers, by pattern; the same patterns are the manifest's Subscriptions.
        services.AddIntegrationHandler<CompanyChangedHandler>(EInvoicingEvents.CompanyChanged);
        services.AddIntegrationHandler<ItemChangedHandler>(EInvoicingEvents.ItemChanged);
        services.AddIntegrationHandler<UnitChangedHandler>(EInvoicingEvents.UnitChanged);
        services.AddIntegrationHandler<PartyChangedHandler>(EInvoicingEvents.PartyChanged);
        services.AddIntegrationHandler<SalesPostedHandler>(EInvoicingEvents.SalesPosted);

        services.AddMediatorSourceGen();
        return services;
    }
}
