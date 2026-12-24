using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OnvifEventValidator.Core.Models;

namespace OnvifEventValidator.Core.Interfaces
{
    public interface IDeviceCapabilitiesService
    {
        Task<IReadOnlyList<OnvifProfileFeature>> GetProfileCapabilitiesAsync(
            string endpoint,
            IAppCredentials credentials,
            TimeSpan clockOffset = default,
            CancellationToken cancellationToken = default);

        Task<(bool Success, string Message)> SyncCameraClockToUtcNowAsync(
            string endpoint,
            IAppCredentials credentials,
            TimeSpan currentClockOffset = default,
            CancellationToken cancellationToken = default);
    }
}
