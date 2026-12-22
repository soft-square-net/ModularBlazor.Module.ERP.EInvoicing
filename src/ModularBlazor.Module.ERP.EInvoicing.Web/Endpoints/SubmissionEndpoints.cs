using ModularBlazor.Module.ERP.EInvoicing.Core.SubmissionAggregate;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Submissions;

namespace ModularBlazor.Module.ERP.EInvoicing.Web.Endpoints;

/// <summary>Where each posted document stands with the tax authority.</summary>
public static class SubmissionEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(EInvoicingPermissions.SubmissionsRead).WithName("EInvoicing_ListSubmissions");
        group.MapPost("/{company}/{number}/send-now", SendDocumentNowAsync).RequirePermission(EInvoicingPermissions.SubmissionsWrite).WithName("EInvoicing_SendDocumentNow");
        group.MapPost("/{company}/{number}/cancel", CancelAsync).RequirePermission(EInvoicingPermissions.SubmissionsCancel).WithName("EInvoicing_CancelDocument");
        group.MapPost("/{company}/send-now", SendNowAsync).RequirePermission(EInvoicingPermissions.SubmissionsWrite).WithName("EInvoicing_SendNow");
    }

    private static async Task<Results<Ok<IReadOnlyList<SubmissionDto>>, ProblemHttpResult>> ListAsync(
        string company, ISender sender, CancellationToken ct, SubmissionStatus? status = null, int skip = 0, int take = 50) =>
        (await sender.Send(new ListSubmissionsQuery(company, status, skip, take), ct)).ToOkResult();

    public sealed record CancelRequest(int Version, string Reason);

    public sealed record SendRequest(int Version);

    private static async Task<Results<Ok<SubmissionDto>, ProblemHttpResult>> SendDocumentNowAsync(string company, string number, SendRequest b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SendDocumentNowCommand(company, number, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<SubmissionDto>, ProblemHttpResult>> CancelAsync(string company, string number, CancelRequest b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CancelDocumentCommand(company, number, b.Version, b.Reason), ct)).ToOkResult();

    private static async Task<Results<Ok<ProcessSummary>, ProblemHttpResult>> SendNowAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SendNowCommand(company), ct)).ToOkResult();
}
