using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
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

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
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
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainWindowViewModel.IsCompactMode) || _viewModel is null)
        {
            return;
        }

        if (_viewModel.IsCompactMode)
        {
            EnterCompact();
        }
        else
        {
            ExitCompact();
        }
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
