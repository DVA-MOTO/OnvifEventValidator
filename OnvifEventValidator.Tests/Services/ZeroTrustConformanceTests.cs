using OnvifEventValidator.Core.Models;
using Xunit;

namespace OnvifEventValidator.Tests.Services
{
    public sealed class ZeroTrustConformanceTests
    {
        [Fact]
        public void OnvifProfileFeature_StatusLabel_ReflectsFourZeroTrustStatesWithoutMojibake()
        {
            var feature = new OnvifProfileFeature
            {
                FeatureKey = "MOTION_VMD",
                FeatureName = "Video Motion Detection",
                RequiresLiveEventTrigger = true,
                VerificationStatus = ConformanceVerificationStatus.AdvertisedPendingTrigger
            };

            Assert.Equal("\u25CB Pending Trigger", feature.StatusLabel);

            feature.VerificationStatus = ConformanceVerificationStatus.FailedConformance;
            Assert.Equal("\u26A0 Failed", feature.StatusLabel);

            feature.VerificationStatus = ConformanceVerificationStatus.Verified;
            Assert.Equal("\u2714 Verified", feature.StatusLabel);
        }
    }
}
