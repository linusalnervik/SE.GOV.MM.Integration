using SE.GOV.MM.Integration.Core.Interface;
using SE.GOV.MM.Integration.Core.Model;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace SE.GOV.MM.Integration.Infrastructure.Helper;

/// <inheritdoc cref="ISerializeHelper"/>
public sealed class SerializeHelper : ISerializeHelper
{
    public XmlDocument Serialize(SignedDelivery signedDelivery, string defaultNamespace = MessageNamespaces.V3) =>
        SerializeToDocument(signedDelivery, defaultNamespace);

    public XmlDocument Serialize(SealedDelivery sealedDelivery, string defaultNamespace = MessageNamespaces.V3) =>
        SerializeToDocument(sealedDelivery, defaultNamespace);

    public SignedDelivery DeserializeSignedDelivery(XmlDocument xmlDocument, string defaultNamespace = MessageNamespaces.V3) =>
        DeserializeFromDocument<SignedDelivery>(xmlDocument, defaultNamespace);

    public SealedDelivery DeserializeSealedDelivery(XmlDocument xmlDocument, string defaultNamespace = MessageNamespaces.V3) =>
        DeserializeFromDocument<SealedDelivery>(xmlDocument, defaultNamespace);

    private static XmlDocument SerializeToDocument<T>(T value, string defaultNamespace) where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultNamespace);

        var namespaces = new XmlSerializerNamespaces();
        namespaces.Add(string.Empty, defaultNamespace);

        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { OmitXmlDeclaration = true, Encoding = new UTF8Encoding(false) }))
        {
            new XmlSerializer(typeof(T), defaultNamespace).Serialize(writer, value, namespaces);
        }

        stream.Position = 0;
        var document = new XmlDocument { PreserveWhitespace = false };
        document.Load(stream);
        return document;
    }

    private static T DeserializeFromDocument<T>(XmlDocument xmlDocument, string defaultNamespace) where T : class
    {
        ArgumentNullException.ThrowIfNull(xmlDocument);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultNamespace);

        using var reader = new XmlNodeReader(xmlDocument);
        return (T)new XmlSerializer(typeof(T), defaultNamespace).Deserialize(reader)!;
    }
}
