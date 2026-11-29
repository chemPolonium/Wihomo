using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Wihomo.Views;

public sealed partial class OverviewView : UserControl
{
    private bool _syncingMode;

    public MainViewModel ViewModel { get; }

    public string AppVersionText { get; } =
        $"程序版本: {typeof(App).Assembly.GetName().Version?.ToString(3) ?? "未知"}";

    public OverviewView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        Loaded += (_, _) => SyncMode();
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentMode))
        {
            SyncMode();
        }
    }

    private async void ModeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingMode)
        {
            return;
        }

        var mode = ModeSelector.SelectedIndex switch
        {
            1 => "global",
            2 => "direct",
            _ => "rule",
        };

        await ViewModel.SetModeCommand.ExecuteAsync(mode);
        SyncMode();
    }

    private void SyncMode()
    {
        var index = ViewModel.CurrentMode switch
        {
            "global" => 1,
            "direct" => 2,
            _ => 0,
        };

        if (ModeSelector.SelectedIndex == index)
        {
            return;
        }

        _syncingMode = true;
        try
        {
            ModeSelector.SelectedIndex = index;
        }
        finally
        {
            _syncingMode = false;
        }
    }
}
