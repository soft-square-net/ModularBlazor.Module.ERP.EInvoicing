using System.Security.Cryptography.X509Certificates;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.EInvoicing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Companies;

namespace ModularBlazor.Module.ERP.EInvoicing.UseCases.Settings;

/// <summary>A company's e-invoicing settings as the screen sees them. No secret leaves the module: only whether one is set.</summary>
/// <param name="Version">0 until the company's settings are first saved.</param>
public sealed record SettingsDto(
    string CompanyCode, bool Enabled, EtaEnvironment Environment, string IssuerRegistrationNumber, string BranchCode, string ActivityCode, string ClientId,
    bool HasClientSecret, bool HasCertificate, string? CertificateSubject, string? CertificateThumbprint, DateTimeOffset? CertificateNotAfter, int Version,
    string Governorate = "", string City = "", string Street = "", string BuildingNumber = "")
{
    public static SettingsDto From(EInvoicingSettings s) => new(
        s.CompanyCode, s.Enabled, s.Environment, s.IssuerRegistrationNumber, s.BranchCode, s.ActivityCode, s.ClientId, s.HasClientSecret, s.HasCertificate,
        s.CertificateSubject, s.CertificateThumbprint, s.CertificateNotAfter, s.Version, s.Governorate, s.City, s.Street, s.BuildingNumber);

    public static SettingsDto None(string company) => new(
        company, false, EtaEnvironment.Preproduction, "", "0", "", "", false, false, null, null, null, 0);
}

/// <summary>Reads a PKCS#12 file: refuses a wrong password, a file without a private key and one that has expired.</summary>
public static class SigningCertificate
{
    public static Result<CertificateInfo> Read(byte[] pfx, string password, DateTimeOffset now)
    {
        try
        {
            using var certificate = X509CertificateLoader.LoadPkcs12(pfx, password, X509KeyStorageFlags.EphemeralKeySet);
            if (!certificate.HasPrivateKey) return Result<CertificateInfo>.Invalid(new ValidationError("certificate", "The file has no private key to sign with."));
            var until = new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero);
            if (until <= now) return Result<CertificateInfo>.Invalid(new ValidationError("certificate", $"The certificate expired on {until:yyyy-MM-dd}."));
            return new CertificateInfo(certificate.Subject, certificate.Thumbprint, until);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return Result<CertificateInfo>.Invalid(new ValidationError("certificate", "The file is not a certificate (PKCS#12, .pfx), or the password is wrong."));
        }
    }
}

public sealed record GetSettingsQuery(string Company) : IQuery<Result<SettingsDto>>;

public sealed class GetSettingsHandler(IReadRepository<EInvoicingSettings> settings, CompanyDirectory companies) : IQueryHandler<GetSettingsQuery, Result<SettingsDto>>
{
    public async ValueTask<Result<SettingsDto>> Handle(GetSettingsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SettingsDto>();
        return await settings.FirstOrDefaultAsync(new EInvoicingSettingsSpec(company.Value.Code), ct) is { } saved
            ? SettingsDto.From(saved)
            : SettingsDto.None(company.Value.Code);
    }
}

/// <param name="ClientSecret">The new ETA client secret; null or empty keeps the one stored.</param>
public sealed record UpdateSettingsCommand(
    string Company, int Version, bool Enabled, EtaEnvironment Environment, string? IssuerRegistrationNumber, string? BranchCode, string? ActivityCode,
    string? ClientId, string? ClientSecret, string? Governorate = null, string? City = null, string? Street = null, string? BuildingNumber = null)
    : ICommand<Result<SettingsDto>>;

