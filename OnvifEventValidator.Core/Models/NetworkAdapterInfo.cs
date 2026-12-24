using System.Net;

namespace OnvifEventValidator.Core.Models
{
    /// <summary>
    /// Represents a network interface available on the host machine for discovery targeting.
    /// </summary>
    public sealed class NetworkAdapterInfo
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public IPAddress? IpAddress { get; init; }
        public IPAddress? BroadcastAddress { get; init; }
        public bool IsAllAdapters { get; init; }

        public string DisplayName => IsAllAdapters
            ? "All Network Adapters (Automatic)"
            : $"{Name} - {IpAddress} ({Description})";

        public override string ToString() => DisplayName;
    }
}