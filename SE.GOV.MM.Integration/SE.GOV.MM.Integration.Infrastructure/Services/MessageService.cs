using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SE.GOV.MM.Integration.Core.Exceptions;
using SE.GOV.MM.Integration.Core.Interface;
using SE.GOV.MM.Integration.Core.Model;
using SE.GOV.MM.Integration.Infrastructure.Configuration;
using SE.GOV.MM.Integration.Infrastructure.Handler;
using SE.GOV.MM.Integration.Infrastructure.Helper;
using System.Xml;

namespace SE.GOV.MM.Integration.Infrastructure.Services;

/// <inheritdoc cref="IMessageService"/>
public sealed partial class MessageService(
    IMinaMeddelandenClient client,
    ISigningHandler signingHandler,
    ISerializeHelper serializeHelper,
    ISigningCertificateProvider certificateProvider,
    IOptions<MinaMeddelandenOptions> options,
    TimeProvider timeProvider,
    ILogger<MessageService> logger) : IMessageService
{
    /// <summary>
    /// Creates a service without a DI container, for console apps and scripts.
    /// In applications, prefer <c>services.AddMinaMeddelanden(...)</c> and inject <see cref="IMessageService"/>.
    /// </summary>
    public static MessageService Create(MinaMeddelandenOptions options, ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        loggerFactory ??= NullLoggerFactory.Instance;
        var wrapped = Options.Create(options);
        return new MessageService(
            new MinaMeddelandenClient(wrapped, loggerFactory.CreateLogger<MinaMeddelandenClient>()),
            new SigningHandler(),
            new SerializeHelper(),
            new ConfiguredSigningCertificateProvider(wrapped),
            wrapped,
            TimeProvider.System,
            loggerFactory.CreateLogger<MessageService>());
    }

    public async Task<DeliveryResult> DistributeSecureAsync(SignedDelivery signedDelivery, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(signedDelivery);
        var header = GetHeader(signedDelivery);

        var senders = await GetSendersAsync(cancellationToken).ConfigureAwait(false);
        var reachability = await IsUserReachableAsync(header.Recipient, header.Sender.Id, cancellationToken).ConfigureAwait(false);

        return await DistributeSecureAsync(signedDelivery, senders, reachability, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DeliveryResult> DistributeSecureAsync(SignedDelivery signedDelivery, IReadOnlyCollection<Sender> senders, ReachabilityStatus? reachability, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(signedDelivery);
        ArgumentNullException.ThrowIfNull(senders);
        var header = GetHeader(signedDelivery);

        // Validate everything before any signing work is done.
        if (!senders.Any(sender => sender.Id == header.Sender.Id))
        {
            throw Fail(MinaMeddelandenError.SenderNotRegistered, $"Sender '{header.Sender.Id}' is not a registered sender.");
        }

        if (reachability is null)
        {
            throw Fail(MinaMeddelandenError.RecipientNotReachable, $"Recipient '{header.Recipient}' is not reachable.");
        }

        if (!reachability.SenderAccepted)
        {
            throw Fail(MinaMeddelandenError.SenderNotAccepted, $"Recipient '{header.Recipient}' does not accept messages from sender '{header.Sender.Id}'.");
        }

        var serviceAddress = reachability.AccountStatus?.ServiceSupplier?.ServiceAdress;
        if (string.IsNullOrWhiteSpace(serviceAddress))
        {
            throw Fail(MinaMeddelandenError.RecipientHasNoMailbox, $"Recipient '{header.Recipient}' has no mailbox in FaR.");
        }

        var certificate = certificateProvider.GetCertificate();
        var sealedDelivery = SignAndSeal(signedDelivery, certificate);

        LogDelivering(header.Recipient, header.Sender.Id, serviceAddress);
        return await client.DeliverSecureAsync(new Uri(serviceAddress), sealedDelivery, certificate, cancellationToken).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<Sender>> GetSendersAsync(CancellationToken cancellationToken = default) =>
        client.GetSendersAsync(RequireEndpoint(options.Value.AuthorityEndpoint, nameof(MinaMeddelandenOptions.AuthorityEndpoint)),
            certificateProvider.GetCertificate(), cancellationToken);

    public async Task<ReachabilityStatus?> IsUserReachableAsync(string recipientId, string senderOrgNr, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientId);
        ArgumentException.ThrowIfNullOrWhiteSpace(senderOrgNr);

        var statuses = await client.IsReachableAsync(
            RequireEndpoint(options.Value.RecipientEndpoint, nameof(MinaMeddelandenOptions.RecipientEndpoint)),
            senderOrgNr, [recipientId], certificateProvider.GetCertificate(), cancellationToken).ConfigureAwait(false);

        return statuses.FirstOrDefault();
    }

    public bool IsValidSignature(XmlDocument xmlDocument) => signingHandler.IsValidSignature(xmlDocument);

    private SealedDelivery SignAndSeal(SignedDelivery signedDelivery, System.Security.Cryptography.X509Certificates.X509Certificate2 certificate)
    {
        // Sign as the sender unless the sender already signed the delivery.
        var signedXml = serializeHelper.Serialize(signedDelivery);
        if (!signingHandler.IsMessageSigned(signedXml))
        {
            signingHandler.SignXmlDocument(signedXml, TagNames.Delivery, certificate);
            signedDelivery = serializeHelper.DeserializeSignedDelivery(signedXml);
        }

        var sealedDelivery = new SealedDelivery
        {
            SignedDelivery = signedDelivery,
            Seal = new Seal { ReceivedTime = timeProvider.GetLocalNow().DateTime, SignaturesOK = true },
        };

        var sealedXml = serializeHelper.Serialize(sealedDelivery);
        signingHandler.SignXmlDocument(sealedXml, TagNames.Seal, certificate);
        return serializeHelper.DeserializeSealedDelivery(sealedXml);
    }

    private static SecureDeliveryHeader GetHeader(SignedDelivery signedDelivery) =>
        signedDelivery.Delivery?.Header is { Sender: not null } header
            ? header
            : throw new ArgumentException("The delivery has no header or sender.", nameof(signedDelivery));

    private static Uri RequireEndpoint(Uri? endpoint, string name) =>
        endpoint ?? throw new MinaMeddelandenException(MinaMeddelandenError.InvalidConfiguration, $"MinaMeddelanden:{name} is not configured.");

    private MinaMeddelandenException Fail(MinaMeddelandenError error, string message)
    {
        LogRejected(error, message);
        return new MinaMeddelandenException(error, message);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Delivering message to {Recipient} from {Sender} via {ServiceAddress}")]
    private partial void LogDelivering(string recipient, string sender, string serviceAddress);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Delivery rejected ({Error}): {Reason}")]
    private partial void LogRejected(MinaMeddelandenError error, string reason);
}
