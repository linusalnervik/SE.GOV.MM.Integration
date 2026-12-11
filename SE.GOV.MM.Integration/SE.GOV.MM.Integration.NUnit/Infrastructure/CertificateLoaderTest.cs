using Microsoft.Extensions.Options;
using NUnit.Framework;
using SE.GOV.MM.Integration.Core.Exceptions;
using SE.GOV.MM.Integration.Infrastructure.Configuration;
using SE.GOV.MM.Integration.Infrastructure.Helper;
using System.Security.Cryptography;

namespace SE.GOV.MM.Integration.NUnit.Infrastructure;

[TestFixture]
public class CertificateLoaderTest
{
    [Test]
    public void LoadFromFile_ValidFileAndPassword_ReturnsCertificateWithPrivateKey()
    {
        var path = TestData.CreateCertificateFile("pw");
        try
        {
            using var certificate = CertificateLoader.LoadFromFile(path, "pw");

            Assert.That(certificate.HasPrivateKey, Is.True);
            Assert.That(certificate.Subject, Does.Contain("CN=Test Sender"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void LoadFromFile_BundledKommunACertificate_StillLoads()
    {
        using var certificate = CertificateLoader.LoadFromFile(TestData.CertificatePath, TestData.CertificatePassword);

        Assert.That(certificate.Subject, Does.Contain("CN=Kommun A"));
    }

    [Test]
    public void LoadFromFile_WrongPassword_ThrowsCryptographicException()
    {
        var path = TestData.CreateCertificateFile("pw");
        try
        {
            Assert.Catch<CryptographicException>(() => CertificateLoader.LoadFromFile(path, "wrong"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void LoadFromFile_MissingFile_ThrowsCertificateNotFound()
    {
        var ex = Assert.Throws<MinaMeddelandenException>(() => CertificateLoader.LoadFromFile(TestData.FilePath("Certificates", "missing.p12"), "pw"));

        Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.CertificateNotFound));
    }

    [Test]
    public void LoadFromFile_NoPrivateKey_ThrowsCertificateMissingPrivateKey()
    {
        var path = TestData.CreateCertificateFile("pw", includePrivateKey: false);
        try
        {
            var ex = Assert.Throws<MinaMeddelandenException>(() => CertificateLoader.LoadFromFile(path, "pw"));

            Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.CertificateMissingPrivateKey));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void LoadFromStore_UnknownSubject_ThrowsCertificateNotFound()
    {
        var ex = Assert.Throws<MinaMeddelandenException>(() => CertificateLoader.LoadFromStore("SE.GOV.MM.Integration test " + Guid.NewGuid()));

        Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.CertificateNotFound));
    }

    [Test]
    public void ConfiguredProvider_FromFile_LoadsOnceAndReuses()
    {
        var path = TestData.CreateCertificateFile("pw");
        try
        {
            using var provider = new ConfiguredSigningCertificateProvider(Options.Create(new MinaMeddelandenOptions
            {
                Certificate = new SigningCertificateOptions { Path = path, Password = "pw" },
            }));

            Assert.That(provider.GetCertificate(), Is.SameAs(provider.GetCertificate()));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void ConfiguredProvider_NothingConfigured_ThrowsInvalidConfiguration()
    {
        using var provider = new ConfiguredSigningCertificateProvider(Options.Create(new MinaMeddelandenOptions()));

        var ex = Assert.Throws<MinaMeddelandenException>(() => provider.GetCertificate());

        Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.InvalidConfiguration));
    }
}
