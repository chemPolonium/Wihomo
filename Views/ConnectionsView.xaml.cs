using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Wihomo.Views;

public sealed partial class ConnectionsView : UserControl
{
    private bool _isDetailsOpen;

    public MainViewModel ViewModel { get; }

    public ConnectionsView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    private async void ConnectionDetails_Click(object sender, RoutedEventArgs e)
    {
        var connection = ViewModel.Telemetry.SelectedConnection;
        if (connection is null || _isDetailsOpen)
        {
            return;
        }

        _isDetailsOpen = true;
        try
        {
            ConnectionDetailsText.Text = connection.GetDetails();
            ConnectionDetailsDialog.XamlRoot = XamlRoot;
            await ConnectionDetailsDialog.ShowAsync();
        }
        finally
        {
            _isDetailsOpen = false;
        }
    }
}
