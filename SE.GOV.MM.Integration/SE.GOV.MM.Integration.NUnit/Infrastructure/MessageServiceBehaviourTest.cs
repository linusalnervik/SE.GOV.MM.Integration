using NUnit.Framework;
using SE.GOV.MM.Integration.Core.Model;
using SE.GOV.MM.Integration.Infrastructure;
using SE.GOV.MM.Integration.Infrastructure.Services;
using System;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.ServiceModel;
using System.Threading.Tasks;

namespace SE.GOV.MM.Integration.NUnit.Infrastructure
{
    /// <summary>
    /// Characterization tests for MessageService that run without the real Mina meddelanden services.
    /// Validation paths are tested directly; calls that need a service go to an endpoint that refuses
    /// the connection, which shows the request was attempted and that errors reach the caller.
    /// The tests against the real test environment stay in MessageServiceTest (marked Explicit).
    /// </summary>
    [TestFixture]
    public class MessageServiceBehaviourTest
    {
        private MessageService service = null!;
        private X509Certificate2 certificate = null!;
        private SignedDelivery signedDelivery = null!;

        [SetUp]
        public void Setup()
        {
            service = new MessageService(TestData.Logger);
            certificate = TestData.CreateSelfSignedCertificate();
            signedDelivery = new SerializeHelper().DeserializeXmlToSignedDeliveryV3(
                TestData.LoadXml("SignedDeliveryWithoutSignature.xml"), TestData.DefaultNamespace);
        }

        [TearDown]
        public void TearDown() => certificate.Dispose();

        private Sender[] SendersIncludingMessageSender() =>
            new[] { new Sender { Id = "000000000000", Name = "Other" }, new Sender { Id = signedDelivery.Delivery.Header.Sender.Id, Name = "Sender" } };

        private static ReachabilityStatus Reachable(string serviceAddress) => new ReachabilityStatus
        {
            SenderAccepted = true,
            AccountStatus = new AccountStatus { ServiceSupplier = new ServiceSupplier { Id = "1", Name = "Supplier", ServiceAdress = serviceAddress } }
        };

        [Test]
        public void TimeoutInSeconds_DefaultsTo60()
        {
            Assert.That(new MessageService().timeoutInSeconds, Is.EqualTo(60));
        }

        // IsValidSignature

        [Test]
        public async Task IsValidSignature_SignedDocument_ReturnsTrue()
        {
            Assert.That(await service.IsValidSignature(TestData.LoadXml("SignedDeliveryWithSignature.xml")), Is.True);
        }

        [Test]
        public async Task IsValidSignature_UnsignedDocument_ReturnsFalse()
        {
            Assert.That(await service.IsValidSignature(TestData.LoadXml("SignedDeliveryWithoutSignature.xml")), Is.False);
        }

        // distributeSecure(SignedDelivery, Sender[], ReachabilityStatus, X509Certificate2)

        [Test]
        public void DistributeSecure_Prevalidated_CertificateWithoutPrivateKey_Throws()
        {
            using var publicOnly = TestData.PublicOnly(certificate);

            var ex = Assert.ThrowsAsync<Exception>(() => service.distributeSecure(signedDelivery, SendersIncludingMessageSender(), Reachable(TestData.UnreachableEndpoint), publicOnly));

            Assert.That(ex!.Message, Does.Contain("private key missing"));
        }

        [Test]
        public void DistributeSecure_Prevalidated_SenderNotRegistered_Throws()
        {
            var senders = new[] { new Sender { Id = "000000000000", Name = "Other" } };

            var ex = Assert.ThrowsAsync<Exception>(() => service.distributeSecure(signedDelivery, senders, Reachable(TestData.UnreachableEndpoint), certificate));

            Assert.That(ex!.Message, Does.Contain("not valid SenderId=" + signedDelivery.Delivery.Header.Sender.Id));
        }

        [Test]
        public void DistributeSecure_Prevalidated_RecipientNotReachable_Throws()
        {
            var ex = Assert.ThrowsAsync<Exception>(() => service.distributeSecure(signedDelivery, SendersIncludingMessageSender(), null!, certificate));

            Assert.That(ex!.Message, Does.Contain("Recipient is not reachable"));
        }

        [Test]
        public void DistributeSecure_Prevalidated_SenderNotAccepted_Throws()
        {
            var status = Reachable(TestData.UnreachableEndpoint);
            status.SenderAccepted = false;

            var ex = Assert.ThrowsAsync<Exception>(() => service.distributeSecure(signedDelivery, SendersIncludingMessageSender(), status, certificate));

            Assert.That(ex!.Message, Does.Contain("does not accept delivery"));
        }

        [Test]
        public void DistributeSecure_Prevalidated_NoServiceSupplier_Throws()
        {
            var status = new ReachabilityStatus { SenderAccepted = true, AccountStatus = new AccountStatus() };

            var ex = Assert.ThrowsAsync<Exception>(() => service.distributeSecure(signedDelivery, SendersIncludingMessageSender(), status, certificate));

            Assert.That(ex!.Message, Does.Contain("does not have an account"));
        }

