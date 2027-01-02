using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;
using HardwareMonitor.UI.Controls;

namespace HardwareMonitor.UI.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    public const string AllSensorTypes = "All types";
    public const string AllAvailability = "All";
    private const string WindowsThermalProviderId = ProviderNames.WindowsThermalProviderId;

    private readonly IMonitoringService _monitoringService;
    private readonly ISystemInventoryProvider _inventoryProvider;
    private readonly IDiagnosticsService _diagnostics;
    private readonly IReportExporter _reportExporter;
    private readonly ISettingsStore _settingsStore;
    private readonly IHistoryStore _historyStore;
    private readonly IElevationService _elevationService;
    private readonly ICpuIdentityProvider? _cpuIdentityProvider;
    private readonly IDriverAccessService? _driverAccessService;
    private readonly IUpdateService? _updateService;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<SensorRowViewModel> _allSensors = [];
    private readonly Dictionary<string, SessionStat> _sessionStats = new(StringComparer.Ordinal);
    private IBrush _okBrush => ThemePalette.LiveBrush;
    private IBrush _warnBrush => ThemePalette.WarningBrush;
    private IBrush _errorBrush => ThemePalette.ErrorBrush;
    private IBrush _mutedBrush => ThemePalette.MutedBrush;

    private SystemInventory? _inventory;
    private CpuIdentitySnapshot? _cpuIdentity;
    private IReadOnlyList<DiagnosticFinding> _findings = [];
    private MonitoringSettings _settings;
    private DateTimeOffset? _lastSessionUpdate;
    private DateTimeOffset _lastLoopRefresh;
    private DateTimeOffset? _lastHistorySample;
    private DateTimeOffset? _lastHistoryPrune;
    private bool _isReloadingHistory;
    private bool _started;
    private int _applyScheduled;

    [ObservableProperty]
    private int _selectedNavIndex;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _selectedSensorType = AllSensorTypes;

    [ObservableProperty]
    private string _selectedAvailabilityFilter = AllAvailability;

    [ObservableProperty]
    private HardwareDeviceFilterOption? _selectedDeviceFilter;

    [ObservableProperty]
    private SensorRowViewModel? _selectedSensorRow;

    [ObservableProperty]
    private string _lastUpdatedText = "—";

    [ObservableProperty]
    private string _countsText = "No sensors read yet";

    [ObservableProperty]
    private string _statusText = "Starting hardware providers…";

    [ObservableProperty]
    private string _statusDetailText = string.Empty;

    [ObservableProperty]
    private IBrush _statusBrush;

    [ObservableProperty] private string _liveSensorCountText = "0";
    [ObservableProperty] private string _unavailableSensorCountText = "0";
    [ObservableProperty] private string _checkSensorCountText = "0";
    [ObservableProperty] private IBrush _checkSensorCountBrush;
    [ObservableProperty] private string _sidebarFooterText = string.Empty;

    [ObservableProperty]
    private string _systemBannerText = "Detecting hardware…";

    [ObservableProperty]
    private bool _hasNoSensors = true;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private string _inventoryStatusText = "Inventory has not been read yet.";

    [ObservableProperty]
    private string _reportStatusText = "No report exported yet.";

    [ObservableProperty]
    private string _lastReportPath = string.Empty;

    [ObservableProperty]
    private string _diagnosticsSummary = "No diagnostics evaluated yet";

    [ObservableProperty]
    private string _diagnosticCriticalCount = "0";

    [ObservableProperty]
    private string _diagnosticWarningCount = "0";

    [ObservableProperty]
    private string _diagnosticInfoCount = "0";

    [ObservableProperty]
    private bool _hasNoDiagnostics = true;

    [ObservableProperty]
    private int _refreshIntervalSeconds = MonitoringSettings.DefaultRefreshSeconds;

    [ObservableProperty]
    private bool _isPaused;

    [ObservableProperty]
    private string _pauseButtonText = "Pause";

    [ObservableProperty]
    private string _settingsStatusText = string.Empty;

    [ObservableProperty]
    private string _temperatureUnit = MonitoringSettings.CelsiusUnit;

    [ObservableProperty]
    private string _appTheme = MonitoringSettings.DarkTheme;

    [ObservableProperty]
    private bool _minimizeToTrayOnClose = true;

    [ObservableProperty]
    private bool _startMinimizedToTray;

    [ObservableProperty]
    private string _trayTooltipText = "Deep Hardware Monitor";

    [ObservableProperty]
    private int _cpuTempWarningC = 90;

    [ObservableProperty]
    private int _gpuTempWarningC = 85;

    [ObservableProperty]
    private int _memoryLoadWarningPercent = 90;

    [ObservableProperty]
    private int _storageTempWarningC = 70;

    [ObservableProperty]
    private int _storageWearWarningPercent = 80;

    [ObservableProperty]
    private int _coreImbalanceWarningPercent = 50;

    [ObservableProperty]
    private HistorySensorOptionViewModel? _selectedHistorySensor;

    [ObservableProperty]
    private HistoryRangeOption _selectedHistoryRange = new("Last hour", TimeSpan.FromHours(1));

    [ObservableProperty]
    private string _historyStatusText = "History has not been loaded yet.";

    [ObservableProperty]
    private Geometry? _chartLine;

    [ObservableProperty]
    private Geometry? _chartArea;

    [ObservableProperty]
    private bool _hasHistorySamples;

    [ObservableProperty]
    private string _historyYMaxText = "—";

    [ObservableProperty]
    private string _historyYMidText = "—";

    [ObservableProperty]
    private string _historyYMinText = "—";

    [ObservableProperty]
    private string _historyXStartText = "—";

    [ObservableProperty]
    private string _historyXEndText = "—";

    [ObservableProperty]
    private string _historyMinStatText = "—";

    [ObservableProperty]
    private string _historyAvgStatText = "—";

    [ObservableProperty]
    private string _historyMaxStatText = "—";

    [ObservableProperty]
    private string _historySampleCountText = "0";

    [ObservableProperty]
    private HistoryCompareOptionViewModel? _selectedHistoryCompare;

    [ObservableProperty]
    private Geometry? _chartCompareLine;

    [ObservableProperty]
    private Geometry? _chartCompareArea;

    [ObservableProperty]
    private bool _hasCompareHistorySamples;

    [ObservableProperty]
    private string _historyCompareText = string.Empty;

    [ObservableProperty]
    private string _historyOverviewText = "No history overview yet.";

    [ObservableProperty]
    private string _historyMaintenanceStatusText = string.Empty;

    [ObservableProperty]
    private string _updateStatusText = "Check the official release feed for a newer version.";

    [ObservableProperty]
    private bool _isCheckingUpdates;

    [ObservableProperty]
    private bool _hasAvailableUpdate;

    [ObservableProperty]
    private string _availableUpdateTitle = string.Empty;

    [ObservableProperty]
    private string _availableUpdateNotes = string.Empty;

    private string? _availableUpdateDownloadUrl;

    [ObservableProperty]
    private int _historySampleIntervalSeconds = MonitoringSettings.DefaultHistorySampleSeconds;

    [ObservableProperty]
    private int _historyRetentionDays = MonitoringSettings.DefaultHistoryRetentionDays;

    [ObservableProperty]
    private bool _isElevated;

    [ObservableProperty]
    private string _elevationStatusText = string.Empty;

    [ObservableProperty]
    private bool _isPawnIoInstalled;

    [ObservableProperty]
    private bool _isPawnIoAccessible;

    [ObservableProperty]
    private bool _showCpuAccessBanner;

    [ObservableProperty]
    private bool _showAdminPrompt;

    private bool _adminPromptShown;

    // Hero Overview properties
    [ObservableProperty] private string _heroCpuTitle = "Processor";
    [ObservableProperty] private string _heroCpuSub = "Detecting…";
    [ObservableProperty] private string _heroCpuLoadText = "—";
    [ObservableProperty] private double _heroCpuLoadPercent;
    [ObservableProperty] private string _heroCpuTempText = "Unavailable";
    [ObservableProperty] private string _heroCpuClockText = "—";

    [ObservableProperty] private string _heroGpuTitle = "Graphics";
    [ObservableProperty] private string _heroGpuSub = "Detecting…";
    [ObservableProperty] private string _heroGpuLoadText = "—";
    [ObservableProperty] private double _heroGpuLoadPercent;
    [ObservableProperty] private string _heroGpuTempText = "—";
    [ObservableProperty] private string _heroGpuVramText = "—";

    [ObservableProperty] private string _heroRamTitle = "Memory";
    [ObservableProperty] private string _heroRamSub = "Detecting…";
    [ObservableProperty] private string _heroRamLoadText = "—";
    [ObservableProperty] private double _heroRamLoadPercent;
    [ObservableProperty] private string _heroRamUsedText = "—";
    [ObservableProperty] private string _heroRamCommitText = "—";

    [ObservableProperty] private string _heroBoardTitle = "Mainboard & BIOS";
    [ObservableProperty] private string _heroBoardSub = "Detecting…";
    [ObservableProperty] private string _heroStorageTitle = "Storage";
    [ObservableProperty] private string _heroStorageSub = "Detecting…";
    [ObservableProperty] private string _heroBatteryTitle = "Battery";
    [ObservableProperty] private string _heroBatterySub = "Detecting…";

    // CPU Page summary properties
    [ObservableProperty] private string _cpuBrandTitle = "Processor";
    [ObservableProperty] private string _cpuArchitectureBadge = "x86-64";
    [ObservableProperty] private string _cpuPackageTempText = "Unavailable";
    [ObservableProperty] private string _cpuCoreMaxTempText = "Unavailable";
    [ObservableProperty] private string _cpuCoreAvgTempText = "Unavailable";
    [ObservableProperty] private string _cpuPackagePowerText = "Unavailable";
    [ObservableProperty] private string _cpuThermalZoneText = "Unavailable";
    [ObservableProperty] private string _cpuTotalLoadText = "—";
    [ObservableProperty] private double _cpuTotalLoadPercent;
    [ObservableProperty] private string _cpuAverageClockText = "—";

    // Memory Page summary properties
    [ObservableProperty] private string _memoryTotalText = "—";
    [ObservableProperty] private string _memoryUsedText = "—";
    [ObservableProperty] private string _memoryAvailableText = "—";
    [ObservableProperty] private string _memoryLoadText = "—";
    [ObservableProperty] private double _memoryLoadPercent;
    [ObservableProperty] private string _commitUsedText = "—";
    [ObservableProperty] private string _commitLimitText = "—";
    [ObservableProperty] private double _commitPercent;
    [ObservableProperty] private string _memoryPhysicalClockSummary = "—";

    // Storage / Battery summary
    [ObservableProperty] private BatteryCardViewModel? _batteryCard;
    [ObservableProperty] private bool _hasBattery;

    public MainWindowViewModel(
        IMonitoringService monitoringService,
        ISystemInventoryProvider inventoryProvider,
        IDiagnosticsService diagnostics,
        IReportExporter reportExporter,
        ISettingsStore settingsStore,
        IHistoryStore historyStore,
        IElevationService elevationService,
        ICpuIdentityProvider? cpuIdentityProvider = null,
        IDriverAccessService? driverAccessService = null,
        IUpdateService? updateService = null)
    {
        _monitoringService = monitoringService;
        _inventoryProvider = inventoryProvider;
        _diagnostics = diagnostics;
        _reportExporter = reportExporter;
        _settingsStore = settingsStore;
        _historyStore = historyStore;
        _elevationService = elevationService;
        _cpuIdentityProvider = cpuIdentityProvider;
        _driverAccessService = driverAccessService;
        _updateService = updateService;

        _isElevated = elevationService.IsElevated;
        _elevationStatusText = string.Empty;

        RefreshDriverStatus();

        _settings = settingsStore.Load();
        _refreshIntervalSeconds = _settings.RefreshIntervalSeconds;
        _historySampleIntervalSeconds = _settings.HistorySampleIntervalSeconds;
        _historyRetentionDays = _settings.HistoryRetentionDays;
        _temperatureUnit = _settings.TemperatureUnit;
        _appTheme = _settings.AppTheme;
        _minimizeToTrayOnClose = _settings.CloseToTray;
        _startMinimizedToTray = _settings.StartMinimizedToTray;
        _cpuTempWarningC = _settings.CpuTempWarningC;
        _gpuTempWarningC = _settings.GpuTempWarningC;
        _memoryLoadWarningPercent = _settings.MemoryLoadWarningPercent;
        _storageTempWarningC = _settings.StorageTempWarningC;
        _storageWearWarningPercent = _settings.StorageWearWarningPercent;
        _coreImbalanceWarningPercent = _settings.CoreImbalanceWarningPercent;
        _statusBrush = _warnBrush;
        _checkSensorCountBrush = _mutedBrush;
        _sidebarFooterText = $"v{AppVersionText} · Read-only telemetry";
        _settingsStatusText = $"Settings file: {_settingsStore.SettingsPath}";
        _monitoringService.StateUpdated += OnStateUpdated;

        ThemeManager.Apply(_appTheme);
        LoadCpuIdentity();
    }

    public IReadOnlyList<NavSectionItem> NavSections { get; } =
    [
        new(0, "Overview", "System summary & live health"),
        new(1, "CPU", "Specs, caches & per-core readings"),
        new(2, "Mainboard", "Motherboard, BIOS & OS"),
        new(3, "Memory & SPD", "RAM usage, slots & DDR rates"),
        new(4, "Graphics", "GPUs, clocks, VRAM & loads"),
        new(5, "Storage & Battery", "Disk health & battery wear"),
        new(6, "Sensors", "All live & unavailable sensors"),
        new(7, "Diagnostics", "Evidence-based findings"),
        new(8, "History", "SQLite trends & samples"),
        new(9, "Reports", "JSON, CSV, HTML & PDF export"),
        new(10, "Settings", "Polling, units & access"),
    ];

    public IReadOnlyList<string> AvailabilityFilters { get; } =
    [
        AllAvailability,
        "Live",
        "Check",
        "Unavailable",
    ];

    public ObservableCollection<ProviderStatusViewModel> Providers { get; } = [];
    public ObservableCollection<HardwareDeviceViewModel> Devices { get; } = [];
    public ObservableCollection<HardwareDeviceFilterOption> DeviceFilters { get; } = [HardwareDeviceFilterOption.All];
    public ObservableCollection<SensorRowViewModel> Sensors { get; } = [];
    public ObservableCollection<string> SensorTypeFilters { get; } = [AllSensorTypes];
    public ObservableCollection<InventorySectionViewModel> InventorySections { get; } = [];
    public ObservableCollection<QuickMetricViewModel> QuickMetrics { get; } = [];
    public ObservableCollection<QuickMetricViewModel> CompactMetrics { get; } = [];

    [ObservableProperty] private bool _isCompactMode;

    public bool IsFullMode => !IsCompactMode;

    partial void OnIsCompactModeChanged(bool value)
    {
        OnPropertyChanged(nameof(IsFullMode));
    }

    public ObservableCollection<DiagnosticFindingViewModel> Diagnostics { get; } = [];
    public ObservableCollection<HistorySensorOptionViewModel> HistorySensors { get; } = [];
    public ObservableCollection<HistoryPointViewModel> HistoryPoints { get; } = [];
    public ObservableCollection<HistoryCompareOptionViewModel> HistoryCompareOptions { get; } = [];

    // Structured spec-sheet style collections
    public ObservableCollection<KeyValueRowViewModel> CpuSpecRows { get; } = [];
    public ObservableCollection<CpuCacheCardViewModel> CpuCaches { get; } = [];
    public ObservableCollection<string> CpuInstructionSets { get; } = [];
    public ObservableCollection<CpuCoreRowViewModel> CpuCores { get; } = [];

    public ObservableCollection<KeyValueRowViewModel> MotherboardRows { get; } = [];
    public ObservableCollection<KeyValueRowViewModel> BiosRows { get; } = [];
    public ObservableCollection<KeyValueRowViewModel> SystemOsRows { get; } = [];

    public ObservableCollection<MemoryModuleCardViewModel> MemoryModules { get; } = [];
    public ObservableCollection<KeyValueRowViewModel> SpdProfileRows { get; } = [];

    public ObservableCollection<GpuCardViewModel> GpuCards { get; } = [];
    public ObservableCollection<StorageDiskCardViewModel> StorageDisks { get; } = [];

    public IReadOnlyList<HistoryRangeOption> HistoryRanges { get; } =
    [
        new("Last 5 minutes", TimeSpan.FromMinutes(5)),
        new("Last 15 minutes", TimeSpan.FromMinutes(15)),
        new("Last hour", TimeSpan.FromHours(1)),
        new("Last 6 hours", TimeSpan.FromHours(6)),
        new("Last 24 hours", TimeSpan.FromHours(24)),
    ];

    public string SelectedNavTitle => NavSections.Count > 0 && SelectedNavIndex >= 0 && SelectedNavIndex < NavSections.Count
        ? NavSections[SelectedNavIndex].Title
        : "Overview";

    public bool IsOverviewPage => SelectedNavIndex == 0;
    public bool IsCpuPage => SelectedNavIndex == 1;
    public bool IsMainboardPage => SelectedNavIndex == 2;
    public bool IsMemoryPage => SelectedNavIndex == 3;
    public bool IsGraphicsPage => SelectedNavIndex == 4;
    public bool IsStoragePage => SelectedNavIndex == 5;
    public bool IsSensorsPage => SelectedNavIndex == 6;
    public bool IsDiagnosticsPage => SelectedNavIndex == 7;
    public bool IsHistoryPage => SelectedNavIndex == 8;
    public bool IsReportsPage => SelectedNavIndex == 9;
    public bool IsSettingsPage => SelectedNavIndex == 10;

    public bool UseFahrenheit => string.Equals(TemperatureUnit, MonitoringSettings.FahrenheitUnit, StringComparison.OrdinalIgnoreCase);
    public string TemperatureUnitButtonText => UseFahrenheit ? "Units: °F" : "Units: °C";
    public string TemperatureUnitShortText => UseFahrenheit ? "°F" : "°C";

    public bool IsDarkThemeSelected => string.Equals(AppTheme, MonitoringSettings.DarkTheme, StringComparison.OrdinalIgnoreCase);
    public bool IsLightThemeSelected => !IsDarkThemeSelected;
    public string ThemeButtonText => IsDarkThemeSelected ? "Light mode" : "Dark mode";
    public string ThemeModeStatusText => IsLightThemeSelected ? "Light appearance" : "Dark appearance";

    // Selected states for the Settings option buttons (drives Button.option.active).
    public bool IsCelsiusSelected => !UseFahrenheit;
    public bool IsFahrenheitSelected => UseFahrenheit;
    public bool IsMinimizeToTrayOnSelected => MinimizeToTrayOnClose;
    public bool IsMinimizeToTrayOffSelected => !MinimizeToTrayOnClose;
    public bool IsStartMinimizedSelected => StartMinimizedToTray;
    public bool IsStartMinimizedOffSelected => !StartMinimizedToTray;
    public bool IsCpuTemp85Selected => CpuTempWarningC == 85;
    public bool IsCpuTemp90Selected => CpuTempWarningC == 90;
    public bool IsCpuTemp95Selected => CpuTempWarningC == 95;
    public bool IsGpuTemp80Selected => GpuTempWarningC == 80;
    public bool IsGpuTemp85Selected => GpuTempWarningC == 85;
    public bool IsGpuTemp90Selected => GpuTempWarningC == 90;
    public bool IsMemoryLoad80Selected => MemoryLoadWarningPercent == 80;
    public bool IsMemoryLoad90Selected => MemoryLoadWarningPercent == 90;
    public bool IsMemoryLoad95Selected => MemoryLoadWarningPercent == 95;
    public bool IsStorageTemp60Selected => StorageTempWarningC == 60;
    public bool IsStorageTemp70Selected => StorageTempWarningC == 70;
    public bool IsStorageTemp80Selected => StorageTempWarningC == 80;
    public bool IsStorageWear70Selected => StorageWearWarningPercent == 70;
    public bool IsStorageWear80Selected => StorageWearWarningPercent == 80;
    public bool IsStorageWear90Selected => StorageWearWarningPercent == 90;
    public bool IsCoreImbalance30Selected => CoreImbalanceWarningPercent == 30;
    public bool IsCoreImbalance50Selected => CoreImbalanceWarningPercent == 50;
    public bool IsCoreImbalance70Selected => CoreImbalanceWarningPercent == 70;
    public bool IsRefresh1Selected => RefreshIntervalSeconds == 1;
    public bool IsRefresh2Selected => RefreshIntervalSeconds == 2;
    public bool IsRefresh5Selected => RefreshIntervalSeconds == 5;
    public bool IsRefresh10Selected => RefreshIntervalSeconds == 10;
    public bool IsHistorySample10Selected => HistorySampleIntervalSeconds == 10;
    public bool IsHistorySample30Selected => HistorySampleIntervalSeconds == 30;
    public bool IsHistorySample60Selected => HistorySampleIntervalSeconds == 60;
    public bool IsHistoryRetention7Selected => HistoryRetentionDays == 7;
    public bool IsHistoryRetention14Selected => HistoryRetentionDays == 14;
    public bool IsHistoryRetention30Selected => HistoryRetentionDays == 30;

    public bool ShowElevationAction => !IsElevated;

    public string CpuAccessBannerText => IsElevated
        ? "Per-core CPU temperature sensors did not report values in this environment. The system thermal zone card shows a live firmware-level reading, not a per-core die temperature."
        : "Per-core CPU temperatures, package power and some clocks require administrator access. Restart Deep Hardware Monitor as administrator to unlock detailed CPU telemetry. Live per-core clocks and the system thermal zone are still shown below; the zone is a firmware-level system reading, not a per-core die temperature.";

    public string AccessStatusText => IsElevated
        ? IsPawnIoAccessible
            ? "Administrator access is active. Detailed CPU temperatures, clocks and power sensors are enabled when supported by this hardware."
            : "Administrator access is active, but detailed CPU sensors are not available in this environment. Live CPU clocks and the system thermal zone are still available."
        : "Running with standard permissions. Restart as administrator to unlock detailed CPU temperatures, clocks and power.";

    public string RefreshIntervalText => $"{RefreshIntervalSeconds} s";
    public string HistorySampleIntervalText => $"{HistorySampleIntervalSeconds} s";
    public string HistoryRetentionText => $"{HistoryRetentionDays} days";
    public string HistoryDatabasePath => _historyStore.DatabasePath;
    public string ReportsDirectoryText => _reportExporter.OutputDirectory;
    public string SettingsPathText => _settingsStore.SettingsPath;
    public string AppVersionText { get; } = ResolveAppVersion();

    public async Task StartAsync()
    {
        if (_started)
        {
            return;
        }

        _started = true;

        try
        {
            SetStatus("Initializing hardware providers…", string.Empty, _warnBrush);
            await _monitoringService.InitializeAsync(_cts.Token);
            await _monitoringService.RefreshAsync(_cts.Token);
            ApplySnapshot();
            PromptForAdminIfNeeded();
            await InitializeHistoryAsync();
            await LoadInventoryAsync();

            _lastLoopRefresh = DateTimeOffset.UtcNow;
            while (!_cts.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), _cts.Token);
                if (IsPaused)
                {
                    continue;
                }

                if (DateTimeOffset.UtcNow - _lastLoopRefresh < TimeSpan.FromSeconds(RefreshIntervalSeconds))
                {
                    continue;
                }

                await _monitoringService.RefreshAsync(_cts.Token);
                _lastLoopRefresh = DateTimeOffset.UtcNow;
                await MaybeRecordHistoryAsync();
            }
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            SetStatus("Monitoring error", ex.Message, _errorBrush);
        }
    }

    [RelayCommand]
    private void SelectNav(string? indexText)
    {
        if (int.TryParse(indexText, out var index) && index >= 0 && index < NavSections.Count)
        {
            SelectedNavIndex = index;
        }
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsRefreshing)
        {
            return;
        }

        try
        {
            IsRefreshing = true;
            RefreshDriverStatus();
            await _monitoringService.RefreshAsync(_cts.Token);
            ApplySnapshot();
            await MaybeRecordHistoryAsync();
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            SetStatus("Refresh failed", ex.Message, _errorBrush);
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private void ToggleCompactMode()
    {
        IsCompactMode = !IsCompactMode;
    }

    [RelayCommand]
    private void TogglePause()
    {
        IsPaused = !IsPaused;
        PauseButtonText = IsPaused ? "Resume" : "Pause";
        if (IsPaused)
        {
            SetStatus("Monitoring paused", "Last values remain visible", _warnBrush);
        }
        else
        {
            UpdateProviderStatus(_monitoringService.ProviderStatuses);
        }

        UpdateTrayTooltipText();
    }

    [RelayCommand]
    private void ToggleTemperatureUnit()
    {
        TemperatureUnit = UseFahrenheit ? MonitoringSettings.CelsiusUnit : MonitoringSettings.FahrenheitUnit;
    }

    [RelayCommand]
    private void SetTemperatureUnit(string? unit)
    {
        TemperatureUnit = string.Equals(unit, MonitoringSettings.FahrenheitUnit, StringComparison.OrdinalIgnoreCase)
            ? MonitoringSettings.FahrenheitUnit
            : MonitoringSettings.CelsiusUnit;
    }

    [RelayCommand]
    private void SetTheme(string? theme)
    {
        AppTheme = string.Equals(theme, MonitoringSettings.LightTheme, StringComparison.OrdinalIgnoreCase)
            ? MonitoringSettings.LightTheme
            : MonitoringSettings.DarkTheme;
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        AppTheme = IsDarkThemeSelected ? MonitoringSettings.LightTheme : MonitoringSettings.DarkTheme;
    }

    [RelayCommand]
    private void SetRefreshInterval(string? seconds)
    {
        if (int.TryParse(seconds, out var value))
        {
            RefreshIntervalSeconds = value;
        }
    }

    [RelayCommand]
    private void SetHistorySampleInterval(string? seconds)
    {
        if (int.TryParse(seconds, out var value))
        {
            HistorySampleIntervalSeconds = value;
        }
    }

    [RelayCommand]
    private void SetMinimizeToTray(string? value)
    {
        MinimizeToTrayOnClose = string.Equals(value, "on", StringComparison.OrdinalIgnoreCase);
    }

    [RelayCommand]
    private void SetStartMinimized(string? value)
    {
        StartMinimizedToTray = string.Equals(value, "on", StringComparison.OrdinalIgnoreCase);
    }

    [RelayCommand]
    private async Task CheckForUpdatesAsync()
    {
        if (IsCheckingUpdates)
        {
            return;
        }

        if (_updateService is null)
        {
            UpdateStatusText = "Update checking is not available in this build.";
            return;
        }

        try
        {
            IsCheckingUpdates = true;
            UpdateStatusText = "Checking for updates…";
            var result = await _updateService.CheckAsync(_cts.Token);
            UpdateStatusText = result.Message;
            if (result.Status == UpdateCheckStatus.UpdateAvailable && result.Update is { } update)
            {
                HasAvailableUpdate = true;
                AvailableUpdateTitle = $"Version {update.VersionText} available";
                AvailableUpdateNotes = update.Notes ?? "A newer version is available on the official download page.";
                _availableUpdateDownloadUrl = update.DownloadUrl;
            }
            else
            {
                HasAvailableUpdate = false;
                AvailableUpdateTitle = string.Empty;
                AvailableUpdateNotes = string.Empty;
                _availableUpdateDownloadUrl = null;
            }
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            UpdateStatusText = $"Update check failed: {ex.Message}";
        }
        finally
        {
            IsCheckingUpdates = false;
        }
    }

    [RelayCommand]
    private void OpenUpdateDownload()
    {
        if (string.IsNullOrWhiteSpace(_availableUpdateDownloadUrl))
        {
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = _availableUpdateDownloadUrl,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            UpdateStatusText = $"Could not open the update download link: {ex.Message}";
        }
    }

    [RelayCommand]
    private void SetDiagnosticThreshold(string? spec)
    {
        if (string.IsNullOrWhiteSpace(spec))
        {
            return;
        }

        var parts = spec.Split(':', 2);
        if (parts.Length != 2 || !int.TryParse(parts[1], out var value))
        {
            return;
        }

        switch (parts[0])
        {
            case "cpu":
                CpuTempWarningC = value;
                break;
            case "gpu":
                GpuTempWarningC = value;
                break;
            case "memory":
                MemoryLoadWarningPercent = value;
                break;
            case "storage-temp":
                StorageTempWarningC = value;
                break;
            case "storage-wear":
                StorageWearWarningPercent = value;
                break;
            case "imbalance":
                CoreImbalanceWarningPercent = value;
                break;
        }
    }

    [RelayCommand]
    private void SetHistoryRetention(string? days)
    {
        if (int.TryParse(days, out var value))
        {
            HistoryRetentionDays = value;
        }
    }

    [RelayCommand]
    private void DismissAdminPrompt()
    {
        ShowAdminPrompt = false;
    }

    private void PromptForAdminIfNeeded()
    {
        if (IsElevated || _adminPromptShown)
        {
            return;
        }

        _adminPromptShown = true;
        ShowAdminPrompt = true;
    }

    [RelayCommand]
    private async Task RestartElevatedAsync()
    {
        ShowAdminPrompt = false;
        if (IsElevated)
        {
            return;
        }

        try
        {
            var started = await _elevationService.TryRestartElevatedAsync(_cts.Token);
            if (started)
            {
                ElevationStatusText = "Restarting with administrator rights…";
                if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                {
                    desktop.Shutdown();
                }
            }
            else
            {
                ElevationStatusText = "Administrator restart was cancelled. Continuing with limited readings.";
            }
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            ElevationStatusText = $"Could not restart with administrator rights: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ReinitializeProvidersAsync()
    {
        RefreshDriverStatus();
        await _monitoringService.InitializeAsync(_cts.Token);
        await _monitoringService.RefreshAsync(_cts.Token);
        ApplySnapshot();
    }

    [RelayCommand]
    private async Task RefreshHistoryAsync() => await ReloadHistoryAsync();

    [RelayCommand]
    private async Task ReloadInventoryAsync()
    {
        await LoadInventoryAsync();
    }

    [RelayCommand]
    private async Task ExportJsonAsync() => await ExportAsync(ReportFormat.Json);

    [RelayCommand]
    private async Task ExportCsvAsync() => await ExportAsync(ReportFormat.Csv);

    [RelayCommand]
    private async Task ExportPdfAsync() => await ExportAsync(ReportFormat.Pdf);

    [RelayCommand]
    private async Task ExportHtmlAsync() => await ExportAsync(ReportFormat.Html);

    [RelayCommand]
    private void OpenReportsFolder()
    {
        try
        {
            Directory.CreateDirectory(_reportExporter.OutputDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = _reportExporter.OutputDirectory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            ReportStatusText = $"Could not open folder: {ex.Message}";
        }
    }

    partial void OnSelectedNavIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsOverviewPage));
        OnPropertyChanged(nameof(IsCpuPage));
        OnPropertyChanged(nameof(IsMainboardPage));
        OnPropertyChanged(nameof(IsMemoryPage));
        OnPropertyChanged(nameof(IsGraphicsPage));
        OnPropertyChanged(nameof(IsStoragePage));
        OnPropertyChanged(nameof(IsSensorsPage));
        OnPropertyChanged(nameof(IsDiagnosticsPage));
        OnPropertyChanged(nameof(IsHistoryPage));
        OnPropertyChanged(nameof(IsReportsPage));
        OnPropertyChanged(nameof(IsSettingsPage));
        OnPropertyChanged(nameof(SelectedNavTitle));
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSelectedSensorTypeChanged(string value) => ApplyFilter();

    partial void OnSelectedAvailabilityFilterChanged(string value) => ApplyFilter();

    partial void OnSelectedDeviceFilterChanged(HardwareDeviceFilterOption? value) => ApplyFilter();

    partial void OnSelectedHistorySensorChanged(HistorySensorOptionViewModel? value) => _ = ReloadHistoryAsync();

    partial void OnSelectedHistoryCompareChanged(HistoryCompareOptionViewModel? value) => _ = ReloadHistoryAsync();

    partial void OnSelectedHistoryRangeChanged(HistoryRangeOption value) => _ = ReloadHistoryAsync();

    partial void OnMinimizeToTrayOnCloseChanged(bool value)
    {
        OnPropertyChanged(nameof(IsMinimizeToTrayOnSelected));
        OnPropertyChanged(nameof(IsMinimizeToTrayOffSelected));
        PersistSettings();
    }

    partial void OnStartMinimizedToTrayChanged(bool value)
    {
        OnPropertyChanged(nameof(IsStartMinimizedSelected));
        OnPropertyChanged(nameof(IsStartMinimizedOffSelected));
        PersistSettings();
    }

    partial void OnCpuTempWarningCChanged(int value)
    {
        OnPropertyChanged(nameof(IsCpuTemp85Selected));
        OnPropertyChanged(nameof(IsCpuTemp90Selected));
        OnPropertyChanged(nameof(IsCpuTemp95Selected));
        PersistSettings();
    }

    partial void OnGpuTempWarningCChanged(int value)
    {
        OnPropertyChanged(nameof(IsGpuTemp80Selected));
        OnPropertyChanged(nameof(IsGpuTemp85Selected));
        OnPropertyChanged(nameof(IsGpuTemp90Selected));
        PersistSettings();
    }

    partial void OnMemoryLoadWarningPercentChanged(int value)
    {
        OnPropertyChanged(nameof(IsMemoryLoad80Selected));
        OnPropertyChanged(nameof(IsMemoryLoad90Selected));
        OnPropertyChanged(nameof(IsMemoryLoad95Selected));
        PersistSettings();
    }

    partial void OnStorageTempWarningCChanged(int value)
    {
        OnPropertyChanged(nameof(IsStorageTemp60Selected));
        OnPropertyChanged(nameof(IsStorageTemp70Selected));
        OnPropertyChanged(nameof(IsStorageTemp80Selected));
        PersistSettings();
    }

    partial void OnStorageWearWarningPercentChanged(int value)
    {
        OnPropertyChanged(nameof(IsStorageWear70Selected));
        OnPropertyChanged(nameof(IsStorageWear80Selected));
        OnPropertyChanged(nameof(IsStorageWear90Selected));
        PersistSettings();
    }

    partial void OnCoreImbalanceWarningPercentChanged(int value)
    {
        OnPropertyChanged(nameof(IsCoreImbalance30Selected));
        OnPropertyChanged(nameof(IsCoreImbalance50Selected));
        OnPropertyChanged(nameof(IsCoreImbalance70Selected));
        PersistSettings();
    }

    partial void OnTemperatureUnitChanged(string value)
    {
        OnPropertyChanged(nameof(UseFahrenheit));
        OnPropertyChanged(nameof(TemperatureUnitButtonText));
        OnPropertyChanged(nameof(TemperatureUnitShortText));
        OnPropertyChanged(nameof(IsCelsiusSelected));
        OnPropertyChanged(nameof(IsFahrenheitSelected));
        PersistSettings();
        ApplySnapshot();
        _ = ReloadHistoryAsync();
    }

    partial void OnAppThemeChanged(string value)
    {
        var normalized = ThemeManager.Normalize(value);
        if (!string.Equals(value, normalized, StringComparison.Ordinal))
        {
            AppTheme = normalized;
            return;
        }

        OnPropertyChanged(nameof(IsDarkThemeSelected));
        OnPropertyChanged(nameof(IsLightThemeSelected));
        OnPropertyChanged(nameof(ThemeButtonText));
        OnPropertyChanged(nameof(ThemeModeStatusText));
        PersistSettings();
        ThemeManager.Apply(normalized);
        ApplySnapshot();
        _ = ReloadHistoryAsync();
    }

    partial void OnRefreshIntervalSecondsChanged(int value)
    {
        if (value < MonitoringSettings.MinimumRefreshSeconds || value > MonitoringSettings.MaximumRefreshSeconds)
        {
            RefreshIntervalSeconds = MonitoringSettings.DefaultRefreshSeconds;
            return;
        }

        OnPropertyChanged(nameof(RefreshIntervalText));
        OnPropertyChanged(nameof(IsRefresh1Selected));
        OnPropertyChanged(nameof(IsRefresh2Selected));
        OnPropertyChanged(nameof(IsRefresh5Selected));
        OnPropertyChanged(nameof(IsRefresh10Selected));
        PersistSettings();
    }

    partial void OnHistorySampleIntervalSecondsChanged(int value)
    {
        if (value < MonitoringSettings.MinimumHistorySampleSeconds || value > MonitoringSettings.MaximumHistorySampleSeconds)
        {
            HistorySampleIntervalSeconds = MonitoringSettings.DefaultHistorySampleSeconds;
            return;
        }

        OnPropertyChanged(nameof(HistorySampleIntervalText));
        OnPropertyChanged(nameof(IsHistorySample10Selected));
        OnPropertyChanged(nameof(IsHistorySample30Selected));
        OnPropertyChanged(nameof(IsHistorySample60Selected));
        PersistSettings();
    }

    partial void OnHistoryRetentionDaysChanged(int value)
    {
        if (value < MonitoringSettings.MinimumHistoryRetentionDays || value > MonitoringSettings.MaximumHistoryRetentionDays)
        {
            HistoryRetentionDays = MonitoringSettings.DefaultHistoryRetentionDays;
            return;
        }

        OnPropertyChanged(nameof(HistoryRetentionText));
        OnPropertyChanged(nameof(IsHistoryRetention7Selected));
        OnPropertyChanged(nameof(IsHistoryRetention14Selected));
        OnPropertyChanged(nameof(IsHistoryRetention30Selected));
        PersistSettings();
        _ = PruneHistoryAsync();
    }

    public void Dispose()
    {
        _monitoringService.StateUpdated -= OnStateUpdated;
        _cts.Cancel();
        _cts.Dispose();
    }

    private void RefreshDriverStatus()
    {
        if (_driverAccessService is null)
        {
            IsPawnIoInstalled = false;
            IsPawnIoAccessible = false;
            NotifyAccessBindings();
            return;
        }

        _driverAccessService.Refresh();
        IsPawnIoInstalled = _driverAccessService.IsPawnIoInstalled;
        IsPawnIoAccessible = IsPawnIoInstalled && _driverAccessService.IsPawnIoAccessible;
        NotifyAccessBindings();
    }

    private void NotifyAccessBindings()
    {
        OnPropertyChanged(nameof(AccessStatusText));
        OnPropertyChanged(nameof(CpuAccessBannerText));
        OnPropertyChanged(nameof(ShowElevationAction));
        OnPropertyChanged(nameof(ElevationStatusText));
    }

    private void LoadCpuIdentity()
    {
        if (_cpuIdentityProvider is null)
        {
            return;
        }

        try
        {
            _cpuIdentity = _cpuIdentityProvider.ReadIdentity();
            CpuBrandTitle = _cpuIdentity.BrandName;
            CpuArchitectureBadge = _cpuIdentity.Architecture;
            HeroCpuTitle = _cpuIdentity.BrandName;
            HeroCpuSub = $"{_cpuIdentity.PhysicalCores}C / {_cpuIdentity.LogicalProcessors}T · {_cpuIdentity.Architecture}";

            CpuSpecRows.Clear();
            CpuSpecRows.Add(new("Processor Name", _cpuIdentity.BrandName));
            CpuSpecRows.Add(new("Vendor", _cpuIdentity.Vendor));
            CpuSpecRows.Add(new("Architecture", _cpuIdentity.Architecture));
            CpuSpecRows.Add(new("Family / Model / Stepping", $"0x{_cpuIdentity.Family:X} ({_cpuIdentity.Family}) / 0x{_cpuIdentity.Model:X} ({_cpuIdentity.Model}) / {_cpuIdentity.Stepping}"));
            CpuSpecRows.Add(new("Processor Signature", _cpuIdentity.ProcessorSignatureHex));
            CpuSpecRows.Add(new("Topology", _cpuIdentity.IsHybrid
                ? $"{_cpuIdentity.PhysicalCores} Cores ({_cpuIdentity.PerformanceCoreCount} P-Cores + {_cpuIdentity.EfficiencyCoreCount} E-Cores) / {_cpuIdentity.LogicalProcessors} Threads"
                : $"{_cpuIdentity.PhysicalCores} Physical Cores / {_cpuIdentity.LogicalProcessors} Threads"));
            CpuSpecRows.Add(new("Base / Max Boost / Bus", string.Join(" · ",
                new[]
                {
                    _cpuIdentity.BaseClockMhz is { } b ? $"Base {b} MHz" : null,
                    _cpuIdentity.MaxTurboClockMhz is { } m ? $"Max {m} MHz" : null,
                    _cpuIdentity.BusClockMhz is { } bus ? $"BCLK {bus} MHz" : null,
                }.Where(s => s is not null) is var parts && parts.Any() ? parts : ["Not reported"])));
            CpuSpecRows.Add(new("Virtualization", _cpuIdentity.VirtualizationSupported ? "Supported (VMX/SVM)" : "Not reported"));

            CpuCaches.Clear();
            foreach (var cache in _cpuIdentity.Caches)
            {
                var title = $"L{cache.Level} {cache.CacheType}";
                var sizeText = cache.SizeKilobytes >= 1024
                    ? $"{cache.SizeKilobytes / 1024d:0.##} MB"
                    : $"{cache.SizeKilobytes} KB";
                var detail = $"{cache.Ways}-way · {cache.LineSizeBytes} B line · {cache.SharedByThreads}T shared";
                CpuCaches.Add(new CpuCacheCardViewModel(title, sizeText, detail));
            }

            CpuInstructionSets.Clear();
            foreach (var flag in _cpuIdentity.InstructionSets)
            {
                CpuInstructionSets.Add(flag);
            }
        }
        catch
        {
            // Processor identification failure degrades gracefully to inventory values.
        }
    }

    private void OnStateUpdated(object? sender, EventArgs e)
    {
        // Coalesce bursts of provider updates into one UI pass.
        if (System.Threading.Interlocked.Exchange(ref _applyScheduled, 1) == 1)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            System.Threading.Interlocked.Exchange(ref _applyScheduled, 0);
            ApplySnapshot();
        });
    }

    private void ApplySnapshot()
    {
        var statuses = _monitoringService.ProviderStatuses;
        var devices = _monitoringService.Devices;
        var readings = _monitoringService.LatestReadings;
        var updatedAt = _monitoringService.LastUpdated ?? DateTimeOffset.UtcNow;

        Providers.Clear();
        foreach (var status in statuses)
        {
            Providers.Add(new ProviderStatusViewModel(status));
        }

        Devices.Clear();
        var hardwareNames = new Dictionary<string, string>(StringComparer.Ordinal);
        var hardwareCategories = new Dictionary<string, HardwareCategory>(StringComparer.Ordinal);
        foreach (var device in devices)
        {
            Devices.Add(new HardwareDeviceViewModel(device));
            hardwareNames[device.HardwareId] = device.Name;
            hardwareCategories[device.HardwareId] = device.Category;
        }

        UpdateDeviceFilters(devices);

        if (_lastSessionUpdate != _monitoringService.LastUpdated)
        {
            foreach (var reading in readings)
            {
                UpdateSessionStatistics(reading);
            }

            _lastSessionUpdate = _monitoringService.LastUpdated;
        }

        var selectedSensorId = SelectedSensorRow?.SensorId;
        _allSensors.Clear();
        foreach (var reading in readings)
        {
            _sessionStats.TryGetValue(reading.SensorId, out var statistics);
            var hardwareName = hardwareNames.TryGetValue(reading.HardwareId, out var name)
                ? name
                : reading.HardwareId;
            _allSensors.Add(new SensorRowViewModel(
                reading,
                hardwareName,
                statistics?.Minimum,
                statistics?.Maximum,
                statistics?.Count ?? 0,
                UseFahrenheit));
        }

        UpdateSensorTypes(readings);
        ApplyFilter();
        if (selectedSensorId is not null)
        {
            SelectedSensorRow = Sensors.FirstOrDefault(s => s.SensorId == selectedSensorId);
        }

        LastUpdatedText = _monitoringService.LastUpdated is { } updated
            ? updated.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)
            : "—";

        var available = readings.Count(reading => reading.IsAvailable);
        var stale = readings.Count(reading => reading.IsAvailable && reading.IsStale);
        var suspect = readings.Count(reading => reading.Quality == ReadingQuality.SuspectZero);
        var unavailable = readings.Count - available;
        CountsText = $"{readings.Count} sensors · {available} live · {unavailable} unavailable"
            + (stale > 0 ? $" · {stale} stale" : string.Empty)
            + (suspect > 0 ? $" · {suspect} check" : string.Empty);
        LiveSensorCountText = available.ToString(CultureInfo.InvariantCulture);
        UnavailableSensorCountText = unavailable.ToString(CultureInfo.InvariantCulture);
        CheckSensorCountText = suspect.ToString(CultureInfo.InvariantCulture);
        CheckSensorCountBrush = suspect > 0 ? _warnBrush : _mutedBrush;
        SidebarFooterText = $"v{AppVersionText} · {readings.Count} sensors · Read-only";

        UpdateProviderStatus(statuses);
        UpdateDiagnostics(statuses, devices, readings, updatedAt, hardwareNames);
        UpdateQuickMetrics(readings, hardwareNames, hardwareCategories);
        UpdateCpuView(readings, devices);
        UpdateMemoryLiveView(readings);
        UpdateGpuCards(readings, devices);
        UpdateBatteryCard(readings);
        UpdateSystemBanner();
    }

    private void UpdateDeviceFilters(IReadOnlyList<HardwareDevice> devices)
    {
        var currentId = SelectedDeviceFilter?.HardwareId;
        var desired = new List<HardwareDeviceFilterOption> { HardwareDeviceFilterOption.All };
        desired.AddRange(devices.Select(d => new HardwareDeviceFilterOption(d.HardwareId, d.Name, d.Category.ToString())));

        if (!DeviceFilters.Select(d => d.HardwareId).SequenceEqual(desired.Select(d => d.HardwareId), StringComparer.Ordinal))
        {
            DeviceFilters.Clear();
            foreach (var item in desired)
            {
                DeviceFilters.Add(item);
            }
        }

        var match = DeviceFilters.FirstOrDefault(d => d.HardwareId == currentId) ?? HardwareDeviceFilterOption.All;
        if (!ReferenceEquals(SelectedDeviceFilter, match))
        {
            SelectedDeviceFilter = match;
        }
    }

    private void UpdateCpuView(IReadOnlyList<SensorReading> readings, IReadOnlyList<HardwareDevice> devices)
    {
        var cpuDeviceIds = devices
            .Where(d => d.Category == HardwareCategory.Cpu)
            .Select(d => d.HardwareId)
            .ToHashSet(StringComparer.Ordinal);
        var cpuReadings = readings.Where(r => cpuDeviceIds.Contains(r.HardwareId)).ToList();

        var pkgTemp = cpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Temperature && r.Name == "CPU Package");
        var coreMaxTemp = cpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Temperature && r.Name == "Core Max");
        var coreAvgTemp = cpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Temperature && r.Name == "Core Average");
        var pkgPower = cpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Power && r.Name == "CPU Package");
        var totalLoad = cpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Load && r.Name == "CPU Total");
        var avgClock = cpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Clock && r.Name == "CPU Average Clock");
        var thermalZone = cpuReadings.FirstOrDefault(r =>
            r.SensorType == SensorTypes.Temperature && r.Provider == WindowsThermalProviderId);

        var msrUnavailable = IsElevated ? "Unavailable" : "Admin needed";
        CpuPackageTempText = pkgTemp is { IsAvailable: true } ? FormatReadingWithUnit(pkgTemp, msrUnavailable) : msrUnavailable;
        CpuCoreMaxTempText = coreMaxTemp is { IsAvailable: true } ? FormatReadingWithUnit(coreMaxTemp, msrUnavailable) : msrUnavailable;
        CpuCoreAvgTempText = coreAvgTemp is { IsAvailable: true } ? FormatReadingWithUnit(coreAvgTemp, msrUnavailable) : msrUnavailable;
        CpuThermalZoneText = FormatReadingWithUnit(thermalZone, "Unavailable");
        CpuPackagePowerText = pkgPower is null || !pkgPower.IsAvailable
            ? msrUnavailable
            : pkgPower.Quality == ReadingQuality.SuspectZero
                ? $"{ReadingDisplay.Value(pkgPower, UseFahrenheit)} {pkgPower.Unit} (Check)"
                : FormatReadingWithUnit(pkgPower, "Unavailable");

        CpuTotalLoadPercent = totalLoad is { IsAvailable: true, Value: { } loadVal } ? Math.Clamp(loadVal, 0, 100) : 0;
        CpuTotalLoadText = totalLoad is { IsAvailable: true, Value: { } lv } ? $"{lv:0.#} %" : "—";
        CpuAverageClockText = FormatReadingWithUnit(avgClock, "—");

        // The system thermal zone is a firmware-level proxy and must not hide the fact that
        // true per-core/package temperatures still require elevated sensor access.
        var hasAnyCpuMsrTemp = cpuReadings.Any(r =>
            r.SensorType == SensorTypes.Temperature
            && r.IsAvailable
            && r.Provider != WindowsThermalProviderId);
        ShowCpuAccessBanner = !hasAnyCpuMsrTemp;
        OnPropertyChanged(nameof(CpuAccessBannerText));
        OnPropertyChanged(nameof(ShowElevationAction));
        OnPropertyChanged(nameof(AccessStatusText));

        // Build Per-Core Telemetry Rows
        CpuCores.Clear();
        var cores = _cpuIdentity?.Cores ?? [];
        if (cores.Count > 0)
        {
            foreach (var core in cores)
            {
                var tempReading = cpuReadings.FirstOrDefault(r =>
                    r.SensorType == SensorTypes.Temperature &&
                    (string.Equals(r.Name, core.Label, StringComparison.OrdinalIgnoreCase)
                     || string.Equals(r.Name, $"CPU Core #{core.CoreIndex}", StringComparison.OrdinalIgnoreCase)));

                var tjMaxReading = cpuReadings.FirstOrDefault(r =>
                    r.SensorType == SensorTypes.Temperature &&
                    string.Equals(r.Name, $"{core.Label} Distance to TjMax", StringComparison.OrdinalIgnoreCase));

                // Prefer hardware clock when available; fall back to live system clock counters.
                var lhmClock = cpuReadings.FirstOrDefault(r =>
                    r.Provider != ProviderNames.WindowsCpuProviderId &&
                    r.SensorType == SensorTypes.Clock &&
                    string.Equals(r.Name, core.Label, StringComparison.OrdinalIgnoreCase) &&
                    r.IsAvailable);
                var pdhClock = cpuReadings.FirstOrDefault(r =>
                    r.Provider == ProviderNames.WindowsCpuProviderId &&
                    r.SensorType == SensorTypes.Clock &&
                    string.Equals(r.Name, core.Label, StringComparison.OrdinalIgnoreCase));
                var clockReading = lhmClock ?? pdhClock;

                // Load: match "CPU Core #N" or average/max of threads "CPU Core #N Thread #*"
                var directLoad = cpuReadings.FirstOrDefault(r =>
                    r.SensorType == SensorTypes.Load &&
                    string.Equals(r.Name, $"CPU Core #{core.CoreIndex}", StringComparison.OrdinalIgnoreCase) &&
                    r.IsAvailable);
                var threadLoads = cpuReadings.Where(r =>
                    r.SensorType == SensorTypes.Load &&
                    r.Name.StartsWith($"CPU Core #{core.CoreIndex} Thread ", StringComparison.OrdinalIgnoreCase) &&
                    r.IsAvailable &&
                    r.Value.HasValue).ToList();

                double? coreLoadVal = directLoad?.Value ?? (threadLoads.Count > 0 ? threadLoads.Average(t => t.Value!.Value) : null);

                double? tempCelsius = tempReading is { IsAvailable: true, Value: { } tv } ? tv : null;
                var hasTemp = tempCelsius.HasValue;
                var tempText = hasTemp
                    ? ReadingDisplay.FormatNumber(tempCelsius!.Value, Units.Celsius, UseFahrenheit)
                    : IsElevated ? "Unavailable" : "Admin needed";
                var tempBarPercent = tempCelsius is { } c ? Math.Clamp(c, 0, 100) : 0;
                var tempBrush = ReadingDisplay.TemperatureBrush(tempCelsius);

                var tjMaxText = tjMaxReading is { IsAvailable: true, Value: { } tj }
                    ? $"{ReadingDisplay.ConvertValue(tj, Units.Celsius, UseFahrenheit):0.#} {(UseFahrenheit ? "°F" : "°C")} headroom"
                    : "—";

                SessionStat? tempStat = null;
                if (tempReading is not null)
                {
                    _sessionStats.TryGetValue(tempReading.SensorId, out tempStat);
                }

                var minTempText = tempStat?.Minimum is { } minT
                    ? ReadingDisplay.FormatNumber(minT, Units.Celsius, UseFahrenheit)
                    : "—";
                var maxTempText = tempStat?.Maximum is { } maxT
                    ? ReadingDisplay.FormatNumber(maxT, Units.Celsius, UseFahrenheit)
                    : "—";

                var clockText = clockReading is { IsAvailable: true, Value: { } clk }
                    ? $"{clk:0} MHz"
                    : "Unavailable";
                var clockSource = clockReading is null
                    ? "—"
                    : clockReading.Provider == ProviderNames.WindowsCpuProviderId ? "System counter" : "CPU sensor";

                var loadText = coreLoadVal is { } l ? $"{l:0.#} %" : "—";
                var loadPercent = coreLoadVal is { } lp ? Math.Clamp(lp, 0, 100) : 0;

                var threadsText = core.LogicalProcessorIndices.Count > 0
                    ? string.Join(" · ", core.LogicalProcessorIndices.Select(t => $"T{t}"))
                    : "—";

                var displayCoreLabel = core.Label.Replace(" #", " ", StringComparison.Ordinal);

                var coreBadge = core.CoreClass switch
                {
                    "P-Core" => "P-CORE",
                    "E-Core" => "E-CORE",
                    _ => "CORE",
                };

                var tooltip = $"{core.Label} ({threadsText})\n"
                    + $"Temp: {(tempReading?.AvailabilityNote ?? (hasTemp ? "Live CPU temperature" : "Unavailable"))}\n"
                    + $"Clock: {clockReading?.AvailabilityNote ?? "Unavailable"}\n"
                    + $"Load: {loadText}";

                CpuCores.Add(new CpuCoreRowViewModel(
                    displayCoreLabel,
                    coreBadge,
                    threadsText,
                    tempText,
                    tempBarPercent,
                    tempBrush,
                    hasTemp,
                    tjMaxText,
                    minTempText,
                    maxTempText,
                    clockText,
                    clockSource,
                    loadText,
                    loadPercent,
                    tooltip));
            }
        }

        // Hero CPU values
        HeroCpuLoadPercent = CpuTotalLoadPercent;
        HeroCpuLoadText = CpuTotalLoadText;
        HeroCpuTempText = hasAnyCpuMsrTemp
            ? (pkgTemp is { IsAvailable: true } ? FormatReadingWithUnit(pkgTemp, "—") : FormatReadingWithUnit(coreMaxTemp, "—"))
            : thermalZone is { IsAvailable: true }
                ? $"{FormatReadingWithUnit(thermalZone, "—")} Zone"
                : IsElevated ? "Unavailable" : "Admin needed";
        HeroCpuClockText = CpuAverageClockText;
    }

    private void UpdateMemoryLiveView(IReadOnlyList<SensorReading> readings)
    {
        var total = readings.FirstOrDefault(r => r.SensorId == "windows-memory:memory/total");
        var avail = readings.FirstOrDefault(r => r.SensorId == "windows-memory:memory/available");
        var used = readings.FirstOrDefault(r => r.SensorId == "windows-memory:memory/used");
        var load = readings.FirstOrDefault(r => r.SensorId == "windows-memory:memory/load");
        var cLimit = readings.FirstOrDefault(r => r.SensorId == "windows-memory:commit/limit");
        var cUsed = readings.FirstOrDefault(r => r.SensorId == "windows-memory:commit/used");

        MemoryTotalText = FormatReadingWithUnit(total, "—");
        MemoryUsedText = FormatReadingWithUnit(used, "—");
        MemoryAvailableText = FormatReadingWithUnit(avail, "—");
        MemoryLoadPercent = load is { IsAvailable: true, Value: { } lv } ? Math.Clamp(lv, 0, 100) : 0;
        MemoryLoadText = load is { IsAvailable: true, Value: { } l } ? $"{l:0.#} %" : "—";

        CommitUsedText = FormatReadingWithUnit(cUsed, "—");
        CommitLimitText = FormatReadingWithUnit(cLimit, "—");
        CommitPercent = cUsed is { IsAvailable: true, Value: { } cu } && cLimit is { IsAvailable: true, Value: > 0 } cl
            ? Math.Clamp(cu / cl.Value!.Value * 100.0, 0, 100)
            : 0;

        HeroRamLoadPercent = MemoryLoadPercent;
        HeroRamLoadText = MemoryLoadText;
        HeroRamUsedText = total is { IsAvailable: true } && used is { IsAvailable: true }
            ? $"{used.Value:0.#} / {total.Value:0.#} GB"
            : "—";
        HeroRamCommitText = cUsed is { IsAvailable: true } && cLimit is { IsAvailable: true }
            ? $"Commit {cUsed.Value:0.#} / {cLimit.Value:0.#} GB"
            : "—";
    }

    private void UpdateGpuCards(IReadOnlyList<SensorReading> readings, IReadOnlyList<HardwareDevice> devices)
    {
        var gpuDevices = devices.Where(d => d.Category == HardwareCategory.Gpu).ToList();
        var graphicsItems = _inventory?.Sections.FirstOrDefault(s => s.Title == "Graphics")?.Items ?? [];

        GpuCards.Clear();
        foreach (var gpu in gpuDevices)
        {
            var r = readings.Where(item => item.HardwareId == gpu.HardwareId).ToList();
            var coreTemp = r.FirstOrDefault(x => x.SensorType == SensorTypes.Temperature && x.Name == "GPU Core");
            var hotspot = r.FirstOrDefault(x => x.SensorType == SensorTypes.Temperature && x.Name == "GPU Hot Spot");
            var memJunction = r.FirstOrDefault(x => x.SensorType == SensorTypes.Temperature && x.Name == "GPU Memory Junction");
            var coreClock = r.FirstOrDefault(x => x.SensorType == SensorTypes.Clock && x.Name == "GPU Core");
            var memClock = r.FirstOrDefault(x => x.SensorType == SensorTypes.Clock && x.Name == "GPU Memory");
            var voltage = r.FirstOrDefault(x => x.SensorType == SensorTypes.Voltage);
            var power = r.FirstOrDefault(x => x.SensorType == SensorTypes.Power);
            var coreLoad = r.FirstOrDefault(x => x.SensorType == SensorTypes.Load && x.Name == "GPU Core")
                ?? r.FirstOrDefault(x => x.SensorType == SensorTypes.Load && x.Name == "D3D 3D");

            var vramTotal = r.FirstOrDefault(x => x.SensorType == SensorTypes.SmallData && x.Name == "GPU Memory Total")
                ?? r.FirstOrDefault(x => x.SensorType == SensorTypes.SmallData && x.Name == "D3D Shared Memory Total");
            var vramUsed = r.FirstOrDefault(x => x.SensorType == SensorTypes.SmallData && x.Name == "GPU Memory Used")
                ?? r.FirstOrDefault(x => x.SensorType == SensorTypes.SmallData && x.Name == "D3D Dedicated Memory Used")
                ?? r.FirstOrDefault(x => x.SensorType == SensorTypes.SmallData && x.Name == "D3D Shared Memory Used");

            var pcieRx = r.FirstOrDefault(x => x.SensorType == SensorTypes.Throughput && x.Name.Contains("Rx", StringComparison.OrdinalIgnoreCase));
            var pcieTx = r.FirstOrDefault(x => x.SensorType == SensorTypes.Throughput && x.Name.Contains("Tx", StringComparison.OrdinalIgnoreCase));

            var hasVram = vramTotal is { IsAvailable: true, Value: > 0 } && vramUsed is { IsAvailable: true, Value: not null };
            var vramPercent = hasVram ? Math.Clamp(vramUsed!.Value!.Value / vramTotal!.Value!.Value * 100.0, 0, 100) : 0;
            var vramSummary = hasVram
                ? $"{vramUsed!.Value:0} / {vramTotal!.Value:0} MB ({vramPercent:0.#}%)"
                : "Unavailable";

            var engineLoads = r
                .Where(x => x.SensorType == SensorTypes.Load && x.IsAvailable && x.Value.HasValue && !string.IsNullOrWhiteSpace(x.Name))
                .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g =>
                {
                    var maxVal = g.Max(item => item.Value!.Value);
                    return new EngineLoadItemViewModel(g.Key, $"{maxVal:0.#} %", Math.Clamp(maxVal, 0, 100));
                })
                .Take(10)
                .ToList();

            var invMatch = graphicsItems.FirstOrDefault(item =>
                item.Label.Contains(gpu.Name.Split(' ')[0], StringComparison.OrdinalIgnoreCase)
                && (gpu.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) == item.Label.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)));

            var categoryTag = gpu.HardwareId.Contains("nvidia", StringComparison.OrdinalIgnoreCase)
                ? "DISCRETE GPU"
                : gpu.HardwareId.Contains("intel", StringComparison.OrdinalIgnoreCase)
                    ? "INTEGRATED GPU"
                    : "GPU";

            GpuCards.Add(new GpuCardViewModel(
                gpu.Name,
                categoryTag,
                invMatch?.Value ?? "Driver info pending",
                FormatReadingWithUnit(coreTemp, "—"),
                FormatReadingWithUnit(hotspot, "—"),
                FormatReadingWithUnit(memJunction, "—"),
                FormatReadingWithUnit(coreClock, "—"),
                FormatReadingWithUnit(memClock, "—"),
                FormatReadingWithUnit(voltage, "—"),
                FormatReadingWithUnit(power, "—"),
                coreLoad is { IsAvailable: true, Value: { } cl } ? $"{cl:0.#} %" : "—",
                coreLoad is { IsAvailable: true, Value: { } clp } ? Math.Clamp(clp, 0, 100) : 0,
                vramSummary,
                vramPercent,
                hasVram,
                FormatThroughput(pcieRx),
                FormatThroughput(pcieTx),
                engineLoads));
        }

        var primaryGpu = GpuCards.FirstOrDefault(g => g.CategoryTag == "DISCRETE GPU") ?? GpuCards.FirstOrDefault();
        if (primaryGpu is not null)
        {
            HeroGpuTitle = primaryGpu.Name;
            HeroGpuSub = primaryGpu.CategoryTag;
            HeroGpuLoadText = primaryGpu.CoreLoadText;
            HeroGpuLoadPercent = primaryGpu.CoreLoadPercent;
            HeroGpuTempText = primaryGpu.CoreTempText;
            HeroGpuVramText = primaryGpu.VramSummaryText;
        }
    }

    private void UpdateBatteryCard(IReadOnlyList<SensorReading> readings)
    {
        var batteryReadings = readings.Where(r => r.HardwareId.Contains("/battery/", StringComparison.OrdinalIgnoreCase)).ToList();
        if (batteryReadings.Count == 0)
        {
            HasBattery = false;
            BatteryCard = null;
            HeroBatteryTitle = "No battery detected";
            HeroBatterySub = "AC / Desktop";
            return;
        }

        HasBattery = true;
        var charge = batteryReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Level && r.Name.Contains("Charge", StringComparison.OrdinalIgnoreCase));
        var remaining = batteryReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Energy && r.Name.Contains("Remaining", StringComparison.OrdinalIgnoreCase));
        var full = batteryReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Energy && r.Name.Contains("Fully-Charged", StringComparison.OrdinalIgnoreCase));
        var designed = batteryReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Energy && r.Name.Contains("Designed", StringComparison.OrdinalIgnoreCase));
        var wear = batteryReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Level && r.Name.Contains("Degradation", StringComparison.OrdinalIgnoreCase));
        var voltage = batteryReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Voltage);
        var rate = batteryReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Power);
        var current = batteryReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Current);

        var batteryInv = _inventory?.Sections.FirstOrDefault(s => s.Title == "Battery")?.Items;
        var status = batteryInv?.FirstOrDefault(i => i.Label == "Status")?.Value ?? "Battery reported";
        var wmiCharge = batteryInv?.FirstOrDefault(i => i.Label == "Charge")?.Value;

        var chargePct = charge is { IsAvailable: true, Value: { } cv } ? Math.Clamp(cv, 0, 100) : 0;
        var chargeText = charge is { IsAvailable: true, Value: { } ct } ? $"{ct:0.#} %" : (wmiCharge ?? "—");

        BatteryCard = new BatteryCardViewModel(
            batteryInv?.FirstOrDefault(i => i.Label == "Battery")?.Value ?? "System Battery",
            status,
            chargePct,
            chargeText,
            FormatReadingWithUnit(remaining, "—"),
            FormatReadingWithUnit(full, "—"),
            FormatReadingWithUnit(designed, "—"),
            FormatReadingWithUnit(wear, "—"),
            FormatReadingWithUnit(voltage, "—"),
            FormatReadingWithUnit(rate, "—"),
            FormatReadingWithUnit(current, "—"));

        HeroBatteryTitle = $"Battery {chargeText} · {status}";
        HeroBatterySub = wear is { IsAvailable: true, Value: { } wv } ? $"Wear {wv:0.#}% · {FormatReadingWithUnit(voltage, "")}" : status;
    }

    private void UpdateSystemBanner()
    {
        var cpu = _cpuIdentity?.BrandName ?? HeroCpuTitle;
        var ram = MemoryTotalText != "—" ? $"{MemoryTotalText} RAM" : null;
        var gpu = GpuCards.FirstOrDefault(g => g.CategoryTag == "DISCRETE GPU")?.Name ?? GpuCards.FirstOrDefault()?.Name;
        var os = SystemOsRows.FirstOrDefault(r => r.Label == "Operating system")?.Value;

        var parts = new[] { cpu, ram, gpu, os }.Where(p => !string.IsNullOrWhiteSpace(p) && p != "Processor" && p != "Detecting…");
        SystemBannerText = string.Join("  ·  ", parts);
    }

    private static string FormatThroughput(SensorReading? reading)
    {
        if (reading is not { IsAvailable: true, Value: { } bytesPerSec })
        {
            return "—";
        }

        if (bytesPerSec >= 1024 * 1024)
        {
            return $"{bytesPerSec / (1024 * 1024):0.##} MB/s";
        }

        if (bytesPerSec >= 1024)
        {
            return $"{bytesPerSec / 1024:0.#} KB/s";
        }

        return $"{bytesPerSec:0} B/s";
    }

    private string FormatReadingWithUnit(SensorReading? reading, string fallback)
    {
        if (reading is null || !reading.IsAvailable || reading.Value is not { } v)
        {
            return fallback;
        }

        return ReadingDisplay.FormatNumber(v, reading.Unit, UseFahrenheit);
    }

    private void UpdateSessionStatistics(SensorReading reading)
    {
        if (!_sessionStats.TryGetValue(reading.SensorId, out var statistics))
        {
            statistics = new SessionStat();
            _sessionStats[reading.SensorId] = statistics;
        }

        if (!reading.IsAvailable || reading.Value is not { } value || !double.IsFinite(value))
        {
            return;
        }

        statistics.Minimum = statistics.Minimum is { } minimum ? Math.Min(minimum, value) : value;
        statistics.Maximum = statistics.Maximum is { } maximum ? Math.Max(maximum, value) : value;
        statistics.Count++;
    }

    private void UpdateSensorTypes(IReadOnlyList<SensorReading> readings)
    {
        var types = readings
            .Select(reading => reading.SensorType)
            .Where(type => !string.IsNullOrWhiteSpace(type))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(type => type, StringComparer.Ordinal)
            .ToList();

        if (SensorTypeFilters.Skip(1).SequenceEqual(types, StringComparer.Ordinal))
        {
            return;
        }

        SensorTypeFilters.Clear();
        SensorTypeFilters.Add(AllSensorTypes);
        foreach (var type in types)
        {
            SensorTypeFilters.Add(type);
        }

        if (!SensorTypeFilters.Contains(SelectedSensorType))
        {
            SelectedSensorType = AllSensorTypes;
        }
    }

    private void UpdateProviderStatus(IReadOnlyList<ProviderStatus> statuses)
    {
        var failedProviders = statuses.Count(status => status.State == ProviderState.Failed);
        var readyProviders = statuses.Count(status => status.IsOperational);
        if (statuses.Count == 0)
        {
            SetStatus("No hardware providers configured", string.Empty, _warnBrush);
            return;
        }

        var detail = $"{readyProviders}/{statuses.Count} providers ready"
            + (failedProviders > 0 ? $" · {failedProviders} failed" : string.Empty);
        if (IsPaused)
        {
            SetStatus("Monitoring paused", "Last values remain visible", _warnBrush);
        }
        else if (failedProviders > 0)
        {
            SetStatus("Monitoring active", detail, _warnBrush);
        }
        else
        {
            SetStatus("Monitoring active", detail, _okBrush);
        }
    }

    private void SetStatus(string headline, string detail, IBrush brush)
    {
        StatusText = headline;
        StatusDetailText = detail;
        StatusBrush = brush;
    }

    private void UpdateDiagnostics(
        IReadOnlyList<ProviderStatus> statuses,
        IReadOnlyList<HardwareDevice> devices,
        IReadOnlyList<SensorReading> readings,
        DateTimeOffset now,
        IReadOnlyDictionary<string, string> hardwareNames)
    {
        var context = new DiagnosticContext
        {
            Readings = readings,
            Devices = devices,
            Providers = statuses,
            Now = now,
            StaleAfter = TimeSpan.FromSeconds(5),
            Thresholds = DiagnosticThresholds.FromSettings(_settings),
            Inventory = _inventory,
        };

        _findings = _diagnostics.Evaluate(context);

        Diagnostics.Clear();
        foreach (var finding in _findings)
        {
            var hardwareName = finding.HardwareId is { } id && hardwareNames.TryGetValue(id, out var name)
                ? name
                : finding.HardwareId ?? "System";
            Diagnostics.Add(new DiagnosticFindingViewModel(finding, hardwareName));
        }

        HasNoDiagnostics = _findings.Count == 0;
        var critical = _findings.Count(finding => finding.Severity == DiagnosticSeverity.Critical);
        var warnings = _findings.Count(finding => finding.Severity == DiagnosticSeverity.Warning);
        var info = _findings.Count(finding => finding.Severity == DiagnosticSeverity.Info);
        DiagnosticCriticalCount = critical.ToString(CultureInfo.InvariantCulture);
        DiagnosticWarningCount = warnings.ToString(CultureInfo.InvariantCulture);
        DiagnosticInfoCount = info.ToString(CultureInfo.InvariantCulture);
        if (_findings.Count == 0)
        {
            DiagnosticsSummary = "No findings from the active rules";
            return;
        }

        DiagnosticsSummary = $"{_findings.Count} findings · {critical} critical · {warnings} warning · {info} info";
    }

    private void UpdateQuickMetrics(
        IReadOnlyList<SensorReading> readings,
        IReadOnlyDictionary<string, string> hardwareNames,
        IReadOnlyDictionary<string, HardwareCategory> hardwareCategories)
    {
        QuickMetrics.Clear();

        bool IsCategory(SensorReading reading, HardwareCategory category) =>
            hardwareCategories.TryGetValue(reading.HardwareId, out var value) && value == category;

        var cpuPkgTemp = readings.FirstOrDefault(r =>
            r.SensorType == SensorTypes.Temperature && r.Name == "CPU Package" && IsCategory(r, HardwareCategory.Cpu));
        var acpiTemp = readings.FirstOrDefault(r =>
            r.SensorType == SensorTypes.Temperature && r.Provider == WindowsThermalProviderId);
        var cpuTemp = cpuPkgTemp is { IsAvailable: true }
            ? cpuPkgTemp
            : acpiTemp is { IsAvailable: true } ? acpiTemp : cpuPkgTemp;
        QuickMetrics.Add(BuildTemperatureMetric(
            "CPU TEMP",
            cpuTemp,
            IsElevated ? "Not reported" : "Administrator access needed",
            cpuPkgTemp is { IsAvailable: true } ? "CPU Package" : "Firmware zone · not core die"));

        var cpuLoad = readings.FirstOrDefault(r => r.SensorType == SensorTypes.Load && r.Name == "CPU Total");
        QuickMetrics.Add(BuildPercentMetric("CPU LOAD", cpuLoad, "CPU Total"));

        var cpuClock = readings.FirstOrDefault(r => r.SensorType == SensorTypes.Clock && r.Name == "CPU Average Clock");
        QuickMetrics.Add(BuildClockMetric("CPU CLOCK", cpuClock, "Average effective clock"));

        var cpuPower = readings.FirstOrDefault(r =>
            r.SensorType == SensorTypes.Power && r.Name == "CPU Package" && IsCategory(r, HardwareCategory.Cpu));
        QuickMetrics.Add(BuildPowerMetric("CPU POWER", cpuPower, IsElevated ? "Not reported" : "Administrator access needed", "CPU Package"));

        var memLoad = readings.FirstOrDefault(r => r.SensorId == "windows-memory:memory/load");
        var memUsed = readings.FirstOrDefault(r => r.SensorId == "windows-memory:memory/used");
        var memTotal = readings.FirstOrDefault(r => r.SensorId == "windows-memory:memory/total");
        var memSub = memUsed is { IsAvailable: true, Value: { } usedGb } && memTotal is { IsAvailable: true, Value: { } totalGb }
            ? $"{usedGb:0.#} / {totalGb:0.#} GB"
            : "Physical memory";
        QuickMetrics.Add(BuildPercentMetric("MEMORY", memLoad, memSub));

        var gpuIds = hardwareCategories
            .Where(pair => pair.Value == HardwareCategory.Gpu)
            .Select(pair => pair.Key)
            .ToList();
        var gpuId = gpuIds.FirstOrDefault(id => id.Contains("nvidia", StringComparison.OrdinalIgnoreCase))
            ?? gpuIds.FirstOrDefault(id => id.Contains("amd", StringComparison.OrdinalIgnoreCase))
            ?? gpuIds.FirstOrDefault();

        if (gpuId is not null)
        {
            var gpuName = hardwareNames.TryGetValue(gpuId, out var resolvedName) ? resolvedName : "GPU";
            var gpuShortName = ShortDeviceName(gpuName);
            var gpuReadings = readings.Where(r => r.HardwareId == gpuId).ToList();

            var gpuTemp = gpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Temperature && r.Name == "GPU Core")
                ?? gpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Temperature);
            QuickMetrics.Add(BuildTemperatureMetric("GPU TEMP", gpuTemp, "Not reported", gpuShortName));

            var gpuLoad = gpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Load && r.Name == "GPU Core")
                ?? gpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Load && r.Name == "D3D 3D");
            QuickMetrics.Add(BuildPercentMetric("GPU LOAD", gpuLoad, gpuShortName));

            var gpuClock = gpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Clock && r.Name == "GPU Core");
            QuickMetrics.Add(BuildClockMetric("GPU CLOCK", gpuClock, gpuShortName));

            var gpuPower = gpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.Power);
            QuickMetrics.Add(BuildPowerMetric("GPU POWER", gpuPower, "Not reported", gpuShortName));

            var vramUsed = gpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.SmallData && r.Name == "GPU Memory Used")
                ?? gpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.SmallData && r.Name == "D3D Dedicated Memory Used");
            var vramTotal = gpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.SmallData && r.Name == "GPU Memory Total")
                ?? gpuReadings.FirstOrDefault(r => r.SensorType == SensorTypes.SmallData && r.Name == "D3D Shared Memory Total");
            QuickMetrics.Add(BuildVramMetric(vramUsed, vramTotal, gpuName));
        }

        CompactMetrics.Clear();
        var compactLabels = new HashSet<string>(StringComparer.Ordinal)
        {
            "CPU TEMP", "CPU LOAD", "CPU CLOCK", "MEMORY", "GPU TEMP", "GPU LOAD", "GPU CLOCK", "GPU POWER",
        };
        foreach (var metric in QuickMetrics.Where(item => compactLabels.Contains(item.Label)))
        {
            CompactMetrics.Add(metric);
        }

        UpdateTrayTooltipText();
    }

    private void UpdateTrayTooltipText()
    {
        var cpuTemp = QuickMetrics.FirstOrDefault(item => item.Label == "CPU TEMP");
        var cpuLoad = QuickMetrics.FirstOrDefault(item => item.Label == "CPU LOAD");
        var parts = new List<string>();
        if (cpuTemp is { } temp && temp.ValueText != "—")
        {
            parts.Add($"CPU {temp.ValueText} {temp.UnitText}");
        }

        if (cpuLoad is { } load && load.ValueText != "—")
        {
            parts.Add($"Load {load.ValueText} {load.UnitText}");
        }

        var suffix = IsPaused ? " (paused)" : string.Empty;
        TrayTooltipText = parts.Count > 0
            ? $"Deep Hardware Monitor — {string.Join(" · ", parts)}{suffix}"
            : $"Deep Hardware Monitor{suffix}";
    }

    private static string ShortDeviceName(string name)
    {
        var result = name;
        foreach (var prefix in new[] { "NVIDIA ", "GeForce ", "AMD ", "Radeon ", "Intel(R) ", "Intel " })
        {
            result = result.Replace(prefix, string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        return string.IsNullOrWhiteSpace(result) ? name : result.Trim();
    }

    private QuickMetricViewModel BuildTemperatureMetric(string label, SensorReading? reading, string missingSub, string sub)
    {
        if (reading is not { IsAvailable: true, Value: { } celsius })
        {
            return new QuickMetricViewModel(
                label,
                "—",
                UseFahrenheit ? "°F" : "°C",
                missingSub,
                $"{label}: unavailable{Environment.NewLine}{missingSub}",
                ReadingDisplay.MutedBrush);
        }

        var display = ReadingDisplay.ConvertValue(celsius, Units.Celsius, UseFahrenheit);
        var unit = ReadingDisplay.DisplayUnit(Units.Celsius, UseFahrenheit);
        var brush = ReadingDisplay.TemperatureBrush(celsius);
        return new QuickMetricViewModel(
            label,
            display.ToString("0.#", CultureInfo.InvariantCulture),
            unit,
            sub,
            $"{label}: {display:0.#} {unit}{Environment.NewLine}{sub}{Environment.NewLine}Source: {ProviderNames.Display(reading.Provider)} · {reading.ValueOrigin}",
            brush,
            Math.Clamp(celsius, 0, 100),
            true,
            brush);
    }

    private QuickMetricViewModel BuildPercentMetric(string label, SensorReading? reading, string sub)
    {
        if (reading is not { IsAvailable: true, Value: { } value })
        {
            return new QuickMetricViewModel(label, "—", "%", "Not reported", $"{label}: unavailable", ReadingDisplay.MutedBrush);
        }

        return new QuickMetricViewModel(
            label,
            value.ToString("0.#", CultureInfo.InvariantCulture),
            "%",
            sub,
            $"{label}: {value:0.#} %{Environment.NewLine}{sub}{Environment.NewLine}Source: {ProviderNames.Display(reading.Provider)} · {reading.ValueOrigin}",
            ReadingDisplay.PrimaryBrush,
            Math.Clamp(value, 0, 100),
            true,
            ReadingDisplay.LiveBrush);
    }

    private QuickMetricViewModel BuildClockMetric(string label, SensorReading? reading, string sub)
    {
        if (reading is not { IsAvailable: true, Value: { } mhz })
        {
            return new QuickMetricViewModel(label, "—", "MHz", "Not reported", $"{label}: unavailable", ReadingDisplay.MutedBrush);
        }

        return new QuickMetricViewModel(
            label,
            mhz.ToString("0", CultureInfo.InvariantCulture),
            "MHz",
            sub,
            $"{label}: {mhz:0} MHz{Environment.NewLine}{sub}{Environment.NewLine}Source: {ProviderNames.Display(reading.Provider)} · {reading.ValueOrigin}",
            ReadingDisplay.PrimaryBrush);
    }

    private QuickMetricViewModel BuildPowerMetric(string label, SensorReading? reading, string missingSub, string sub)
    {
        if (reading is null || !reading.IsAvailable || reading.Value is not { } watts)
        {
            return new QuickMetricViewModel(
                label,
                "—",
                "W",
                missingSub,
                $"{label}: unavailable{Environment.NewLine}{missingSub}",
                ReadingDisplay.MutedBrush);
        }

        if (reading.Quality == ReadingQuality.SuspectZero)
        {
            return new QuickMetricViewModel(
                label,
                watts.ToString("0.#", CultureInfo.InvariantCulture),
                "W",
                "Unverified zero · Check",
                $"{label}: {watts:0.#} W reported as zero while loaded and kept as Check.{Environment.NewLine}"
                    + (reading.AvailabilityNote ?? "Administrator access is required for a reliable CPU power reading."),
                ReadingDisplay.WarningBrush);
        }

        return new QuickMetricViewModel(
            label,
            watts.ToString("0.#", CultureInfo.InvariantCulture),
            "W",
            sub,
            $"{label}: {watts:0.#} W{Environment.NewLine}{sub}{Environment.NewLine}Source: {ProviderNames.Display(reading.Provider)} · {reading.ValueOrigin}",
            ReadingDisplay.PrimaryBrush);
    }

    private QuickMetricViewModel BuildVramMetric(SensorReading? used, SensorReading? total, string gpuName)
    {
        if (used is not { IsAvailable: true, Value: { } usedMb }
            || total is not { IsAvailable: true, Value: > 0 }
            || total.Value is not { } totalMb)
        {
            return new QuickMetricViewModel("VRAM", "—", "MB", "Not reported", "VRAM: unavailable", ReadingDisplay.MutedBrush);
        }

        var percent = Math.Clamp(usedMb / totalMb * 100.0, 0, 100);
        return new QuickMetricViewModel(
            "VRAM",
            usedMb.ToString("0", CultureInfo.InvariantCulture),
            "MB",
            $"{usedMb:0} / {totalMb:0} MB · {percent:0.#}%",
            $"VRAM: {usedMb:0} / {totalMb:0} MB ({percent:0.#}%){Environment.NewLine}{gpuName}{Environment.NewLine}Source: {ProviderNames.Display(used.Provider)} · {used.ValueOrigin}",
            ReadingDisplay.PrimaryBrush,
            percent,
            true,
            ReadingDisplay.LiveBrush);
    }

    private void ApplyFilter()
    {
        var query = SearchText?.Trim() ?? string.Empty;
        var typeFilter = SelectedSensorType ?? AllSensorTypes;
        var availability = SelectedAvailabilityFilter ?? AllAvailability;
        var deviceId = SelectedDeviceFilter?.HardwareId;

        IEnumerable<SensorRowViewModel> filtered = _allSensors;
        if (!string.IsNullOrEmpty(deviceId))
        {
            filtered = filtered.Where(row => string.Equals(row.HardwareId, deviceId, StringComparison.Ordinal));
        }

        if (query.Length > 0)
        {
            filtered = filtered.Where(row =>
                row.SensorName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || row.HardwareName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || row.SensorType.Contains(query, StringComparison.OrdinalIgnoreCase)
                || row.Provider.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.Equals(typeFilter, AllSensorTypes, StringComparison.Ordinal))
        {
            filtered = filtered.Where(row => string.Equals(row.SensorType, typeFilter, StringComparison.Ordinal));
        }

        if (!string.Equals(availability, AllAvailability, StringComparison.Ordinal))
        {
            filtered = filtered.Where(row => string.Equals(row.StatusText, availability, StringComparison.OrdinalIgnoreCase));
        }

        Sensors.Clear();
        foreach (var row in filtered)
        {
            Sensors.Add(row);
        }

        HasNoSensors = Sensors.Count == 0;
    }

    private void PersistSettings()
    {
        var normalized = MonitoringSettings.Normalize(new MonitoringSettings
        {
            RefreshIntervalSeconds = RefreshIntervalSeconds,
            HistorySampleIntervalSeconds = HistorySampleIntervalSeconds,
            HistoryRetentionDays = HistoryRetentionDays,
            TemperatureUnit = TemperatureUnit,
            AppTheme = AppTheme,
            CloseToTray = MinimizeToTrayOnClose,
            StartMinimizedToTray = StartMinimizedToTray,
            CpuTempWarningC = CpuTempWarningC,
            GpuTempWarningC = GpuTempWarningC,
            MemoryLoadWarningPercent = MemoryLoadWarningPercent,
            StorageTempWarningC = StorageTempWarningC,
            StorageWearWarningPercent = StorageWearWarningPercent,
            CoreImbalanceWarningPercent = CoreImbalanceWarningPercent,
        });

        _settings = normalized;
        try
        {
            _settingsStore.Save(normalized);
            SettingsStatusText = $"Saved refresh {normalized.RefreshIntervalSeconds} s, unit °{normalized.TemperatureUnit}, "
                + $"history every {normalized.HistorySampleIntervalSeconds} s, retain {normalized.HistoryRetentionDays} days "
                + $"to {_settingsStore.SettingsPath}";
        }
        catch (Exception ex)
        {
            SettingsStatusText = $"Could not save settings: {ex.Message}";
        }
    }

    private async Task InitializeHistoryAsync()
    {
        try
        {
            await _historyStore.InitializeAsync(_cts.Token);
            await _historyStore.PruneAsync(DateTimeOffset.UtcNow.AddDays(-HistoryRetentionDays), _cts.Token);
            _lastHistoryPrune = DateTimeOffset.UtcNow;
            await MaybeRecordHistoryAsync(force: true);
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            HistoryStatusText = $"History unavailable: {ex.Message}";
        }
    }

    private async Task MaybeRecordHistoryAsync(bool force = false)
    {
        var now = DateTimeOffset.UtcNow;
        if (!force
            && _lastHistorySample is { } last
            && now - last < TimeSpan.FromSeconds(HistorySampleIntervalSeconds))
        {
            return;
        }

        try
        {
            await _historyStore.RecordAsync(_monitoringService.LatestReadings, now, _cts.Token);
            _lastHistorySample = now;

            if (_lastHistoryPrune is null || now - _lastHistoryPrune.Value >= TimeSpan.FromHours(24))
            {
                await _historyStore.PruneAsync(now.AddDays(-HistoryRetentionDays), _cts.Token);
                _lastHistoryPrune = now;
            }

            await LoadHistorySensorsAsync();
            await ReloadHistoryAsync();
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            HistoryStatusText = $"History write failed: {ex.Message}";
        }
    }

    private async Task LoadHistorySensorsAsync()
    {
        try
        {
            var sensors = await _historyStore.GetSensorsAsync(_cts.Token);
            var selectedId = SelectedHistorySensor?.SensorId;

            if (!HistorySensors.Select(sensor => sensor.SensorId)
                .SequenceEqual(sensors.Select(sensor => sensor.SensorId), StringComparer.Ordinal))
            {
                HistorySensors.Clear();
                foreach (var sensor in sensors)
                {
                    HistorySensors.Add(new HistorySensorOptionViewModel(sensor));
                }
            }

            var compareId = SelectedHistoryCompare?.SensorId;
            var compareDesired = new List<HistoryCompareOptionViewModel>
            {
                new(null),
            };
            compareDesired.AddRange(HistorySensors.Select(sensor => new HistoryCompareOptionViewModel(sensor)));
            if (!HistoryCompareOptions.Select(option => option.SensorId)
                .SequenceEqual(compareDesired.Select(option => option.SensorId), StringComparer.Ordinal))
            {
                HistoryCompareOptions.Clear();
                foreach (var option in compareDesired)
                {
                    HistoryCompareOptions.Add(option);
                }
            }

            var selected = HistorySensors.FirstOrDefault(sensor => sensor.SensorId == selectedId)
                ?? HistorySensors.FirstOrDefault();
            if (!ReferenceEquals(selected, SelectedHistorySensor))
            {
                SelectedHistorySensor = selected;
            }

            var compareSelected = HistoryCompareOptions.FirstOrDefault(option => option.SensorId == compareId)
                ?? HistoryCompareOptions.FirstOrDefault();
            if (!ReferenceEquals(compareSelected, SelectedHistoryCompare))
            {
                SelectedHistoryCompare = compareSelected;
            }

            if (selected is null)
            {
                HistoryPoints.Clear();
                ChartLine = null;
                ChartArea = null;
                ChartCompareLine = null;
                ChartCompareArea = null;
                HasCompareHistorySamples = false;
                HistoryCompareText = string.Empty;
                HasHistorySamples = false;
                HistoryStatusText = $"No history has been recorded yet. Samples are written every {HistorySampleIntervalSeconds} s while monitoring runs.";
                HistoryOverviewText = "No history recorded yet.";
            }
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            HistoryStatusText = $"Could not read history: {ex.Message}";
        }
    }

    private async Task ReloadHistoryAsync()
    {
        if (_isReloadingHistory)
        {
            return;
        }

        var sensor = SelectedHistorySensor;
        if (sensor is null)
        {
            return;
        }

        try
        {
            _isReloadingHistory = true;
            var range = SelectedHistoryRange ?? new HistoryRangeOption("Last hour", TimeSpan.FromHours(1));
            var to = DateTimeOffset.UtcNow;
            var from = to - range.Duration;
            var samples = await _historyStore.GetSamplesAsync(sensor.SensorId, from, _cts.Token);

            var compareOption = SelectedHistoryCompare?.Sensor;
            var compareSensor = compareOption is not null && compareOption.SensorId != sensor.SensorId
                ? compareOption
                : null;
            IReadOnlyList<HistorySample> compareSamples = compareSensor is not null
                ? await _historyStore.GetSamplesAsync(compareSensor.SensorId, from, _cts.Token)
                : [];

            HistoryPoints.Clear();
            foreach (var sample in samples.OrderByDescending(item => item.Timestamp).Take(25))
            {
                HistoryPoints.Add(new HistoryPointViewModel(sample, sensor.Unit, UseFahrenheit));
            }

            HasHistorySamples = samples.Count > 0;
            await RefreshHistoryOverviewAsync(from, range.Label);

            if (samples.Count == 0)
            {
                ChartLine = null;
                ChartArea = null;
                ChartCompareLine = null;
                ChartCompareArea = null;
                HasCompareHistorySamples = false;
                HistoryCompareText = compareSensor is null
                    ? string.Empty
                    : $"No samples for {sensor.Name} in {range.Label.ToLowerInvariant()}.";
                HistoryYMaxText = "—";
                HistoryYMidText = "—";
                HistoryYMinText = "—";
                HistoryXStartText = from.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
                HistoryXEndText = to.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
                HistoryMinStatText = "—";
                HistoryAvgStatText = "—";
                HistoryMaxStatText = "—";
                HistorySampleCountText = "0";
                HistoryStatusText = $"No samples for {sensor.Name} in {range.Label.ToLowerInvariant()}. "
                    + $"History is written every {HistorySampleIntervalSeconds} s while the app is running.";
                return;
            }

            var values = samples.Select(sample => ReadingDisplay.ConvertValue(sample.Value, sensor.Unit, UseFahrenheit)).ToList();
            var minimum = values.Min();
            var maximum = values.Max();
            var average = values.Average();
            var displayUnit = ReadingDisplay.DisplayUnit(sensor.Unit, UseFahrenheit);
            var unitSuffix = string.IsNullOrWhiteSpace(displayUnit) ? string.Empty : $" {displayUnit}";

            HistoryMinStatText = $"{minimum:0.##}{unitSuffix}";
            HistoryAvgStatText = $"{average:0.##}{unitSuffix}";
            HistoryMaxStatText = $"{maximum:0.##}{unitSuffix}";
            HistorySampleCountText = samples.Count.ToString(CultureInfo.InvariantCulture);
            HistoryXStartText = from.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            HistoryXEndText = to.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);

            HistoryStatusText = $"{samples.Count} samples · min {HistoryMinStatText} · "
                + $"avg {HistoryAvgStatText} · max {HistoryMaxStatText} · {range.Label.ToLowerInvariant()}";

            UpdateChartGeometry(samples, values, sensor.Unit, compareSamples, compareSensor, from, to);
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            HistoryStatusText = $"Could not load history: {ex.Message}";
            ChartLine = null;
            ChartArea = null;
            ChartCompareLine = null;
            ChartCompareArea = null;
            HasCompareHistorySamples = false;
            HasHistorySamples = false;
        }
        finally
        {
            _isReloadingHistory = false;
        }
    }

    private async Task RefreshHistoryOverviewAsync(DateTimeOffset from, string rangeLabel)
    {
        try
        {
            var overview = await _historyStore.GetOverviewAsync(from, _cts.Token);
            var size = FormatBytes(overview.DatabaseSizeBytes);
            if (overview.SampleCount == 0 || overview.OldestSample is null || overview.NewestSample is null)
            {
                HistoryOverviewText = $"No samples in {rangeLabel.ToLowerInvariant()} · database {size}";
                return;
            }

            var started = overview.OldestSample.Value.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            var ended = overview.NewestSample.Value.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            var sensorLabel = overview.SensorCount == 1 ? "sensor" : "sensors";
            HistoryOverviewText = $"{overview.SampleCount} samples · {overview.SensorCount} {sensorLabel} in {rangeLabel.ToLowerInvariant()} "
                + $"· {started} → {ended} · database {size}";
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch
        {
            HistoryOverviewText = "History overview unavailable.";
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 B";
        }

        string[] units = ["B", "KB", "MB", "GB"];
        double value = bytes;
        var index = 0;
        while (value >= 1024 && index < units.Length - 1)
        {
            value /= 1024;
            index++;
        }

        return $"{value:0.##} {units[index]}";
    }

    [RelayCommand]
    private async Task ExportHistoryCsvAsync()
    {
        var sensor = SelectedHistorySensor;
        if (sensor is null)
        {
            HistoryMaintenanceStatusText = "Select a sensor before exporting history.";
            return;
        }

        try
        {
            var range = SelectedHistoryRange ?? new HistoryRangeOption("Last hour", TimeSpan.FromHours(1));
            var from = DateTimeOffset.UtcNow - range.Duration;
            Directory.CreateDirectory(_reportExporter.OutputDirectory);
            var safeName = new string(sensor.Name.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');
            if (string.IsNullOrWhiteSpace(safeName))
            {
                safeName = "sensor";
            }

            var path = Path.Combine(
                _reportExporter.OutputDirectory,
                $"history-{safeName}-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            var rows = await _historyStore.ExportCsvAsync(path, from, sensor.SensorId, _cts.Token);
            HistoryMaintenanceStatusText = $"Exported {rows} samples for {sensor.Name} to {path}";
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            HistoryMaintenanceStatusText = $"History export failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task BackupHistoryAsync()
    {
        try
        {
            var directory = Path.Combine(
                Path.GetDirectoryName(_historyStore.DatabasePath) ?? ".",
                "backups");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, $"history-{DateTime.Now:yyyyMMdd-HHmmss}.db");
            await _historyStore.BackupAsync(path, _cts.Token);
            HistoryMaintenanceStatusText = $"Backup saved to {path}";
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            HistoryMaintenanceStatusText = $"Backup failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task RestoreHistoryAsync()
    {
        try
        {
            var window = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
            if (window is null)
            {
                HistoryMaintenanceStatusText = "Restore is unavailable without a window.";
                return;
            }

            var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Restore history backup",
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("SQLite history database")
                    {
                        Patterns = ["*.db", "*.sqlite"],
                    },
                ],
            });
            if (files.Count == 0)
            {
                return;
            }

            var path = files[0].TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                HistoryMaintenanceStatusText = "Restore requires a local database file.";
                return;
            }

            await _historyStore.RestoreAsync(path, _cts.Token);
            await LoadHistorySensorsAsync();
            await ReloadHistoryAsync();
            HistoryMaintenanceStatusText = $"Restored history from {path}";
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            HistoryMaintenanceStatusText = $"Restore failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenHistoryBackupsFolder()
    {
        try
        {
            var directory = Path.Combine(
                Path.GetDirectoryName(_historyStore.DatabasePath) ?? ".",
                "backups");
            Directory.CreateDirectory(directory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = directory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            HistoryMaintenanceStatusText = $"Could not open backups folder: {ex.Message}";
        }
    }

    private async Task PruneHistoryAsync()
    {
        try
        {
            var now = DateTimeOffset.UtcNow;
            await _historyStore.PruneAsync(now.AddDays(-HistoryRetentionDays), _cts.Token);
            _lastHistoryPrune = now;
            await ReloadHistoryAsync();
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            HistoryStatusText = $"Could not prune history: {ex.Message}";
        }
    }

    private void UpdateChartGeometry(
        IReadOnlyList<HistorySample> samples,
        IReadOnlyList<double> values,
        string unit,
        IReadOnlyList<HistorySample> compareSamples,
        HistorySensorOptionViewModel? compareSensor,
        DateTimeOffset from,
        DateTimeOffset to)
    {
        const double width = 1000;
        const double height = 240;
        const double top = 10;
        const double bottom = 230;

        var primaryMin = values.Min();
        var primaryMax = values.Max();
        var sharedScale = compareSensor is not null
            && string.Equals(compareSensor.Unit, unit, StringComparison.OrdinalIgnoreCase);
        var compareValues = compareSensor is not null && compareSamples.Count > 0
            ? compareSamples.Select(sample => ReadingDisplay.ConvertValue(sample.Value, compareSensor.Unit, UseFahrenheit)).ToList()
            : [];

        var axisMin = primaryMin;
        var axisMax = primaryMax;
        if (sharedScale && compareValues.Count > 0)
        {
            axisMin = Math.Min(primaryMin, compareValues.Min());
            axisMax = Math.Max(primaryMax, compareValues.Max());
        }

        if (axisMax - axisMin < double.Epsilon)
        {
            var padding = Math.Max(Math.Abs(axisMax) * 0.05, 1);
            axisMin -= padding;
            axisMax += padding;
        }

        var displayUnit = ReadingDisplay.DisplayUnit(unit, UseFahrenheit);
        var suffix = string.IsNullOrWhiteSpace(displayUnit) ? string.Empty : $" {displayUnit}";
        HistoryYMaxText = $"{axisMax:0.##}{suffix}";
        HistoryYMidText = $"{(axisMin + axisMax) / 2.0:0.##}{suffix}";
        HistoryYMinText = $"{axisMin:0.##}{suffix}";

        var (primaryLine, primaryArea) = BuildChartGeometry(
            samples,
            values,
            from,
            to,
            axisMin,
            axisMax,
            width,
            height,
            top,
            bottom);
        ChartLine = primaryLine;
        ChartArea = primaryArea;

        if (compareSensor is null)
        {
            ChartCompareLine = null;
            ChartCompareArea = null;
            HasCompareHistorySamples = false;
            HistoryCompareText = string.Empty;
            return;
        }

        if (compareSamples.Count == 0 || compareValues.Count == 0)
        {
            ChartCompareLine = null;
            ChartCompareArea = null;
            HasCompareHistorySamples = false;
            HistoryCompareText = $"{compareSensor.Name} (amber) has no samples in this range.";
            return;
        }

        var compareMin = compareValues.Min();
        var compareMax = compareValues.Max();
        var compareAverage = compareValues.Average();
        var compareScaleMin = sharedScale ? axisMin : compareMin;
        var compareScaleMax = sharedScale ? axisMax : compareMax;
        if (!sharedScale && compareScaleMax - compareScaleMin < double.Epsilon)
        {
            var padding = Math.Max(Math.Abs(compareScaleMax) * 0.05, 1);
            compareScaleMin -= padding;
            compareScaleMax += padding;
        }

        var (compareLine, compareArea) = BuildChartGeometry(
            compareSamples,
            compareValues,
            from,
            to,
            compareScaleMin,
            compareScaleMax,
            width,
            height,
            top,
            bottom);
        ChartCompareLine = compareLine;
        ChartCompareArea = compareArea;
        HasCompareHistorySamples = compareLine is not null;

        var compareUnit = ReadingDisplay.DisplayUnit(compareSensor.Unit, UseFahrenheit);
        var compareSuffix = string.IsNullOrWhiteSpace(compareUnit) ? string.Empty : $" {compareUnit}";
        var scaleText = sharedScale ? "shared scale" : "normalized (different units)";
        HistoryCompareText = $"{compareSensor.Name} (amber) · min {compareMin:0.##}{compareSuffix} · "
            + $"avg {compareAverage:0.##}{compareSuffix} · max {compareMax:0.##}{compareSuffix} · {scaleText}";
    }

    private (Geometry? Line, Geometry? Area) BuildChartGeometry(
        IReadOnlyList<HistorySample> samples,
        IReadOnlyList<double> convertedValues,
        DateTimeOffset from,
        DateTimeOffset to,
        double minimum,
        double maximum,
        double width,
        double height,
        double top,
        double bottom)
    {
        var totalMilliseconds = Math.Max(1, (to - from).TotalMilliseconds);
        if (samples.Count == 1)
        {
            var sample = samples[0];
            var x = Math.Clamp((sample.Timestamp - from).TotalMilliseconds / totalMilliseconds * width, 8, width - 8);
            var normalized = (convertedValues[0] - minimum) / (maximum - minimum);
            var y = bottom - normalized * (bottom - top);

            var dash = new StreamGeometry();
            using (var context = dash.Open())
            {
                context.BeginFigure(new Point(x - 6, y), isFilled: false);
                context.LineTo(new Point(x + 6, y));
                context.EndFigure(isClosed: false);
            }

            return (dash, null);
        }

        var segments = new List<List<Point>>();
        var maxGap = TimeSpan.FromSeconds(Math.Max(HistorySampleIntervalSeconds * 2, 30));
        List<Point>? segment = null;
        DateTimeOffset? previousTimestamp = null;
        for (var i = 0; i < samples.Count; i++)
        {
            var sample = samples[i];
            if (segment is null
                || (previousTimestamp is { } previous && sample.Timestamp - previous > maxGap))
            {
                segment = [];
                segments.Add(segment);
            }

            var x = Math.Clamp((sample.Timestamp - from).TotalMilliseconds / totalMilliseconds * width, 0, width);
            var normalized = (convertedValues[i] - minimum) / (maximum - minimum);
            var y = bottom - normalized * (bottom - top);
            segment.Add(new Point(x, y));
            previousTimestamp = sample.Timestamp;
        }

        var line = new StreamGeometry();
        using (var context = line.Open())
        {
            foreach (var item in segments.Where(item => item.Count > 1))
            {
                context.BeginFigure(item[0], isFilled: false);
                for (var index = 1; index < item.Count; index++)
                {
                    context.LineTo(item[index]);
                }

                context.EndFigure(isClosed: false);
            }
        }

        var area = new StreamGeometry();
        using (var context = area.Open())
        {
            foreach (var item in segments.Where(item => item.Count > 1))
            {
                context.BeginFigure(new Point(item[0].X, height), isFilled: true);
                foreach (var point in item)
                {
                    context.LineTo(point);
                }

                context.LineTo(new Point(item[^1].X, height));
                context.EndFigure(isClosed: true);
            }
        }

        return (line, area);
    }
    private async Task LoadInventoryAsync()
    {
        try
        {
            InventoryStatusText = "Reading Windows inventory…";
            _inventory = await _inventoryProvider.ReadAsync(_cts.Token);
            InventorySections.Clear();
            foreach (var section in _inventory.Sections)
            {
                InventorySections.Add(new InventorySectionViewModel(section));
            }

            PopulateStructuredInventory(_inventory);

            InventoryStatusText = $"{ProviderNames.Display(_inventory.Provider)} {_inventory.ProviderVersion} · "
                + $"{_inventory.Sections.Count} sections · collected {_inventory.CollectedAt.ToLocalTime():HH:mm:ss}";
            UpdateGpuCards(_monitoringService.LatestReadings, _monitoringService.Devices);
            UpdateBatteryCard(_monitoringService.LatestReadings);
            UpdateSystemBanner();
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            _inventory = null;
            InventorySections.Clear();
            InventoryStatusText = $"Inventory unavailable: {ex.Message}";
        }
    }

    private void PopulateStructuredInventory(SystemInventory inventory)
    {
        MotherboardRows.Clear();
        BiosRows.Clear();
        SystemOsRows.Clear();
        MemoryModules.Clear();
        SpdProfileRows.Clear();
        StorageDisks.Clear();

        var boardBios = inventory.Sections.FirstOrDefault(s => s.Title == "Motherboard & BIOS");
        if (boardBios is not null)
        {
            foreach (var item in boardBios.Items)
            {
                if (item.Label.StartsWith("Board", StringComparison.OrdinalIgnoreCase))
                {
                    MotherboardRows.Add(new(item.Label, item.Value));
                }
                else
                {
                    BiosRows.Add(new(item.Label, item.Value));
                }
            }

            var boardName = boardBios.Items.FirstOrDefault(i => i.Label == "Board product")?.Value ?? "Motherboard";
            var biosVer = boardBios.Items.FirstOrDefault(i => i.Label == "BIOS version")?.Value ?? "";
            HeroBoardTitle = boardName;
            HeroBoardSub = string.IsNullOrWhiteSpace(biosVer) ? "BIOS info loaded" : $"BIOS {biosVer}";
        }

        var sys = inventory.Sections.FirstOrDefault(s => s.Title == "System & OS");
        if (sys is not null)
        {
            foreach (var item in sys.Items)
            {
                SystemOsRows.Add(new(item.Label, item.Value));
            }
        }

        var memMod = inventory.Sections.FirstOrDefault(s => s.Title == "Memory modules");
        if (memMod is not null)
        {
            foreach (var item in memMod.Items)
            {
                var parts = item.Value.Split('|', StringSplitOptions.TrimEntries);
                var capacity = parts.ElementAtOrDefault(0) ?? "—";
                var generation = parts.ElementAtOrDefault(1) ?? "—";
                var rated = parts.ElementAtOrDefault(2) ?? "—";
                var configured = parts.ElementAtOrDefault(3) ?? "—";
                var voltage = parts.FirstOrDefault(p => p.EndsWith(" V", StringComparison.OrdinalIgnoreCase)) ?? "—";
                var mfg = parts.Length >= 6 ? parts[^2] : (parts.ElementAtOrDefault(4) ?? "—");
                var partNumber = parts.Length >= 2 ? parts[^1] : "—";

                var physicalNote = "—";
                var rateDigits = new string(rated.TakeWhile(char.IsDigit).ToArray());
                if (int.TryParse(rateDigits, out var mtPerSec) && mtPerSec > 0)
                {
                    physicalNote = $"{mtPerSec / 2} MHz physical clock · {mtPerSec} MT/s effective";
                }

                MemoryModules.Add(new MemoryModuleCardViewModel(
                    item.Label,
                    capacity,
                    generation,
                    rated,
                    configured,
                    physicalNote,
                    voltage,
                    mfg,
                    partNumber));

                HeroRamTitle = $"{capacity} {generation}";
                HeroRamSub = $"{rated} · {item.Label}";
                MemoryPhysicalClockSummary = physicalNote;
            }
        }

        var spd = inventory.Sections.FirstOrDefault(s => s.Title == "Memory SPD profiles");
        if (spd is not null)
        {
            foreach (var item in spd.Items)
            {
                SpdProfileRows.Add(new(item.Label, item.Value));
            }
        }

        var storageHealth = inventory.Sections.FirstOrDefault(s => s.Title == "Storage health");
        if (storageHealth is not null)
        {
            var items = storageHealth.Items;
            string currentModel = "Physical Disk";
            string health = "Unknown";
            string opStatus = "—";
            string media = "—";
            string bus = "—";
            string firmware = "—";
            string capacity = "—";
            var extras = new List<string>();
            var hasDisk = false;

            void FlushDisk()
            {
                if (!hasDisk) return;
                var brush = health switch
                {
                    "Healthy" => ReadingDisplay.OkGreenBrush,
                    "Warning" => ReadingDisplay.WarningBrush,
                    "Unhealthy" => ReadingDisplay.ErrorBrush,
                    _ => ReadingDisplay.MutedBrush,
                };
                StorageDisks.Add(new StorageDiskCardViewModel(
                    currentModel,
                    health,
                    brush,
                    media,
                    bus,
                    firmware,
                    capacity,
                    opStatus,
                    extras.Count > 0 ? string.Join(" · ", extras) : "Raw SMART/NVMe logs require admin/driver access"));
            }

            foreach (var item in items)
            {
                if (item.Label == "Disk")
                {
                    FlushDisk();
                    hasDisk = true;
                    currentModel = item.Value;
                    health = "Unknown";
                    opStatus = media = bus = firmware = capacity = "—";
                    extras.Clear();
                }
                else if (item.Label == "Health") health = item.Value;
                else if (item.Label == "Operational status") opStatus = item.Value;
                else if (item.Label == "Media") media = item.Value;
                else if (item.Label == "Bus") bus = item.Value;
                else if (item.Label == "Firmware") firmware = item.Value;
                else if (item.Label == "Capacity") capacity = item.Value;
                else extras.Add($"{item.Label}: {item.Value}");
            }

            FlushDisk();

            if (StorageDisks.FirstOrDefault() is { } firstDisk)
            {
                HeroStorageTitle = firstDisk.Model;
                HeroStorageSub = $"{firstDisk.Capacity} · {firstDisk.Bus} {firstDisk.Media} · {firstDisk.Health}";
            }
        }
    }

    private async Task ExportAsync(ReportFormat format)
    {
        try
        {
            ReportStatusText = "Exporting current snapshot…";
            var snapshot = CreateSnapshot();
            var result = format switch
            {
                ReportFormat.Json => await _reportExporter.ExportJsonAsync(snapshot, _cts.Token),
                ReportFormat.Csv => await _reportExporter.ExportCsvAsync(snapshot, _cts.Token),
                ReportFormat.Html => await _reportExporter.ExportHtmlAsync(snapshot, _cts.Token),
                _ => await _reportExporter.ExportPdfAsync(snapshot, _cts.Token),
            };

            LastReportPath = result.Path;
            ReportStatusText = $"Exported {format.ToString().ToUpperInvariant()} with {result.ReadingCount} readings at {result.GeneratedAt.ToLocalTime():HH:mm:ss} to {result.Path}";
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            ReportStatusText = $"Export failed: {ex.Message}";
        }
    }

    private MonitoringSnapshot CreateSnapshot() =>
        new()
        {
            Providers = _monitoringService.ProviderStatuses,
            Devices = _monitoringService.Devices,
            Readings = _monitoringService.LatestReadings,
            Inventory = _inventory,
            Diagnostics = _findings,
            GeneratedAt = DateTimeOffset.UtcNow,
        };

    private static string ResolveAppVersion()
    {
        var assembly = typeof(MainWindowViewModel).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        return informational?.Split('+')[0] ?? assembly.GetName().Version?.ToString() ?? "dev";
    }

    private enum ReportFormat
    {
        Json,
        Csv,
        Pdf,
        Html,
    }

    private sealed class SessionStat
    {
        public double? Minimum { get; set; }
        public double? Maximum { get; set; }
        public int Count { get; set; }
    }
}

public sealed record HardwareDeviceFilterOption(string HardwareId, string Name, string Category)
{
    public static readonly HardwareDeviceFilterOption All = new(string.Empty, "All devices", "ALL");

    public override string ToString() => string.IsNullOrEmpty(HardwareId) ? Name : $"{Name} ({Category})";
}
