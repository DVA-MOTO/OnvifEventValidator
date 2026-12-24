using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using OnvifEventValidator.Core.Interfaces;
using OnvifEventValidator.Core.Models;

namespace OnvifEventValidator.Core.Services
{
    public sealed class DeviceCapabilitiesService : IDeviceCapabilitiesService
    {
        private const string GetCapabilitiesAction = "http://www.onvif.org/ver10/device/wsdl/GetCapabilities";
        private const string GetEventPropertiesAction = "http://www.onvif.org/ver10/events/wsdl/GetEventProperties";
        private const string SetSystemDateAndTimeAction = "http://www.onvif.org/ver10/device/wsdl/SetSystemDateAndTime";

        private readonly IPasswordDigestCalculator _digestCalculator;

        public DeviceCapabilitiesService(IPasswordDigestCalculator digestCalculator)
        {
            _digestCalculator = digestCalculator ?? throw new ArgumentNullException(nameof(digestCalculator));
        }

        public async Task<(bool Success, string Message)> SyncCameraClockToUtcNowAsync(
            string endpoint,
            IAppCredentials credentials,
            TimeSpan currentClockOffset = default,
            CancellationToken cancellationToken = default)
        {
            Uri userUri = OnvifSoapClientHelper.NormalizeEndpoint(endpoint);
            List<Uri> candidates = OnvifSoapClientHelper.BuildCandidateEndpoints(userUri);

            // Query current camera offset right before sending so the WS-Security digest matches the camera's current clock
            DateTime? preSyncUtc = await OnvifSoapClientHelper.QueryCameraUtcTimeAsync(userUri, _digestCalculator, credentials, cancellationToken);
            TimeSpan effectiveOffset = preSyncUtc.HasValue ? (preSyncUtc.Value - DateTime.UtcNow) : currentClockOffset;

            DateTime nowUtc = DateTime.UtcNow;
            string posixTz = OnvifSoapClientHelper.GetLocalPosixTimeZone();
            bool isDst = TimeZoneInfo.Local.IsDaylightSavingTime(DateTime.Now);

            string bodyXml =
                "<tds:SetSystemDateAndTime xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\" xmlns:tt=\"http://www.onvif.org/ver10/schema\">" +
                "<tds:DateTimeType>Manual</tds:DateTimeType>" +
                $"<tds:DaylightSavings>{(isDst ? "true" : "false")}</tds:DaylightSavings>" +
                $"<tds:TimeZone><tt:TZ>{posixTz}</tt:TZ></tds:TimeZone>" +
                "<tds:UTCDateTime>" +
                $"<tt:Time><tt:Hour>{nowUtc.Hour}</tt:Hour><tt:Minute>{nowUtc.Minute}</tt:Minute><tt:Second>{nowUtc.Second}</tt:Second></tt:Time>" +
                $"<tt:Date><tt:Year>{nowUtc.Year}</tt:Year><tt:Month>{nowUtc.Month}</tt:Month><tt:Day>{nowUtc.Day}</tt:Day></tt:Date>" +
                "</tds:UTCDateTime>" +
                "</tds:SetSystemDateAndTime>";

            XDocument? responseDoc = null;
            string lastFault = "HTTP non-200 or authentication rejected";

            foreach (Uri candidate in candidates)
            {
                try
                {
                    string soap = OnvifSoapClientHelper.BuildAuthenticatedSoapEnvelope(
                        _digestCalculator,
                        credentials,
                        SetSystemDateAndTimeAction,
                        candidate.ToString(),
                        bodyXml,
                        effectiveOffset);

                    XDocument? doc = await OnvifSoapClientHelper.PostSoapAsync(
                        candidate,
                        SetSystemDateAndTimeAction,
                        soap,
                        TimeSpan.FromSeconds(8),
                        cancellationToken);

                    if (doc != null)
                    {
                        bool isFault = doc.Descendants().Any(e => e.Name.LocalName.Equals("Fault", StringComparison.OrdinalIgnoreCase));
                        if (isFault)
                        {
                            lastFault = doc.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("Text", StringComparison.OrdinalIgnoreCase))?.Value ?? "SOAP Fault";
                            continue;
                        }
                        responseDoc = doc;
                        break;
                    }
                }
                catch (Exception ex)
                {
                    lastFault = ex.Message;
                }
            }

