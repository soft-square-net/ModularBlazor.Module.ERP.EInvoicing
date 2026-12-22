using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Eta;

namespace ModularBlazor.Module.ERP.EInvoicing.IntegrationTests.Data;

public sealed class CmsDocumentSignerTests
{
    [Fact]
    public void TheSignatureIsADetachedCmsThatChecksOutAndCarriesTheCertificateAndTheCadesAttribute()
    {
        var pfx = Pfxs.Make("pw");
        const string text = "\"ISSUER\"\"ID\"\"123456789\"";

        var signature = new CmsDocumentSigner().Sign(pfx, "pw", text);

        var cms = new SignedCms(new ContentInfo(new System.Security.Cryptography.Oid("1.2.840.113549.1.7.5"), Encoding.UTF8.GetBytes(text)), detached: true);
        cms.Decode(Convert.FromBase64String(signature));
        cms.CheckSignature(verifySignatureOnly: true); // throws when it does not match
        cms.SignerInfos.Count.ShouldBe(1);
        var info = cms.SignerInfos[0];
        info.DigestAlgorithm.Value.ShouldBe("2.16.840.1.101.3.4.2.1");
        info.SignedAttributes.Cast<CryptographicAttributeObject>().Select(a => a.Oid.Value).ShouldContain("1.2.840.113549.1.9.16.2.47");
        info.SignedAttributes.Cast<CryptographicAttributeObject>().Select(a => a.Oid.Value).ShouldContain("1.2.840.113549.1.9.5");
        cms.Certificates.Count.ShouldBe(1);
        cms.Certificates[0].Subject.ShouldBe("CN=Nile Press");
    }

    [Fact]
    public void AnotherTextDoesNotMatchTheSignature()
    {
        var pfx = Pfxs.Make("pw");
        var signature = new CmsDocumentSigner().Sign(pfx, "pw", "one");

        var cms = new SignedCms(new ContentInfo(new System.Security.Cryptography.Oid("1.2.840.113549.1.7.5"), Encoding.UTF8.GetBytes("two")), detached: true);
        cms.Decode(Convert.FromBase64String(signature));

        Should.Throw<System.Security.Cryptography.CryptographicException>(() => cms.CheckSignature(verifySignatureOnly: true));
    }

    [Fact]
    public void AWrongPasswordIsRefused() =>
        Should.Throw<System.Security.Cryptography.CryptographicException>(() => new CmsDocumentSigner().Sign(Pfxs.Make("pw"), "other", "x"));
}
