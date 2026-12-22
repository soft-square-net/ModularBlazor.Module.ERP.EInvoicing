using ModularBlazor.Module.ERP.EInvoicing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Companies;

namespace ModularBlazor.Module.ERP.EInvoicing.UseCases.Documents;

public sealed record DocumentSummary(
    string Number, string Kind, DateOnly Date, string PartyCode, string? PartyNameEn, string? PartyNameAr, string Currency, decimal Net, decimal Tax, decimal Gross,
    string? OriginalNumber, int LineCount)
{
    public static DocumentSummary From(SalesDocumentCopy d) => new(
        d.Number, d.Kind, d.Date, d.PartyCode, d.PartyNameEn, d.PartyNameAr, d.Currency, d.Net, d.Tax, d.Gross, d.OriginalNumber, d.Lines.Count);
}

/// <summary>A company's posted documents that came to this module, newest first.</summary>
public sealed record ListDocumentsQuery(string Company, int Skip = 0, int Take = 50) : IQuery<Result<IReadOnlyList<DocumentSummary>>>;

public sealed class ListDocumentsHandler(IReadRepository<SalesDocumentCopy> documents, CompanyDirectory companies)
    : IQueryHandler<ListDocumentsQuery, Result<IReadOnlyList<DocumentSummary>>>
{
    public async ValueTask<Result<IReadOnlyList<DocumentSummary>>> Handle(ListDocumentsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<DocumentSummary>>();
        var list = await documents.ListAsync(new SalesDocumentCopiesSpec(company.Value.Code, Math.Max(query.Skip, 0), Math.Clamp(query.Take, 1, 200)), ct);
        return Result<IReadOnlyList<DocumentSummary>>.Success([.. list.Select(DocumentSummary.From)]);
    }
}
