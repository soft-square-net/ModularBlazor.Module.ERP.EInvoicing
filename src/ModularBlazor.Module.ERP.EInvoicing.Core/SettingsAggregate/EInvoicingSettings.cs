namespace ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;

/// <summary>Which ETA system a company submits to. Preproduction is the tax authority's test portal.</summary>
public enum EtaEnvironment
{
    Preproduction = 1,
    Production = 2
}

/// <summary>What the signing certificate looks like: read from the file when it was uploaded, shown on screen, never the key.</summary>
public sealed record CertificateInfo(string Subject, string Thumbprint, DateTimeOffset NotAfter);

/// <summary>
/// A company's e-invoicing settings: who it is to the Egyptian tax authority (ETA), the credentials of its ETA integration and
/// the certificate it signs with. Nothing is stored until one is changed. The secrets (the client secret, the certificate file and
/// its password) are kept protected: this class holds what the infrastructure protected, never the clear text.
/// </summary>
public sealed class EInvoicingSettings : AggregateRoot<int>, ITenantOwned
{
    public const int ClientIdMaxLength = 100;
    public const int SecretMaxLength = 8000;
    public const int AddressPartMaxLength = 100;

    private EInvoicingSettings() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";

    /// <summary>Documents are submitted only while this is on, and it needs every setting below.</summary>
    public bool Enabled { get; private set; }

    public EtaEnvironment Environment { get; private set; } = EtaEnvironment.Preproduction;

    /// <summary>The company's tax registration number as ETA knows it: nine digits.</summary>
    public string IssuerRegistrationNumber { get; private set; } = "";

    /// <summary>The ETA branch id of the issuing branch ("0" for the head office).</summary>
    public string BranchCode { get; private set; } = "0";

    /// <summary>The company's ETA activity code (four to six digits).</summary>
    public string ActivityCode { get; private set; } = "";

    /// <summary>The issuing branch's address as ETA wants it (every document carries it). Empty until typed.</summary>
    public string Governorate { get; private set; } = "";

    public string City { get; private set; } = "";
    public string Street { get; private set; } = "";
    public string BuildingNumber { get; private set; } = "";

    public bool HasAddress => Governorate.Length > 0 && City.Length > 0 && Street.Length > 0 && BuildingNumber.Length > 0;

    public string ClientId { get; private set; } = "";

    /// <summary>The ETA client secret, protected. Empty: not set.</summary>
    public string ProtectedClientSecret { get; private set; } = "";

    /// <summary>The certificate file (PKCS#12), protected. Empty: no certificate.</summary>
    public string ProtectedCertificate { get; private set; } = "";

    public string ProtectedCertificatePassword { get; private set; } = "";
    public string? CertificateSubject { get; private set; }
    public string? CertificateThumbprint { get; private set; }
    public DateTimeOffset? CertificateNotAfter { get; private set; }

    public int Version { get; private set; }

    public bool HasClientSecret => ProtectedClientSecret.Length > 0;
    public bool HasCertificate => ProtectedCertificate.Length > 0;

