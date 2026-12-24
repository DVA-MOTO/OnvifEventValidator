using System;

namespace OnvifEventValidator.Core.Models
{
    /// <summary>
    /// Configuration model for establishing an ONVIF PullPoint subscription.
    /// </summary>
    public sealed class SubscriptionParameters
    {
        public string DeviceEndpointUri { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public TimeSpan InitialTerminationTime { get; set; } = TimeSpan.FromMinutes(10);
        public TimeSpan MessageLimitTimeout { get; set; } = TimeSpan.FromSeconds(5);
        public int MaxMessageCount { get; set; } = 100;
    }
}