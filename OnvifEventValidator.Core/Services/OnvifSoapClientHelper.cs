using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using OnvifEventValidator.Core.Interfaces;
using OnvifEventValidator.Core.Models;
using OnvifEventValidator.Core.Security;

namespace OnvifEventValidator.Core.Services
{
    internal static class OnvifSoapClientHelper
    {
        private const string GetSystemDateAndTimeAction = "http://www.onvif.org/ver10/device/wsdl/GetSystemDateAndTime";

        private static readonly HttpClient SharedHttpClient = new(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            MaxConnectionsPerServer = 10
        })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        public static string EscapeXml(string? value) =>
            SecurityElement.Escape(value ?? string.Empty) ?? string.Empty;

        public static Uri NormalizeEndpoint(string rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl))
                throw new ArgumentException("Endpoint URL cannot be empty.", nameof(rawUrl));

            string trimmed = rawUrl.Trim();
            if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = "http://" + trimmed;
            }

            return new Uri(trimmed);
        }

        public static List<Uri> BuildCandidateEndpoints(Uri baseUri)
        {
            var candidates = new List<Uri>();
            Uri authority = new Uri(baseUri.GetLeftPart(UriPartial.Authority));
            candidates.Add(new Uri(authority, "/onvif/device_service"));
            if (!candidates.Contains(baseUri)) candidates.Add(baseUri);
            Uri servicesUri = new Uri(authority, "/onvif/services");
            if (!candidates.Contains(servicesUri)) candidates.Add(servicesUri);
            return candidates;
        }

        public static string GetLocalPosixTimeZone()
        {
            TimeSpan offset = TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow);
            // POSIX TZ sign is inverted relative to ISO-8601 (UTC-6 CST is POSIX UTC+6)
            int posixHours = -(int)offset.TotalHours;
            return posixHours >= 0 ? $"UTC+{posixHours}" : $"UTC{posixHours}";
        }

        public static async Task<DateTime?> QueryCameraUtcTimeAsync(
            Uri baseUri,
            IPasswordDigestCalculator? digestCalculator = null,
            IAppCredentials? credentials = null,
            CancellationToken cancellationToken = default)
        {
            foreach (Uri candidate in BuildCandidateEndpoints(baseUri))
            {
                string unauthSoap =
                    "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                    "<soap:Envelope xmlns:soap=\"http://www.w3.org/2003/05/soap-envelope\" " +
                    "xmlns:wsa=\"http://www.w3.org/2005/08/addressing\" " +
                    "xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\">" +
                    "<soap:Header>" +
                    $"<wsa:Action>{GetSystemDateAndTimeAction}</wsa:Action>" +
                    $"<wsa:To>{EscapeXml(candidate.ToString())}</wsa:To>" +
                    "</soap:Header>" +
                    "<soap:Body><tds:GetSystemDateAndTime /></soap:Body>" +
                    "</soap:Envelope>";

                try
                {
                    XDocument? doc = await PostSoapAsync(candidate, GetSystemDateAndTimeAction, unauthSoap, TimeSpan.FromSeconds(4), cancellationToken);
                    DateTime? parsed = ParseUtcDateTime(doc);
                    if (parsed.HasValue) return parsed.Value;
                }
                catch { }

                if (digestCalculator != null && credentials != null)
                {
                    try
                    {
                        string authSoap = BuildAuthenticatedSoapEnvelope(
                            digestCalculator,
                            credentials,
                            GetSystemDateAndTimeAction,
                            candidate.ToString(),
                            "<tds:GetSystemDateAndTime xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\"/>");
                        XDocument? authDoc = await PostSoapAsync(candidate, GetSystemDateAndTimeAction, authSoap, TimeSpan.FromSeconds(4), cancellationToken);
                        DateTime? parsed = ParseUtcDateTime(authDoc);
                        if (parsed.HasValue) return parsed.Value;
                    }
                    catch { }
                }
            }

            return null;
        }

        private static DateTime? ParseUtcDateTime(XDocument? doc)
        {
            XElement? utcElem = doc?.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("UTCDateTime", StringComparison.OrdinalIgnoreCase));
            if (utcElem == null) return null;

            XElement? date = utcElem.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Date", StringComparison.OrdinalIgnoreCase));
            XElement? time = utcElem.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Time", StringComparison.OrdinalIgnoreCase));
            if (date == null || time == null) return null;

            if (int.TryParse(date.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Year", StringComparison.OrdinalIgnoreCase))?.Value, out int year) &&
                int.TryParse(date.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Month", StringComparison.OrdinalIgnoreCase))?.Value, out int month) &&
                int.TryParse(date.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Day", StringComparison.OrdinalIgnoreCase))?.Value, out int day) &&
                int.TryParse(time.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Hour", StringComparison.OrdinalIgnoreCase))?.Value, out int hour) &&
                int.TryParse(time.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Minute", StringComparison.OrdinalIgnoreCase))?.Value, out int minute) &&
                int.TryParse(time.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Second", StringComparison.OrdinalIgnoreCase))?.Value, out int second))
            {
                return new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc);
            }

            return null;
        }

        public static string BuildAuthenticatedSoapEnvelope(
            IPasswordDigestCalculator digestCalculator,
            IAppCredentials credentials,
            string action,
            string toUri,
            string bodyXml,
            TimeSpan clockOffset = default)
        {
            PasswordDigestResult digest = digestCalculator.CalculateDigest(credentials, clockOffset);

            return "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                   "<soap:Envelope xmlns:soap=\"http://www.w3.org/2003/05/soap-envelope\" " +
                   "xmlns:wsa=\"http://schemas.xmlsoap.org/ws/2005/08/addressing\" " +
                   "xmlns:wsse=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-secext-1.0.xsd\" " +
                   "xmlns:wsu=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-utility-1.0.xsd\">" +
                   "<soap:Header>" +
                   $"<wsa:Action>{EscapeXml(action)}</wsa:Action>" +
                   $"<wsa:To>{EscapeXml(toUri)}</wsa:To>" +
                   "<wsse:Security soap:mustUnderstand=\"1\">" +
                   "<wsse:UsernameToken>" +
                   $"<wsse:Username>{EscapeXml(credentials.Username)}</wsse:Username>" +
                   $"<wsse:Password Type=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-username-token-profile-1.0#PasswordDigest\">{EscapeXml(digest.Digest)}</wsse:Password>" +
                   $"<wsse:Nonce EncodingType=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-soap-message-security-1.0#Base64Binary\">{EscapeXml(digest.NonceBase64)}</wsse:Nonce>" +
                   $"<wsu:Created>{EscapeXml(digest.CreatedTimestamp)}</wsu:Created>" +
                   "</wsse:UsernameToken>" +
                   "</wsse:Security>" +
                   "</soap:Header>" +
                   "<soap:Body>" +
                   bodyXml +
                   "</soap:Body>" +
                   "</soap:Envelope>";
        }

        public static async Task<XDocument?> PostSoapAsync(
            Uri endpoint,
            string action,
            string soapEnvelope,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            using var timeoutCts = new CancellationTokenSource(timeout);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(timeoutCts.Token, cancellationToken);

            using var content = new StringContent(soapEnvelope, Encoding.UTF8);
            content.Headers.ContentType = MediaTypeHeaderValue.Parse($"application/soap+xml; charset=utf-8; action=\"{action}\"");

            using HttpResponseMessage response = await SharedHttpClient.PostAsync(endpoint, content, linkedCts.Token);
            if (!response.IsSuccessStatusCode) return null;

            string xml = await response.Content.ReadAsStringAsync(linkedCts.Token);
            using XmlReader reader = SecureXmlReaderFactory.CreateReader(xml);
            return XDocument.Load(reader);
        }
    }
}
