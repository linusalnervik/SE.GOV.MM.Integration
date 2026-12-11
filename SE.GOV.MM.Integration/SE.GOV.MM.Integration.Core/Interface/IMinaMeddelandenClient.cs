using SE.GOV.MM.Integration.Core.Model;
using System.Security.Cryptography.X509Certificates;

namespace SE.GOV.MM.Integration.Core.Interface;

/// <summary>
/// Low-level calls to the Mina meddelanden SOAP services. <see cref="IMessageService"/> builds on this;
/// use it directly when you need a different certificate per call, or replace it in tests.
/// </summary>
public interface IMinaMeddelandenClient
{
    /// <summary>Authority service: all registered senders.</summary>
    Task<IReadOnlyList<Sender>> GetSendersAsync(Uri authorityEndpoint, X509Certificate2 certificate, CancellationToken cancellationToken = default);

    /// <summary>Recipient v3 service (FaR): reachability for each recipient.</summary>
    Task<IReadOnlyList<ReachabilityStatus>> IsReachableAsync(Uri recipientEndpoint, string senderOrgNr, IReadOnlyCollection<string> recipientIds, X509Certificate2 certificate, CancellationToken cancellationToken = default);

    /// <summary>Service v3: delivers a sealed message to the recipient's mailbox operator.</summary>
    Task<DeliveryResult> DeliverSecureAsync(Uri serviceSupplierEndpoint, SealedDelivery sealedDelivery, X509Certificate2 certificate, CancellationToken cancellationToken = default);
}
