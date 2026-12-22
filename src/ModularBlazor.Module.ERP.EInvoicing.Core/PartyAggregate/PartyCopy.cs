namespace ModularBlazor.Module.ERP.EInvoicing.Core.PartyAggregate;

/// <summary>What e-invoicing keeps of a MasterData party: who the receiver of a document is to the tax authority.</summary>
public sealed class PartyCopy : AggregateRoot<int>, ITenantOwned
{
    public const int CodeMaxLength = 30;

    private PartyCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public string? TaxRegistrationNumber { get; private set; }

    /// <summary>The two-letter country code (EG for Egypt).</summary>
    public string Country { get; private set; } = "";

    public bool IsCustomer { get; private set; }
    public int SourceVersion { get; private set; }

    public static PartyCopy Create(string code, string nameEn, string nameAr, string? taxRegistrationNumber, string country, bool isCustomer, int version) =>
        new() { Code = code, NameEn = nameEn, NameAr = nameAr, TaxRegistrationNumber = taxRegistrationNumber, Country = country, IsCustomer = isCustomer, SourceVersion = version };

    public void Apply(string nameEn, string nameAr, string? taxRegistrationNumber, string country, bool isCustomer, int version)
    {
        if (version <= SourceVersion) return;
        (NameEn, NameAr, TaxRegistrationNumber, Country, IsCustomer, SourceVersion) = (nameEn, nameAr, taxRegistrationNumber, country, isCustomer, version);
    }
}

public sealed class PartyCopyByCodeSpec : SingleResultSpecification<PartyCopy>
{
    public PartyCopyByCodeSpec(string code) => Query.Where(p => p.Code == code);
}
