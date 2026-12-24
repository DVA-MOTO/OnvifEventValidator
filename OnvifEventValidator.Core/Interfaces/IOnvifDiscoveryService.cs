using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OnvifEventValidator.Core.Models;

namespace OnvifEventValidator.Core.Interfaces
{
    public interface IOnvifDiscoveryService
    {
        /// <summary>
        /// Retrieves all operational IPv4 network adapters on the host system.
        /// </summary>
        IReadOnlyList<NetworkAdapterInfo> GetAvailableAdapters();

        /// <summary>
        /// Executes WS-Discovery across the specified network adapter (or all adapters if null/all).
        /// </summary>
        Task<IReadOnlyList<DiscoveredDevice>> DiscoverDevicesAsync(
            NetworkAdapterInfo? selectedAdapter,
            TimeSpan timeout,
            CancellationToken cancellationToken = default);
    }
}