using NUnit.Framework;
using SE.GOV.MM.Integration.Core.Exceptions;
using SE.GOV.MM.Integration.Core.Model;
using SE.GOV.MM.Integration.Infrastructure.Handler;
using SE.GOV.MM.Integration.Infrastructure.Helper;
using System.Security.Cryptography.X509Certificates;
using System.Xml;

namespace SE.GOV.MM.Integration.NUnit.Infrastructure;

/// <summary>
/// Signing uses throw-away self-signed certificates, so the tests keep working when the bundled
/// KommunA test certificate expires. The bundled signed XML files are still checked as-is.
/// </summary>
[TestFixture]
public class SigningHandlerTest
{
    private readonly SigningHandler handler = new();

    [Test]
    public void IsMessageSigned_DocumentWithSignature_ReturnsTrue()
    {
        Assert.That(handler.IsMessageSigned(TestData.LoadXml("SignedDeliveryWithSignature.xml")), Is.True);
    }

    [Test]
    public void IsMessageSigned_DocumentWithoutSignature_ReturnsFalse()
    {
        Assert.That(handler.IsMessageSigned(TestData.LoadXml("SignedDeliveryWithoutSignature.xml")), Is.False);
    }

    [Test]
    public void IsValidSignature_BundledSignedDelivery_ReturnsTrue()
    {
        Assert.That(handler.IsValidSignature(TestData.LoadXml("SignedDeliveryWithSignature.xml")), Is.True);
    }

    [Test]
    public void IsValidSignature_DocumentWithoutSignature_ReturnsFalse()
    {
        Assert.That(handler.IsValidSignature(TestData.LoadXml("SignedDeliveryWithoutSignature.xml")), Is.False);
    }

    [Test]
    public void SignXmlDocument_ProducesValidSignatureAfterDeliveryElement()
    {
        using var certificate = TestData.CreateSelfSignedCertificate();
        var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

        handler.SignXmlDocument(xml, TagNames.Delivery, certificate);

        Assert.That(handler.IsMessageSigned(xml), Is.True);
        Assert.That(handler.IsValidSignature(xml), Is.True);
        var delivery = xml.DocumentElement!.GetElementsByTagName(TagNames.Delivery)[0]!;
        Assert.That(delivery.NextSibling?.LocalName, Is.EqualTo("Signature"));
    }

    [Test]
    public void SignXmlDocument_EmbedsCertificateAndSubjectName()
    {
        using var certificate = TestData.CreateSelfSignedCertificate();
        var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

        handler.SignXmlDocument(xml, TagNames.Delivery, certificate);

        Assert.That(Convert.FromBase64String(xml.GetElementsByTagName("X509Certificate")[0]!.InnerText), Is.EqualTo(certificate.RawData));
        Assert.That(xml.GetElementsByTagName("X509SubjectName")[0]!.InnerText, Is.EqualTo(certificate.SubjectName.Name));
    }

    [Test]
    public void IsValidSignature_ContentChangedAfterSigning_ReturnsFalse()
    {
        using var certificate = TestData.CreateSelfSignedCertificate();
        var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");
        handler.SignXmlDocument(xml, TagNames.Delivery, certificate);

        var subject = xml.GetElementsByTagName("Subject")[0]!;
        subject.InnerText += " (tampered)";

        Assert.That(handler.IsValidSignature(xml), Is.False);
    }

    [Test]
    public void IsValidSignature_CertificateSwappedInKeyInfo_ReturnsFalse()
    {
        using var signer = TestData.CreateSelfSignedCertificate("Signer");
        using var other = TestData.CreateSelfSignedCertificate("Other");
        var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");
        handler.SignXmlDocument(xml, TagNames.Delivery, signer);

        xml.GetElementsByTagName("X509Certificate")[0]!.InnerText = Convert.ToBase64String(other.RawData);

        Assert.That(handler.IsValidSignature(xml), Is.False);
    }

    [Test]
    public void IsValidSignature_BundledSealedDelivery_ReturnsTrue()
    {
        Assert.That(handler.IsValidSignature(TestData.LoadXml("SealedDeliveryWithSignature.xml")), Is.True);
    }

