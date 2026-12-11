using SE.GOV.MM.Integration.Core.Exceptions;
using SE.GOV.MM.Integration.Core.Interface;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Xml;

namespace SE.GOV.MM.Integration.Infrastructure.Handler;

/// <inheritdoc cref="ISigningHandler"/>
public sealed class SigningHandler : ISigningHandler
{
    public void SignXmlDocument(XmlDocument xmlDocument, string tagName, X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(xmlDocument);
        ArgumentException.ThrowIfNullOrWhiteSpace(tagName);
        ArgumentNullException.ThrowIfNull(certificate);

        using var key = certificate.GetRSAPrivateKey()
            ?? throw new MinaMeddelandenException(MinaMeddelandenError.CertificateMissingPrivateKey,
                $"Certificate '{certificate.Subject}' has no RSA private key and cannot sign.");

        var anchor = xmlDocument.DocumentElement?.GetElementsByTagName(tagName).Item(0)
            ?? throw new ArgumentException($"The document has no '{tagName}' element to place the signature after.", nameof(tagName));

        xmlDocument.Normalize();

        var signedXml = new SignedXml(xmlDocument) { SigningKey = key };

        var reference = new Reference(string.Empty);
        reference.AddTransform(new XmlDsigEnvelopedSignatureTransform());
        signedXml.AddReference(reference);
        signedXml.SignedInfo!.CanonicalizationMethod = SignedXml.XmlDsigExcC14NTransformUrl;

        var keyInfoData = new KeyInfoX509Data();
        keyInfoData.AddSubjectName(certificate.SubjectName.Name);
        keyInfoData.AddCertificate(certificate);
        signedXml.KeyInfo = new KeyInfo();
        signedXml.KeyInfo.AddClause(keyInfoData);

        signedXml.ComputeSignature();

        anchor.ParentNode!.InsertAfter(xmlDocument.ImportNode(signedXml.GetXml(), deep: true), anchor);
    }

    public bool IsValidSignature(XmlDocument xmlDocument) => ValidateSignatures(xmlDocument, trustedCertificates: null);

    public bool IsValidSignature(XmlDocument xmlDocument, X509Certificate2Collection trustedCertificates)
    {
        ArgumentNullException.ThrowIfNull(trustedCertificates);
        return ValidateSignatures(xmlDocument, trustedCertificates);
    }

    public bool IsMessageSigned(XmlDocument xmlDocument)
    {
        ArgumentNullException.ThrowIfNull(xmlDocument);
        return GetSignatures(xmlDocument).Any(signature => GetEmbeddedCertificateElement(signature) is not null);
    }

    private static bool ValidateSignatures(XmlDocument xmlDocument, X509Certificate2Collection? trustedCertificates)
    {
        ArgumentNullException.ThrowIfNull(xmlDocument);

        var signatures = GetSignatures(xmlDocument);
        if (signatures.Count == 0)
        {
            return false;
        }

        foreach (var signature in signatures)
        {
            // Each signature is checked against the certificate in its own KeyInfo.
            var certificateElement = GetEmbeddedCertificateElement(signature);
            if (certificateElement is null)
            {
                return false;
            }

            using var certificate = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(certificateElement.InnerText));

            if (trustedCertificates is not null
                && trustedCertificates.Find(X509FindType.FindByThumbprint, certificate.Thumbprint, validOnly: false).Count == 0)
            {
                return false;
            }

            // A signature references the whole document it was made in (URI=""). A signature that is not
            // directly under the root (the sender's signature inside a SealedDelivery) was made in the
            // SignedDelivery document, so it is checked against that element on its own.
            var context = signature.ParentNode == xmlDocument.DocumentElement
                ? xmlDocument
                : ExtractAsDocument((XmlElement)signature.ParentNode!);
            var contextSignature = ReferenceEquals(context, xmlDocument)
                ? signature
                : GetSignatures(context).First(s => s.ParentNode == context.DocumentElement);

            var signedXml = new SignedXml(context);
            signedXml.LoadXml(contextSignature);
            if (!signedXml.CheckSignature(certificate, verifySignatureOnly: true))
            {
                return false;
            }
        }

        return true;
    }

    private static XmlDocument ExtractAsDocument(XmlElement element)
    {
        var document = new XmlDocument { PreserveWhitespace = element.OwnerDocument.PreserveWhitespace };
        var root = (XmlElement)document.ImportNode(element, deep: true);
        document.AppendChild(root);

        // Carry over namespace declarations the element inherited from its ancestors.
        for (var ancestor = element.ParentNode as XmlElement; ancestor is not null; ancestor = ancestor.ParentNode as XmlElement)
        {
            foreach (XmlAttribute attribute in ancestor.Attributes)
            {
                var isNamespaceDeclaration = attribute.Prefix == "xmlns" || (attribute.Prefix.Length == 0 && attribute.LocalName == "xmlns");
                if (isNamespaceDeclaration && !root.HasAttribute(attribute.Name))
                {
                    root.SetAttribute(attribute.Name, "http://www.w3.org/2000/xmlns/", attribute.Value);
                }
            }
        }

        return document;
    }

    private static List<XmlElement> GetSignatures(XmlDocument xmlDocument) =>
        xmlDocument.GetElementsByTagName("Signature", SignedXml.XmlDsigNamespaceUrl).OfType<XmlElement>().ToList();

    private static XmlElement? GetEmbeddedCertificateElement(XmlElement signature) =>
        signature.GetElementsByTagName("X509Certificate", SignedXml.XmlDsigNamespaceUrl).OfType<XmlElement>().FirstOrDefault();
}
