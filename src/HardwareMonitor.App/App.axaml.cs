using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Engine;
using HardwareMonitor.Engine.Diagnostics;
using HardwareMonitor.Engine.Reporting;
using HardwareMonitor.Engine.Settings;
using HardwareMonitor.Providers.LibreHardwareMonitor;
using HardwareMonitor.Persistence;
using HardwareMonitor.Providers.Windows;
using HardwareMonitor.UI.ViewModels;
using HardwareMonitor.UI.Views;
using Microsoft.Extensions.DependencyInjection;

namespace HardwareMonitor.App;

public partial class App : Application
{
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
            }
            services.AddSingleton<IMonitoringService>(provider =>
                new MonitoringService(provider.GetServices<IHardwareProvider>()));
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
            services.AddSingleton<MainWindowViewModel>();
            services.AddSingleton<MainWindow>();

            _services = services.BuildServiceProvider();

            var window = _services.GetRequiredService<MainWindow>();
            var viewModel = _services.GetRequiredService<MainWindowViewModel>();
            _viewModel = viewModel;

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
