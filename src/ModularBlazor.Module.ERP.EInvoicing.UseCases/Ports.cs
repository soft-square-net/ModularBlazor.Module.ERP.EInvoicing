namespace ModularBlazor.Module.ERP.EInvoicing.UseCases;

public sealed record CompanyInfo(string Code, string NameEn, string NameAr, string BaseCurrency, bool IsActive, int Version);

public interface ICompanyLookup
{
    /// <summary>Null: MasterData has no such company, or the caller may not see it.</summary>
    /// <exception cref="MasterDataUnavailableException">MasterData could not be asked.</exception>
    Task<CompanyInfo?> FindAsync(string code, CancellationToken ct);
}

public sealed class MasterDataUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Protects what must not sit in the database in clear: a client secret, a certificate and its password.</summary>
public interface ISecretProtector
{
    string Protect(string clear);

    /// <exception cref="System.Security.Cryptography.CryptographicException">The text was not protected by this system (or its key is gone).</exception>
    string Unprotect(string protectedText);
}

/// <summary>What the module needs to talk to ETA as a company: its environment and API credentials (the secret in clear, held only for the call).</summary>
public sealed record EtaCredentials(Core.SettingsAggregate.EtaEnvironment Environment, string ClientId, string ClientSecret);

public sealed record EtaAccepted(string InternalId, string Uuid, string? LongId);

public sealed record EtaRefused(string InternalId, IReadOnlyList<string> Errors);

/// <param name="SubmissionUuid">ETA's id of the batch (null when ETA took nothing).</param>
public sealed record EtaSubmitResult(string? SubmissionUuid, IReadOnlyList<EtaAccepted> Accepted, IReadOnlyList<EtaRefused> Refused);

public enum EtaDocumentState
{
    /// <summary>ETA is still checking it.</summary>
    Submitted,
    Valid,
    Invalid,
    Cancelled,

    /// <summary>ETA has no such document.</summary>
    Unknown
}

/// <param name="Done">ETA cancelled the document.</param>
/// <param name="Error">ETA's reason when it did not (outside the window, already used by a credit note…).</param>
public sealed record EtaCancelResult(bool Done, string? Error);

public sealed record EtaDocumentStatus(EtaDocumentState State, string? LongId, IReadOnlyList<string> Errors);

/// <summary>ETA could not be reached or could not take the call now (network, timeout, 429, 5xx, an expired token that did not refresh): try again later.</summary>
public sealed class EtaUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The tax authority's invoicing API. The real one is an HTTP adapter; tests use a fake.</summary>
public interface IEtaGateway
{
    /// <param name="documentsJson">The body for <c>documentsubmissions</c>: <c>{"documents":[…]}</c>, already signed.</param>
    /// <exception cref="EtaUnavailableException"/>
    Task<EtaSubmitResult> SubmitAsync(EtaCredentials credentials, string documentsJson, CancellationToken ct);

    /// <exception cref="EtaUnavailableException"/>
    Task<EtaDocumentStatus> GetStatusAsync(EtaCredentials credentials, string uuid, CancellationToken ct);

    /// <exception cref="EtaUnavailableException"/>
    Task<EtaCancelResult> CancelAsync(EtaCredentials credentials, string uuid, string reason, CancellationToken ct);
}

/// <summary>Signs the serialized document with the company certificate (CAdES-BES, as ETA wants).</summary>
public interface IDocumentSigner
{
    /// <returns>The signature, base64.</returns>
    string Sign(byte[] pfx, string password, string canonicalDocument);
}

internal static class Stale
{
    public static string Message(string what) => $"{what} was changed by someone else; reload it and try again.";
}
