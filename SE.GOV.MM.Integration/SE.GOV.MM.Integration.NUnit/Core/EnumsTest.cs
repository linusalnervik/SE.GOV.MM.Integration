using EnumsNET;
using NUnit.Framework;
using static SE.GOV.MM.Integration.Core.Model.Enums;

namespace SE.GOV.MM.Integration.NUnit.Core
{
    /// <summary>
    /// The descriptions are used as XML namespace and element names when signing, so they must not change.
    /// </summary>
    [TestFixture]
    public class EnumsTest
    {
        [Test]
        public void DefaultNamespace_V3_HasMessageV3Namespace()
        {
            Assert.That(DefaultNamespace.v3.AsString(EnumFormat.Description), Is.EqualTo("http://minameddelanden.gov.se/schema/Message/v3"));
        }

        [TestCase(TagName.Seal, "Seal")]
        [TestCase(TagName.Delivery, "Delivery")]
        public void TagName_DescriptionMatchesXmlElementName(TagName tagName, string expected)
        {
            Assert.That(tagName.AsString(EnumFormat.Description), Is.EqualTo(expected));
        }
    }
}
