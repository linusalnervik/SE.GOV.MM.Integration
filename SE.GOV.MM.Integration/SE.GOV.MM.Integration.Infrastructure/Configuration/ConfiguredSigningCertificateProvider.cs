using Microsoft.Extensions.Options;
using SE.GOV.MM.Integration.Core.Exceptions;
using SE.GOV.MM.Integration.Core.Interface;
using SE.GOV.MM.Integration.Infrastructure.Helper;
using System.Security.Cryptography.X509Certificates;

namespace SE.GOV.MM.Integration.Infrastructure.Configuration;

/// <summary>
/// Loads the certificate described by <see cref="MinaMeddelandenOptions.Certificate"/> once and reuses it.
/// </summary>
public sealed class ConfiguredSigningCertificateProvider(IOptions<MinaMeddelandenOptions> options) : ISigningCertificateProvider, IDisposable
{
    private readonly Lazy<X509Certificate2> certificate = new(() => Load(options.Value.Certificate), LazyThreadSafetyMode.ExecutionAndPublication);

    public X509Certificate2 GetCertificate() => certificate.Value;

    private static X509Certificate2 Load(SigningCertificateOptions settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.Path))
        {
            return CertificateLoader.LoadFromFile(settings.Path, settings.Password);
        }

        if (!string.IsNullOrWhiteSpace(settings.StoreSubjectName))
        {
            return CertificateLoader.LoadFromStore(settings.StoreSubjectName, settings.StoreLocation);
        }

        throw new MinaMeddelandenException(MinaMeddelandenError.InvalidConfiguration,
            "No certificate configured. Set MinaMeddelanden:Certificate:Path (and Password) or MinaMeddelanden:Certificate:StoreSubjectName, or register your own ISigningCertificateProvider.");
    }

    public void Dispose()
    {
        if (certificate.IsValueCreated)
        {
            certificate.Value.Dispose();
        }
    }
}
