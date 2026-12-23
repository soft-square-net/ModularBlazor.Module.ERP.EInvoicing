using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.EInvoicing.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.PartyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SubmissionAggregate;

namespace ModularBlazor.Module.ERP.EInvoicing.UseCases.Documents;

// This module's copies of the events it reads. Only what it needs; an event may carry more. The platform saves with the inbox row,
// so a handler never saves; a copy it has not seen yet is added, one it has is brought up (an older version changes nothing).

public sealed record ItemChanged(string Code, string NameEn, string NameAr, string UnitCode, bool IsActive, int Version, string? EtaCodeType = null, string? EtaCode = null);

public sealed record UnitChanged(string Code, bool IsActive, int Version, string? EtaUnitCode = null);

public sealed record PartyChanged(string Code, string NameEn, string NameAr, bool IsCustomer, string? TaxRegistrationNumber, string Country, int Version);

public sealed record SalesPostedLine(
    int LineNumber, string? ItemCode, string Description, decimal Quantity, decimal UnitPrice, decimal DiscountPercent, string? TaxCode, decimal TaxRate, decimal Net, decimal Tax);

/// <param name="Kind">"invoice" or "credit-note".</param>
public sealed record SalesPosted(
    string CompanyCode, string Kind, string Number, DateOnly Date, DateOnly DueDate, string PartyCode, string Currency, decimal Net, decimal Tax, decimal Gross,
    string EntryNumber, string? OriginalNumber, IReadOnlyList<SalesPostedLine>? Lines = null, string? PartyNameEn = null, string? PartyNameAr = null,
    string? PartyTaxNumber = null, DateTimeOffset? PostedAt = null, bool? Replayed = null);

/// <summary><c>erp-einvoicing.document-decided.v1</c>: where a posted document ended up with ETA.</summary>
/// <param name="Status">"valid", "rejected" or "cancelled".</param>
/// <param name="ShareUrl">The address on ETA's portal that the QR code on the printed document holds; null unless valid.</param>
/// <param name="Reasons">ETA's reasons for a rejection, or the reason a document was cancelled.</param>
public sealed record DocumentDecided(
    string CompanyCode, string DocumentNumber, string Kind, string Status, string? EtaUuid, string? EtaLongId, string? ShareUrl, string? Reasons, DateTimeOffset DecidedAt);

public sealed class ItemChangedHandler(IRepository<ItemCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var item = envelope.DataAs<ItemChanged>();
        if (await copies.FirstOrDefaultAsync(new ItemCopyByCodeSpec(item.Code), ct) is { } copy)
            copy.Apply(item.NameEn, item.NameAr, item.UnitCode, item.EtaCodeType, item.EtaCode, item.IsActive, item.Version);
        else
            await copies.AddAsync(ItemCopy.Create(item.Code, item.NameEn, item.NameAr, item.UnitCode, item.EtaCodeType, item.EtaCode, item.IsActive, item.Version), ct);
    }
}

public sealed class UnitChangedHandler(IRepository<UnitCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var unit = envelope.DataAs<UnitChanged>();
        if (await copies.FirstOrDefaultAsync(new UnitCopyByCodeSpec(unit.Code), ct) is { } copy)
            copy.Apply(unit.EtaUnitCode, unit.IsActive, unit.Version);
        else
            await copies.AddAsync(UnitCopy.Create(unit.Code, unit.EtaUnitCode, unit.IsActive, unit.Version), ct);
    }
}

public sealed class PartyChangedHandler(IRepository<PartyCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var party = envelope.DataAs<PartyChanged>();
        if (await copies.FirstOrDefaultAsync(new PartyCopyByCodeSpec(party.Code), ct) is { } copy)
            copy.Apply(party.NameEn, party.NameAr, party.TaxRegistrationNumber, party.Country, party.IsCustomer, party.Version);
        else
            await copies.AddAsync(PartyCopy.Create(party.Code, party.NameEn, party.NameAr, party.TaxRegistrationNumber, party.Country, party.IsCustomer, party.Version), ct);
    }
}

/// <summary>Keeps a posted document once: the same document arriving twice is recorded once.</summary>
public sealed class SalesPostedHandler(
    IRepository<SalesDocumentCopy> copies, IRepository<Submission> submissions, IReadRepository<EInvoicingSettings> settings, TimeProvider clock) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var d = envelope.DataAs<SalesPosted>();
        var company = d.CompanyCode.Trim().ToUpperInvariant();
        if (await copies.FirstOrDefaultAsync(new SalesDocumentCopyByNumberSpec(company, d.Number), ct) is not null) return;
        var lines = (d.Lines ?? []).Select(l => new SalesDocumentLine(l.LineNumber, l.ItemCode, l.Description, l.Quantity, l.UnitPrice, l.DiscountPercent, l.TaxCode, l.TaxRate, l.Net, l.Tax));
        var copy = SalesDocumentCopy.Create(company, d.Kind, d.Number, d.Date, d.Currency, d.PartyCode, d.PartyNameEn, d.PartyNameAr, d.PartyTaxNumber,
            d.OriginalNumber, d.Net, d.Tax, d.Gross, d.PostedAt, lines);
        await copies.AddAsync(copy, ct);

        // Queued for ETA only while the company has e-invoicing on; a document posted before that is never sent behind the owner's back.
        // An event sent again by Finance's replay (Replayed) is only a copy for the record: an old document is never queued because of a replay.
        if (d.Replayed != true && copy.HasLines && await settings.FirstOrDefaultAsync(new EInvoicingSettingsSpec(company), ct) is { Enabled: true })
            await submissions.AddAsync(Submission.Create(company, d.Number, d.Kind, clock.GetUtcNow()), ct);
    }
}
