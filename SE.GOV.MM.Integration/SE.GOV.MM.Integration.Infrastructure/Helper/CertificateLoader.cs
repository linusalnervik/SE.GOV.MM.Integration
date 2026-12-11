using SE.GOV.MM.Integration.Core.Exceptions;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace SE.GOV.MM.Integration.Infrastructure.Helper;

/// <summary>
/// Loads a certificate with a private key, from a PKCS#12 file or the Personal (My) certificate store.
/// </summary>
public static class CertificateLoader
{
    // Certificates issued for Mina meddelanden (e.g. the ExpiTrust test certificates) repeat bag attributes,
    // which the default .NET limits reject. Everything else keeps the safe defaults.
    private static readonly Pkcs12LoaderLimits LoaderLimits = new(Pkcs12LoaderLimits.Defaults) { AllowDuplicateAttributes = true };

    /// <summary>Loads a .p12/.pfx file. Throws if the file has no private key.</summary>
    public static X509Certificate2 LoadFromFile(string path, string? password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!File.Exists(path))
        {
            throw new MinaMeddelandenException(MinaMeddelandenError.CertificateNotFound, $"Certificate file '{path}' was not found.");
        }

        var certificate = X509CertificateLoader.LoadPkcs12FromFile(path, password, X509KeyStorageFlags.DefaultKeySet, LoaderLimits);
        return EnsurePrivateKey(certificate);
    }

    /// <summary>Finds the first certificate whose subject name contains <paramref name="subjectName"/>.</summary>
    public static X509Certificate2 LoadFromStore(string subjectName, StoreLocation storeLocation = StoreLocation.LocalMachine)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subjectName);

        X509Certificate2Collection found;
        try
        {
            using var store = new X509Store(StoreName.My, storeLocation);
            store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
            // No validity check: test certificates are often issued by a CA the machine does not trust.
            found = store.Certificates.Find(X509FindType.FindBySubjectName, subjectName, validOnly: false);
        }
        catch (CryptographicException ex)
        {
            throw new MinaMeddelandenException(MinaMeddelandenError.CertificateNotFound,
                $"No certificate found with subject name '{subjectName}' in {storeLocation}\\My: the store could not be opened.", ex);
        }

        if (found.Count == 0)
        {
            throw new MinaMeddelandenException(MinaMeddelandenError.CertificateNotFound,
                $"No certificate found with subject name '{subjectName}' in {storeLocation}\\My.");
        }

        return EnsurePrivateKey(found[0]);
    }

    private static X509Certificate2 EnsurePrivateKey(X509Certificate2 certificate)
    {
        if (!certificate.HasPrivateKey)
        {
            var subject = certificate.Subject;
            certificate.Dispose();
            throw new MinaMeddelandenException(MinaMeddelandenError.CertificateMissingPrivateKey,
                $"Certificate '{subject}' has no private key.");
        }

        return certificate;
    }
}
