using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Settings;

namespace ModularBlazor.Module.ERP.EInvoicing.Web.Endpoints;

/// <summary>A company's e-invoicing settings, and its signing certificate. No secret is ever returned.</summary>
public static class SettingsEndpoints
{
    /// <param name="ClientSecret">The new ETA client secret; leave it out to keep the stored one.</param>
    public sealed record SettingsEdit(
        int Version, bool Enabled, EtaEnvironment Environment, string? IssuerRegistrationNumber, string? BranchCode, string? ActivityCode, string? ClientId,
        string? ClientSecret, string? Governorate = null, string? City = null, string? Street = null, string? BuildingNumber = null);

    /// <param name="Pfx">The certificate file (PKCS#12), as bytes (base64 in JSON).</param>
    public sealed record CertificateUpload(int Version, byte[] Pfx, string Password);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", GetAsync).RequirePermission(EInvoicingPermissions.SettingsRead).WithName("EInvoicing_GetSettings");
        group.MapPut("/{company}", UpdateAsync).RequirePermission(EInvoicingPermissions.SettingsWrite).WithName("EInvoicing_UpdateSettings");
        group.MapPut("/{company}/certificate", SetCertificateAsync).RequirePermission(EInvoicingPermissions.SettingsWrite).WithName("EInvoicing_SetCertificate");
        group.MapDelete("/{company}/certificate", RemoveCertificateAsync).RequirePermission(EInvoicingPermissions.SettingsWrite).WithName("EInvoicing_RemoveCertificate");
    }

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> GetAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetSettingsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> UpdateAsync(string company, SettingsEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateSettingsCommand(company, b.Version, b.Enabled, b.Environment, b.IssuerRegistrationNumber, b.BranchCode, b.ActivityCode,
            b.ClientId, b.ClientSecret, b.Governorate, b.City, b.Street, b.BuildingNumber), ct)).ToOkResult();

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> SetCertificateAsync(string company, CertificateUpload b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SetCertificateCommand(company, b.Version, b.Pfx, b.Password), ct)).ToOkResult();

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> RemoveCertificateAsync(string company, int version, ISender sender, CancellationToken ct) =>
        (await sender.Send(new RemoveCertificateCommand(company, version), ct)).ToOkResult();
}
