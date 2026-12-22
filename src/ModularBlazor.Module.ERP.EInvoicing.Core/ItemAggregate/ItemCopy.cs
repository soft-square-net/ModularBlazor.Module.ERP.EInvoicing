namespace ModularBlazor.Module.ERP.EInvoicing.Core.ItemAggregate;

/// <summary>
/// What e-invoicing keeps of a MasterData item and its unit: the codes the tax authority wants on every line. MasterData owns them;
/// these copies follow its events (an older version changes nothing).
/// </summary>
public sealed class ItemCopy : AggregateRoot<int>, ITenantOwned
{
    public const int CodeMaxLength = 30;

    private ItemCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public string UnitCode { get; private set; } = "";

    /// <summary>"GS1" or "EGS"; null when the item has no ETA code yet.</summary>
    public string? EtaCodeType { get; private set; }

    public string? EtaCode { get; private set; }
    public bool IsActive { get; private set; }
    public int SourceVersion { get; private set; }

    public bool HasEtaCode => EtaCodeType is not null && EtaCode is not null;

    public static ItemCopy Create(string code, string nameEn, string nameAr, string unitCode, string? etaCodeType, string? etaCode, bool isActive, int version) =>
        new() { Code = code, NameEn = nameEn, NameAr = nameAr, UnitCode = unitCode, EtaCodeType = etaCodeType, EtaCode = etaCode, IsActive = isActive, SourceVersion = version };

    public void Apply(string nameEn, string nameAr, string unitCode, string? etaCodeType, string? etaCode, bool isActive, int version)
    {
        if (version <= SourceVersion) return;
        (NameEn, NameAr, UnitCode, EtaCodeType, EtaCode, IsActive, SourceVersion) = (nameEn, nameAr, unitCode, etaCodeType, etaCode, isActive, version);
    }
}

public sealed class ItemCopyByCodeSpec : SingleResultSpecification<ItemCopy>
{
    public ItemCopyByCodeSpec(string code) => Query.Where(i => i.Code == code);
}

/// <summary>The items with these codes, untracked.</summary>
public sealed class ItemCopiesByCodesSpec : Specification<ItemCopy>
{
    public ItemCopiesByCodesSpec(IReadOnlyCollection<string> codes) => Query.Where(i => codes.Contains(i.Code)).AsNoTracking();
}

/// <summary>A unit of measure with its ETA code (UN/ECE Recommendation 20, such as EA or KGM).</summary>
public sealed class UnitCopy : AggregateRoot<int>, ITenantOwned
{
    private UnitCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string Code { get; private set; } = "";
    public string? EtaUnitCode { get; private set; }
    public bool IsActive { get; private set; }
    public int SourceVersion { get; private set; }

    public static UnitCopy Create(string code, string? etaUnitCode, bool isActive, int version) =>
        new() { Code = code, EtaUnitCode = etaUnitCode, IsActive = isActive, SourceVersion = version };

    public void Apply(string? etaUnitCode, bool isActive, int version)
    {
        if (version <= SourceVersion) return;
        (EtaUnitCode, IsActive, SourceVersion) = (etaUnitCode, isActive, version);
    }
}

public sealed class UnitCopiesByCodesSpec : Specification<UnitCopy>
{
    public UnitCopiesByCodesSpec(IReadOnlyCollection<string> codes) => Query.Where(u => codes.Contains(u.Code)).AsNoTracking();
}

public sealed class UnitCopyByCodeSpec : SingleResultSpecification<UnitCopy>
{
    public UnitCopyByCodeSpec(string code) => Query.Where(u => u.Code == code);
}
