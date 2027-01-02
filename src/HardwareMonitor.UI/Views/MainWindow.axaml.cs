using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HardwareMonitor.UI.Controls;
using HardwareMonitor.UI.ViewModels;

namespace HardwareMonitor.UI.Views;

public partial class MainWindow : Window
{
    private const double FullMinWidth = 1040;
    private const double FullMinHeight = 640;
    private const double CompactWidth = 420;
    private const double CompactHeight = 430;

    private MainWindowViewModel? _viewModel;
    private Size _restoreSize;
    private WindowState _restoreState;
    private bool _restoreTopmost;
    private bool _hasSavedBounds;
    private TrayIcon? _trayIcon;
    private NativeMenuItem? _trayPauseItem;
    private NativeMenuItem? _trayMiniItem;
    private Stream? _trayIconStream;
    private bool _isExiting;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Opened += OnWindowOpened;
        Closing += OnWindowClosing;
        Closed += OnWindowClosed;
        KeyDown += OnWindowKeyDown;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            var handled = true;
            switch (e.Key)
            {
                case Key.D1 or Key.NumPad1:
                    _viewModel.SelectNavCommand.Execute("0");
                    break;
                case Key.D2 or Key.NumPad2:
                    _viewModel.SelectNavCommand.Execute("1");
                    break;
                case Key.D3 or Key.NumPad3:
                    _viewModel.SelectNavCommand.Execute("2");
                    break;
                case Key.D4 or Key.NumPad4:
                    _viewModel.SelectNavCommand.Execute("3");
                    break;
                case Key.D5 or Key.NumPad5:
                    _viewModel.SelectNavCommand.Execute("4");
                    break;
                case Key.D6 or Key.NumPad6:
                    _viewModel.SelectNavCommand.Execute("5");
                    break;
                case Key.D7 or Key.NumPad7:
                    _viewModel.SelectNavCommand.Execute("6");
                    break;
                case Key.D8 or Key.NumPad8:
                    _viewModel.SelectNavCommand.Execute("7");
                    break;
                case Key.D9 or Key.NumPad9:
                    _viewModel.SelectNavCommand.Execute("8");
                    break;
                case Key.D0 or Key.NumPad0:
                    _viewModel.SelectNavCommand.Execute("9");
                    break;
                case Key.M:
                    _viewModel.ToggleCompactModeCommand.Execute(null);
                    break;
                case Key.P:
                    _viewModel.TogglePauseCommand.Execute(null);
                    break;
                case Key.U:
                    _viewModel.ToggleTemperatureUnitCommand.Execute(null);
                    break;
                case Key.T:
                    _viewModel.ToggleThemeCommand.Execute(null);
                    break;
                default:
                    handled = false;
                    break;
            }

