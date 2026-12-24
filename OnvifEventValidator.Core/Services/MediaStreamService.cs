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
    public sealed class MediaStreamService : IMediaStreamService
    {
        private const string GetCapabilitiesAction = "http://www.onvif.org/ver10/device/wsdl/GetCapabilities";
        private const string GetProfilesAction = "http://www.onvif.org/ver10/media/wsdl/GetProfiles";
        private const string GetStreamUriAction = "http://www.onvif.org/ver10/media/wsdl/GetStreamUri";

        private readonly IPasswordDigestCalculator _digestCalculator;

        public MediaStreamService(IPasswordDigestCalculator digestCalculator)
        {
            _digestCalculator = digestCalculator ?? throw new ArgumentNullException(nameof(digestCalculator));
        }

        public async Task<IReadOnlyList<VideoStreamInfo>> GetMediaStreamsAsync(
            string endpoint,
            IAppCredentials credentials,
            TimeSpan clockOffset = default,
            CancellationToken cancellationToken = default)
        {
            Uri mediaUri = await ResolveMediaEndpointAsync(endpoint, credentials, clockOffset, cancellationToken);

            string getProfilesSoap = OnvifSoapClientHelper.BuildAuthenticatedSoapEnvelope(
                _digestCalculator,
                credentials,
                GetProfilesAction,
                mediaUri.ToString(),
                "<trt:GetProfiles xmlns:trt=\"http://www.onvif.org/ver10/media/wsdl\" />",
                clockOffset);

            XDocument? doc = await OnvifSoapClientHelper.PostSoapAsync(mediaUri, GetProfilesAction, getProfilesSoap, TimeSpan.FromSeconds(10), cancellationToken);
            if (doc == null) return Array.Empty<VideoStreamInfo>();

            var profiles = doc.Descendants().Where(e => e.Name.LocalName.Equals("Profiles", StringComparison.OrdinalIgnoreCase)).ToList();
            var resultStreams = new List<VideoStreamInfo>();
            int streamIndex = 1;

            foreach (XElement profile in profiles)
            {
                string token = profile.Attribute("token")?.Value ?? string.Empty;
                string name = profile.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Name", StringComparison.OrdinalIgnoreCase))?.Value ?? $"Profile {streamIndex}";

                XElement? videoConfig = profile.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("VideoEncoderConfiguration", StringComparison.OrdinalIgnoreCase));
                if (videoConfig == null) continue;

                string encoding = videoConfig.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Encoding", StringComparison.OrdinalIgnoreCase))?.Value ?? "Unknown";

                XElement? resolutionElem = videoConfig.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("Resolution", StringComparison.OrdinalIgnoreCase));
                int width = 0, height = 0;
                if (resolutionElem != null)
                {
                    int.TryParse(resolutionElem.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Width", StringComparison.OrdinalIgnoreCase))?.Value, out width);
                    int.TryParse(resolutionElem.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Height", StringComparison.OrdinalIgnoreCase))?.Value, out height);
                }

                XElement? rateControl = videoConfig.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("RateControl", StringComparison.OrdinalIgnoreCase));
                double frameRate = 0;
                int bitrateLimit = 0;
                if (rateControl != null)
                {
                    double.TryParse(rateControl.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("FrameRateLimit", StringComparison.OrdinalIgnoreCase))?.Value, out frameRate);
                    int.TryParse(rateControl.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("BitrateLimit", StringComparison.OrdinalIgnoreCase))?.Value, out bitrateLimit);
                }

                string govLength = "N/A";
                XElement? codecElem = videoConfig.Descendants().FirstOrDefault(e =>
                    e.Name.LocalName.Equals("H264", StringComparison.OrdinalIgnoreCase) ||
                    e.Name.LocalName.Equals("H265", StringComparison.OrdinalIgnoreCase));
                XElement? govElem = codecElem?.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("GovLength", StringComparison.OrdinalIgnoreCase));
                if (govElem != null && !string.IsNullOrWhiteSpace(govElem.Value))
                {
                    govLength = $"{govElem.Value.Trim()} frames";
                }

                string quality = videoConfig.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Quality", StringComparison.OrdinalIgnoreCase))?.Value ?? "Default";
                string rtspUri = await GetStreamUriAsync(mediaUri, token, credentials, clockOffset, cancellationToken);

                string streamRole = streamIndex switch
                {
                    1 => "Primary Stream (Main)",
                    2 => "Secondary Stream (Sub)",
                    3 => "Tertiary Stream (Third)",
                    _ => $"Auxiliary Stream #{streamIndex}"
                };

                resultStreams.Add(new VideoStreamInfo
                {
                    StreamRole = streamRole,
                    ProfileToken = token,
                    ProfileName = name,
                    Encoding = encoding,
                    Resolution = width > 0 && height > 0 ? $"{width} x {height}" : "Not Specified",
                    Width = width,
                    Height = height,
                    FrameRate = frameRate,
                    KeyframeInterval = govLength,
                    BitrateLimitKbps = bitrateLimit,
                    Quality = quality,
                    RtspUri = rtspUri
                });

                streamIndex++;
            }

            return resultStreams;
        }

        private async Task<string> GetStreamUriAsync(Uri mediaUri, string profileToken, IAppCredentials credentials, TimeSpan clockOffset, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(profileToken)) return "N/A";

            try
            {
                string safeProfileToken = OnvifSoapClientHelper.EscapeXml(profileToken);
                string soap = OnvifSoapClientHelper.BuildAuthenticatedSoapEnvelope(
                    _digestCalculator,
                    credentials,
                    GetStreamUriAction,
                    mediaUri.ToString(),
                    $"<trt:GetStreamUri xmlns:trt=\"http://www.onvif.org/ver10/media/wsdl\" xmlns:tt=\"http://www.onvif.org/ver10/schema\">" +
                    $"<trt:StreamSetup><tt:Stream>RTP-Unicast</tt:Stream><tt:Transport><tt:Protocol>RTSP</tt:Protocol></tt:Transport></trt:StreamSetup>" +
                    $"<trt:ProfileToken>{safeProfileToken}</trt:ProfileToken>" +
                    $"</trt:GetStreamUri>",
                    clockOffset);

                XDocument? doc = await OnvifSoapClientHelper.PostSoapAsync(mediaUri, GetStreamUriAction, soap, TimeSpan.FromSeconds(8), cancellationToken);
                return doc?.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("Uri", StringComparison.OrdinalIgnoreCase))?.Value?.Trim() ?? "N/A";
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch { return "N/A"; }
        }

        private async Task<Uri> ResolveMediaEndpointAsync(string endpoint, IAppCredentials credentials, TimeSpan clockOffset, CancellationToken cancellationToken)
        {
            Uri userUri = OnvifSoapClientHelper.NormalizeEndpoint(endpoint);
            foreach (Uri candidate in OnvifSoapClientHelper.BuildCandidateEndpoints(userUri))
            {
                try
                {
                    string soap = OnvifSoapClientHelper.BuildAuthenticatedSoapEnvelope(
                        _digestCalculator,
                        credentials,
                        GetCapabilitiesAction,
                        candidate.ToString(),
                        "<tds:GetCapabilities xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\"><tds:Category>Media</tds:Category></tds:GetCapabilities>",
                        clockOffset);

                    XDocument? doc = await OnvifSoapClientHelper.PostSoapAsync(candidate, GetCapabilitiesAction, soap, TimeSpan.FromSeconds(6), cancellationToken);
                    XElement? mediaXAddr = doc?.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("XAddr", StringComparison.OrdinalIgnoreCase));
                    if (mediaXAddr != null && Uri.TryCreate(mediaXAddr.Value.Trim(), UriKind.Absolute, out Uri? resolvedMediaUri))
                    {
                        return new UriBuilder(resolvedMediaUri) { Host = userUri.Host, Port = userUri.Port }.Uri;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch { }
            }

            return new Uri(new Uri(userUri.GetLeftPart(UriPartial.Authority)), "/onvif/services");
        }
    }
}
