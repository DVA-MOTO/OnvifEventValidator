using System;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OnvifEventValidator.Core.Interfaces;
using OnvifEventValidator.UI.Hosting;

namespace OnvifEventValidator.UI
{
    public partial class App : Application
    {
        private static IHost? _host;

        public static IServiceProvider Services => Host.Services;
        public static IHost Host => _host ?? throw new InvalidOperationException("Application Host is not initialized.");

        public App()
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose;

            _host = Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()
                .ConfigureServices((context, services) =>
                {
                    services.AddCoreServices();
                    services.AddApplicationComponents();
                })
                .Build();
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            await Host.StartAsync();
            var mainWindow = Services.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            mainWindow.Show();
            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // Run teardown on a ThreadPool thread with a strict 1.5s cap so the WPF UI thread never deadlocks
            Task.Run(async () =>
            {
                try
                {
                    if (_host != null)
                    {
                        var eventService = _host.Services.GetService<IOnvifEventService>();
                        if (eventService != null)
                        {
                            await eventService.StopSubscriptionAsync();
                        }
                        await _host.StopAsync(TimeSpan.FromSeconds(1));
                        _host.Dispose();
                    }
                }
                catch { }
            }).Wait(TimeSpan.FromMilliseconds(1500));

            base.OnExit(e);
            Environment.Exit(0);
        }
    }
}
