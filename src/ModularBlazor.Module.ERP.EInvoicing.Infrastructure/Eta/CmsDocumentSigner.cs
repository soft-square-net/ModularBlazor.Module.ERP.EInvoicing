using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using ModularBlazor.Module.ERP.EInvoicing.UseCases;

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Eta;

/// <summary>
/// ETA's signature: a detached CMS signature (SHA-256) over the serialized document, with the signing time and the signing-certificate-v2
/// attribute that make it CAdES-BES, the certificate included. The private key is read from the company's .pfx for this one call only.
/// </summary>
public sealed class CmsDocumentSigner : IDocumentSigner
{
    private const string DigestedData = "1.2.840.113549.1.7.5";
    private const string Sha256 = "2.16.840.1.101.3.4.2.1";
    private const string SigningCertificateV2 = "1.2.840.113549.1.9.16.2.47";

    public string Sign(byte[] pfx, string password, string canonicalDocument)
    {
        using var certificate = X509CertificateLoader.LoadPkcs12(pfx, password, X509KeyStorageFlags.EphemeralKeySet);
        if (!certificate.HasPrivateKey) throw new CryptographicException("The certificate has no private key.");

        var content = new ContentInfo(new Oid(DigestedData), Encoding.UTF8.GetBytes(canonicalDocument));
        var cms = new SignedCms(content, detached: true);
        var signer = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, certificate)
        {
            DigestAlgorithm = new Oid(Sha256),
            IncludeOption = X509IncludeOption.EndCertOnly
        };
        signer.SignedAttributes.Add(new Pkcs9SigningTime());
        signer.SignedAttributes.Add(new AsnEncodedData(new Oid(SigningCertificateV2), SigningCertificateAttribute(certificate)));
        cms.ComputeSignature(signer);
        return Convert.ToBase64String(cms.Encode());
    }

    /// <summary>SigningCertificateV2 ::= SEQUENCE { certs SEQUENCE OF ESSCertIDv2 }, with the certificate's SHA-256 hash and its issuer and serial number.</summary>
    private static byte[] SigningCertificateAttribute(X509Certificate2 certificate)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        using (writer.PushSequence())
        using (writer.PushSequence())
        {
            writer.WriteOctetString(SHA256.HashData(certificate.RawData));
            using (writer.PushSequence()) // IssuerSerial
            {
                using (writer.PushSequence()) // GeneralNames
                using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 4, isConstructed: true))) // directoryName
                    writer.WriteEncodedValue(certificate.IssuerName.RawData);
                writer.WriteInteger(new BigInteger(certificate.SerialNumberBytes.Span, isUnsigned: true, isBigEndian: true));
            }
        }
        return writer.Encode();
    }
}
