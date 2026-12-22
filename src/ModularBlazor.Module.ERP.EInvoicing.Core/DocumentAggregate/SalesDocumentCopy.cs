namespace ModularBlazor.Module.ERP.EInvoicing.Core.DocumentAggregate;

/// <summary>One line of a posted sales document, as Finance posted it.</summary>
public sealed class SalesDocumentLine
{
    private SalesDocumentLine() { } // EF Core

    public SalesDocumentLine(int lineNumber, string? itemCode, string description, decimal quantity, decimal unitPrice, decimal discountPercent, string? taxCode, decimal taxRate, decimal net, decimal tax) =>
        (LineNumber, ItemCode, Description, Quantity, UnitPrice, DiscountPercent, TaxCode, TaxRate, Net, Tax) =
        (lineNumber, itemCode, description, quantity, unitPrice, discountPercent, taxCode, taxRate, net, tax);

    public int Id { get; private set; }
    public int LineNumber { get; private set; }
    public string? ItemCode { get; private set; }
    public string Description { get; private set; } = "";
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public string? TaxCode { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal Net { get; private set; }
    public decimal Tax { get; private set; }
}

/// <summary>
/// A sales invoice or credit note Finance posted, kept for good as it was posted: it is what is signed and sent to the tax authority.
/// Finance owns the document; this copy is made once from its <c>erp-finance.sales-posted.v1</c> event and never changes.
/// </summary>
public sealed class SalesDocumentCopy : AggregateRoot<int>, ITenantOwned
{
    public const int NumberMaxLength = 40;

    private readonly List<SalesDocumentLine> _lines = [];

    private SalesDocumentCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";

    /// <summary>"invoice" or "credit-note".</summary>
    public string Kind { get; private set; } = "";

    public string Number { get; private set; } = "";
    public DateOnly Date { get; private set; }
    public string Currency { get; private set; } = "";
    public string PartyCode { get; private set; } = "";
    public string? PartyNameEn { get; private set; }
    public string? PartyNameAr { get; private set; }
    public string? PartyTaxNumber { get; private set; }
    public string? OriginalNumber { get; private set; }
    public decimal Net { get; private set; }
    public decimal Tax { get; private set; }
    public decimal Gross { get; private set; }
    public DateTimeOffset? PostedAt { get; private set; }

    /// <summary>The event carried no lines (an older Finance): there is nothing to sign, so it cannot be sent.</summary>
    public bool HasLines => _lines.Count > 0;

    public IReadOnlyList<SalesDocumentLine> Lines => _lines;

    public static SalesDocumentCopy Create(
        string companyCode, string kind, string number, DateOnly date, string currency, string partyCode, string? partyNameEn, string? partyNameAr,
        string? partyTaxNumber, string? originalNumber, decimal net, decimal tax, decimal gross, DateTimeOffset? postedAt, IEnumerable<SalesDocumentLine> lines)
    {
        var document = new SalesDocumentCopy
        {
            CompanyCode = companyCode, Kind = kind, Number = number, Date = date, Currency = currency, PartyCode = partyCode, PartyNameEn = partyNameEn,
            PartyNameAr = partyNameAr, PartyTaxNumber = partyTaxNumber, OriginalNumber = originalNumber, Net = net, Tax = tax, Gross = gross, PostedAt = postedAt
        };
        document._lines.AddRange(lines.OrderBy(l => l.LineNumber));
        return document;
    }
}

public sealed class SalesDocumentCopyByNumberSpec : SingleResultSpecification<SalesDocumentCopy>
{
    public SalesDocumentCopyByNumberSpec(string companyCode, string number) => Query.Where(d => d.CompanyCode == companyCode && d.Number == number);
}

/// <summary>A company's documents, newest first, untracked.</summary>
public sealed class SalesDocumentCopiesSpec : Specification<SalesDocumentCopy>
{
    public SalesDocumentCopiesSpec(string companyCode, int skip, int take) =>
        Query.Where(d => d.CompanyCode == companyCode).OrderByDescending(d => d.Date).ThenByDescending(d => d.Id).Skip(skip).Take(take).AsNoTracking();
}
