using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using soft.square.net.ModularBlazor.Abstractions.MudTail;
using soft.square.net.ModularBlazor.Abstractions.Shell;
using soft.square.net.Share.All.Localization;

namespace ModularBlazor.Module.ERP.EInvoicing.Admin.Tests;

/// <summary>What every component test registers: the module's texts through the platform's own localizer, a fake API.</summary>
public abstract class EInvoicingTestContext : BunitContext
{
    protected FakeApi Api { get; } = new();

    protected EInvoicingTestContext()
    {
        // The host's localizer: each assembly's embedded i18n/{culture}.json, keys are the English texts.
        Services.AddSingleton<IStringLocalizerFactory>(new EmbeddedJsonStringLocalizerFactory());
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(factory);
        Services.AddScoped<MudTailRuntime>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<PageHeader>();
    }

    /// <summary>Runs <paramref name="test"/> with the UI in <paramref name="culture"/>, as a user who chose that language.</summary>
    protected static void InCulture(string culture, Action test)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            test();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}

/// <summary>The module's API, answered from memory; every call is recorded.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public List<(string Method, string Path)> Calls { get; } = [];

    /// <summary>The last request body sent (the secrets are checked here, never on screen).</summary>
    public string? LastBody { get; private set; }

    /// <summary>The body sent to a path (the page may call again afterwards, which clears <see cref="LastBody"/>).</summary>
    public Dictionary<string, string> BodyOf { get; } = [];

    public Dictionary<string, string> Answers { get; } = new()
    {
        ["/api/erp-masterdata/companies"] = """
            [ { "code": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل" } ]
            """,
        ["/api/erp-einvoicing/submissions/HQ"] = """
            [ { "documentNumber": "INV-1", "kind": "invoice", "status": 3, "attempts": 1, "createdAt": "2027-03-01T10:00:00+00:00", "nextAttemptAt": "2027-03-01T10:01:00+00:00",
                "etaUuid": "uuid-1", "etaLongId": "long-1", "shareUrl": "https://preprod.invoicing.eta.gov.eg/documents/uuid-1/share/long-1", "canCancel": true,
                "cancelUntil": "2027-03-04T10:00:00+00:00", "version": 4 },
              { "documentNumber": "INV-2", "kind": "invoice", "status": 1, "attempts": 2, "createdAt": "2027-03-01T10:00:00+00:00", "nextAttemptAt": "2027-03-01T10:09:00+00:00",
                "lastError": "ETA could not be reached: 503", "canCancel": false, "version": 2 },
              { "documentNumber": "CN-1", "kind": "credit-note", "status": 4, "attempts": 1, "createdAt": "2027-03-01T10:00:00+00:00", "nextAttemptAt": "2027-03-01T10:01:00+00:00",
                "reasons": "Bad item code (itemCode)\nDate too old", "canCancel": false, "version": 3 } ]
            """,
        ["/api/erp-einvoicing/submissions/HQ/INV-2/send-now"] = """{ "documentNumber": "INV-2", "kind": "invoice", "status": 2, "attempts": 3, "version": 3 }""",
        ["/api/erp-einvoicing/submissions/HQ/INV-1/cancel"] = """{ "documentNumber": "INV-1", "kind": "invoice", "status": 5, "attempts": 1, "version": 5 }""",
        ["/api/erp-einvoicing/settings/HQ"] = """
            { "companyCode": "HQ", "enabled": false, "environment": 1, "issuerRegistrationNumber": "123456789", "branchCode": "0", "activityCode": "4690",
              "clientId": "client-1", "hasClientSecret": true, "hasCertificate": true, "certificateSubject": "CN=Nile Press", "certificateThumbprint": "ABCD",
              "certificateNotAfter": "2028-01-01T00:00:00+00:00", "version": 3 }
            """
    };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        LastBody = request.Content is null ? null : request.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
        if (LastBody is not null) BodyOf[path] = LastBody;
        return Task.FromResult(Answers.TryGetValue(path, out var json)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