public sealed class UpdateSettingsHandler(IRepository<EInvoicingSettings> settings, CompanyDirectory companies, ISecretProtector protector)
    : ICommandHandler<UpdateSettingsCommand, Result<SettingsDto>>
{
    public async ValueTask<Result<SettingsDto>> Handle(UpdateSettingsCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SettingsDto>();
        var secret = string.IsNullOrEmpty(command.ClientSecret) ? null : protector.Protect(command.ClientSecret);

        var saved = await settings.FirstOrDefaultAsync(new EInvoicingSettingsSpec(company.Value.Code), ct);
        if (saved is null)
        {
            if (command.Version != 0) return Result<SettingsDto>.Conflict(Stale.Message("The e-invoicing settings"));
            saved = EInvoicingSettings.Create(company.Value.Code, command.Enabled, command.Environment, command.IssuerRegistrationNumber, command.BranchCode,
                command.ActivityCode, command.ClientId, secret, command.Governorate, command.City, command.Street, command.BuildingNumber);
            await settings.AddAsync(saved, ct);
        }
        else
        {
            if (saved.Version != command.Version) return Result<SettingsDto>.Conflict(Stale.Message("The e-invoicing settings"));
            saved.Update(command.Enabled, command.Environment, command.IssuerRegistrationNumber, command.BranchCode, command.ActivityCode, command.ClientId, secret,
                command.Governorate, command.City, command.Street, command.BuildingNumber);
            await settings.UpdateAsync(saved, ct);
        }
        return SettingsDto.From(saved);
    }
}

/// <summary>Stores the signing certificate (a PKCS#12 file) and its password, after checking that they open and the certificate is current.</summary>
public sealed record SetCertificateCommand(string Company, int Version, byte[] Pfx, string Password) : ICommand<Result<SettingsDto>>;

public sealed class SetCertificateHandler(IRepository<EInvoicingSettings> settings, CompanyDirectory companies, ISecretProtector protector, TimeProvider clock)
    : ICommandHandler<SetCertificateCommand, Result<SettingsDto>>
{
    public const int MaxFileBytes = 64 * 1024;

    public async ValueTask<Result<SettingsDto>> Handle(SetCertificateCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SettingsDto>();
        if (command.Pfx.Length is 0 or > MaxFileBytes) return Result<SettingsDto>.Invalid(new ValidationError("certificate", "The certificate file is up to 64 KB."));
        var info = SigningCertificate.Read(command.Pfx, command.Password ?? "", clock.GetUtcNow());
        if (!info.IsSuccess) return Result<SettingsDto>.Invalid(info.ValidationErrors.ToArray());

        var saved = await settings.FirstOrDefaultAsync(new EInvoicingSettingsSpec(company.Value.Code), ct);
        var isNew = saved is null;
        if (isNew)
        {
            if (command.Version != 0) return Result<SettingsDto>.Conflict(Stale.Message("The e-invoicing settings"));
            saved = EInvoicingSettings.Create(company.Value.Code, false, EtaEnvironment.Preproduction, null, null, null, null, null);
        }
        else if (saved!.Version != command.Version) return Result<SettingsDto>.Conflict(Stale.Message("The e-invoicing settings"));

        saved!.SetCertificate(protector.Protect(Convert.ToBase64String(command.Pfx)), protector.Protect(command.Password!), info.Value);
        if (isNew) await settings.AddAsync(saved, ct); else await settings.UpdateAsync(saved, ct);
        return SettingsDto.From(saved);
    }
}

public sealed record RemoveCertificateCommand(string Company, int Version) : ICommand<Result<SettingsDto>>;

public sealed class RemoveCertificateHandler(IRepository<EInvoicingSettings> settings, CompanyDirectory companies) : ICommandHandler<RemoveCertificateCommand, Result<SettingsDto>>
{
    public async ValueTask<Result<SettingsDto>> Handle(RemoveCertificateCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SettingsDto>();
        if (await settings.FirstOrDefaultAsync(new EInvoicingSettingsSpec(company.Value.Code), ct) is not { HasCertificate: true } saved)
            return Result<SettingsDto>.NotFound("The company has no certificate.");
        if (saved.Version != command.Version) return Result<SettingsDto>.Conflict(Stale.Message("The e-invoicing settings"));
        saved.RemoveCertificate();
        await settings.UpdateAsync(saved, ct);
        return SettingsDto.From(saved);
    }
}
