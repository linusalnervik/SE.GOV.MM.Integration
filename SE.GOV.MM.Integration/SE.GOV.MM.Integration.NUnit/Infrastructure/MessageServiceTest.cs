using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using SE.GOV.MM.Integration.Core.Exceptions;
using SE.GOV.MM.Integration.Core.Interface;
using SE.GOV.MM.Integration.Core.Model;
using SE.GOV.MM.Integration.Infrastructure.Configuration;
using SE.GOV.MM.Integration.Infrastructure.Handler;
using SE.GOV.MM.Integration.Infrastructure.Helper;
using SE.GOV.MM.Integration.Infrastructure.Services;
using System.Security.Cryptography.X509Certificates;
using System.Xml;

namespace SE.GOV.MM.Integration.NUnit.Infrastructure;

/// <summary>
/// MessageService against a fake <see cref="IMinaMeddelandenClient"/>, so the whole flow, including a
/// successful delivery, is tested without the real services.
/// </summary>
[TestFixture]
public class MessageServiceTest
{
    private static readonly Uri Authority = new("https://authority.test/Authority");
    private static readonly Uri Recipient = new("https://recipient.test/Recipient/v3");
    private const string SupplierAddress = "https://supplier.test/Service/v3";

    private X509Certificate2 certificate = null!;
    private FakeClient client = null!;
    private MessageService service = null!;
    private SignedDelivery delivery = null!;

    private string SenderId => delivery.Delivery.Header.Sender.Id;
    private string RecipientId => delivery.Delivery.Header.Recipient;

    [SetUp]
    public void Setup()
    {
        certificate = TestData.CreateSelfSignedCertificate();
        delivery = TestData.LoadUnsignedDelivery();
        client = new FakeClient
        {
            Senders = [new Sender { Id = "000000000000", Name = "Other" }, new Sender { Id = TestData.LoadUnsignedDelivery().Delivery.Header.Sender.Id, Name = "Sender" }],
            Reachability = [Reachable()],
        };
        service = CreateService(client, certificate);
    }

    [TearDown]
    public void TearDown() => certificate.Dispose();

    private static MessageService CreateService(IMinaMeddelandenClient client, X509Certificate2 certificate, MinaMeddelandenOptions? options = null) =>
        new(client, new SigningHandler(), new SerializeHelper(), new FixedCertificateProvider(certificate),
            Options.Create(options ?? new MinaMeddelandenOptions { AuthorityEndpoint = Authority, RecipientEndpoint = Recipient }),
            new FixedTimeProvider(new DateTimeOffset(2026, 12, 11, 14, 30, 0, TimeSpan.FromHours(1))),
            NullLogger<MessageService>.Instance);

    private static ReachabilityStatus Reachable() => new()
    {
        SenderAccepted = true,
        AccountStatus = new AccountStatus { ServiceSupplier = new ServiceSupplier { Id = "1", Name = "Supplier", ServiceAdress = SupplierAddress } },
    };

    // DistributeSecureAsync(SignedDelivery)

    [Test]
    public async Task DistributeSecure_HappyPath_LooksUpSenderAndRecipientThenDeliversToSupplier()
    {
        var result = await service.DistributeSecureAsync(delivery);

        Assert.That(result, Is.SameAs(client.DeliveryResult));
        Assert.That(client.GetSendersEndpoint, Is.EqualTo(Authority));
        Assert.That(client.IsReachableCall, Is.EqualTo((Recipient, SenderId, RecipientId)));
        Assert.That(client.DeliveredTo, Is.EqualTo(new Uri(SupplierAddress)));
        Assert.That(client.UsedCertificate, Is.SameAs(certificate));
    }

    [Test]
    public async Task DistributeSecure_UnsignedDelivery_IsSignedBySenderAndSealed()
    {
        await service.DistributeSecureAsync(delivery);

        var sealedXml = new SerializeHelper().Serialize(client.Delivered!);
        var signedXml = new SerializeHelper().Serialize(client.Delivered!.SignedDelivery);
        var signing = new SigningHandler();
        Assert.That(signing.IsValidSignature(signedXml), Is.True, "sender signature over SignedDelivery");
        Assert.That(sealedXml.GetElementsByTagName("Signature", "http://www.w3.org/2000/09/xmldsig#").Count, Is.EqualTo(2));
        Assert.That(client.Delivered.Seal.SignaturesOK, Is.True);
        Assert.That(client.Delivered.Seal.ReceivedTime, Is.EqualTo(new DateTime(2026, 12, 11)), "xs:date, time is dropped");
    }