    public static EInvoicingSettings Create(
        string companyCode, bool enabled, EtaEnvironment environment, string? issuerRegistrationNumber, string? branchCode, string? activityCode,
        string? clientId, string? protectedClientSecret, string? governorate = null, string? city = null, string? street = null, string? buildingNumber = null)
    {
        var settings = new EInvoicingSettings { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength) };
        settings.Set(enabled, environment, issuerRegistrationNumber, branchCode, activityCode, clientId, protectedClientSecret, governorate, city, street, buildingNumber);
        return settings;
    }

    /// <param name="protectedClientSecret">The new secret, protected; null keeps the one stored.</param>
    public void Update(
        bool enabled, EtaEnvironment environment, string? issuerRegistrationNumber, string? branchCode, string? activityCode,
        string? clientId, string? protectedClientSecret, string? governorate = null, string? city = null, string? street = null, string? buildingNumber = null)
    {
        Set(enabled, environment, issuerRegistrationNumber, branchCode, activityCode, clientId, protectedClientSecret, governorate, city, street, buildingNumber);
        Version++;
    }

    public void SetCertificate(string protectedCertificate, string protectedPassword, CertificateInfo info)
    {
        if (protectedCertificate.Length == 0 || protectedPassword.Length == 0) throw new DomainException("The certificate and its password are both needed.");
        (ProtectedCertificate, ProtectedCertificatePassword) = (protectedCertificate, protectedPassword);
        (CertificateSubject, CertificateThumbprint, CertificateNotAfter) = (info.Subject, info.Thumbprint, info.NotAfter);
        Version++;
    }

    public void RemoveCertificate()
    {
        if (Enabled) throw new DomainException("Turn e-invoicing off before removing the certificate.");
        (ProtectedCertificate, ProtectedCertificatePassword) = ("", "");
        (CertificateSubject, CertificateThumbprint, CertificateNotAfter) = (null, null, null);
        Version++;
    }

    private void Set(
        bool enabled, EtaEnvironment environment, string? issuerRegistrationNumber, string? branchCode, string? activityCode, string? clientId,
        string? protectedClientSecret, string? governorate, string? city, string? street, string? buildingNumber)
    {
        string Part(string? value, string current, string what)
        {
            if (value is null) return current;
            var text = value.Trim();
            if (text.Length > AddressPartMaxLength) throw new DomainException($"{what} is at most {AddressPartMaxLength} characters.");
            return text;
        }
        var (gov, town, road, building) = (Part(governorate, Governorate, "The governorate"), Part(city, City, "The city"), Part(street, Street, "The street"),
            Part(buildingNumber, BuildingNumber, "The building number"));
        if (!Enum.IsDefined(environment)) throw new DomainException("The environment is preproduction or production.");
        var issuer = issuerRegistrationNumber?.Trim() ?? "";
        if (issuer.Length > 0 && !(issuer.Length == 9 && issuer.All(char.IsAsciiDigit)))
            throw new DomainException("A tax registration number is nine digits.");
        var branch = string.IsNullOrWhiteSpace(branchCode) ? "0" : branchCode.Trim();
        if (branch.Length > 10 || !branch.All(char.IsAsciiDigit)) throw new DomainException("A branch code is up to ten digits.");
        var activity = activityCode?.Trim() ?? "";
        if (activity.Length > 0 && !(activity.Length is >= 4 and <= 6 && activity.All(char.IsAsciiDigit)))
            throw new DomainException("An activity code is four to six digits.");
        var client = clientId?.Trim() ?? "";
        if (client.Length > ClientIdMaxLength) throw new DomainException($"A client id is at most {ClientIdMaxLength} characters.");
        if (protectedClientSecret is { Length: > SecretMaxLength }) throw new DomainException("The client secret is too long.");

        var secret = protectedClientSecret ?? ProtectedClientSecret;
        if (enabled)
        {
            if (issuer.Length == 0) throw new DomainException("Enter the company's tax registration number before turning e-invoicing on.");
            if (activity.Length == 0) throw new DomainException("Enter the activity code before turning e-invoicing on.");
            if (client.Length == 0 || secret.Length == 0) throw new DomainException("Enter the ETA client id and secret before turning e-invoicing on.");
            if (!HasCertificate) throw new DomainException("Upload the signing certificate before turning e-invoicing on.");
        }

        (Enabled, Environment, IssuerRegistrationNumber, BranchCode, ActivityCode, ClientId, ProtectedClientSecret) =
            (enabled, environment, issuer, branch, activity, client, secret);
        (Governorate, City, Street, BuildingNumber) = (gov, town, road, building);
    }
}

public sealed class EInvoicingSettingsSpec : SingleResultSpecification<EInvoicingSettings>
{
    public EInvoicingSettingsSpec(string companyCode) => Query.Where(s => s.CompanyCode == companyCode);
}
