using Microsoft.Extensions.DependencyInjection;
using OnvifEventValidator.Core.Interfaces;
using OnvifEventValidator.Core.Security;
using OnvifEventValidator.Core.Services;
using OnvifEventValidator.UI.ViewModels;

namespace OnvifEventValidator.UI.Hosting
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddCoreServices(this IServiceCollection services)
        {
            services.AddSingleton<IPasswordDigestCalculator, PasswordDigestCalculator>();
            services.AddSingleton<IXmlEventParser, XmlEventParser>();
            services.AddSingleton<IOnvifEventService, OnvifEventService>();
            services.AddSingleton<IOnvifDiscoveryService, OnvifDiscoveryService>();
            services.AddSingleton<IDeviceCapabilitiesService, DeviceCapabilitiesService>();
            services.AddSingleton<IMediaStreamService, MediaStreamService>();
            return services;
        }

        public static IServiceCollection AddApplicationComponents(this IServiceCollection services)
        {
            services.AddTransient<MainViewModel>();
            services.AddSingleton<MainWindow>();
            return services;
        }
    }
}