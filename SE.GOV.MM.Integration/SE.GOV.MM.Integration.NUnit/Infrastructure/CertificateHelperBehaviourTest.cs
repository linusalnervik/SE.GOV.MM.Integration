using NUnit.Framework;
using SE.GOV.MM.Integration.Infrastructure;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace SE.GOV.MM.Integration.NUnit.Infrastructure
{
    /// <summary>
    /// Characterization tests for CertificateHelper. They describe today's behaviour and run without
    /// network access or a certificate installed in the machine store.
    /// </summary>
    [TestFixture]
    public class CertificateHelperBehaviourTest
    {
        [Test]
        public void GetXMLSigningCertificateFromUrl_ValidFileAndPassword_ReturnsCertificateWithPrivateKey()
        {
            var helper = new CertificateHelper(TestData.Logger);

            var certificate = helper.GetXMLSigningCertificateFromUrl(TestData.CertificatePath, TestData.CertificatePassword);

            Assert.That(certificate.HasPrivateKey, Is.True);
            Assert.That(certificate.GetRSAPrivateKey(), Is.Not.Null);
            Assert.That(certificate.Subject, Does.Contain("CN=Kommun A"));
        }

        [Test]
        public void GetXMLSigningCertificateFromUrl_WrongPassword_ThrowsCryptographicException()
        {
            var helper = new CertificateHelper(TestData.Logger);

            Assert.Catch<CryptographicException>(() => helper.GetXMLSigningCertificateFromUrl(TestData.CertificatePath, "wrong-password"));
        }

        [Test]
        public void GetXMLSigningCertificateFromUrl_MissingFile_Throws()
        {
            var helper = new CertificateHelper(TestData.Logger);
            var missing = Path.Combine(TestContext.CurrentContext.TestDirectory, "Certificates", "does-not-exist.p12");

            Assert.Catch<Exception>(() => helper.GetXMLSigningCertificateFromUrl(missing, TestData.CertificatePassword));
        }

        [Test]
        public void GetXMLSigningCertificateFromStore_UnknownSubject_ThrowsNoCertificateFound()
        {
            var helper = new CertificateHelper(TestData.Logger);

            var ex = Assert.Throws<Exception>(() => helper.GetXMLSigningCertificateFromStore("SE.GOV.MM.Integration test " + Guid.NewGuid()));

            Assert.That(ex!.Message, Does.Contain("No certificate found"));
        }

        [Test]
        public void DefaultConstructor_UsesNullLogger_AndLoadsCertificate()
        {
            var helper = new CertificateHelper();

            var certificate = helper.GetXMLSigningCertificateFromUrl(TestData.CertificatePath, TestData.CertificatePassword);

            Assert.That(helper.logger, Is.Not.Null);
            Assert.That(certificate.HasPrivateKey, Is.True);
        }
    }
}
