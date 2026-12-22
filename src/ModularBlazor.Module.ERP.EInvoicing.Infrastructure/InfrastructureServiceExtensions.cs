using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data;
using ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Eta;
using ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Http;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Submissions;
using ModularBlazor.Module.ERP.EInvoicing.UseCases;

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure;

public static class InfrastructureServiceExtensions
{
    /// <summary>
    /// The module's data access, in the module's own container: the tenant DbContext, and through it
    /// <c>IRepository&lt;T&gt;</c> / <c>IReadRepository&lt;T&gt;</c> for every aggregate root, and the integration events
    /// (outbox to publish, inbox the host delivers subscribed events to). The connection comes from the tenant.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddTenantDbContext<EInvoicingDbContext>();
        services.AddIntegrationEvents<EInvoicingDbContext>(o => o.Source = "erp-einvoicing");
        services.AddDataProtection();
        services.AddScoped<ISecretProtector, DataProtectionSecretProtector>();
        services.AddHttpContextAccessor();
        services.AddScoped<SubmissionProcessor>();
        services.AddSingleton<IDocumentSigner, CmsDocumentSigner>();
        services.AddSingleton(TimeProvider.System);
        services.AddHttpClient<IEtaGateway, HttpEtaGateway>(c => c.Timeout = TimeSpan.FromSeconds(30));
        services.AddHostedService<SubmissionWorker>();
        services.AddHttpClient<ICompanyLookup, MasterDataCompanyLookup>();
        return services;
    }
}
