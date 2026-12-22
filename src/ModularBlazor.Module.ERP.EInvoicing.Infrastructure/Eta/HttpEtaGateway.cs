using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.UseCases;

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Eta;

/// <summary>
/// <see cref="IEtaGateway"/> over the Egyptian tax authority's invoicing API (version 1): a client-credentials token (kept until shortly
/// before it ends), <c>documentsubmissions</c> to send, and the document's details to ask how ETA's check went. Anything that is
/// a problem of the moment (no connection, timeout, 401, 429, 5xx) is an <see cref="EtaUnavailableException"/>; the queue tries again later.
/// </summary>
public sealed class HttpEtaGateway(HttpClient http, TimeProvider clock) : IEtaGateway
{
    private static readonly ConcurrentDictionary<string, (string Token, DateTimeOffset Until)> Tokens = new();

    public static (string Identity, string Api) Hosts(EtaEnvironment environment) => environment == EtaEnvironment.Production
        ? ("https://id.eta.gov.eg", "https://api.invoicing.eta.gov.eg")
        : ("https://id.preprod.eta.gov.eg", "https://api.preprod.invoicing.eta.gov.eg");

    public async Task<EtaSubmitResult> SubmitAsync(EtaCredentials credentials, string documentsJson, CancellationToken ct)
    {
        var (_, api) = Hosts(credentials.Environment);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{api}/api/v1/documentsubmissions")
        {
            Content = new StringContent(documentsJson, Encoding.UTF8, "application/json")
        };
        using var response = await SendAsync(credentials, request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        if (response.StatusCode is HttpStatusCode.Accepted or HttpStatusCode.OK or HttpStatusCode.UnprocessableEntity or HttpStatusCode.BadRequest)
        {
            var body = Parse(text);
            if (body is not null && (body["acceptedDocuments"] is not null || body["rejectedDocuments"] is not null))
                return new EtaSubmitResult(
                    body["submissionId"]?.GetValue<string>(),
                    [.. (body["acceptedDocuments"] as JsonArray ?? []).Select(a => new EtaAccepted(
                        a?["internalId"]?.GetValue<string>() ?? "", a?["uuid"]?.GetValue<string>() ?? "", a?["longId"]?.GetValue<string>()))],
                    [.. (body["rejectedDocuments"] as JsonArray ?? []).Select(r => new EtaRefused(r?["internalId"]?.GetValue<string>() ?? "", Reasons(r?["error"])))]);
        }
        throw new EtaUnavailableException($"ETA answered {(int)response.StatusCode} to the submission: {Short(text)}");
    }

    public async Task<EtaDocumentStatus> GetStatusAsync(EtaCredentials credentials, string uuid, CancellationToken ct)
    {
        var (_, api) = Hosts(credentials.Environment);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{api}/api/v1/documents/{Uri.EscapeDataString(uuid)}/details");
        using var response = await SendAsync(credentials, request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return new EtaDocumentStatus(EtaDocumentState.Unknown, null, []);
        var text = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode || Parse(text) is not { } body)
            throw new EtaUnavailableException($"ETA answered {(int)response.StatusCode} about the document: {Short(text)}");

        var state = body["status"]?.GetValue<string>()?.ToLowerInvariant() switch
        {
            "valid" => EtaDocumentState.Valid,
            "invalid" or "rejected" => EtaDocumentState.Invalid,
            "cancelled" => EtaDocumentState.Cancelled,
            _ => EtaDocumentState.Submitted
        };
        var errors = new List<string>();
        foreach (var step in body["validationResults"]?["validationSteps"] as JsonArray ?? [])
            if (string.Equals(step?["status"]?.GetValue<string>(), "Invalid", StringComparison.OrdinalIgnoreCase)) errors.AddRange(Reasons(step?["error"]));
        if (state == EtaDocumentState.Invalid && errors.Count == 0 && body["documentStatusReason"]?.GetValue<string>() is { Length: > 0 } reason) errors.Add(reason);
        return new EtaDocumentStatus(state, body["longId"]?.GetValue<string>(), errors);
    }

    public async Task<EtaCancelResult> CancelAsync(EtaCredentials credentials, string uuid, string reason, CancellationToken ct)
    {
        var (_, api) = Hosts(credentials.Environment);
        using var request = new HttpRequestMessage(HttpMethod.Put, $"{api}/api/v1/documents/state/{Uri.EscapeDataString(uuid)}/state")
        {
            Content = new StringContent(new JsonObject { ["status"] = "cancelled", ["reason"] = reason }.ToJsonString(), Encoding.UTF8, "application/json")
        };
        using var response = await SendAsync(credentials, request, ct);
        if (response.IsSuccessStatusCode) return new EtaCancelResult(true, null);
        var text = await response.Content.ReadAsStringAsync(ct);
        var reasons = Parse(text) is { } body ? Reasons(body["error"] ?? body) : [];
        return new EtaCancelResult(false, reasons.Count > 0 ? string.Join("; ", reasons) : $"ETA answered {(int)response.StatusCode}: {Short(text)}");
    }

    private async Task<HttpResponseMessage> SendAsync(EtaCredentials credentials, HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(credentials, ct));
            var response = await http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                Tokens.TryRemove(Key(credentials), out _);
                response.Dispose();
                throw new EtaUnavailableException("ETA refused the token (401); a new one is asked for next time.");
            }
            if (response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
            {
                var code = (int)response.StatusCode;
                response.Dispose();
                throw new EtaUnavailableException($"ETA answered {code}.");
            }
            return response;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new EtaUnavailableException(e.Message, e);
        }
    }

    private async Task<string> TokenAsync(EtaCredentials credentials, CancellationToken ct)
    {
        var key = Key(credentials);
        if (Tokens.TryGetValue(key, out var cached) && cached.Until > clock.GetUtcNow()) return cached.Token;

        var (identity, _) = Hosts(credentials.Environment);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{identity}/connect/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials", ["client_id"] = credentials.ClientId, ["client_secret"] = credentials.ClientSecret, ["scope"] = "InvoicingAPI"
            })
        };
        using var response = await http.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode || Parse(text) is not { } body || body["access_token"]?.GetValue<string>() is not { Length: > 0 } token)
            throw new EtaUnavailableException($"ETA's identity service answered {(int)response.StatusCode} to the login: {Short(text)}");
        var seconds = body["expires_in"]?.GetValue<int>() ?? 3600;
        Tokens[key] = (token, clock.GetUtcNow().AddSeconds(Math.Max(seconds - 60, 30)));
        return token;
    }

    private static string Key(EtaCredentials c) => $"{c.Environment}:{c.ClientId}";

    private static JsonNode? Parse(string text)
    {
        try { return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text); }
        catch (System.Text.Json.JsonException) { return null; }
    }

    /// <summary>ETA's error object: a message and nested details, flattened to one line each.</summary>
    private static IReadOnlyList<string> Reasons(JsonNode? error)
    {
        var list = new List<string>();
        void Add(JsonNode? e)
        {
            if (e is null) return;
            var target = e["target"]?.GetValue<string>();
            var message = e["message"]?.GetValue<string>() ?? e["error"]?.GetValue<string>();
            if (!string.IsNullOrWhiteSpace(message)) list.Add(string.IsNullOrWhiteSpace(target) ? message : $"{message} ({target})");
            foreach (var inner in e["details"] as JsonArray ?? []) Add(inner);
            foreach (var inner in e["innerError"] as JsonArray ?? []) Add(inner);
        }
        Add(error);
        return list;
    }

    private static string Short(string text) => text.Length <= 300 ? text : text[..300];
}
