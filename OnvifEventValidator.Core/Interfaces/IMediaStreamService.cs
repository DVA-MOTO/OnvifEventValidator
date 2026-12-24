using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OnvifEventValidator.Core.Models;

namespace OnvifEventValidator.Core.Interfaces
{
    /// <summary>
    /// Contract managing extraction of video stream profiles and video encoder configurations.
    /// </summary>
    public interface IMediaStreamService
    {
        Task<IReadOnlyList<VideoStreamInfo>> GetMediaStreamsAsync(
            string endpoint,
            IAppCredentials credentials,
            TimeSpan clockOffset = default,
            CancellationToken cancellationToken = default);
    }
}