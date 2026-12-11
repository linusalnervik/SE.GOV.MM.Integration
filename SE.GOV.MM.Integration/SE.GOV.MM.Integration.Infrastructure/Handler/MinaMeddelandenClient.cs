using Authority;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Recipient;
using SE.GOV.MM.Integration.Core.Interface;
using SE.GOV.MM.Integration.Core.Model;
using SE.GOV.MM.Integration.Infrastructure.Configuration;
using Service;
using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using System.ServiceModel;

namespace SE.GOV.MM.Integration.Infrastructure.Handler;

/// <summary>
/// WCF implementation of <see cref="IMinaMeddelandenClient"/>: basic HTTP binding over TLS with a client certificate.
/// Every call opens its own channel and closes it (or aborts it on failure).
/// </summary>
public sealed partial class MinaMeddelandenClient(IOptions<MinaMeddelandenOptions> options, ILogger<MinaMeddelandenClient> logger) : IMinaMeddelandenClient
{
    public Task<IReadOnlyList<Sender>> GetSendersAsync(Uri authorityEndpoint, X509Certificate2 certificate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authorityEndpoint);
        ArgumentNullException.ThrowIfNull(certificate);

        var client = new AuthorityPortClient(CreateBinding(), new EndpointAddress(authorityEndpoint));
        return CallAsync(client, certificate, authorityEndpoint, "getSenders", async c =>
            (IReadOnlyList<Sender>)((await c.getSendersAsync().ConfigureAwait(false)).@return ?? []), cancellationToken);
    }

    public Task<IReadOnlyList<ReachabilityStatus>> IsReachableAsync(Uri recipientEndpoint, string senderOrgNr, IReadOnlyCollection<string> recipientIds, X509Certificate2 certificate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipientEndpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(senderOrgNr);
        ArgumentNullException.ThrowIfNull(recipientIds);
        ArgumentNullException.ThrowIfNull(certificate);

        var client = new RecipientPortv3Client(CreateBinding(), new EndpointAddress(recipientEndpoint));
        return CallAsync(client, certificate, recipientEndpoint, "isReachable", async c =>
            (IReadOnlyList<ReachabilityStatus>)((await c.isReachableAsync(senderOrgNr, [.. recipientIds]).ConfigureAwait(false)).@return ?? []), cancellationToken);
    }

    public Task<DeliveryResult> DeliverSecureAsync(Uri serviceSupplierEndpoint, SealedDelivery sealedDelivery, X509Certificate2 certificate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(serviceSupplierEndpoint);
        ArgumentNullException.ThrowIfNull(sealedDelivery);
        ArgumentNullException.ThrowIfNull(certificate);

        var client = new ServicePortv3Client(CreateBinding(), new EndpointAddress(serviceSupplierEndpoint));
        return CallAsync(client, certificate, serviceSupplierEndpoint, "deliverSecure", async c =>
            (await c.deliverSecureAsync(sealedDelivery).ConfigureAwait(false)).@return, cancellationToken);
    }

    private async Task<TResult> CallAsync<TClient, TResult>(TClient client, X509Certificate2 certificate, Uri endpoint, string operation,
        Func<TClient, Task<TResult>> call, CancellationToken cancellationToken)
        where TClient : ICommunicationObject
    {
        SetClientCertificate(client, certificate);
        var started = Stopwatch.GetTimestamp();
        try
        {
            // WCF calls cannot be cancelled; WaitAsync stops waiting and the channel is aborted below.
            var result = await call(client).WaitAsync(cancellationToken).ConfigureAwait(false);
            await Task.Factory.FromAsync(client.BeginClose, client.EndClose, null).ConfigureAwait(false);
            LogCallCompleted(operation, endpoint, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            return result;
        }
        catch (Exception ex)
        {
            client.Abort();
            LogCallFailed(ex, operation, endpoint);
            throw;
        }
    }

    private static void SetClientCertificate(ICommunicationObject client, X509Certificate2 certificate)
    {
        var credentials = client switch
        {
            AuthorityPortClient c => c.ClientCredentials,
            RecipientPortv3Client c => c.ClientCredentials,
            ServicePortv3Client c => c.ClientCredentials,
            _ => throw new NotSupportedException(client.GetType().Name),
        };
        credentials.ClientCertificate.Certificate = certificate;
    }

    private BasicHttpBinding CreateBinding()
    {
        var timeout = options.Value.Timeout;
        return new BasicHttpBinding(BasicHttpSecurityMode.Transport)
        {
            Name = "MinaMeddelanden",
            MaxBufferSize = int.MaxValue,
            MaxReceivedMessageSize = int.MaxValue,
            Security = { Transport = { ClientCredentialType = HttpClientCredentialType.Certificate } },
            OpenTimeout = timeout,
            SendTimeout = timeout,
            ReceiveTimeout = timeout,
            CloseTimeout = timeout,
        };
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Mina meddelanden {Operation} against {Endpoint} completed in {ElapsedMs} ms")]
    private partial void LogCallCompleted(string operation, Uri endpoint, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Error, Message = "Mina meddelanden {Operation} against {Endpoint} failed")]
    private partial void LogCallFailed(Exception exception, string operation, Uri endpoint);
}
