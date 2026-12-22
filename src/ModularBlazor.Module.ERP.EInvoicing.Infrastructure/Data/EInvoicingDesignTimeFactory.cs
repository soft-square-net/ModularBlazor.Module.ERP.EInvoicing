using Microsoft.EntityFrameworkCore.Design;
using soft.square.net.WebApi.Data;

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data;

/// <summary>
/// Design time, one migration set per engine (Data/Migrations/&lt;Provider&gt;): add migrations with the platform's
/// src/WebApi/scripts/Add-Migration.ps1 -Project &lt;this project&gt; -Name &lt;Name&gt; -MigrationsDir Data/Migrations
/// -Namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data.Migrations (see the README).
/// </summary>
internal sealed class EInvoicingDesignTimeFactory : IDesignTimeDbContextFactory<EInvoicingDbContext>
{
    public EInvoicingDbContext CreateDbContext(string[] args) =>
        new(TenantDbDesignTime.Options<EInvoicingDbContext>(args), TenantDbDesignTime.Tenant);
}
