using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace ModularBlazor.Module.ERP.EInvoicing.IntegrationTests;

/// <summary>A self-signed certificate file made on the fly: nothing real is committed.</summary>
internal static class Pfxs
{
    public static byte[] Make(string password)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Nile Press", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        return certificate.Export(X509ContentType.Pfx, password);
    }
}
