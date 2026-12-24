using System.IO;
using System.Text;
using System.Xml;

namespace OnvifEventValidator.Core.Security
{
    /// <summary>
    /// Factory providing configured XmlReader instances hardened against XXE and XML DoS attacks.
    /// </summary>
    public static class SecureXmlReaderFactory
    {
        private static readonly XmlReaderSettings HardenedSettings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersFromEntities = 1024,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            CloseInput = true
        };

        /// <summary>
        /// Creates an XmlReader over an XML string with XXE protections enabled.
        /// </summary>
        public static XmlReader CreateReader(string xmlContent)
        {
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(xmlContent ?? string.Empty));
            return XmlReader.Create(stream, HardenedSettings);
        }

        /// <summary>
        /// Creates an XmlReader over an existing Stream with XXE protections enabled.
        /// </summary>
        public static XmlReader CreateReader(Stream stream)
        {
            return XmlReader.Create(stream, HardenedSettings);
        }

        /// <summary>
        /// Returns a copy of the security settings for custom reader configurations.
        /// </summary>
        public static XmlReaderSettings GetSecureSettings()
        {
            return HardenedSettings.Clone();
        }
    }
}