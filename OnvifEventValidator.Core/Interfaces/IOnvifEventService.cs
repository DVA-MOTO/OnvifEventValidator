using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OnvifEventValidator.Core.Models;

namespace OnvifEventValidator.Core.Interfaces
{
    public interface IOnvifEventService
    {
        event EventHandler<OnvifEvent>? EventReceived;
        event EventHandler<string>? StatusMessageUpdated;
        bool IsSubscribed { get; }
        TimeSpan CameraClockOffset { get; }
        IReadOnlySet<string> AdvertisedTopics { get; }

        Task StartSubscriptionAsync(string deviceEndpoint, IAppCredentials credentials, CancellationToken cancellationToken = default);
        Task StopSubscriptionAsync();
    }
}
