using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;
using HardwareMonitor.Engine;
using HardwareMonitor.Engine.Diagnostics;
using HardwareMonitor.Engine.Reporting;
using HardwareMonitor.Engine.Settings;
using HardwareMonitor.Providers.LibreHardwareMonitor;
using HardwareMonitor.Persistence;
using HardwareMonitor.Providers.Windows;
using HardwareMonitor.UI;
using HardwareMonitor.UI.ViewModels;
using HardwareMonitor.UI.Views;
using Microsoft.Extensions.DependencyInjection;

namespace HardwareMonitor.App;

public partial class App : Application
{
    // Set to the published release manifest URL (for example https://your-domain/update.json) before release.
    // Can be overridden at runtime with the DEEP_HARDWARE_MONITOR_UPDATE_URL environment variable for testing.
    private const string UpdateManifestUrl = "";

    private ServiceProvider? _services;
    private MainWindowViewModel? _viewModel;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var services = new ServiceCollection();

            services.AddSingleton<IHardwareProvider, LibreHardwareMonitorProvider>();
            services.AddSingleton<IHardwareProvider, WindowsMemoryProvider>();
            if (OperatingSystem.IsWindows())
            {
                services.AddSingleton<IHardwareProvider, WindowsCpuProvider>();
                services.AddSingleton<IHardwareProvider, WindowsThermalProvider>();
                services.AddSingleton<IHardwareProvider, WindowsStorageHealthProvider>();
            }
            services.AddSingleton<IMonitoringService>(provider =>
                new MonitoringService(
                    provider.GetServices<IHardwareProvider>(),
                    providerIntervals: new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase)
                    {
                        [ProviderNames.WindowsStorageProviderId] = TimeSpan.FromSeconds(5),
                    }));
            services.AddSingleton<ICpuIdentityProvider>(_ =>
            {
                if (!OperatingSystem.IsWindows())
                {
                    throw new PlatformNotSupportedException("Deep Hardware Monitor currently supports Windows only.");
                }

                return new CpuIdReader();
            });
            services.AddSingleton<IDriverAccessService>(_ =>
            {
                if (!OperatingSystem.IsWindows())
                {
                    throw new PlatformNotSupportedException("Deep Hardware Monitor currently supports Windows only.");
                }

                return new WindowsDriverAccessService(
                    LibreHardwareMonitorProvider.GetPawnIoStatus,
                    LibreHardwareMonitorProvider.CanAccessPawnIoDevice);
            });
            services.AddSingleton<ISystemInventoryProvider>(_ =>
            {
                if (!OperatingSystem.IsWindows())
                {
                    throw new PlatformNotSupportedException("Deep Hardware Monitor currently supports Windows only.");
                }

                return new WindowsInventoryProvider();
            });
            services.AddSingleton<IDiagnosticsService>(_ => new DiagnosticEngine());
            services.AddSingleton<IReportExporter>(_ => new ReportExporter());
            services.AddSingleton<ISettingsStore>(_ => new SettingsStore());
            services.AddSingleton<IHistoryStore>(_ => new SqliteHistoryStore());
            services.AddSingleton<IElevationService>(_ =>
            {
                if (!OperatingSystem.IsWindows())
                {
                    throw new PlatformNotSupportedException("Deep Hardware Monitor currently supports Windows only.");
                }

                return new WindowsElevationService();
            });
            services.AddSingleton<IUpdateService>(_ =>
            {
                var manifestUrl = Environment.GetEnvironmentVariable("DEEP_HARDWARE_MONITOR_UPDATE_URL")
                    ?? UpdateManifestUrl;
                return new UpdateService(
                    manifestUrl,
                    currentVersion: typeof(App).Assembly.GetName().Version?.ToString(3) ?? "0.1.0");
            });
            services.AddSingleton<MainWindowViewModel>();
            services.AddSingleton<MainWindow>();

            _services = services.BuildServiceProvider();

            var window = _services.GetRequiredService<MainWindow>();
            var viewModel = _services.GetRequiredService<MainWindowViewModel>();
            _viewModel = viewModel;

            // Apply the persisted appearance before the window is shown for the first time.
            ThemeManager.Apply(viewModel.AppTheme);

            window.DataContext = viewModel;
            desktop.MainWindow = window;

            desktop.Exit += (_, _) =>
            {
                _viewModel?.Dispose();
                _services?.Dispose();
            };

            _ = viewModel.StartAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
