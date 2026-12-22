using System.Reflection;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.EInvoicing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.PartyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SubmissionAggregate;

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data;

/// <summary>
/// The module's tenant data: schema "erp_einvoicing" in each tenant's database (table prefix on engines without schemas).
/// The platform's <see cref="TenantDbContext"/> adds the tenant filter on every <c>ITenantOwned</c> entity, stamps the
/// tenant on save and dispatches domain events. The entity mappings are the <c>IEntityTypeConfiguration</c> classes in
/// <c>Data/Config</c>; the migrations, one set per engine, are in <c>Data/Migrations/&lt;Provider&gt;</c>.
/// <para><see cref="UsesIntegrationEvents"/> maps the platform's integration outbox and inbox.</para>
/// </summary>
public sealed class EInvoicingDbContext(DbContextOptions<EInvoicingDbContext> options, ITenantContext tenant) : TenantDbContext(options, tenant)
{
    protected override string Schema => "erp_einvoicing";

    protected override bool UsesIntegrationEvents => true;

    public DbSet<CompanyCopy> Companies => Set<CompanyCopy>();
    public DbSet<EInvoicingSettings> Settings => Set<EInvoicingSettings>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<ItemCopy> Items => Set<ItemCopy>();
    public DbSet<UnitCopy> Units => Set<UnitCopy>();
    public DbSet<PartyCopy> Parties => Set<PartyCopy>();
    public DbSet<SalesDocumentCopy> Documents => Set<SalesDocumentCopy>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
}
