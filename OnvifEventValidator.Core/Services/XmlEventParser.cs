using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using OnvifEventValidator.Core.Interfaces;
using OnvifEventValidator.Core.Models;
using OnvifEventValidator.Core.Security;

namespace OnvifEventValidator.Core.Services
{
    public sealed class XmlEventParser : IXmlEventParser
    {
        private static readonly string[] NativeUnityTopicPrefixes =
        {
            "VideoSource/MotionAlarm",
            "RuleEngine/CellMotionDetector/Motion",
            "RuleEngine/MotionRegionDetector/Motion",
            "RuleEngine/FieldDetector/ObjectsInside",
            "RuleEngine/LineDetector/Crossed",
            "VideoSource/ImageTooDark",
            "VideoSource/ImageTooBright",
            "VideoSource/ImageTooBlurry",
            "VideoSource/GlobalSceneChange",
            "Device/Trigger/DigitalInput",
            "Device/HardwareFailure"
        };

        public OnvifEvent? ParseNotificationMessage(
            string xmlContent,
            IReadOnlySet<string>? advertisedTopics = null,
            TimeSpan? verifiedCameraClockOffset = null)
        {
            if (string.IsNullOrWhiteSpace(xmlContent)) return null;

            try
            {
                using XmlReader reader = SecureXmlReaderFactory.CreateReader(xmlContent);
                XDocument doc = XDocument.Load(reader);

                XElement? notifElem = doc.Descendants()
                    .FirstOrDefault(e => e.Name.LocalName.Equals("NotificationMessage", StringComparison.OrdinalIgnoreCase))
                    ?? doc.Root;

                if (notifElem == null) return null;

                string rawTopic = notifElem.Descendants()
                    .FirstOrDefault(e => e.Name.LocalName.Equals("Topic", StringComparison.OrdinalIgnoreCase))?.Value?.Trim() ?? "General";

                XElement? ttMessageElem = notifElem.Descendants()
                    .FirstOrDefault(e => e.Name.LocalName.Equals("Message", StringComparison.OrdinalIgnoreCase) &&
                                         (e.Attribute("UtcTime") != null ||
                                          e.Attribute("PropertyOperation") != null ||
                                          e.Elements().Any(c => c.Name.LocalName.Equals("Source", StringComparison.OrdinalIgnoreCase) ||
                                                                c.Name.LocalName.Equals("Data", StringComparison.OrdinalIgnoreCase))))
                    ?? notifElem.Descendants().LastOrDefault(e => e.Name.LocalName.Equals("Message", StringComparison.OrdinalIgnoreCase));

                DateTime timestamp = DateTime.UtcNow;
                string? utcAttr = ttMessageElem?.Attribute("UtcTime")?.Value;
                if (!string.IsNullOrWhiteSpace(utcAttr) && DateTime.TryParse(utcAttr, null, DateTimeStyles.AdjustToUniversal, out DateTime parsedUtc))
                {
                    timestamp = parsedUtc.ToUniversalTime();
                }

                string propertyOperation = ttMessageElem?.Attribute("PropertyOperation")?.Value?.Trim() ?? "Stateless";

                var sourceDict = ExtractItems(ttMessageElem, "Source");
                foreach (var kvp in ExtractItems(ttMessageElem, "Key"))
                {
                    sourceDict.TryAdd($"Key:{kvp.Key}", kvp.Value);
                }

                var dataDict = ExtractItems(ttMessageElem, "Data");

                string sourceName = sourceDict.Count > 0 ? string.Join(", ", sourceDict.Keys) : string.Empty;
                string sourceValue = sourceDict.Count == 1
                    ? sourceDict.Values.First()
                    : string.Join("; ", sourceDict.Select(kv => $"{kv.Key}={kv.Value}"));

                string stateName = dataDict.Count > 0 ? string.Join(", ", dataDict.Keys) : string.Empty;
                string stateValue = dataDict.Count == 1
                    ? dataDict.Values.First()
                    : string.Join("; ", dataDict.Select(kv => $"{kv.Key}={kv.Value}"));

                (string compatibility, string notes) = EvaluateUnityConformance(
                    rawTopic,
                    propertyOperation,
                    timestamp,
                    dataDict,
                    advertisedTopics,
                    verifiedCameraClockOffset);

                return new OnvifEvent
                {
                    Timestamp = DateTimeUtc.FromDateTime(timestamp),
                    Topic = rawTopic,
                    PropertyOperation = propertyOperation,
                    SourceName = sourceName,
                    SourceValue = sourceValue,
                    StateName = stateName,
                    StateValue = stateValue,
                    SourceItems = sourceDict,
                    DataItems = dataDict,
                    UnityCompatibility = compatibility,
                    ConformanceNotes = notes,
                    RawXmlPayload = doc.ToString(SaveOptions.None)
                };
            }
            catch
            {
                return null;
            }
        }

        public IReadOnlyList<OnvifEvent> ParsePullMessagesResponse(
            string soapResponseXml,
            IReadOnlySet<string>? advertisedTopics = null,
            TimeSpan? verifiedCameraClockOffset = null)
        {
            if (string.IsNullOrWhiteSpace(soapResponseXml)) return Array.Empty<OnvifEvent>();

            try
            {
                using XmlReader reader = SecureXmlReaderFactory.CreateReader(soapResponseXml);
                XDocument doc = XDocument.Load(reader);

                var events = new List<OnvifEvent>();
                foreach (XElement notif in doc.Descendants().Where(e => e.Name.LocalName.Equals("NotificationMessage", StringComparison.OrdinalIgnoreCase)))
                {
                    OnvifEvent? parsed = ParseNotificationMessage(notif.ToString(), advertisedTopics, verifiedCameraClockOffset);
                    if (parsed != null) events.Add(parsed);
                }

                return events;
            }
            catch
            {
                return Array.Empty<OnvifEvent>();
            }
        }

