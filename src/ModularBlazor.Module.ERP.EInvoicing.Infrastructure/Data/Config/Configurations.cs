using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.EInvoicing.Core;
using ModularBlazor.Module.ERP.EInvoicing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.PartyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SubmissionAggregate;

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data.Config;

public sealed class CompanyCopyConfiguration : IEntityTypeConfiguration<CompanyCopy>
{
    public void Configure(EntityTypeBuilder<CompanyCopy> company)
    {
        company.ToTable("companies");
        company.Property(c => c.Code).HasMaxLength(Rules.CompanyCodeMaxLength);
        company.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.BaseCurrency).HasMaxLength(3);
        company.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class EInvoicingSettingsConfiguration : IEntityTypeConfiguration<EInvoicingSettings>
{
    public void Configure(EntityTypeBuilder<EInvoicingSettings> settings)
    {
        settings.ToTable("settings");
        settings.Property(s => s.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        settings.Property(s => s.Environment).HasConversion<string>().HasMaxLength(20);
        settings.Property(s => s.IssuerRegistrationNumber).HasMaxLength(9);
        settings.Property(s => s.BranchCode).HasMaxLength(10);
        settings.Property(s => s.ActivityCode).HasMaxLength(6);
        settings.Property(s => s.ClientId).HasMaxLength(EInvoicingSettings.ClientIdMaxLength);
        settings.Property(s => s.Governorate).HasMaxLength(EInvoicingSettings.AddressPartMaxLength);
        settings.Property(s => s.City).HasMaxLength(EInvoicingSettings.AddressPartMaxLength);
        settings.Property(s => s.Street).HasMaxLength(EInvoicingSettings.AddressPartMaxLength);
        settings.Property(s => s.BuildingNumber).HasMaxLength(EInvoicingSettings.AddressPartMaxLength);
        settings.Ignore(s => s.HasAddress);
        settings.Property(s => s.ProtectedClientSecret).HasMaxLength(EInvoicingSettings.SecretMaxLength);
        settings.Property(s => s.ProtectedCertificate); // unbounded: the protected file
        settings.Property(s => s.ProtectedCertificatePassword).HasMaxLength(EInvoicingSettings.SecretMaxLength);
        settings.Property(s => s.CertificateSubject).HasMaxLength(1000);
        settings.Property(s => s.CertificateThumbprint).HasMaxLength(100);
        settings.Ignore(s => s.HasClientSecret);
        settings.Ignore(s => s.HasCertificate);
        settings.Property(s => s.Version).IsConcurrencyToken();
        settings.HasIndex(s => new { s.TenantId, s.CompanyCode }).IsUnique();
    }
}

public sealed class ItemCopyConfiguration : IEntityTypeConfiguration<ItemCopy>
{
    public void Configure(EntityTypeBuilder<ItemCopy> item)
    {
        item.ToTable("items");
        item.Property(i => i.Code).HasMaxLength(ItemCopy.CodeMaxLength);
        item.Property(i => i.NameEn).HasMaxLength(Rules.NameMaxLength);
        item.Property(i => i.NameAr).HasMaxLength(Rules.NameMaxLength);
        item.Property(i => i.UnitCode).HasMaxLength(10);
        item.Property(i => i.EtaCodeType).HasMaxLength(3);
        item.Property(i => i.EtaCode).HasMaxLength(100);
        item.Ignore(i => i.HasEtaCode);
        item.HasIndex(i => new { i.TenantId, i.Code }).IsUnique();
    }
}

public sealed class UnitCopyConfiguration : IEntityTypeConfiguration<UnitCopy>
{
    public void Configure(EntityTypeBuilder<UnitCopy> unit)
    {
        unit.ToTable("units");
        unit.Property(u => u.Code).HasMaxLength(10);
        unit.Property(u => u.EtaUnitCode).HasMaxLength(5);
        unit.HasIndex(u => new { u.TenantId, u.Code }).IsUnique();
    }
}

public sealed class PartyCopyConfiguration : IEntityTypeConfiguration<PartyCopy>
{
    public void Configure(EntityTypeBuilder<PartyCopy> party)
    {
        party.ToTable("parties");
        party.Property(p => p.Code).HasMaxLength(PartyCopy.CodeMaxLength);
        party.Property(p => p.NameEn).HasMaxLength(Rules.NameMaxLength);
        party.Property(p => p.NameAr).HasMaxLength(Rules.NameMaxLength);
        party.Property(p => p.TaxRegistrationNumber).HasMaxLength(50);
        party.Property(p => p.Country).HasMaxLength(2);
        party.HasIndex(p => new { p.TenantId, p.Code }).IsUnique();
    }
}

public sealed class SalesDocumentCopyConfiguration : IEntityTypeConfiguration<SalesDocumentCopy>
{
    public void Configure(EntityTypeBuilder<SalesDocumentCopy> document)
    {
        document.ToTable("documents");
        document.Property(d => d.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        document.Property(d => d.Kind).HasMaxLength(12);
        document.Property(d => d.Number).HasMaxLength(SalesDocumentCopy.NumberMaxLength);
        document.Property(d => d.Currency).HasMaxLength(3);
        document.Property(d => d.PartyCode).HasMaxLength(PartyCopy.CodeMaxLength);
        document.Property(d => d.PartyNameEn).HasMaxLength(Rules.NameMaxLength);
        document.Property(d => d.PartyNameAr).HasMaxLength(Rules.NameMaxLength);
        document.Property(d => d.PartyTaxNumber).HasMaxLength(50);
        document.Property(d => d.OriginalNumber).HasMaxLength(SalesDocumentCopy.NumberMaxLength);
        document.Property(d => d.Net).HasPrecision(19, 4);
        document.Property(d => d.Tax).HasPrecision(19, 4);
        document.Property(d => d.Gross).HasPrecision(19, 4);
        document.Ignore(d => d.HasLines);
        document.HasIndex(d => new { d.TenantId, d.CompanyCode, d.Number }).IsUnique();
        document.HasIndex(d => new { d.TenantId, d.CompanyCode, d.Date });
        document.OwnsMany(d => d.Lines, line =>
        {
            line.ToTable("document_lines");
            line.WithOwner().HasForeignKey("DocumentId");
            line.HasKey(l => l.Id);
            line.Property(l => l.ItemCode).HasMaxLength(ItemCopy.CodeMaxLength);
            line.Property(l => l.Description).HasMaxLength(500);
            line.Property(l => l.Quantity).HasPrecision(19, 4);
            line.Property(l => l.UnitPrice).HasPrecision(19, 4);
            line.Property(l => l.DiscountPercent).HasPrecision(5, 2);
            line.Property(l => l.TaxCode).HasMaxLength(20);
            line.Property(l => l.TaxRate).HasPrecision(9, 4);
            line.Property(l => l.Net).HasPrecision(19, 4);
            line.Property(l => l.Tax).HasPrecision(19, 4);
        });
        document.Navigation(d => d.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class SubmissionConfiguration : IEntityTypeConfiguration<Submission>
{
    public void Configure(EntityTypeBuilder<Submission> submission)
    {
        submission.ToTable("submissions");
        submission.Property(s => s.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        submission.Property(s => s.DocumentNumber).HasMaxLength(SalesDocumentCopy.NumberMaxLength);
        submission.Property(s => s.Kind).HasMaxLength(12);
        submission.Property(s => s.Status).HasConversion<int>();
        submission.Property(s => s.LastError).HasMaxLength(Submission.TextMaxLength);
        submission.Property(s => s.Reasons).HasMaxLength(Submission.ReasonsMaxLength);
        submission.Property(s => s.SubmissionUuid).HasMaxLength(100);
        submission.Property(s => s.EtaUuid).HasMaxLength(100);
        submission.Property(s => s.EtaLongId).HasMaxLength(100);
        submission.Property(s => s.SignedDocument).HasColumnType("text");
        submission.HasIndex(s => new { s.TenantId, s.CompanyCode, s.DocumentNumber }).IsUnique();
        submission.HasIndex(s => new { s.TenantId, s.Status, s.NextAttemptAt });
    }
}
