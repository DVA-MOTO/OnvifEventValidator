using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OnvifEventValidator.Core.Interfaces;
using OnvifEventValidator.Core.Models;
using OnvifEventValidator.Core.Security;

namespace OnvifEventValidator.UI.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        private readonly IOnvifEventService _eventService;
        private readonly IOnvifDiscoveryService _discoveryService;
        private readonly IDeviceCapabilitiesService _capabilitiesService;
        private readonly IMediaStreamService _mediaStreamService;

        private CancellationTokenSource? _sessionCts;

        [ObservableProperty] private string _windowTitle = "ONVIF Event Validator";
        [ObservableProperty] private string _statusMessage = "Ready - Standby";
        [ObservableProperty] private string _cameraClockStatusText = "Camera Clock: Not Connected";
        [ObservableProperty] private bool _isClockSkewed;
        [ObservableProperty] private bool _isConnected;
        [ObservableProperty] private bool _isScanning;
        [ObservableProperty] private bool _isStreamPaused;
        [ObservableProperty] private string _pauseButtonText = "Pause Stream";
        [ObservableProperty] private string _scanButtonText = "Scan Local Subnet";
        [ObservableProperty] private string _connectButtonText = "Connect & Subscribe";
        [ObservableProperty] private string _deviceEndpoint = "http://192.168.1.154";
        [ObservableProperty] private string _username = "administrator";
        [ObservableProperty] private ObservableCollection<NetworkAdapterInfo> _networkAdapters = new();
        [ObservableProperty] private NetworkAdapterInfo? _selectedNetworkAdapter;
        [ObservableProperty] private ObservableCollection<OnvifEvent> _events = new();
        [ObservableProperty] private OnvifEvent? _selectedEvent;
        [ObservableProperty] private ObservableCollection<DiscoveredDevice> _discoveredDevices = new();
        [ObservableProperty] private DiscoveredDevice? _selectedDiscoveredDevice;
        [ObservableProperty] private ObservableCollection<OnvifProfileFeature> _profileFeatures = new();
        [ObservableProperty] private ObservableCollection<VideoStreamInfo> _videoStreams = new();
        [ObservableProperty] private VideoStreamInfo? _selectedVideoStream;

        public MainViewModel(
            IOnvifEventService eventService,
            IOnvifDiscoveryService discoveryService,
            IDeviceCapabilitiesService capabilitiesService,
            IMediaStreamService mediaStreamService)
        {
            _eventService = eventService ?? throw new ArgumentNullException(nameof(eventService));
            _discoveryService = discoveryService ?? throw new ArgumentNullException(nameof(discoveryService));
            _capabilitiesService = capabilitiesService ?? throw new ArgumentNullException(nameof(capabilitiesService));
            _mediaStreamService = mediaStreamService ?? throw new ArgumentNullException(nameof(mediaStreamService));

            _eventService.EventReceived += OnLiveEventReceived;
            _eventService.StatusMessageUpdated += OnStatusMessageUpdated;

            LoadNetworkAdapters();
        }

        private void LoadNetworkAdapters()
        {
            NetworkAdapters.Clear();
            foreach (var a in _discoveryService.GetAvailableAdapters()) NetworkAdapters.Add(a);

            SelectedNetworkAdapter = NetworkAdapters.FirstOrDefault(a => a.IpAddress != null && a.IpAddress.ToString().StartsWith("192.168.1."))
                                  ?? NetworkAdapters.FirstOrDefault();
        }

        partial void OnSelectedDiscoveredDeviceChanged(DiscoveredDevice? value)
        {
            if (value != null)
            {
                DeviceEndpoint = value.BaseUrl;
                StatusMessage = $"Selected Device: {value.DisplayLabel}";
            }
        }

        private void UpdateCameraClockBanner()
        {
            TimeSpan offset = _eventService.CameraClockOffset;
            DateTime approxCamLocal = (DateTime.UtcNow + offset).ToLocalTime();
            double absMinutes = Math.Abs(offset.TotalMinutes);
            IsClockSkewed = absMinutes > 5.0;

            CameraClockStatusText = IsClockSkewed
                ? $"Camera Clock: {approxCamLocal:yyyy-MM-dd hh:mm:ss tt} (SKEW: {offset.TotalMinutes:F0}m)"
                : $"Camera Clock: {approxCamLocal:yyyy-MM-dd hh:mm:ss tt} (Synced, {offset.TotalSeconds:+0.0;-0.0;0.0}s)";
        }

        [RelayCommand]
        private async Task ScanNetworkAsync()
        {
            if (IsScanning) return;

            IsScanning = true;
            ScanButtonText = "Scanning...";
            StatusMessage = SelectedNetworkAdapter != null && !SelectedNetworkAdapter.IsAllAdapters
                ? $"Probing via {SelectedNetworkAdapter.Name} ({SelectedNetworkAdapter.IpAddress})..."
                : "Broadcasting WS-Discovery probes across all network adapters...";

            DiscoveredDevices.Clear();

            try
            {
                var devices = await _discoveryService.DiscoverDevicesAsync(SelectedNetworkAdapter, TimeSpan.FromSeconds(5.0));
                foreach (var device in devices) DiscoveredDevices.Add(device);
                StatusMessage = $"Discovery Complete: {devices.Count} device(s) identified.";
            }
            catch (Exception ex) { StatusMessage = $"Discovery Notice: {ex.Message}"; }
            finally
            {
                IsScanning = false;
                ScanButtonText = "Scan Local Subnet";
            }
        }

        [RelayCommand]
        private async Task SyncCameraClockAsync(object? passwordBoxObj)
        {
            if (passwordBoxObj is not PasswordBox passwordBox)
            {
                StatusMessage = "Authentication Error: Unable to access password field.";
                return;
            }

            if (string.IsNullOrWhiteSpace(DeviceEndpoint) || string.IsNullOrWhiteSpace(Username))
            {
                StatusMessage = "Input Required: Specify Device Address and Username before syncing clock.";
                return;
            }

            using SecureString securePassword = passwordBox.SecurePassword;
            using var creds = new AppCredentials(Username, securePassword);

            StatusMessage = $"Sending ONVIF SetSystemDateAndTime to {DeviceEndpoint}...";
            var (success, message) = await _capabilitiesService.SyncCameraClockToUtcNowAsync(
                DeviceEndpoint,
                creds,
                _eventService.CameraClockOffset);

            if (success && IsConnected)
            {
                await ConnectAsync(passwordBox);
                await ConnectAsync(passwordBox);
            }

            StatusMessage = message;
        }

        [RelayCommand]
        private async Task ConnectAsync(object? passwordBoxObj)
        {
            if (passwordBoxObj is not PasswordBox passwordBox)
            {
                StatusMessage = "Authentication Error: Unable to access password component.";
                return;
            }

            if (IsConnected)
            {
                StatusMessage = "Disconnecting active session...";
                _sessionCts?.Cancel();
                _sessionCts?.Dispose();
                _sessionCts = null;

                await _eventService.StopSubscriptionAsync();
                ResetAllTabs();

                IsConnected = false;
                IsClockSkewed = false;
                CameraClockStatusText = "Camera Clock: Not Connected";
                ConnectButtonText = "Connect & Subscribe";
                StatusMessage = "Disconnected. System Ready.";
                return;
            }

            if (string.IsNullOrWhiteSpace(DeviceEndpoint) || string.IsNullOrWhiteSpace(Username))
            {
                StatusMessage = "Input Required: Please specify a Device Address and Username.";
                return;
            }

            using SecureString securePassword = passwordBox.SecurePassword;
            using var baseCredentials = new AppCredentials(Username, securePassword);

            _sessionCts = new CancellationTokenSource();
            CancellationToken sessionToken = _sessionCts.Token;

            StatusMessage = $"Connecting to {DeviceEndpoint}...";

            try
            {
                await _eventService.StartSubscriptionAsync(DeviceEndpoint, baseCredentials, sessionToken);

                IsConnected = true;
                ConnectButtonText = "Disconnect";
                UpdateCameraClockBanner();

                await QueryCapabilitiesAsync(DeviceEndpoint, baseCredentials.Clone(), sessionToken);
                _ = QueryMediaStreamsAsync(DeviceEndpoint, baseCredentials.Clone(), sessionToken);
            }
            catch (Exception ex)
            {
                _sessionCts?.Cancel();
                _sessionCts?.Dispose();
                _sessionCts = null;

                StatusMessage = $"Connection Failed: {ex.Message}";
                IsConnected = false;
                CameraClockStatusText = "Camera Clock: Connection Failed";
                ConnectButtonText = "Connect & Subscribe";
                ResetAllTabs();
            }
        }

        private void ResetAllTabs()
        {
            Application.Current?.Dispatcher?.Invoke(() =>
            {
                ProfileFeatures.Clear();
                VideoStreams.Clear();
                SelectedVideoStream = null;
                Events.Clear();
                SelectedEvent = null;
            });
        }

        private async Task QueryCapabilitiesAsync(string endpoint, AppCredentials ownedCredentials, CancellationToken token)
        {
            using (ownedCredentials)
            {
                try
                {
                    var features = await _capabilitiesService.GetProfileCapabilitiesAsync(endpoint, ownedCredentials, _eventService.CameraClockOffset, token);
                    if (token.IsCancellationRequested) return;

                    bool clockOk = Math.Abs(_eventService.CameraClockOffset.TotalMinutes) <= 5.0;

                    Application.Current?.Dispatcher?.Invoke(() =>
                    {
                        ProfileFeatures.Clear();
                        foreach (var f in features)
                        {
                            if (f.FeatureKey == "PULLPOINT_BROKER" && _eventService.IsSubscribed && clockOk)
                            {
                                f.VerificationStatus = ConformanceVerificationStatus.Verified;
                                f.Description = "Verified: PullPoint subscription established and actively polling with synchronized clock.";
                            }
                            ProfileFeatures.Add(f);
                        }

                        foreach (var existingEv in Events)
                        {
                            EvaluateLiveEventAgainstMatrix(existingEv);
                        }
                    });
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Application.Current?.Dispatcher?.Invoke(() => StatusMessage = $"Profile Notice: {ex.Message}"); }
            }
        }

        private async Task QueryMediaStreamsAsync(string endpoint, AppCredentials ownedCredentials, CancellationToken token)
        {
            using (ownedCredentials)
            {
                try
                {
                    var streams = await _mediaStreamService.GetMediaStreamsAsync(endpoint, ownedCredentials, _eventService.CameraClockOffset, token);
                    if (token.IsCancellationRequested) return;

                    Application.Current?.Dispatcher?.Invoke(() =>
                    {
                        VideoStreams.Clear();
                        foreach (var s in streams) VideoStreams.Add(s);

                        var rtspFeature = ProfileFeatures.FirstOrDefault(f => f.FeatureKey == "RTSP_MEDIA");
                        if (rtspFeature != null)
                        {
                            bool hasRealUri = streams.Any(s => s.RtspUri.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase));
                            rtspFeature.VerificationStatus = hasRealUri
                                ? ConformanceVerificationStatus.Verified
                                : ConformanceVerificationStatus.FailedConformance;
                            rtspFeature.Description = hasRealUri
                                ? $"Verified: Extracted {streams.Count} media profile(s) with valid RTSP stream URI(s)."
                                : "Media service advertised, but GetStreamUri failed to return a valid rtsp:// URI.";
                        }
                    });
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Application.Current?.Dispatcher?.Invoke(() => StatusMessage = $"Stream Notice: {ex.Message}"); }
            }
        }

        private void OnLiveEventReceived(object? sender, OnvifEvent ev)
        {
            Application.Current?.Dispatcher?.Invoke(() =>
            {
                EvaluateLiveEventAgainstMatrix(ev);

                if (!IsStreamPaused)
                {
                    Events.Insert(0, ev);
                    if (SelectedEvent == null) SelectedEvent = ev;
                }
            });
        }

        private void EvaluateLiveEventAgainstMatrix(OnvifEvent ev)
        {
            string topic = ev.Topic ?? string.Empty;
            string? targetKey = null;

            if (topic.Contains("MotionAlarm", StringComparison.OrdinalIgnoreCase) ||
                topic.Contains("CellMotionDetector", StringComparison.OrdinalIgnoreCase) ||
                topic.Contains("MotionRegionDetector", StringComparison.OrdinalIgnoreCase) ||
                topic.Contains("MotionDetection", StringComparison.OrdinalIgnoreCase))
            {
                targetKey = "MOTION_VMD";
            }
            else if (topic.Contains("Tamper", StringComparison.OrdinalIgnoreCase) ||
                     topic.Contains("GlobalSceneChange", StringComparison.OrdinalIgnoreCase) ||
                     topic.Contains("ImageTooDark", StringComparison.OrdinalIgnoreCase))
            {
                targetKey = "TAMPER_ALARM";
            }
            else if (topic.Contains("RuleEngine", StringComparison.OrdinalIgnoreCase) ||
                     topic.Contains("FieldDetector", StringComparison.OrdinalIgnoreCase) ||
                     topic.Contains("LineDetector", StringComparison.OrdinalIgnoreCase))
            {
                targetKey = "SMART_ANALYTICS";
            }
            else if (topic.Contains("DigitalInput", StringComparison.OrdinalIgnoreCase) ||
                     topic.Contains("Relay", StringComparison.OrdinalIgnoreCase))
            {
                targetKey = "DEVICE_IO";
            }

            if (targetKey == null) return;

            var feature = ProfileFeatures.FirstOrDefault(f => f.FeatureKey == targetKey);
            if (feature == null || feature.VerificationStatus == ConformanceVerificationStatus.Verified)
            {
                return;
            }

            bool cameraClockSkewed = Math.Abs(_eventService.CameraClockOffset.TotalMinutes) > 5.0;
            if (cameraClockSkewed)
            {
                feature.VerificationStatus = ConformanceVerificationStatus.FailedConformance;
                feature.Description = $"FAILED UNITY VALIDATION: Camera system clock is skewed by {Math.Abs(_eventService.CameraClockOffset.TotalMinutes):F0} min -- Avigilon Unity rejects skewed events.";
                return;
            }

            bool isStateChange = ev.PropertyOperation.Equals("Changed", StringComparison.OrdinalIgnoreCase);
            bool isActiveTrigger = ev.DataItems.Values.Any(v =>
                v.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                v.Equals("1", StringComparison.OrdinalIgnoreCase) ||
                v.Equals("active", StringComparison.OrdinalIgnoreCase));

            // Initialized baseline events NEVER mark a healthy camera as Failed; they remain Pending Trigger!
            if (isStateChange && isActiveTrigger)
            {
                if (ev.DataItems.Count == 0)
                {
                    feature.VerificationStatus = ConformanceVerificationStatus.FailedConformance;
                    feature.Description = $"FAILED UNITY VALIDATION on {ev.Topic}: Empty <tt:Data> on Changed trigger.";
                }
                else
                {
                    feature.VerificationStatus = ConformanceVerificationStatus.Verified;
                    feature.Description = $"VERIFIED LIVE ({ev.LocalTimeDisplay}): Received Operation=Changed active trigger on '{ev.Topic}' ({ev.StateValue}).";
                }
            }
            else if (ev.PropertyOperation.Equals("Initialized", StringComparison.OrdinalIgnoreCase))
            {
                feature.VerificationStatus = ConformanceVerificationStatus.AdvertisedPendingTrigger;
                feature.Description = $"Baseline snapshot received ({ev.Topic} = {ev.StateValue}), PENDING TRIGGER. Walk in front of camera to verify Operation=Changed=true.";
            }
        }

        private void OnStatusMessageUpdated(object? sender, string status) =>
            Application.Current?.Dispatcher?.Invoke(() => StatusMessage = status);

        [RelayCommand]
        private void ToggleStreamPause()
        {
            IsStreamPaused = !IsStreamPaused;
            PauseButtonText = IsStreamPaused ? "Resume Stream" : "Pause Stream";
            StatusMessage = IsStreamPaused ? "Event stream paused by operator." : "Event stream resumed.";
        }

        [RelayCommand]
        private void CopyRtspUri()
        {
            if (SelectedVideoStream != null && !string.IsNullOrWhiteSpace(SelectedVideoStream.RtspUri))
            {
                Clipboard.SetText(SelectedVideoStream.RtspUri);
                StatusMessage = "RTSP URI copied to clipboard.";
            }
        }

        [RelayCommand]
        private void CopySoapPayload()
        {
            if (SelectedEvent != null && !string.IsNullOrWhiteSpace(SelectedEvent.RawXmlPayload))
            {
                Clipboard.SetText(SelectedEvent.RawXmlPayload);
                StatusMessage = "SOAP XML payload copied to clipboard.";
            }
        }

        [RelayCommand]
        private void ClearEvents()
        {
            Events.Clear();
            SelectedEvent = null;
            StatusMessage = "Event log cleared.";
        }
    }
}
