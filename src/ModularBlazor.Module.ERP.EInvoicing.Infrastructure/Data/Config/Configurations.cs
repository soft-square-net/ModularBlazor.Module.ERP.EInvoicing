using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.EInvoicing.Core;
using ModularBlazor.Module.ERP.EInvoicing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;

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