        [Test]
        public void DistributeSecure_Prevalidated_AllValid_SignsAndSendsToServiceSupplier()
        {
            // Everything validates, the message is signed and sealed, and the send to the supplier fails
            // only because the endpoint refuses the connection.
            Assert.CatchAsync<CommunicationException>(() => service.distributeSecure(signedDelivery, SendersIncludingMessageSender(), Reachable(TestData.UnreachableEndpoint), certificate));
        }

        // distributeSecure(SignedDelivery, string, string, X509Certificate2)

        [Test]
        public void DistributeSecure_WithCertificate_WithoutPrivateKey_Throws()
        {
            using var publicOnly = TestData.PublicOnly(certificate);

            var ex = Assert.ThrowsAsync<Exception>(() => service.distributeSecure(signedDelivery, TestData.UnreachableEndpoint, TestData.UnreachableEndpoint, publicOnly));

            Assert.That(ex!.Message, Does.Contain("private key missing"));
        }

        [Test]
        public void DistributeSecure_WithCertificate_AuthorityUnreachable_ThrowsCommunicationException()
        {
            Assert.CatchAsync<CommunicationException>(() => service.distributeSecure(signedDelivery, TestData.UnreachableEndpoint, TestData.UnreachableEndpoint, certificate));
        }

        // distributeSecure(SignedDelivery, string, string, string certificateUrl, string password)

        [Test]
        public void DistributeSecure_WithCertificateFile_WrongPassword_ThrowsCryptographicException()
        {
            Assert.CatchAsync<CryptographicException>(() => service.distributeSecure(signedDelivery, TestData.UnreachableEndpoint, TestData.UnreachableEndpoint, TestData.CertificatePath, "wrong-password"));
        }

        [Test]
        public void DistributeSecure_WithCertificateFile_AuthorityUnreachable_ThrowsCommunicationException()
        {
            Assert.CatchAsync<CommunicationException>(() => service.distributeSecure(signedDelivery, TestData.UnreachableEndpoint, TestData.UnreachableEndpoint, TestData.CertificatePath, TestData.CertificatePassword));
        }

        // distributeSecure(SignedDelivery, string, string, string subjectName)

        [Test]
        public void DistributeSecure_WithStoreSubject_UnknownCertificate_Throws()
        {
            var ex = Assert.ThrowsAsync<Exception>(() => service.distributeSecure(signedDelivery, TestData.UnreachableEndpoint, TestData.UnreachableEndpoint, "Unknown " + Guid.NewGuid()));

            Assert.That(ex!.Message, Does.Contain("No certificate found"));
        }

        // GetSenders

        [Test]
        public void GetSenders_EndpointUnreachable_ThrowsCommunicationException()
        {
            Assert.CatchAsync<CommunicationException>(() => service.GetSenders(TestData.UnreachableEndpoint, certificate));
        }

        // IsUserReachableInFaRV3 (three overloads) and handleIsUserReachableInFaRV3

        [Test]
        public void IsUserReachableInFaRV3_WithCertificate_EndpointUnreachable_ThrowsCommunicationException()
        {
            Assert.CatchAsync<CommunicationException>(() => service.IsUserReachableInFaRV3("197001011234", "162021004748", TestData.UnreachableEndpoint, certificate));
        }

        [Test]
        public void IsUserReachableInFaRV3_WithCertificateFile_WrongPassword_ThrowsCryptographicException()
        {
            Assert.CatchAsync<CryptographicException>(() => service.IsUserReachableInFaRV3("197001011234", "162021004748", TestData.UnreachableEndpoint, TestData.CertificatePath, "wrong-password"));
        }

        [Test]
        public void IsUserReachableInFaRV3_WithCertificateFile_EndpointUnreachable_ThrowsCommunicationException()
        {
            Assert.CatchAsync<CommunicationException>(() => service.IsUserReachableInFaRV3("197001011234", "162021004748", TestData.UnreachableEndpoint, TestData.CertificatePath, TestData.CertificatePassword));
        }

        [Test]
        public void IsUserReachableInFaRV3_WithStoreSubject_UnknownCertificate_Throws()
        {
            var ex = Assert.ThrowsAsync<Exception>(() => service.IsUserReachableInFaRV3("197001011234", "162021004748", TestData.UnreachableEndpoint, "Unknown " + Guid.NewGuid()));

            Assert.That(ex!.Message, Does.Contain("No certificate found"));
        }

        [Test]
        public void HandleIsUserReachableInFaRV3_EndpointUnreachable_ThrowsCommunicationException()
        {
            Assert.CatchAsync<CommunicationException>(() => service.handleIsUserReachableInFaRV3("197001011234", "162021004748", TestData.UnreachableEndpoint, certificate));
        }
    }
}
