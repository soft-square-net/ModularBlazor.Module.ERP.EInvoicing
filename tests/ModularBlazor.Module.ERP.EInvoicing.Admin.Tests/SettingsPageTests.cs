using ModularBlazor.Module.ERP.EInvoicing.Admin.Pages;

namespace ModularBlazor.Module.ERP.EInvoicing.Admin.Tests;

public sealed class SettingsPageTests : EInvoicingTestContext
{
    [Fact]
    public void ShowsTheSettingsAndTheCertificateButNeverASecret()
    {
        var page = Render<EInvoicingSettings>();

        page.WaitForAssertion(() => page.Find("#iv-issuer").GetAttribute("value").ShouldBe("123456789"));
        page.Find("#iv-client-id").GetAttribute("value").ShouldBe("client-1");
        page.Find("#iv-client-secret").GetAttribute("value").ShouldBeNullOrEmpty(); // only "stored" is said
        page.Find("#iv-client-secret").GetAttribute("placeholder").ShouldContain("Stored");
        page.Find("#iv-certificate").TextContent.ShouldContain("CN=Nile Press");
        page.Find("#iv-certificate").TextContent.ShouldContain("2028-01-01");
    }

    [Fact]
    public void SavingSendsTheVersionAndLeavesTheSecretOutWhenNothingWasTyped()
    {
        var page = Render<EInvoicingSettings>();
        page.WaitForAssertion(() => page.Find("#iv-save-settings"));
        page.Find("#iv-activity").Change("4711");

        page.Find("#iv-save-settings").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-einvoicing/settings/HQ")));
        Api.LastBody.ShouldContain("\"version\":3");
        Api.LastBody.ShouldContain("\"activityCode\":\"4711\"");
        Api.LastBody.ShouldContain("\"clientSecret\":null");
    }

    [Fact]
    public void ATypedSecretIsSentOnceAndTheFieldIsEmptiedAfterwards()
    {
        var page = Render<EInvoicingSettings>();
        page.WaitForAssertion(() => page.Find("#iv-save-settings"));
        page.Find("#iv-client-secret").Change("new-secret");

        page.Find("#iv-save-settings").Click();

        page.WaitForAssertion(() => Api.LastBody.ShouldContain("\"clientSecret\":\"new-secret\""));
        page.WaitForAssertion(() => page.Find("#iv-client-secret").GetAttribute("value").ShouldBeNullOrEmpty());
    }
}
