using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using ModularBlazor.Module.ERP.EInvoicing.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Settings;

namespace ModularBlazor.Module.ERP.EInvoicing.UnitTests;

public sealed class SettingsRules
{
    private static readonly CertificateInfo Info = new("CN=Nile Press", "ABCD", new DateTimeOffset(2028, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static EInvoicingSettings Off() => EInvoicingSettings.Create("hq", false, EtaEnvironment.Preproduction, "123456789", null, "4690", "client", "secret");

    internal static byte[] Pfx(string password, DateTimeOffset notBefore, DateTimeOffset notAfter)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Nile Press", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(notBefore, notAfter);
        return certificate.Export(X509ContentType.Pfx, password);
    }

    [Fact]
    public void SettingsStartOffWithTheHeadOfficeBranchAndKeepWhatIsTyped()
    {
        var settings = EInvoicingSettings.Create("hq", false, EtaEnvironment.Preproduction, " 123456789 ", "", "4690", " client ", "protected");

        (settings.CompanyCode, settings.Enabled, settings.BranchCode, settings.IssuerRegistrationNumber, settings.ClientId).ShouldBe(("HQ", false, "0", "123456789", "client"));
        settings.HasClientSecret.ShouldBeTrue();
    }

    [Fact]
    public void TheIssuersAddressIsKeptTrimmedAndAnUntypedPartKeepsWhatWasThere()
    {
        var settings = EInvoicingSettings.Create("hq", false, EtaEnvironment.Preproduction, "123456789", null, "4690", "c", null, " Cairo ", "Nasr City", "Road 9", "12");
        settings.HasAddress.ShouldBeTrue();
        settings.Governorate.ShouldBe("Cairo");

        settings.Update(false, EtaEnvironment.Preproduction, "123456789", "0", "4690", "c", null, city: "Giza");
        (settings.Governorate, settings.City, settings.Street).ShouldBe(("Cairo", "Giza", "Road 9"));
        settings.Update(false, EtaEnvironment.Preproduction, "123456789", "0", "4690", "c", null, street: "");
        settings.HasAddress.ShouldBeFalse();
        Should.Throw<DomainException>(() => settings.Update(false, EtaEnvironment.Preproduction, "123456789", "0", "4690", "c", null, street: new string('x', 101))).Message.ShouldContain("at most 100");
    }

    [Theory]
    [InlineData("12345678", "4690", "0", "nine digits")]
    [InlineData("12345678A", "4690", "0", "nine digits")]
    [InlineData("123456789", "469", "0", "four to six digits")]
    [InlineData("123456789", "4690", "1x", "up to ten digits")]
    public void TheRegistrationActivityAndBranchCodesAreDigits(string issuer, string activity, string branch, string message) =>
        Should.Throw<DomainException>(() => EInvoicingSettings.Create("hq", false, EtaEnvironment.Preproduction, issuer, branch, activity, "c", null)).Message.ShouldContain(message);

    [Fact]
    public void TurningItOnNeedsEverythingIncludingTheCertificate()
    {
        var settings = Off();
        Should.Throw<DomainException>(() => settings.Update(true, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client", null)).Message.ShouldContain("certificate");

        settings.SetCertificate("p", "pw", Info);
        settings.Update(true, EtaEnvironment.Production, "123456789", "0", "4690", "client", null);

        (settings.Enabled, settings.Environment).ShouldBe((true, EtaEnvironment.Production));
        Should.Throw<DomainException>(() => EInvoicingSettings.Create("hq", true, EtaEnvironment.Preproduction, null, null, null, null, null)).Message.ShouldContain("registration number");
    }

    [Fact]
    public void ANullSecretKeepsTheStoredOneAndEachChangeBumpsTheVersion()
    {
        var settings = Off();
        settings.Update(false, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client", null);
        settings.ProtectedClientSecret.ShouldBe("secret");

        settings.Update(false, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client", "new");

        (settings.ProtectedClientSecret, settings.Version).ShouldBe(("new", 2));
    }

    [Fact]
    public void ACertificateCannotBeRemovedWhileSubmissionIsOn()
    {
        var settings = Off();
        settings.SetCertificate("p", "pw", Info);
        settings.Update(true, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client", null);

        Should.Throw<DomainException>(settings.RemoveCertificate).Message.ShouldContain("Turn e-invoicing off");
        settings.Update(false, EtaEnvironment.Preproduction, "123456789", "0", "4690", "client", null);
        settings.RemoveCertificate();
        (settings.HasCertificate, settings.CertificateSubject).ShouldBe((false, null));
    }

    [Fact]
    public void AGoodCertificateIsReadAndABadOneIsRefusedWithAReason()
    {
        var now = new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero);
        var good = Pfx("pw", now.AddDays(-1), now.AddYears(1));

        var read = SigningCertificate.Read(good, "pw", now);
        read.IsSuccess.ShouldBeTrue();
        read.Value.Subject.ShouldContain("Nile Press");

        SigningCertificate.Read(good, "wrong", now).ValidationErrors.Single().ErrorMessage.ShouldContain("password is wrong");
        SigningCertificate.Read([1, 2, 3], "pw", now).ValidationErrors.Single().ErrorMessage.ShouldContain("not a certificate");
        SigningCertificate.Read(Pfx("pw", now.AddYears(-2), now.AddDays(-1)), "pw", now).ValidationErrors.Single().ErrorMessage.ShouldContain("expired");
    }
}
