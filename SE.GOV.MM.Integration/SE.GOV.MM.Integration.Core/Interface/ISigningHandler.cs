using System.Security.Cryptography.X509Certificates;
using System.Xml;

namespace SE.GOV.MM.Integration.Core.Interface;

/// <summary>
/// Creates and checks XML signatures (enveloped, exclusive C14N, RSA-SHA256) on deliveries.
/// </summary>
public interface ISigningHandler
{
    /// <summary>True if the document contains an XML-DSig Signature element with an embedded certificate.</summary>
    bool IsMessageSigned(XmlDocument xmlDocument);

    /// <summary>
    /// True if the document has at least one signature and every signature is valid for the certificate
    /// embedded in that same signature. This proves the content is unchanged, not who signed it.
    /// </summary>
    bool IsValidSignature(XmlDocument xmlDocument);

    /// <summary>
    /// As <see cref="IsValidSignature(XmlDocument)"/>, and every signing certificate must also be one of
    /// <paramref name="trustedCertificates"/> (compared by thumbprint).
    /// </summary>
    bool IsValidSignature(XmlDocument xmlDocument, X509Certificate2Collection trustedCertificates);

    /// <summary>
    /// Signs the whole document and inserts the signature directly after the first element named
    /// <paramref name="tagName"/>. The certificate must have an RSA private key.
    /// </summary>
    void SignXmlDocument(XmlDocument xmlDocument, string tagName, X509Certificate2 certificate);
}
