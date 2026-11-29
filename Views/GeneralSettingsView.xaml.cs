using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace Wihomo.Views;

public sealed partial class GeneralSettingsView : UserControl
{
    public MainViewModel ViewModel { get; }

    public GeneralSettingsView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    private async void ExportSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileSavePicker
            {
                SuggestedFileName = "wihomo-settings",
            };
            picker.FileTypeChoices.Add("JSON", [".json"]);
            PickerHelper.Initialize(picker);

            var file = await picker.PickSaveFileAsync();
            if (file is null)
            {
                return;
            }

            await ViewModel.ExportSettingsToFileAsync(file.Path);
        }
        catch (Exception ex)
        {
            ViewModel.Message = $"导出设置失败: {ex.Message}";
        }
    }

    private async void ImportSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".json");
            PickerHelper.Initialize(picker);

            var file = await picker.PickSingleFileAsync();
            if (file is null)
            {
                return;
            }

            await ViewModel.ImportSettingsFromFileAsync(file.Path);
        }
        catch (Exception ex)
        {
            ViewModel.Message = $"导入设置失败: {ex.Message}";
        }
    }
}
