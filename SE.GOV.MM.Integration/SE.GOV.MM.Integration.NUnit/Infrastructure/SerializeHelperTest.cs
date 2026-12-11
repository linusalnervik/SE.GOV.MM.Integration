using NUnit.Framework;
using SE.GOV.MM.Integration.Core.Model;
using SE.GOV.MM.Integration.Infrastructure.Handler;
using SE.GOV.MM.Integration.Infrastructure.Helper;
using System;
using System.Xml;

namespace SE.GOV.MM.Integration.NUnit.Infrastructure
{
    /// <summary>
    /// Characterization tests for SerializeHelper: XML in and out for SignedDelivery and SealedDelivery (v3).
    /// </summary>
    [TestFixture]
    public class SerializeHelperTest
    {
        private SerializeHelper helper = null!;

        [SetUp]
        public void Setup()
        {
            helper = new SerializeHelper();
        }

        [Test]
        public void DeserializeSignedDelivery_WithoutSignature_ReadsHeaderAndHasNoSignature()
        {
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

            var result = helper.DeserializeSignedDelivery(xml, MessageNamespaces.V3);

            Assert.That(result.Signature, Is.Null);
            Assert.That(result.Delivery.Header.Sender.Id, Is.Not.Empty);
            Assert.That(result.Delivery.Header.Recipient, Is.Not.Empty);
            Assert.That(result.Delivery.Message, Is.Not.Empty);
        }

        [Test]
        public void DeserializeSignedDelivery_WrongNamespace_ThrowsInvalidOperationException()
        {
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

            Assert.Throws<InvalidOperationException>(() => helper.DeserializeSignedDelivery(xml, "urn:wrong-namespace"));
        }

        [Test]
        public void DeserializeSealedDelivery_WrongNamespace_ThrowsInvalidOperationException()
        {
            var xml = TestData.LoadXml("SealedDeliveryWithSignature.xml");

            Assert.Throws<InvalidOperationException>(() => helper.DeserializeSealedDelivery(xml, "urn:wrong-namespace"));
        }

        [Test]
        public void Serialize_SignedDelivery_UsesV3DefaultNamespaceWithoutXmlDeclaration()
        {
            var signedDelivery = helper.DeserializeSignedDelivery(TestData.LoadXml("SignedDeliveryWithoutSignature.xml"), MessageNamespaces.V3);

            var xml = helper.Serialize(signedDelivery, MessageNamespaces.V3);

            Assert.That(xml.DocumentElement!.LocalName, Is.EqualTo("SignedDelivery"));
            Assert.That(xml.DocumentElement.NamespaceURI, Is.EqualTo(MessageNamespaces.V3));
            Assert.That(xml.FirstChild, Is.Not.InstanceOf<XmlDeclaration>());
        }

        [Test]
        public void SerializeThenDeserialize_SignedDelivery_KeepsContent()
        {
            var original = helper.DeserializeSignedDelivery(TestData.LoadXml("SignedDeliveryWithoutSignature.xml"), MessageNamespaces.V3);

            var roundTripped = helper.DeserializeSignedDelivery(
                helper.Serialize(original, MessageNamespaces.V3), MessageNamespaces.V3);

            Assert.That(roundTripped.Delivery.Header.Sender.Id, Is.EqualTo(original.Delivery.Header.Sender.Id));
            Assert.That(roundTripped.Delivery.Header.Recipient, Is.EqualTo(original.Delivery.Header.Recipient));
            Assert.That(roundTripped.Delivery.Message.Length, Is.EqualTo(original.Delivery.Message.Length));
            Assert.That(roundTripped.Delivery.Message[0].Header.Subject, Is.EqualTo(original.Delivery.Message[0].Header.Subject));
        }

        [Test]
        public void Serialize_SignedDeliveryWithSignature_KeepsSignatureValid()
        {
            var signedDelivery = helper.DeserializeSignedDelivery(TestData.LoadXml("SignedDeliveryWithSignature.xml"), MessageNamespaces.V3);

            var xml = helper.Serialize(signedDelivery, MessageNamespaces.V3);

            Assert.That(new SigningHandler().IsValidSignature(xml), Is.True);
        }

        [Test]
        public void SerializeThenDeserialize_SealedDelivery_KeepsSealAndSignedDelivery()
        {
            var signedDelivery = helper.DeserializeSignedDelivery(TestData.LoadXml("SignedDeliveryWithoutSignature.xml"), MessageNamespaces.V3);
            var receivedTime = new DateTime(2026, 1, 2, 3, 4, 5);
            var sealedDelivery = new SealedDelivery
            {
                SignedDelivery = signedDelivery,
                Seal = new Seal { ReceivedTime = receivedTime, SignaturesOK = true }
            };

            var xml = helper.Serialize(sealedDelivery, MessageNamespaces.V3);
            var roundTripped = helper.DeserializeSealedDelivery(xml, MessageNamespaces.V3);

            Assert.That(xml.DocumentElement!.LocalName, Is.EqualTo("SealedDelivery"));
            Assert.That(roundTripped.Seal.SignaturesOK, Is.True);
            // Seal.ReceivedTime is xs:date in the Mina meddelanden schema (the generated model maps it with
            // DataType = "date"), so only the date is sent.
            Assert.That(roundTripped.Seal.ReceivedTime, Is.EqualTo(receivedTime.Date));
            Assert.That(roundTripped.SignedDelivery.Delivery.Header.Sender.Id, Is.EqualTo(signedDelivery.Delivery.Header.Sender.Id));
        }

        [Test]
        public void Serialize_WithoutNamespaceArgument_UsesV3()
        {
            var xml = helper.Serialize(TestData.LoadUnsignedDelivery());

            Assert.That(xml.DocumentElement!.NamespaceURI, Is.EqualTo(MessageNamespaces.V3));
        }
    }
}