    [Test]
    public async Task DistributeSecure_AlreadySignedDelivery_KeepsSendersSignature()
    {
        var signed = new SerializeHelper().DeserializeSignedDelivery(TestData.LoadXml("SignedDeliveryWithSignature.xml"));
        client.Senders = [new Sender { Id = signed.Delivery.Header.Sender.Id }];

        await service.DistributeSecureAsync(signed);

        var signedXml = new SerializeHelper().Serialize(client.Delivered!.SignedDelivery);
        Assert.That(signedXml.GetElementsByTagName("X509SubjectName")[0]!.InnerText, Does.Contain("Kommun A"));
        Assert.That(new SigningHandler().IsValidSignature(signedXml), Is.True);
    }

    [Test]
    public async Task DistributeSecure_MissingAuthorityEndpoint_ThrowsInvalidConfiguration()
    {
        var unconfigured = CreateService(client, certificate, new MinaMeddelandenOptions { RecipientEndpoint = Recipient });

        var ex = await Assert.ThrowsAsync<MinaMeddelandenException>(() => unconfigured.DistributeSecureAsync(delivery));

        Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.InvalidConfiguration));
    }

    [Test]
    public async Task DistributeSecure_DeliveryWithoutHeader_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => service.DistributeSecureAsync(new SignedDelivery { Delivery = new SecureDelivery() }));
    }

    [Test]
    public async Task DistributeSecure_Cancelled_ThrowsOperationCanceled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.CatchAsync<OperationCanceledException>(() => service.DistributeSecureAsync(delivery, cts.Token));
    }

    // DistributeSecureAsync(SignedDelivery, senders, reachability)

    [Test]
    public async Task DistributeSecure_Prevalidated_SenderNotRegistered_Throws()
    {
        var ex = await Assert.ThrowsAsync<MinaMeddelandenException>(() => service.DistributeSecureAsync(delivery, [new Sender { Id = "000000000000" }], Reachable()));

        Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.SenderNotRegistered));
        Assert.That(client.Delivered, Is.Null);
    }

    [Test]
    public async Task DistributeSecure_Prevalidated_NoReachability_ThrowsRecipientNotReachable()
    {
        var ex = await Assert.ThrowsAsync<MinaMeddelandenException>(() => service.DistributeSecureAsync(delivery, client.Senders, null));

        Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.RecipientNotReachable));
    }

    [Test]
    public async Task DistributeSecure_Prevalidated_SenderNotAccepted_Throws()
    {
        var status = Reachable();
        status.SenderAccepted = false;

        var ex = await Assert.ThrowsAsync<MinaMeddelandenException>(() => service.DistributeSecureAsync(delivery, client.Senders, status));

        Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.SenderNotAccepted));
    }

    [TestCase(false, null)]
    [TestCase(true, null)]
    [TestCase(true, "")]
    public async Task DistributeSecure_Prevalidated_NoMailbox_ThrowsRecipientHasNoMailbox(bool hasSupplier, string? address)
    {
        var status = new ReachabilityStatus
        {
            SenderAccepted = true,
            AccountStatus = new AccountStatus { ServiceSupplier = hasSupplier ? new ServiceSupplier { ServiceAdress = address } : null },
        };

        var ex = await Assert.ThrowsAsync<MinaMeddelandenException>(() => service.DistributeSecureAsync(delivery, client.Senders, status));

        Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.RecipientHasNoMailbox));
    }

    [Test]
    public async Task DistributeSecure_Prevalidated_CertificateWithoutPrivateKey_ThrowsBeforeSending()
    {
        using var publicOnly = TestData.PublicOnly(certificate);
        var withoutKey = CreateService(client, publicOnly);

        var ex = await Assert.ThrowsAsync<MinaMeddelandenException>(() => withoutKey.DistributeSecureAsync(delivery, client.Senders, Reachable()));

        Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.CertificateMissingPrivateKey));
        Assert.That(client.Delivered, Is.Null);
    }

    [Test]
    public async Task DistributeSecure_TransportError_IsPassedThrough()
    {
        client.DeliverException = new System.ServiceModel.EndpointNotFoundException("down");

        await Assert.ThrowsAsync<System.ServiceModel.EndpointNotFoundException>(() => service.DistributeSecureAsync(delivery, client.Senders, Reachable()));
    }

    // GetSendersAsync / IsUserReachableAsync / IsValidSignature

    [Test]
    public async Task GetSenders_ReturnsClientResult()
    {
        var senders = await service.GetSendersAsync();

        Assert.That(senders, Is.EqualTo(client.Senders));
    }

    [Test]
    public async Task IsUserReachable_ReturnsFirstStatus()
    {
        var status = await service.IsUserReachableAsync(RecipientId, SenderId);

        Assert.That(status, Is.SameAs(client.Reachability[0]));
    }

    [Test]
    public async Task IsUserReachable_NoStatus_ReturnsNull()
    {
        client.Reachability = [];

        Assert.That(await service.IsUserReachableAsync(RecipientId, SenderId), Is.Null);
    }

    [Test]
    public async Task IsUserReachable_MissingRecipientEndpoint_ThrowsInvalidConfiguration()
    {
        var unconfigured = CreateService(client, certificate, new MinaMeddelandenOptions { AuthorityEndpoint = Authority });

        var ex = await Assert.ThrowsAsync<MinaMeddelandenException>(() => unconfigured.IsUserReachableAsync(RecipientId, SenderId));

        Assert.That(ex!.Error, Is.EqualTo(MinaMeddelandenError.InvalidConfiguration));
    }

    [Test]
    public void IsValidSignature_DelegatesToSigningHandler()
    {
        Assert.That(service.IsValidSignature(TestData.LoadXml("SignedDeliveryWithSignature.xml")), Is.True);
        Assert.That(service.IsValidSignature(TestData.LoadXml("SignedDeliveryWithoutSignature.xml")), Is.False);
    }

    [Test]
    public void Create_WithoutContainer_ReturnsWorkingService()
    {
        var created = MessageService.Create(new MinaMeddelandenOptions());

        Assert.That(created.IsValidSignature(TestData.LoadXml("SignedDeliveryWithSignature.xml")), Is.True);
    }

    private sealed class FakeClient : IMinaMeddelandenClient
    {
        public IReadOnlyList<Sender> Senders { get; set; } = [];
        public IReadOnlyList<ReachabilityStatus> Reachability { get; set; } = [];
        public DeliveryResult DeliveryResult { get; } = new();
        public Exception? DeliverException { get; set; }

        public Uri? GetSendersEndpoint { get; private set; }
        public (Uri, string, string)? IsReachableCall { get; private set; }
        public Uri? DeliveredTo { get; private set; }
        public SealedDelivery? Delivered { get; private set; }
        public X509Certificate2? UsedCertificate { get; private set; }

        public Task<IReadOnlyList<Sender>> GetSendersAsync(Uri authorityEndpoint, X509Certificate2 certificate, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GetSendersEndpoint = authorityEndpoint;
            return Task.FromResult(Senders);
        }

        public Task<IReadOnlyList<ReachabilityStatus>> IsReachableAsync(Uri recipientEndpoint, string senderOrgNr, IReadOnlyCollection<string> recipientIds, X509Certificate2 certificate, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IsReachableCall = (recipientEndpoint, senderOrgNr, recipientIds.Single());
            return Task.FromResult(Reachability);
        }

        public Task<DeliveryResult> DeliverSecureAsync(Uri serviceSupplierEndpoint, SealedDelivery sealedDelivery, X509Certificate2 certificate, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DeliverException is not null)
            {
                return Task.FromException<DeliveryResult>(DeliverException);
            }

            DeliveredTo = serviceSupplierEndpoint;
            Delivered = sealedDelivery;
            UsedCertificate = certificate;
            return Task.FromResult(DeliveryResult);
        }
    }

    private sealed class FixedCertificateProvider(X509Certificate2 certificate) : ISigningCertificateProvider
    {
        public X509Certificate2 GetCertificate() => certificate;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.CreateCustomTimeZone("Test", now.Offset, "Test", "Test");
    }
}
