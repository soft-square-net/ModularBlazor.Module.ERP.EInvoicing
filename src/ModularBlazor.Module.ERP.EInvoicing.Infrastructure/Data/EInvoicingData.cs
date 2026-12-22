using Microsoft.AspNetCore.DataProtection;
using ModularBlazor.Module.ERP.EInvoicing.UseCases;

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data;

/// <summary>
/// <see cref="ISecretProtector"/> over the host's data protection, with a purpose of its own: a protected text opens only here,
/// and only while the host keeps its data protection keys.
/// </summary>
public sealed class DataProtectionSecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("ModularBlazor.Module.ERP.EInvoicing.Secrets.v1");

    public string Protect(string clear) => _protector.Protect(clear);

    public string Unprotect(string protectedText) => _protector.Unprotect(protectedText);
}
