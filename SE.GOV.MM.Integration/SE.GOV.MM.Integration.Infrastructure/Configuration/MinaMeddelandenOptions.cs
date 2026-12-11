using System.Security.Cryptography.X509Certificates;

namespace SE.GOV.MM.Integration.Infrastructure.Configuration;

/// <summary>
/// Settings for Mina meddelanden, usually bound from the "MinaMeddelanden" configuration section.
/// </summary>
public sealed class MinaMeddelandenOptions
{
    public const string SectionName = "MinaMeddelanden";

    /// <summary>Authority service, e.g. https://notarealhost.skatteverket.se/webservice/acc1accao/Authority</summary>
    public Uri? AuthorityEndpoint { get; set; }

    /// <summary>Recipient v3 service (FaR), e.g. https://notarealhost.skatteverket.se/webservice/acc1accao/Recipient/v3</summary>
    public Uri? RecipientEndpoint { get; set; }

    /// <summary>Open, send, receive and close timeout for each SOAP call. Default 60 seconds.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Where the signing and client certificate is loaded from.</summary>
    public SigningCertificateOptions Certificate { get; set; } = new();
}

/// <summary>
/// Load the certificate either from a PKCS#12 file (<see cref="Path"/> + <see cref="Password"/>)
/// or from the certificate store (<see cref="StoreSubjectName"/>). Set one of them.
/// </summary>
public sealed class SigningCertificateOptions
{
    /// <summary>Path to a .p12/.pfx file.</summary>
    public string? Path { get; set; }

    /// <summary>Password for <see cref="Path"/>. Keep it in user secrets or a key vault, not in appsettings.json.</summary>
    public string? Password { get; set; }

    /// <summary>Subject name to look up in the Personal (My) store.</summary>
    public string? StoreSubjectName { get; set; }

    /// <summary>Store to search when <see cref="StoreSubjectName"/> is set. Default LocalMachine.</summary>
    public StoreLocation StoreLocation { get; set; } = StoreLocation.LocalMachine;
}
