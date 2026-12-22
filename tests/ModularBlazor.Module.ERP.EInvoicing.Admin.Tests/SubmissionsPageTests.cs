using ModularBlazor.Module.ERP.EInvoicing.Admin.Pages;

namespace ModularBlazor.Module.ERP.EInvoicing.Admin.Tests;

public sealed class SubmissionsPageTests : EInvoicingTestContext
{
    [Fact]
    public void ListsEachDocumentWithItsStatusReasonsAndTheEtaLink()
    {
        var page = Render<Submissions>();

        page.WaitForAssertion(() => page.FindAll("#iv-submissions tbody tr[data-number]").Count.ShouldBe(3));
        var valid = page.Find("tr[data-number='INV-1']");
        valid.TextContent.ShouldContain("Valid");
        valid.QuerySelector("a")!.GetAttribute("href").ShouldBe("https://preprod.invoicing.eta.gov.eg/documents/uuid-1/share/long-1");
        valid.TextContent.ShouldContain("Cancel at ETA");
        var waiting = page.Find("tr[data-number='INV-2']");
        waiting.TextContent.ShouldContain("ETA could not be reached: 503");
        waiting.TextContent.ShouldContain("Send now");
        waiting.TextContent.ShouldNotContain("Cancel at ETA");
        var rejected = page.Find("tr[data-number='CN-1']");
        rejected.TextContent.ShouldContain("Bad item code (itemCode)");
        rejected.TextContent.ShouldContain("Date too old");
        rejected.TextContent.ShouldNotContain("Send now"); // fixed by a credit note and a new invoice
        rejected.TextContent.ShouldContain("Credit note");
    }

    [Fact]
    public void SendNowSendsTheVersionOfThatDocument()
    {
        var page = Render<Submissions>();
        page.WaitForAssertion(() => page.Find("tr[data-number='INV-2']"));

        page.Find("tr[data-number='INV-2'] button").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-einvoicing/submissions/HQ/INV-2/send-now")));
        Api.BodyOf["/api/erp-einvoicing/submissions/HQ/INV-2/send-now"].ShouldContain("\"version\":2");
    }

    [Fact]
    public void CancellingAsksForAReasonFirstAndSendsIt()
    {
        var page = Render<Submissions>();
        page.WaitForAssertion(() => page.Find("tr[data-number='INV-1']"));
        page.Find("tr[data-number='INV-1'] button").Click();
        page.Find("#iv-cancel-confirm").HasAttribute("disabled").ShouldBeTrue();

        page.Find("#iv-cancel-reason").Input("Wrong customer");
        page.Find("#iv-cancel-confirm").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-einvoicing/submissions/HQ/INV-1/cancel")));
        var body = Api.BodyOf["/api/erp-einvoicing/submissions/HQ/INV-1/cancel"];
        body.ShouldContain("\"reason\":\"Wrong customer\"");
        body.ShouldContain("\"version\":4");
    }

    [Fact]
    public void InArabicTheStatusesAreArabic() => InCulture("ar", () =>
    {
        var page = Render<Submissions>();

        page.WaitForAssertion(() => page.Find("tr[data-number='INV-1']").TextContent.ShouldContain("صالح"));
        page.Find("tr[data-number='CN-1']").TextContent.ShouldContain("مرفوض");
    });
}
