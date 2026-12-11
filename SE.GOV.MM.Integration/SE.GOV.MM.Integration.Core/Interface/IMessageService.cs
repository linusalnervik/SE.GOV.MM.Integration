using SE.GOV.MM.Integration.Core.Model;
using System.Xml;

namespace SE.GOV.MM.Integration.Core.Interface;

/// <summary>
/// Sends secure messages through Mina meddelanden. Endpoints and certificate come from configuration
/// (MinaMeddelandenOptions) and <see cref="ISigningCertificateProvider"/>.
/// </summary>
public interface IMessageService
{
    /// <summary>
    /// Fetches registered senders and the recipient's reachability, then signs (if not already signed),
    /// seals and delivers the message to the recipient's mailbox operator.
    /// </summary>
    Task<DeliveryResult> DistributeSecureAsync(SignedDelivery signedDelivery, CancellationToken cancellationToken = default);

    /// <summary>
    /// As the other overload, with senders and reachability already fetched by the caller,
    /// for example a cached result of <see cref="GetSendersAsync"/>.
    /// </summary>
    Task<DeliveryResult> DistributeSecureAsync(SignedDelivery signedDelivery, IReadOnlyCollection<Sender> senders, ReachabilityStatus? reachability, CancellationToken cancellationToken = default);

    /// <summary>All registered senders, from the Authority service.</summary>
    Task<IReadOnlyList<Sender>> GetSendersAsync(CancellationToken cancellationToken = default);

    /// <summary>Reachability for one recipient in FaR, or null if FaR returns nothing for the recipient.</summary>
    Task<ReachabilityStatus?> IsUserReachableAsync(string recipientId, string senderOrgNr, CancellationToken cancellationToken = default);

    /// <summary>True if every signature in the document is valid. See <see cref="ISigningHandler.IsValidSignature(XmlDocument)"/>.</summary>
    bool IsValidSignature(XmlDocument xmlDocument);
}
