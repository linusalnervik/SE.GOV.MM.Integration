using EnumsNET;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using SE.GOV.MM.Integration.Infrastructure;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Xml;

namespace SE.GOV.MM.Integration.NUnit
{
    /// <summary>
    /// Shared helpers for locating test files and creating common test objects.
    /// Uses Path.Combine so the tests run on Windows, Linux and macOS.
    /// </summary>
    internal static class TestData
    {
        public const string CertificatePassword = "4133250695929096";
        public const string CertificateCN = "Kommun A";

        public static string DefaultNamespace => SE.GOV.MM.Integration.Core.Model.Enums.DefaultNamespace.v3.AsString(EnumFormat.Description);

        public static string CertificatePath => FilePath("Certificates", "KommunA.p12");

        public static string FilePath(params string[] parts)
        {
            var all = new string[parts.Length + 1];
            all[0] = TestContext.CurrentContext.TestDirectory;
            parts.CopyTo(all, 1);
            return Path.Combine(all);
        }

        public static XmlDocument LoadXml(string testSetFileName)
        {
            var xmlDocument = new XmlDocument();
            xmlDocument.Load(FilePath("TestSets", testSetFileName));
            return xmlDocument;
        }

        public static ILogger Logger => NullLogger.Instance;

        /// <summary>
        /// Endpoint that refuses connections, used to exercise the network paths without a real service.
        /// </summary>
        public const string UnreachableEndpoint = "https://localhost:1/unreachable";

        /// <summary>
        /// Creates a throw-away self-signed RSA certificate with a private key, so signing tests
        /// do not depend on the bundled test certificate or its expiry date.
        /// </summary>
        public static X509Certificate2 CreateSelfSignedCertificate(string commonName = "Test Sender")
        {
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest($"CN={commonName}, O=Test, C=SE", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
            // Round-trip through PFX so the key is usable on every platform (Windows needs a persisted key).
            var pfx = ephemeral.Export(X509ContentType.Pfx, "test");
#pragma warning disable SYSLIB0057 // X509CertificateLoader is not available on net8.0 without an extra package
            return new X509Certificate2(pfx, "test", X509KeyStorageFlags.Exportable);
#pragma warning restore SYSLIB0057
        }

        /// <summary>
        /// Returns a copy of the certificate without its private key.
        /// </summary>
        public static X509Certificate2 PublicOnly(X509Certificate2 certificate)
        {
#pragma warning disable SYSLIB0057
            return new X509Certificate2(certificate.Export(X509ContentType.Cert));
#pragma warning restore SYSLIB0057
        }

        public static X509Certificate2 LoadCertificate()
        {
            return new CertificateHelper(Logger).GetXMLSigningCertificateFromUrl(CertificatePath, CertificatePassword);
        }
    }
}
