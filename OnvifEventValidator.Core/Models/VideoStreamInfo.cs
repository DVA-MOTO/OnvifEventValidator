namespace OnvifEventValidator.Core.Models
{
    /// <summary>
    /// Represents comprehensive video stream telemetry extracted from an ONVIF camera media profile.
    /// </summary>
    public sealed class VideoStreamInfo
    {
        public string StreamRole { get; init; } = string.Empty;
        public string ProfileToken { get; init; } = string.Empty;
        public string ProfileName { get; init; } = string.Empty;
        public string Encoding { get; init; } = string.Empty;
        public string Resolution { get; init; } = string.Empty;
        public int Width { get; init; }
        public int Height { get; init; }
        public double FrameRate { get; init; }
        public string KeyframeInterval { get; init; } = "N/A";
        public int BitrateLimitKbps { get; init; }
        public string Quality { get; init; } = string.Empty;
        public string RtspUri { get; init; } = string.Empty;
    }
}