        private static Dictionary<string, string> ExtractItems(XElement? messageElem, string containerLocalName)
        {
            var items = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            XElement? container = messageElem?.Elements()
                .FirstOrDefault(e => e.Name.LocalName.Equals(containerLocalName, StringComparison.OrdinalIgnoreCase));

            if (container == null) return items;

            foreach (XElement simple in container.Elements().Where(e => e.Name.LocalName.Equals("SimpleItem", StringComparison.OrdinalIgnoreCase)))
            {
                string? name = simple.Attribute("Name")?.Value;
                if (!string.IsNullOrWhiteSpace(name))
                    items[name] = simple.Attribute("Value")?.Value ?? string.Empty;
            }

            foreach (XElement elemItem in container.Elements().Where(e => e.Name.LocalName.Equals("ElementItem", StringComparison.OrdinalIgnoreCase)))
            {
                string? name = elemItem.Attribute("Name")?.Value;
                if (!string.IsNullOrWhiteSpace(name))
                    items[$"Xml:{name}"] = elemItem.Elements().FirstOrDefault()?.Name.LocalName ?? "ElementPayload";
            }

            return items;
        }

        private static (string Status, string Notes) EvaluateUnityConformance(
            string rawTopic,
            string propertyOperation,
            DateTime eventTimestampUtc,
            Dictionary<string, string> dataItems,
            IReadOnlySet<string>? advertisedTopics,
            TimeSpan? verifiedCameraClockOffset)
        {
            string cleanPath = NormalizeTopicPath(rawTopic);
            var warnings = new List<string>();

            // Measure clock drift from GetSystemDateAndTime when available!
            // Note: ONVIF PropertyOperation="Initialized" carries the timestamp of the LAST state change (which can be hours/days old on an idle camera).
            if (verifiedCameraClockOffset.HasValue)
            {
                double systemSkewMinutes = Math.Abs(verifiedCameraClockOffset.Value.TotalMinutes);
                if (systemSkewMinutes > 5.0)
                {
                    warnings.Add($"CRITICAL CLOCK DRIFT: Camera system clock differs from PC by {systemSkewMinutes:F0} min -- Avigilon Unity will reject auth/events until NTP is synced");
                }
            }
            else
            {
                double eventDriftMinutes = Math.Abs((DateTime.UtcNow - eventTimestampUtc).TotalMinutes);
                bool isChangedOp = propertyOperation.Equals("Changed", StringComparison.OrdinalIgnoreCase);
                if ((isChangedOp && eventDriftMinutes > 5.0) || eventDriftMinutes > 1440.0)
                {
                    warnings.Add($"CRITICAL CLOCK DRIFT ({eventTimestampUtc:yyyy-MM-dd}): Camera clock differs from UTC by {eventDriftMinutes:F0} min -- Avigilon Unity will reject auth/events until NTP is synced");
                }
            }

            bool isStandardTns1 = rawTopic.StartsWith("tns1:", StringComparison.OrdinalIgnoreCase) || !rawTopic.Contains(':');
            bool isNativeMapped = NativeUnityTopicPrefixes.Any(p => cleanPath.StartsWith(p, StringComparison.OrdinalIgnoreCase));

            if (!isStandardTns1 && !isNativeMapped)
                warnings.Add("Vendor-specific namespace prefix (mappable via custom ONVIF Event Rule in Unity)");

            if (advertisedTopics != null && advertisedTopics.Count > 0 && !advertisedTopics.Contains(cleanPath))
                warnings.Add("Topic not declared in camera GetEventProperties TopicSet");

            bool validOp = propertyOperation.Equals("Initialized", StringComparison.OrdinalIgnoreCase) ||
                           propertyOperation.Equals("Changed", StringComparison.OrdinalIgnoreCase) ||
                           propertyOperation.Equals("Deleted", StringComparison.OrdinalIgnoreCase);

            if (!validOp)
                warnings.Add("Missing PropertyOperation attribute (stateless notification)");

            if (dataItems.Count == 0)
                warnings.Add("Empty <tt:Data> payload");

            if (warnings.Count == 0)
            {
                return isNativeMapped
                    ? ("Unity Native", "Standard ONVIF tns1 topic & stateful payload; supported natively by Avigilon Unity.")
                    : ("Conformant", "Valid ONVIF event structure; mappable via Avigilon Unity ONVIF Event Rules.");
            }

            return ("Warning", string.Join("; ", warnings));
        }

        private static string NormalizeTopicPath(string rawTopic)
        {
            if (string.IsNullOrWhiteSpace(rawTopic)) return string.Empty;

            var segments = rawTopic.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(seg =>
                {
                    int colonIdx = seg.IndexOf(':');
                    return colonIdx >= 0 && colonIdx < seg.Length - 1 ? seg[(colonIdx + 1)..] : seg;
                });

            return string.Join("/", segments).TrimEnd('/');
        }
    }
}
