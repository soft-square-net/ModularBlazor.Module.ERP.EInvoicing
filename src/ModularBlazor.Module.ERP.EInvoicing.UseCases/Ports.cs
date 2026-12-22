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

internal static class Stale
{
    public static string Message(string what) => $"{what} was changed by someone else; reload it and try again.";
}
