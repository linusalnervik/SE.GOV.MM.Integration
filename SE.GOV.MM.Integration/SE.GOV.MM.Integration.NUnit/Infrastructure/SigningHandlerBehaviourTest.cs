using NUnit.Framework;
using SE.GOV.MM.Integration.Infrastructure;
using System;
using System.Xml;

namespace SE.GOV.MM.Integration.NUnit.Infrastructure
{
    /// <summary>
    /// Characterization tests for SigningHandler. Signing uses a throw-away self-signed certificate
    /// so the tests keep working when the bundled KommunA test certificate expires.
    /// </summary>
    [TestFixture]
    public class SigningHandlerBehaviourTest
    {
        [Test]
        public void IsMessageSigned_DocumentWithSignature_ReturnsTrue()
        {
            var xml = TestData.LoadXml("SignedDeliveryWithSignature.xml");

            Assert.That(new SigningHandler().IsMessageSigned(xml), Is.True);
        }

        [Test]
        public void IsMessageSigned_DocumentWithoutSignature_ReturnsFalse()
        {
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

            Assert.That(new SigningHandler().IsMessageSigned(xml), Is.False);
        }

        [Test]
        public void IsValidSignature_BundledSignedDelivery_ReturnsTrue()
        {
            var xml = TestData.LoadXml("SignedDeliveryWithSignature.xml");

            Assert.That(new SigningHandler().IsValidSignature(xml), Is.True);
        }

        [Test]
        public void IsValidSignature_DocumentWithoutSignature_ReturnsFalse()
        {
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

            Assert.That(new SigningHandler().IsValidSignature(xml), Is.False);
        }

        [Test]
        public void SignXmlDocument_CertificateFromConstructor_ProducesValidSignatureAfterDeliveryElement()
        {
            using var certificate = TestData.CreateSelfSignedCertificate();
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");
            var handler = new SigningHandler(certificate);

            handler.SignXmlDocument(xml, "Delivery");

            Assert.That(handler.IsMessageSigned(xml), Is.True);
            Assert.That(handler.IsValidSignature(xml), Is.True);
            var delivery = xml.DocumentElement!.GetElementsByTagName("Delivery")[0]!;
            Assert.That(delivery.NextSibling?.LocalName, Is.EqualTo("Signature"));
        }

        [Test]
        public void SignXmlDocument_CertificateAsArgument_OverridesConstructorCertificate()
        {
            using var first = TestData.CreateSelfSignedCertificate("First");
            using var second = TestData.CreateSelfSignedCertificate("Second");
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");
            var handler = new SigningHandler(first);

            handler.SignXmlDocument(xml, "Delivery", second);

            var subjectName = xml.GetElementsByTagName("X509SubjectName")[0]!.InnerText;
            Assert.That(subjectName, Does.Contain("CN=Second"));
            Assert.That(handler.IsValidSignature(xml), Is.True);
        }

        [Test]
        public void SignXmlDocument_EmbedsCertificateAndSubjectName()
        {
            using var certificate = TestData.CreateSelfSignedCertificate();
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

            new SigningHandler(certificate).SignXmlDocument(xml, "Delivery");

            var embedded = xml.GetElementsByTagName("X509Certificate")[0]!.InnerText;
            Assert.That(Convert.FromBase64String(embedded), Is.EqualTo(certificate.RawData));
            Assert.That(xml.GetElementsByTagName("X509SubjectName")[0]!.InnerText, Is.EqualTo(certificate.SubjectName.Name));
        }

        [Test]
        public void IsValidSignature_ContentChangedAfterSigning_ReturnsFalse()
        {
            using var certificate = TestData.CreateSelfSignedCertificate();
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");
            var handler = new SigningHandler(certificate);
            handler.SignXmlDocument(xml, "Delivery");

            var subject = xml.GetElementsByTagName("Subject")[0]!;
            subject.InnerText = subject.InnerText + " (tampered)";

            Assert.That(handler.IsValidSignature(xml), Is.False);
        }

        [Test]
        public void IsValidSignature_SignatureFromOtherCertificateInKeyInfo_ReturnsFalse()
        {
            using var signer = TestData.CreateSelfSignedCertificate("Signer");
            using var other = TestData.CreateSelfSignedCertificate("Other");
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");
            new SigningHandler(signer).SignXmlDocument(xml, "Delivery");

            // Swap the embedded certificate for one that did not create the signature.
            xml.GetElementsByTagName("X509Certificate")[0]!.InnerText = Convert.ToBase64String(other.RawData);

            Assert.That(new SigningHandler().IsValidSignature(xml), Is.False);
        }

        [Test]
        public void SignXmlDocument_SealedDeliveryOnSealTag_ProducesValidSignature()
        {
            using var certificate = TestData.CreateSelfSignedCertificate();
            var xml = new XmlDocument();
            xml.LoadXml("<SealedDelivery xmlns=\"http://minameddelanden.gov.se/schema/Message/v3\"><SignedDelivery><Delivery>x</Delivery></SignedDelivery><Seal><ReceivedTime>2026-01-01T00:00:00</ReceivedTime><SignaturesOK>true</SignaturesOK></Seal></SealedDelivery>");
            var handler = new SigningHandler(certificate);

            handler.SignXmlDocument(xml, "Seal");

            Assert.That(xml.DocumentElement!.LastChild!.LocalName, Is.EqualTo("Signature"));
            Assert.That(handler.IsValidSignature(xml), Is.True);
        }

        [Test]
        public void SignXmlDocument_WithoutAnyCertificate_Throws()
        {
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

            Assert.Catch<Exception>(() => new SigningHandler().SignXmlDocument(xml, "Delivery"));
        }
    }
}
