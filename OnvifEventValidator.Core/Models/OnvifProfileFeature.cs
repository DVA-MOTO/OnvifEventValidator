using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace OnvifEventValidator.Core.Models
{
    public enum ConformanceVerificationStatus
    {
        Unsupported,
        AdvertisedPendingTrigger,
        FailedConformance,
        Verified
    }

    public sealed class OnvifProfileFeature : INotifyPropertyChanged
    {
        private ConformanceVerificationStatus _verificationStatus;
        private string _description = string.Empty;

        public string FeatureKey { get; init; } = string.Empty;
        public string FeatureName { get; init; } = string.Empty;
        public string Profiles { get; init; } = string.Empty;
        public string Category { get; init; } = string.Empty;
        public bool RequiresLiveEventTrigger { get; init; }
        public string ServiceEndpoint { get; init; } = string.Empty;

        public ConformanceVerificationStatus VerificationStatus
        {
            get => _verificationStatus;
            set
            {
                if (_verificationStatus != value)
                {
                    _verificationStatus = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(StatusLabel));
                }
            }
        }

        public string Description
        {
            get => _description;
            set
            {
                if (_description != value)
                {
                    _description = value;
                    OnPropertyChanged();
                }
            }
        }

        // Pure ASCII Unicode escapes prevent PowerShell ANSI/UTF-8 mojibake
        public string StatusLabel => VerificationStatus switch
        {
            ConformanceVerificationStatus.Verified => "\u2714 Verified",
            ConformanceVerificationStatus.AdvertisedPendingTrigger => "\u25CB Pending Trigger",
            ConformanceVerificationStatus.FailedConformance => "\u26A0 Failed",
            _ => "\u2716 Unsupported"
        };

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