            if (handled)
            {
                e.Handled = true;
                return;
            }
        }

        if (e.Key == Key.F5)
        {
            if (_viewModel.RefreshCommand.CanExecute(null))
            {
                _viewModel.RefreshCommand.Execute(null);
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _viewModel.IsCompactMode)
        {
            _viewModel.ToggleCompactModeCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnWindowOpened(object? sender, EventArgs e)
    {
        EnsureTrayIcon();

        if (_viewModel?.StartMinimizedToTray == true)
        {
            Hide();
        }
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_isExiting)
        {
            return;
        }

        if (_viewModel?.MinimizeToTrayOnClose == true && _trayIcon is not null)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        _isExiting = true;
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        DisposeTray();

        if (!_isExiting)
        {
            _isExiting = true;
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.Shutdown();
            }
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as MainWindowViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        UpdateTrayTooltip();
        UpdateTrayMenuText();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        if (e.PropertyName == nameof(MainWindowViewModel.IsCompactMode))
        {
            if (_viewModel.IsCompactMode)
            {
                EnterCompact();
            }
            else
            {
                ExitCompact();
            }

            UpdateTrayMenuText();
        }
        else if (e.PropertyName == nameof(MainWindowViewModel.TrayTooltipText))
        {
            UpdateTrayTooltip();
        }
        else if (e.PropertyName == nameof(MainWindowViewModel.IsPaused))
        {
            UpdateTrayMenuText();
        }
    }

    private void EnsureTrayIcon()
    {
        if (_trayIcon is not null || Application.Current is null)
        {
            return;
        }

        try
        {
            _trayIconStream = AssetLoader.Open(new Uri("avares://HardwareMonitor.UI/Assets/dhm-logo.ico"));
            var icon = new WindowIcon(_trayIconStream);

            var menu = new NativeMenu();
            var openItem = new NativeMenuItem("Open Deep Hardware Monitor");
            openItem.Click += (_, _) => Dispatcher.UIThread.Post(ShowFromTray);

            _trayMiniItem = new NativeMenuItem("Mini HUD");
            _trayMiniItem.Click += (_, _) =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    ShowFromTray();
                    _viewModel?.ToggleCompactModeCommand.Execute(null);
                });
            };

            _trayPauseItem = new NativeMenuItem("Pause monitoring");
            _trayPauseItem.Click += (_, _) =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    _viewModel?.TogglePauseCommand.Execute(null);
                    UpdateTrayMenuText();
                });
            };

            var exitItem = new NativeMenuItem("Exit");
            exitItem.Click += (_, _) => Dispatcher.UIThread.Post(ExitApplication);

            menu.Items.Add(openItem);
            menu.Items.Add(_trayMiniItem);
            menu.Items.Add(_trayPauseItem);
            menu.Items.Add(exitItem);

            _trayIcon = new TrayIcon
            {
                Icon = icon,
                ToolTipText = _viewModel?.TrayTooltipText ?? "Deep Hardware Monitor",
                Menu = menu,
                IsVisible = true,
            };
            _trayIcon.Clicked += (_, _) => Dispatcher.UIThread.Post(ShowFromTray);

            TrayIcon.SetIcons(Application.Current, new TrayIcons { _trayIcon });
            UpdateTrayMenuText();
            UpdateTrayTooltip();
        }
        catch
        {
            _trayIconStream?.Dispose();
            _trayIconStream = null;
            _trayIcon?.Dispose();
            _trayIcon = null;
            _trayPauseItem = null;
            _trayMiniItem = null;
        }
    }

    private void ShowFromTray()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    private void ExitApplication()
    {
        _isExiting = true;
        DisposeTray();

        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
        else
        {
            Close();
        }
    }

    private void UpdateTrayTooltip()
    {
        if (_trayIcon is not null)
        {
            _trayIcon.ToolTipText = _viewModel?.TrayTooltipText ?? "Deep Hardware Monitor";
        }
    }

    private void UpdateTrayMenuText()
    {
        if (_trayPauseItem is not null)
        {
            _trayPauseItem.Header = _viewModel?.IsPaused == true ? "Resume monitoring" : "Pause monitoring";
        }

        if (_trayMiniItem is not null)
        {
            _trayMiniItem.Header = _viewModel?.IsCompactMode == true ? "Restore full window" : "Mini HUD";
        }
    }

    private void DisposeTray()
    {
        if (_trayIcon is not null)
        {
            try
            {
                _trayIcon.IsVisible = false;
                if (Application.Current is not null)
                {
                    TrayIcon.SetIcons(Application.Current, new TrayIcons());
                }

                _trayIcon.Dispose();
            }
            catch
            {
                // Tray cleanup must never block application shutdown.
            }

            _trayIcon = null;
        }

        _trayPauseItem = null;
        _trayMiniItem = null;
        _trayIconStream?.Dispose();
        _trayIconStream = null;
    }

    private void EnterCompact()
    {
        if (!_hasSavedBounds)
        {
            _restoreSize = new Size(Width, Height);
            _restoreState = WindowState;
            _restoreTopmost = Topmost;
            _hasSavedBounds = true;
        }

        WindowState = WindowState.Normal;
        MinWidth = 340;
        MinHeight = 300;
        Width = CompactWidth;
        Height = CompactHeight;
        Topmost = true;
    }

    private void ExitCompact()
    {
        if (!_hasSavedBounds)
        {
            return;
        }

        MinWidth = FullMinWidth;
        MinHeight = FullMinHeight;
        Width = _restoreSize.Width;
        Height = _restoreSize.Height;
        Topmost = _restoreTopmost;
        WindowState = _restoreState == WindowState.Minimized ? WindowState.Normal : _restoreState;
        _hasSavedBounds = false;
    }

    private void CompactHost_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (e.Source is Visual source && source.FindAncestorOfType<Button>() is not null)
        {
            return;
        }

        BeginMoveDrag(e);
    }
}
