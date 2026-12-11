using NUnit.Framework;
using SE.GOV.MM.Integration.Core.Model;
using SE.GOV.MM.Integration.Infrastructure;
using System;
using System.Xml;

namespace SE.GOV.MM.Integration.NUnit.Infrastructure
{
    /// <summary>
    /// Characterization tests for SerializeHelper: XML in and out for SignedDelivery and SealedDelivery (v3).
    /// </summary>
    [TestFixture]
    public class SerializeHelperBehaviourTest
    {
        private SerializeHelper helper = null!;

        [SetUp]
        public void Setup()
        {
            helper = new SerializeHelper(TestData.Logger);
        }

        [Test]
        public void DeserializeXmlToSignedDeliveryV3_WithoutSignature_ReadsHeaderAndHasNoSignature()
        {
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

            var result = helper.DeserializeXmlToSignedDeliveryV3(xml, TestData.DefaultNamespace);

            Assert.That(result.Signature, Is.Null);
            Assert.That(result.Delivery.Header.Sender.Id, Is.Not.Empty);
            Assert.That(result.Delivery.Header.Recipient, Is.Not.Empty);
            Assert.That(result.Delivery.Message, Is.Not.Empty);
        }

        [Test]
        public void DeserializeXmlToSignedDeliveryV3_WrongNamespace_ThrowsInvalidOperationException()
        {
            var xml = TestData.LoadXml("SignedDeliveryWithoutSignature.xml");

            Assert.Throws<InvalidOperationException>(() => helper.DeserializeXmlToSignedDeliveryV3(xml, "urn:wrong-namespace"));
        }

        [Test]
        public void DeserializeXmlToSealedDeliveryV3_WrongNamespace_ThrowsInvalidOperationException()
        {
            var xml = TestData.LoadXml("SealedDeliveryWithSignature.xml");

            Assert.Throws<InvalidOperationException>(() => helper.DeserializeXmlToSealedDeliveryV3(xml, "urn:wrong-namespace"));
        }

        [Test]
        public void SerializeToXmlDocumentV3_SignedDelivery_UsesV3DefaultNamespaceWithoutXmlDeclaration()
        {
            var signedDelivery = helper.DeserializeXmlToSignedDeliveryV3(TestData.LoadXml("SignedDeliveryWithoutSignature.xml"), TestData.DefaultNamespace);

            var xml = helper.SerializeToXmlDocumentV3(signedDelivery, TestData.DefaultNamespace);

            Assert.That(xml.DocumentElement!.LocalName, Is.EqualTo("SignedDelivery"));
            Assert.That(xml.DocumentElement.NamespaceURI, Is.EqualTo(TestData.DefaultNamespace));
            Assert.That(xml.FirstChild, Is.Not.InstanceOf<XmlDeclaration>());
        }

        [Test]
        public void SerializeThenDeserialize_SignedDelivery_KeepsContent()
        {
            var original = helper.DeserializeXmlToSignedDeliveryV3(TestData.LoadXml("SignedDeliveryWithoutSignature.xml"), TestData.DefaultNamespace);

            var roundTripped = helper.DeserializeXmlToSignedDeliveryV3(
                helper.SerializeToXmlDocumentV3(original, TestData.DefaultNamespace), TestData.DefaultNamespace);

            Assert.That(roundTripped.Delivery.Header.Sender.Id, Is.EqualTo(original.Delivery.Header.Sender.Id));
            Assert.That(roundTripped.Delivery.Header.Recipient, Is.EqualTo(original.Delivery.Header.Recipient));
            Assert.That(roundTripped.Delivery.Message.Length, Is.EqualTo(original.Delivery.Message.Length));
            Assert.That(roundTripped.Delivery.Message[0].Header.Subject, Is.EqualTo(original.Delivery.Message[0].Header.Subject));
        }

        [Test]
        public void SerializeToXmlDocumentV3_SignedDeliveryWithSignature_KeepsSignatureValid()
        {
            var signedDelivery = helper.DeserializeXmlToSignedDeliveryV3(TestData.LoadXml("SignedDeliveryWithSignature.xml"), TestData.DefaultNamespace);

            var xml = helper.SerializeToXmlDocumentV3(signedDelivery, TestData.DefaultNamespace);

            Assert.That(new SigningHandler().IsValidSignature(xml), Is.True);
        }

        [Test]
        public void SerializeThenDeserialize_SealedDelivery_KeepsSealAndSignedDelivery()
        {
            var signedDelivery = helper.DeserializeXmlToSignedDeliveryV3(TestData.LoadXml("SignedDeliveryWithoutSignature.xml"), TestData.DefaultNamespace);
            var receivedTime = new DateTime(2026, 1, 2, 3, 4, 5);
            var sealedDelivery = new SealedDelivery
            {
                SignedDelivery = signedDelivery,
                Seal = new Seal { ReceivedTime = receivedTime, SignaturesOK = true }
            };

            var xml = helper.SerializeToXmlDocumentV3(sealedDelivery, TestData.DefaultNamespace);
            var roundTripped = helper.DeserializeXmlToSealedDeliveryV3(xml, TestData.DefaultNamespace);

            Assert.That(xml.DocumentElement!.LocalName, Is.EqualTo("SealedDelivery"));
            Assert.That(roundTripped.Seal.SignaturesOK, Is.True);
            // Seal.ReceivedTime is mapped as xs:date in the generated model, so only the date survives.
            Assert.That(roundTripped.Seal.ReceivedTime, Is.EqualTo(receivedTime.Date));
            Assert.That(roundTripped.SignedDelivery.Delivery.Header.Sender.Id, Is.EqualTo(signedDelivery.Delivery.Header.Sender.Id));
        }

        [Test]
        public void DefaultConstructor_CanSerialize()
        {
            var signedDelivery = new SerializeHelper().DeserializeXmlToSignedDeliveryV3(TestData.LoadXml("SignedDeliveryWithoutSignature.xml"), TestData.DefaultNamespace);

            Assert.That(new SerializeHelper().SerializeToXmlDocumentV3(signedDelivery, TestData.DefaultNamespace).DocumentElement, Is.Not.Null);
        }
    }
}
