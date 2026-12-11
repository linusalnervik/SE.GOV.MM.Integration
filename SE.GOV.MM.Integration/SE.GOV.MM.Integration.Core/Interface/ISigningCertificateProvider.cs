using System.Security.Cryptography.X509Certificates;

namespace SE.GOV.MM.Integration.Core.Interface;

/// <summary>
/// Supplies the certificate used both to sign messages and as client certificate (mutual TLS)
/// against Mina meddelanden. The default implementation reads it from configuration; register your
/// own implementation to load it from somewhere else, such as Azure Key Vault.
/// </summary>
public interface ISigningCertificateProvider
{
    X509Certificate2 GetCertificate();
}
