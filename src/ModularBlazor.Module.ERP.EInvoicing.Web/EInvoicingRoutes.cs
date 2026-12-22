using Carter;
using ModularBlazor.Module.ERP.EInvoicing.Web.Endpoints;

namespace ModularBlazor.Module.ERP.EInvoicing.Web;

public sealed class EInvoicingRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details for domain rules and lost races, on the module's own groups (module code, unloads with it).
        // One tag keeps one typed client (EInvoicingClient) for the module.
        DocumentEndpoints.Map(app.MapGroup("/documents").WithTags("EInvoicing").AddEndpointFilter<EInvoicingProblemsFilter>());
        SubmissionEndpoints.Map(app.MapGroup("/submissions").WithTags("EInvoicing").AddEndpointFilter<EInvoicingProblemsFilter>());
        SettingsEndpoints.Map(app.MapGroup("/settings").WithTags("EInvoicing").AddEndpointFilter<EInvoicingProblemsFilter>());
    }
}
