using System;

namespace OnvifEventValidator.Core.Models
{
    public enum SubscriptionStatus
    {
        Disconnected,
        Connecting,
        Active,
        Faulted,
        Terminated
    }

    /// <summary>
    /// Represents active PullPoint subscription handle and life-cycle metadata.
    /// </summary>
    public sealed class SubscriptionState
    {
        public string SubscriptionReferenceAddress { get; set; } = string.Empty;
        public DateTime TerminationTimeUtc { get; set; }
        public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Disconnected;
        public string? LastError { get; set; }
    }
}