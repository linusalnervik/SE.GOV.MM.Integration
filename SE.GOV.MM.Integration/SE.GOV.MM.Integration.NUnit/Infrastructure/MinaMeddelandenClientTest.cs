using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using SE.GOV.MM.Integration.Core.Model;
using SE.GOV.MM.Integration.Infrastructure.Configuration;
using SE.GOV.MM.Integration.Infrastructure.Handler;
using System.ServiceModel;

namespace SE.GOV.MM.Integration.NUnit.Infrastructure;

/// <summary>
/// The WCF client against an endpoint that refuses connections: the call is made, the error reaches
/// the caller unchanged and the channel is cleaned up.
/// </summary>
[TestFixture]
public class MinaMeddelandenClientTest
{
    private readonly MinaMeddelandenClient client = new(
        Options.Create(new MinaMeddelandenOptions { Timeout = TimeSpan.FromSeconds(10) }),
        NullLogger<MinaMeddelandenClient>.Instance);

    [Test]
    public async Task GetSenders_EndpointUnreachable_ThrowsCommunicationException()
    {
        using var certificate = TestData.CreateSelfSignedCertificate();

        await Assert.CatchAsync<CommunicationException>(() => client.GetSendersAsync(TestData.UnreachableEndpoint, certificate));
    }

    [Test]
    public async Task IsReachable_EndpointUnreachable_ThrowsCommunicationException()
    {
        using var certificate = TestData.CreateSelfSignedCertificate();

        await Assert.CatchAsync<CommunicationException>(() => client.IsReachableAsync(TestData.UnreachableEndpoint, "162021004748", ["197001011234"], certificate));
    }

    [Test]
    public async Task DeliverSecure_EndpointUnreachable_ThrowsCommunicationException()
    {
        using var certificate = TestData.CreateSelfSignedCertificate();

        await Assert.CatchAsync<CommunicationException>(() => client.DeliverSecureAsync(TestData.UnreachableEndpoint, new SealedDelivery(), certificate));
    }

    [Test]
    public async Task Call_AlreadyCancelled_ThrowsOperationCanceled()
    {
        using var certificate = TestData.CreateSelfSignedCertificate();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.CatchAsync<OperationCanceledException>(() => client.GetSendersAsync(TestData.UnreachableEndpoint, certificate, cts.Token));
    }
}
