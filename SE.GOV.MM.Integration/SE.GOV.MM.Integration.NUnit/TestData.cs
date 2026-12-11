using NUnit.Framework;
using SE.GOV.MM.Integration.Core.Model;
using SE.GOV.MM.Integration.Infrastructure.Helper;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Xml;

namespace SE.GOV.MM.Integration.NUnit;

/// <summary>
/// Shared helpers for test files, certificates and sample deliveries.
/// Uses Path.Combine so the tests run on Windows, Linux and macOS.
/// </summary>
internal static class TestData
{
    // Bundled test certificate (ExpiTrust Test CA v8), valid until 2027-01-08. Only used by tests
    // that need a certificate file or the bundled signed XML.
    public const string CertificatePassword = "4133250695929096";

    /// <summary>Endpoint that refuses connections, to exercise the network paths without a real service.</summary>
    public static readonly Uri UnreachableEndpoint = new("https://localhost:1/unreachable");

    public static string CertificatePath => FilePath("Certificates", "KommunA.p12");

    public static string FilePath(params string[] parts) =>
        Path.Combine([TestContext.CurrentContext.TestDirectory, .. parts]);

    public static XmlDocument LoadXml(string testSetFileName)
    {
        var xmlDocument = new XmlDocument();
        xmlDocument.Load(FilePath("TestSets", testSetFileName));
        return xmlDocument;
    }

    public static SignedDelivery LoadUnsignedDelivery() =>
        new SerializeHelper().DeserializeSignedDelivery(LoadXml("SignedDeliveryWithoutSignature.xml"));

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
        return X509CertificateLoader.LoadPkcs12(ephemeral.Export(X509ContentType.Pfx, "test"), "test", X509KeyStorageFlags.Exportable);
    }

    /// <summary>Writes a self-signed certificate to a temporary .p12 file and returns its path.</summary>
    public static string CreateCertificateFile(string password, bool includePrivateKey = true)
    {
        using var certificate = CreateSelfSignedCertificate();
        var path = Path.Combine(Path.GetTempPath(), $"mm-test-{Guid.NewGuid():N}.p12");
        var bytes = includePrivateKey
            ? certificate.Export(X509ContentType.Pkcs12, password)
            : X509CertificateLoader.LoadCertificate(certificate.Export(X509ContentType.Cert)).Export(X509ContentType.Pkcs12, password);
        File.WriteAllBytes(path, bytes!);
        return path;
    }

    /// <summary>Returns a copy of the certificate without its private key.</summary>
    public static X509Certificate2 PublicOnly(X509Certificate2 certificate) =>
        X509CertificateLoader.LoadCertificate(certificate.Export(X509ContentType.Cert));
}
