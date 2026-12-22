using ModularBlazor.Module.ERP.EInvoicing.UseCases.Documents;

namespace ModularBlazor.Module.ERP.EInvoicing.Web.Endpoints;

/// <summary>The posted invoices and credit notes that came from Finance.</summary>
public static class DocumentEndpoints
{
    public static void Map(IEndpointRouteBuilder group) =>
        group.MapGet("/{company}", ListAsync).RequirePermission(EInvoicingPermissions.DocumentsRead).WithName("EInvoicing_ListDocuments");

    private static async Task<Results<Ok<IReadOnlyList<DocumentSummary>>, ProblemHttpResult>> ListAsync(
        string company, ISender sender, CancellationToken ct, int skip = 0, int take = 50) =>
        (await sender.Send(new ListDocumentsQuery(company, skip, take), ct)).ToOkResult();
}
