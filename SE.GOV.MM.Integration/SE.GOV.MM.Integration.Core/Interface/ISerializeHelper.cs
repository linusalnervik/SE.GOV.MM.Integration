using SE.GOV.MM.Integration.Core.Model;
using System.Xml;

namespace SE.GOV.MM.Integration.Core.Interface;

/// <summary>
/// Converts deliveries to and from XML. The default namespace is <see cref="MessageNamespaces.V3"/>.
/// </summary>
public interface ISerializeHelper
{
    XmlDocument Serialize(SignedDelivery signedDelivery, string defaultNamespace = MessageNamespaces.V3);
    XmlDocument Serialize(SealedDelivery sealedDelivery, string defaultNamespace = MessageNamespaces.V3);
    SignedDelivery DeserializeSignedDelivery(XmlDocument xmlDocument, string defaultNamespace = MessageNamespaces.V3);
    SealedDelivery DeserializeSealedDelivery(XmlDocument xmlDocument, string defaultNamespace = MessageNamespaces.V3);
}
