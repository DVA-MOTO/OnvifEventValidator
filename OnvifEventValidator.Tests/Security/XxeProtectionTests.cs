using System.Xml;
using OnvifEventValidator.Core.Security;
using OnvifEventValidator.Core.Services;
using Xunit;

namespace OnvifEventValidator.Tests.Security
{
    public sealed class XxeProtectionTests
    {
        private readonly XmlEventParser _parser = new XmlEventParser();

        [Fact]
        public void SecureXmlReaderFactory_RejectsExternalDtdEntities()
        {
            // Arrange: Classic XXE payload attempting local filesystem traversal
            string xxePayload =
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                "<!DOCTYPE test [" +
                "  <!ENTITY xxe SYSTEM \"file:///windows/win.ini\">" +
                "]>" +
                "<wsnt:NotificationMessage xmlns:wsnt=\"http://docs.oasis-open.org/wsn/b-2\">" +
                "  <wsnt:Topic>&xxe;</wsnt:Topic>" +
                "</wsnt:NotificationMessage>";

            // Act & Assert: DtdProcessing.Prohibit must throw XmlException when DTD is detected
            Assert.Throws<XmlException>(() =>
            {
                using XmlReader reader = SecureXmlReaderFactory.CreateReader(xxePayload);
                while (reader.Read()) { }
            });
        }

        [Fact]
        public void SecureXmlReaderFactory_RejectsBillionLaughsExpansionAttack()
        {
            // Arrange: Recursive entity expansion payload
            string expansionPayload =
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                "<!DOCTYPE lolz [" +
                "  <!ENTITY lol \"lol\">" +
                "  <!ENTITY lol2 \"&lol;&lol;&lol;&lol;&lol;\">" +
                "]>" +
                "<wsnt:NotificationMessage xmlns:wsnt=\"http://docs.oasis-open.org/wsn/b-2\">" +
                "  <wsnt:Topic>&lol2;</wsnt:Topic>" +
                "</wsnt:NotificationMessage>";

            // Act & Assert
            Assert.Throws<XmlException>(() =>
            {
                using XmlReader reader = SecureXmlReaderFactory.CreateReader(expansionPayload);
                while (reader.Read()) { }
            });
        }

        [Fact]
        public void ParseNotificationMessage_WithMaliciousXxe_SafelyReturnsNull()
        {
            // Arrange
            string maliciousPayload =
                "<!DOCTYPE test [ <!ENTITY xxe SYSTEM \"http://127.0.0.1:8888/leak\"> ]>" +
                "<wsnt:NotificationMessage xmlns:wsnt=\"http://docs.oasis-open.org/wsn/b-2\">" +
                "  <wsnt:Topic>&xxe;</wsnt:Topic>" +
                "</wsnt:NotificationMessage>";

            // Act: Parser must intercept XmlException and quarantine payload
            var result = _parser.ParseNotificationMessage(maliciousPayload);

            // Assert
            Assert.Null(result);
        }
    }
}