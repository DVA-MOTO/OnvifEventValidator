using System;
using System.ServiceModel.Channels;
using System.Xml;

namespace OnvifEventValidator.Core.Security
{
    /// <summary>
    /// Custom WCF MessageHeader serializing OASIS WS-Security UsernameToken with PasswordDigest.
    /// </summary>
    public sealed class WsSecurityHeader : MessageHeader
    {
        private const string WsseNamespace = "http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-secext-1.0.xsd";
        private const string WsuNamespace = "http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-utility-1.0.xsd";
        private const string PasswordTypeDigest = "http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-username-token-profile-1.0#PasswordDigest";
        private const string NonceTypeBase64 = "http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-soap-message-security-1.0#Base64Binary";

        private readonly string _username;
        private readonly string _passwordDigest;
        private readonly string _nonceBase64;
        private readonly string _createdTimestamp;

        public WsSecurityHeader(string username, string passwordDigest, string nonceBase64, string createdTimestamp)
        {
            _username = username ?? throw new ArgumentNullException(nameof(username));
            _passwordDigest = passwordDigest ?? throw new ArgumentNullException(nameof(passwordDigest));
            _nonceBase64 = nonceBase64 ?? throw new ArgumentNullException(nameof(nonceBase64));
            _createdTimestamp = createdTimestamp ?? throw new ArgumentNullException(nameof(createdTimestamp));
        }

        public override string Name => "Security";
        public override string Namespace => WsseNamespace;
        public override bool MustUnderstand => true;

        protected override void OnWriteHeaderContents(XmlDictionaryWriter writer, MessageVersion messageVersion)
        {
            writer.WriteStartElement("wsse", "UsernameToken", WsseNamespace);

            writer.WriteStartElement("wsse", "Username", WsseNamespace);
            writer.WriteString(_username);
            writer.WriteEndElement();

            writer.WriteStartElement("wsse", "Password", WsseNamespace);
            writer.WriteAttributeString("Type", PasswordTypeDigest);
            writer.WriteString(_passwordDigest);
            writer.WriteEndElement();

            writer.WriteStartElement("wsse", "Nonce", WsseNamespace);
            writer.WriteAttributeString("EncodingType", NonceTypeBase64);
            writer.WriteString(_nonceBase64);
            writer.WriteEndElement();

            writer.WriteStartElement("wsu", "Created", WsuNamespace);
            writer.WriteString(_createdTimestamp);
            writer.WriteEndElement();

            writer.WriteEndElement();
        }
    }
}