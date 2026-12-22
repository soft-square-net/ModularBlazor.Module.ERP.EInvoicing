using System.Text;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.EInvoicing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data;
using ModularBlazor.Module.ERP.EInvoicing.UseCases;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Companies;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Settings;

namespace ModularBlazor.Module.ERP.EInvoicing.IntegrationTests.Data;

/// <summary>A company's e-invoicing settings in a real database: secrets stored protected, never returned.</summary>
public sealed class SettingsTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Not real protection: it only proves the stored text is not the clear text and that it opens again.</summary>
    private sealed class Reversible : ISecretProtector
    {
        public string Protect(string clear) => "P:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(clear));
        public string Unprotect(string protectedText) => Encoding.UTF8.GetString(Convert.FromBase64String(protectedText[2..]));
    }

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Fixture(EInvoicingDbContext context)
    {
        private readonly CompanyDirectory _companies = new(new EfRepository<CompanyCopy>(context), new NoCompanies());
        private readonly EfRepository<EInvoicingSettings> _settings = new(context);

        public GetSettingsHandler Get => new(_settings, _companies);
        public UpdateSettingsHandler Update => new(_settings, _companies, new Reversible());
        public SetCertificateHandler SetCertificate => new(_settings, _companies, new Reversible(), TimeProvider.System);
        public RemoveCertificateHandler RemoveCertificate => new(_settings, _companies);
    }

    private async Task SeedAsync(string tenant)
    {
        await using var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
    }

    private static UpdateSettingsCommand Edit(int version, bool enabled = false, string? secret = "s3cret") =>
        new("hq", version, enabled, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client-1", secret);

    [Fact]
    public async Task AnUnsavedCompanyHasEmptySettingsAtVersionZero()
    {
        await SeedAsync("e1");
        await using var context = database.For("e1");

        var result = await new Fixture(context).Get.Handle(new GetSettingsQuery("hq"), Ct);

        result.IsSuccess.ShouldBeTrue();
        (result.Value.Version, result.Value.Enabled, result.Value.HasClientSecret, result.Value.HasCertificate).ShouldBe((0, false, false, false));
    }

    [Fact]
    public async Task TheSecretIsStoredProtectedAndNeverReturned()
    {
        await SeedAsync("e2");
        await using (var context = database.For("e2"))
        {
            var saved = await new Fixture(context).Update.Handle(Edit(0), Ct);
            saved.IsSuccess.ShouldBeTrue(string.Join("; ", saved.Errors));
            (saved.Value.HasClientSecret, saved.Value.Version).ShouldBe((true, 0));
        }

        await using var read = database.For("e2");
        var row = await read.Settings.AsNoTracking().SingleAsync(Ct);
        row.ProtectedClientSecret.ShouldStartWith("P:");
        row.ProtectedClientSecret.ShouldNotContain("s3cret");
        var json = System.Text.Json.JsonSerializer.Serialize((await new Fixture(read).Get.Handle(new GetSettingsQuery("hq"), Ct)).Value);
        json.ShouldNotContain("s3cret");
        json.ShouldNotContain("P:");
    }

    [Fact]
    public async Task LeavingTheSecretEmptyKeepsTheStoredOneAndAStaleVersionIsRefused()
    {
        await SeedAsync("e3");
        await using (var context = database.For("e3")) (await new Fixture(context).Update.Handle(Edit(0), Ct)).IsSuccess.ShouldBeTrue();

        await using (var context = database.For("e3"))
        {
            var again = await new Fixture(context).Update.Handle(Edit(0, secret: null), Ct);
            again.IsSuccess.ShouldBeTrue(string.Join("; ", again.Errors));
        }
        await using var check = database.For("e3");
        var row = await check.Settings.AsNoTracking().SingleAsync(Ct);
        new Reversible().Unprotect(row.ProtectedClientSecret).ShouldBe("s3cret");

        var stale = await new Fixture(check).Update.Handle(Edit(0), Ct);
        stale.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task ACertificateIsCheckedStoredProtectedAndTurnsSubmissionOnPossible()
    {
        await SeedAsync("e4");
        var pfx = ModularBlazor.Module.ERP.EInvoicing.IntegrationTests.Pfxs.Make("pw");
        await using (var context = database.For("e4")) (await new Fixture(context).Update.Handle(Edit(0), Ct)).IsSuccess.ShouldBeTrue();

        await using (var context = database.For("e4"))
        {
            var stored = await new Fixture(context).SetCertificate.Handle(new SetCertificateCommand("hq", 0, pfx, "pw"), Ct);
            stored.IsSuccess.ShouldBeTrue(string.Join("; ", stored.Errors));
            (stored.Value.HasCertificate, stored.Value.CertificateSubject).ShouldBe((true, "CN=Nile Press"));
        }
        await using (var context = database.For("e4"))
        {
            var on = await new Fixture(context).Update.Handle(Edit(1, enabled: true, secret: null), Ct);
            on.IsSuccess.ShouldBeTrue(string.Join("; ", on.Errors));
            on.Value.Enabled.ShouldBeTrue();
        }
        await using var read = database.For("e4");
        (await read.Settings.AsNoTracking().SingleAsync(Ct)).ProtectedCertificate.ShouldNotContain(Convert.ToBase64String(pfx));
    }

    [Fact]
    public async Task ABadCertificateOrPasswordIsRefusedAndNothingIsStored()
    {
        await SeedAsync("e5");
        var pfx = ModularBlazor.Module.ERP.EInvoicing.IntegrationTests.Pfxs.Make("pw");
        await using var context = database.For("e5");

        var wrong = await new Fixture(context).SetCertificate.Handle(new SetCertificateCommand("hq", 0, pfx, "nope"), Ct);

        wrong.Status.ShouldBe(ResultStatus.Invalid);
        (await context.Settings.AsNoTracking().CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task OnlyTheCompanysOwnSettingsAreSeenAcrossTenants()
    {
        await SeedAsync("e6a");
        await SeedAsync("e6b");
        await using (var context = database.For("e6a")) (await new Fixture(context).Update.Handle(Edit(0), Ct)).IsSuccess.ShouldBeTrue();

        await using var other = database.For("e6b");
        (await new Fixture(other).Get.Handle(new GetSettingsQuery("hq"), Ct)).Value.Version.ShouldBe(0);
        (await other.Settings.CountAsync(Ct)).ShouldBe(0);
    }
}