    [Test]
    public void IsValidSignature_TwoSignersOnSealedDelivery_ChecksEachSignatureAgainstItsOwnCertificate()
    {
        // The sender signs the delivery and the sealer signs the seal with another certificate.
        // 1.x checked every signature against the first embedded certificate and so rejected this.
        using var sender = TestData.CreateSelfSignedCertificate("Sender");
        using var sealer = TestData.CreateSelfSignedCertificate("Sealer");

        // Same order as the real flow: the sender signs its SignedDelivery document,
        // which is then embedded in a SealedDelivery whose seal is signed by the sealer.
        var signedDelivery = new XmlDocument();
        signedDelivery.LoadXml("<SignedDelivery xmlns=\"http://minameddelanden.gov.se/schema/Message/v3\"><Delivery>x</Delivery></SignedDelivery>");
        handler.SignXmlDocument(signedDelivery, TagNames.Delivery, sender);

        var xml = new XmlDocument();
        xml.LoadXml("<SealedDelivery xmlns=\"http://minameddelanden.gov.se/schema/Message/v3\">" + signedDelivery.DocumentElement!.OuterXml
            + "<Seal><ReceivedTime>2026-01-01</ReceivedTime><SignaturesOK>true</SignaturesOK></Seal></SealedDelivery>");
        handler.SignXmlDocument(xml, TagNames.Seal, sealer);

        Assert.That(IsSignatureValid(xml, index: 1, sealer), Is.True, "seal signature, checked directly");
        Assert.That(IsSignatureValid(xml, index: 1, sender), Is.False, "seal signature against the wrong certificate");
        Assert.That(handler.IsValidSignature(xml), Is.True, "every signature against its own certificate");
        Assert.That(handler.IsValidSignature(xml, [TestData.PublicOnly(sender), TestData.PublicOnly(sealer)]), Is.True);
        Assert.That(handler.IsValidSignature(xml, [TestData.PublicOnly(sealer)]), Is.False, "sender not trusted");

        // Tampering with the sender's delivery breaks its signature even though the seal is intact.
        xml.GetElementsByTagName("Delivery")[0]!.InnerText = "changed";
        Assert.That(handler.IsValidSignature(xml), Is.False);
    }

    [Test]
    public void IsValidSignature_TrustedCertificates_AcceptsOnlyTrustedSigner()
    {
        using var signer = TestData.CreateSelfSignedCertificate("Signer");
        using var stranger = TestData.CreateSelfSignedCertificate("Stranger");
        var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");
        handler.SignXmlDocument(xml, TagNames.Delivery, signer);

        Assert.That(handler.IsValidSignature(xml, [TestData.PublicOnly(signer)]), Is.True);
        Assert.That(handler.IsValidSignature(xml, [TestData.PublicOnly(stranger)]), Is.False);
    }

    [Test]
    public void SignXmlDocument_SealedDeliveryOnSealTag_PlacesSignatureLast()
    {
        using var certificate = TestData.CreateSelfSignedCertificate();
        var xml = new XmlDocument();
        xml.LoadXml("<SealedDelivery xmlns=\"http://minameddelanden.gov.se/schema/Message/v3\"><SignedDelivery><Delivery>x</Delivery></SignedDelivery><Seal><ReceivedTime>2026-01-01</ReceivedTime><SignaturesOK>true</SignaturesOK></Seal></SealedDelivery>");

        handler.SignXmlDocument(xml, TagNames.Seal, certificate);

        Assert.That(xml.DocumentElement!.LastChild!.LocalName, Is.EqualTo("Signature"));
        Assert.That(handler.IsValidSignature(xml), Is.True);
    }

    [Test]
    public void SignXmlDocument_CertificateWithoutPrivateKey_ThrowsCertificateMissingPrivateKey()
    {
        using var certificate = TestData.CreateSelfSignedCertificate();
        using var publicOnly = TestData.PublicOnly(certificate);
        var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

        var ex = Assert.Throws<MinaMeddelandenException>(() => handler.SignXmlDocument(xml, TagNames.Delivery, publicOnly));

        Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.CertificateMissingPrivateKey));
    }

    [Test]
    public void SignXmlDocument_UnknownTag_ThrowsArgumentException()
    {
        using var certificate = TestData.CreateSelfSignedCertificate();
        var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

        Assert.Throws<ArgumentException>(() => handler.SignXmlDocument(xml, "NoSuchElement", certificate));
    }

    private static bool IsSignatureValid(XmlDocument xml, int index, X509Certificate2 certificate)
    {
        var signature = (XmlElement)xml.GetElementsByTagName("Signature", "http://www.w3.org/2000/09/xmldsig#")[index]!;
        var signedXml = new System.Security.Cryptography.Xml.SignedXml(xml);
        signedXml.LoadXml(signature);
        return signedXml.CheckSignature(certificate, verifySignatureOnly: true);
    }
}