            if (responseDoc == null)
            {
                return (false, $"Camera rejected ONVIF SetSystemDateAndTime: {lastFault}");
            }

            // Wait 500ms and read back GetSystemDateAndTime to prove whether the camera actually kept the time!
            await Task.Delay(500, cancellationToken);
            DateTime? verifiedUtc = await OnvifSoapClientHelper.QueryCameraUtcTimeAsync(userUri, _digestCalculator, credentials, cancellationToken);

            if (verifiedUtc.HasValue)
            {
                double remainingSkewMin = Math.Abs((verifiedUtc.Value - DateTime.UtcNow).TotalMinutes);
                DateTime verifiedLocal = verifiedUtc.Value.ToLocalTime();
                if (remainingSkewMin > 2.0)
                {
                    return (false, $"Camera accepted command, but read-back clock is still {verifiedLocal:yyyy-MM-dd hh:mm:ss tt} (skew: {remainingSkewMin:F0} min). Firmware/RTC ignored manual update.");
                }

                return (true, $"Verified Clock Sync: Camera is now at {verifiedLocal:yyyy-MM-dd hh:mm:ss tt} local ({verifiedUtc.Value:HH:mm:ss} UTC).");
            }

            return (true, $"SetSystemDateAndTime accepted ({nowUtc.ToLocalTime():yyyy-MM-dd hh:mm:ss tt} local). Reconnecting...");
        }

        public async Task<IReadOnlyList<OnvifProfileFeature>> GetProfileCapabilitiesAsync(
            string endpoint,
            IAppCredentials credentials,
            TimeSpan clockOffset = default,
            CancellationToken cancellationToken = default)
        {
            Uri userUri = OnvifSoapClientHelper.NormalizeEndpoint(endpoint);
            List<Uri> candidates = OnvifSoapClientHelper.BuildCandidateEndpoints(userUri);
            XDocument? capDoc = null;

            foreach (Uri candidate in candidates)
            {
                try
                {
                    string soap = OnvifSoapClientHelper.BuildAuthenticatedSoapEnvelope(
                        _digestCalculator,
                        credentials,
                        GetCapabilitiesAction,
                        candidate.ToString(),
                        "<tds:GetCapabilities xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\"><tds:Category>All</tds:Category></tds:GetCapabilities>",
                        clockOffset);

                    capDoc = await OnvifSoapClientHelper.PostSoapAsync(candidate, GetCapabilitiesAction, soap, TimeSpan.FromSeconds(8), cancellationToken);
                    if (capDoc != null) break;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch { }
            }

            if (capDoc == null) return Array.Empty<OnvifProfileFeature>();

            string eventsXAddr = ExtractElementValue(capDoc, "Events", "XAddr");
            XDocument? eventPropsDoc = null;

            if (!string.IsNullOrWhiteSpace(eventsXAddr) && Uri.TryCreate(eventsXAddr, UriKind.Absolute, out Uri? rawEventsUri))
            {
                Uri eventsUri = new UriBuilder(rawEventsUri) { Host = userUri.Host, Port = userUri.Port }.Uri;
                try
                {
                    string eventSoap = OnvifSoapClientHelper.BuildAuthenticatedSoapEnvelope(
                        _digestCalculator,
                        credentials,
                        GetEventPropertiesAction,
                        eventsUri.ToString(),
                        "<tev:GetEventProperties xmlns:tev=\"http://www.onvif.org/ver10/events/wsdl\"/>",
                        clockOffset);

                    eventPropsDoc = await OnvifSoapClientHelper.PostSoapAsync(eventsUri, GetEventPropertiesAction, eventSoap, TimeSpan.FromSeconds(8), cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch { }
            }

            return EvaluateFeatures(capDoc, eventPropsDoc, eventsXAddr, clockOffset);
        }

        private static IReadOnlyList<OnvifProfileFeature> EvaluateFeatures(
            XDocument doc,
            XDocument? eventPropsDoc,
            string eventsEndpoint,
            TimeSpan clockOffset)
        {
            var features = new List<OnvifProfileFeature>();
            bool hasCriticalClockSkew = Math.Abs(clockOffset.TotalMinutes) > 5.0;

            string mediaXAddr = ExtractElementValue(doc, "Media", "XAddr");
            string ptzXAddr = ExtractElementValue(doc, "PTZ", "XAddr");
            string analyticsXAddr = ExtractElementValue(doc, "Analytics", "XAddr");
            string imagingXAddr = ExtractElementValue(doc, "Imaging", "XAddr");
            string recordingXAddr = ExtractElementValue(doc, "Recording", "XAddr");
            string searchXAddr = ExtractElementValue(doc, "Search", "XAddr");
            string replayXAddr = ExtractElementValue(doc, "Replay", "XAddr");
            string deviceIoXAddr = ExtractElementValue(doc, "DeviceIO", "XAddr");
            string accessControlXAddr = ExtractElementValue(doc, "AccessControl", "XAddr");
            string doorControlXAddr = ExtractElementValue(doc, "DoorControl", "XAddr");
            string deviceXAddr = ExtractElementValue(doc, "Device", "XAddr");

            bool hasEventService = !string.IsNullOrWhiteSpace(eventsEndpoint);
            bool hasAnalyticsService = !string.IsNullOrWhiteSpace(analyticsXAddr);
            bool motionAlarmTopicAdvertised = false;
            bool tamperingTopicAdvertised = false;
            bool smartAnalyticsTopicAdvertised = hasAnalyticsService;

            if (eventPropsDoc != null)
            {
                string allTopics = eventPropsDoc.ToString();
                motionAlarmTopicAdvertised = allTopics.Contains("MotionAlarm", StringComparison.OrdinalIgnoreCase) ||
                                             allTopics.Contains("MotionDetection", StringComparison.OrdinalIgnoreCase) ||
                                             allTopics.Contains("MotionRegionDetector", StringComparison.OrdinalIgnoreCase) ||
                                             allTopics.Contains("CellMotionDetector", StringComparison.OrdinalIgnoreCase) ||
                                             allTopics.Contains("SmartMotion", StringComparison.OrdinalIgnoreCase);

                tamperingTopicAdvertised = allTopics.Contains("Tamper", StringComparison.OrdinalIgnoreCase) ||
                                           allTopics.Contains("Tampering", StringComparison.OrdinalIgnoreCase) ||
                                           allTopics.Contains("Covered", StringComparison.OrdinalIgnoreCase);

                if (allTopics.Contains("RuleEngine", StringComparison.OrdinalIgnoreCase) ||
                    allTopics.Contains("SmartMotion", StringComparison.OrdinalIgnoreCase) ||
                    allTopics.Contains("FieldDetector", StringComparison.OrdinalIgnoreCase))
                {
                    smartAnalyticsTopicAdvertised = true;
                }
            }

            ConformanceVerificationStatus InitialEventStatus(bool advertised)
            {
                if (!advertised) return ConformanceVerificationStatus.Unsupported;
                return hasCriticalClockSkew
                    ? ConformanceVerificationStatus.FailedConformance
                    : ConformanceVerificationStatus.AdvertisedPendingTrigger;
            }

            string clockNote = hasCriticalClockSkew
                ? $" [FAILED: Camera clock skewed by {Math.Abs(clockOffset.TotalMinutes):F0} min -- Unity will reject events!]"
                : " [PENDING LIVE TRIGGER: Walk in front of camera to verify Operation=Changed (true) fires]";

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "MOTION_VMD",
                FeatureName = "Video Motion Detection (VMD / MotionAlarm)",
                Profiles = "Profile S, Profile T",
                Category = "Events / Motion",
                RequiresLiveEventTrigger = true,
                VerificationStatus = InitialEventStatus(motionAlarmTopicAdvertised),
                ServiceEndpoint = eventsEndpoint,
                Description = motionAlarmTopicAdvertised
                    ? $"Advertised in WSDL, awaiting physical trigger.{clockNote}"
                    : "Camera does not advertise MotionAlarm or CellMotionDetector topics."
            });

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "SMART_ANALYTICS",
                FeatureName = "Smart Motion & Video Analytics Rules",
                Profiles = "Profile M, Profile T",
                Category = "Analytics / Rules",
                RequiresLiveEventTrigger = true,
                VerificationStatus = InitialEventStatus(smartAnalyticsTopicAdvertised),
                ServiceEndpoint = string.IsNullOrWhiteSpace(analyticsXAddr) ? eventsEndpoint : analyticsXAddr,
                Description = smartAnalyticsTopicAdvertised
                    ? $"Advertised in WSDL, awaiting analytic rule trigger (LineDetector/FieldDetector).{clockNote}"
                    : "No Analytics service or RuleEngine topics advertised."
            });

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "TAMPER_ALARM",
                FeatureName = "Camera Tampering & Scene Obstruction",
                Profiles = "Profile S, Profile T",
                Category = "Events / Security",
                RequiresLiveEventTrigger = true,
                VerificationStatus = InitialEventStatus(tamperingTopicAdvertised),
                ServiceEndpoint = eventsEndpoint,
                Description = tamperingTopicAdvertised
                    ? $"Advertised in WSDL, awaiting live tamper trigger.{clockNote}"
                    : "No Tamper topics advertised."
            });

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "PULLPOINT_BROKER",
                FeatureName = "WS-BaseNotification & PullPoint Telemetry",
                Profiles = "Profile S, Profile T, Profile M, Profile G, Profile C, Profile A",
                Category = "Events",
                RequiresLiveEventTrigger = false,
                VerificationStatus = !hasEventService
                    ? ConformanceVerificationStatus.Unsupported
                    : (hasCriticalClockSkew ? ConformanceVerificationStatus.FailedConformance : ConformanceVerificationStatus.AdvertisedPendingTrigger),
                ServiceEndpoint = eventsEndpoint,
                Description = hasCriticalClockSkew
                    ? $"PullPoint reachable, but camera clock is skewed ({Math.Abs(clockOffset.TotalMinutes):F0} min) -- Unity auth/events will fail."
                    : "PullPoint endpoint advertised; awaiting active PullMessages verification."
            });

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "RTSP_MEDIA",
                FeatureName = "H.264 / H.265 RTSP Video Streaming",
                Profiles = "Profile S, Profile T",
                Category = "Media",
                RequiresLiveEventTrigger = false,
                VerificationStatus = !string.IsNullOrWhiteSpace(mediaXAddr)
                    ? ConformanceVerificationStatus.AdvertisedPendingTrigger
                    : ConformanceVerificationStatus.Unsupported,
                ServiceEndpoint = mediaXAddr,
                Description = !string.IsNullOrWhiteSpace(mediaXAddr)
                    ? "Media XAddr advertised; verifying live RTSP stream profiles..."
                    : "No Media service advertised."
            });

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "METADATA_STREAM",
                FeatureName = "Object & Event Metadata Streaming",
                Profiles = "Profile M",
                Category = "Analytics / Metadata",
                VerificationStatus = (hasAnalyticsService && !string.IsNullOrWhiteSpace(mediaXAddr))
                    ? ConformanceVerificationStatus.AdvertisedPendingTrigger
                    : ConformanceVerificationStatus.Unsupported,
                ServiceEndpoint = analyticsXAddr,
                Description = "Analytics XAddr advertised (requires live metadata track verification)."
            });

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "PTZ",
                FeatureName = "Pan, Tilt & Zoom (PTZ) Mechanics",
                Profiles = "Profile S, Profile T",
                Category = "PTZ",
                VerificationStatus = !string.IsNullOrWhiteSpace(ptzXAddr) ? ConformanceVerificationStatus.AdvertisedPendingTrigger : ConformanceVerificationStatus.Unsupported,
                ServiceEndpoint = ptzXAddr,
                Description = !string.IsNullOrWhiteSpace(ptzXAddr) ? "PTZ XAddr advertised in GetCapabilities." : "Not supported."
            });

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "IMAGING",
                FeatureName = "Imaging & Exposure Optimization",
                Profiles = "Profile S, Profile T",
                Category = "Imaging",
                VerificationStatus = !string.IsNullOrWhiteSpace(imagingXAddr) ? ConformanceVerificationStatus.Verified : ConformanceVerificationStatus.Unsupported,
                ServiceEndpoint = imagingXAddr,
                Description = "Adjusts white balance, backlight compensation, focus, and brightness."
            });

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "RECORDING_G",
                FeatureName = "Edge Storage & Recording Control",
                Profiles = "Profile G",
                Category = "Recording",
                VerificationStatus = !string.IsNullOrWhiteSpace(recordingXAddr) ? ConformanceVerificationStatus.AdvertisedPendingTrigger : ConformanceVerificationStatus.Unsupported,
                ServiceEndpoint = recordingXAddr,
                Description = "Manages onboard SD/SSD recordings, recording tracks, and storage jobs."
            });

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "REPLAY_G",
                FeatureName = "Recorded Media Search & Playback",
                Profiles = "Profile G",
                Category = "Search & Replay",
                VerificationStatus = (!string.IsNullOrWhiteSpace(searchXAddr) || !string.IsNullOrWhiteSpace(replayXAddr)) ? ConformanceVerificationStatus.AdvertisedPendingTrigger : ConformanceVerificationStatus.Unsupported,
                ServiceEndpoint = string.IsNullOrWhiteSpace(searchXAddr) ? replayXAddr : searchXAddr,
                Description = "Discovers and streams recorded video tracks from edge memory."
            });

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "DEVICE_IO",
                FeatureName = "Relay Outputs & Auxiliary I/O",
                Profiles = "Profile S, Profile T, Profile C",
                Category = "Device I/O",
                RequiresLiveEventTrigger = true,
                VerificationStatus = (!string.IsNullOrWhiteSpace(deviceIoXAddr) || !string.IsNullOrWhiteSpace(deviceXAddr))
                    ? InitialEventStatus(true)
                    : ConformanceVerificationStatus.Unsupported,
                ServiceEndpoint = string.IsNullOrWhiteSpace(deviceIoXAddr) ? deviceXAddr : deviceIoXAddr,
                Description = "Awaiting live DigitalInput/Relay state transition (Operation=Changed) to verify."
            });

            features.Add(new OnvifProfileFeature
            {
                FeatureKey = "ACCESS_CONTROL",
                FeatureName = "Physical Access Control & Doors",
                Profiles = "Profile C, Profile A",
                Category = "Access Control",
                VerificationStatus = (!string.IsNullOrWhiteSpace(accessControlXAddr) || !string.IsNullOrWhiteSpace(doorControlXAddr)) ? ConformanceVerificationStatus.AdvertisedPendingTrigger : ConformanceVerificationStatus.Unsupported,
                ServiceEndpoint = string.IsNullOrWhiteSpace(accessControlXAddr) ? doorControlXAddr : accessControlXAddr,
                Description = "Controls physical turnstiles, locks, credentials, and door state access rules."
            });

            return features;
        }

        private static string ExtractElementValue(XDocument doc, string parentLocalName, string childLocalName)
        {
            XElement? parent = doc.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals(parentLocalName, StringComparison.OrdinalIgnoreCase));
            return parent?.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals(childLocalName, StringComparison.OrdinalIgnoreCase))?.Value?.Trim() ?? string.Empty;
        }
    }
}
