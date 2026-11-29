using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;

namespace Wihomo.Views;

public sealed partial class SubscriptionsView : UserControl
{
    public MainViewModel ViewModel { get; }

    public SubscriptionsView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    private async void ImportFromClipboard_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var package = Clipboard.GetContent();
            if (!package.Contains(StandardDataFormats.Text))
            {
                ViewModel.Message = "剪贴板中没有可导入的文本。";
                return;
            }

            var text = (await package.GetTextAsync()).Trim();
            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                ViewModel.Message = "剪贴板内容不是有效的 HTTP/HTTPS 订阅地址。";
                return;
            }

            ViewModel.Subscriptions.EditUrl = text;
            if (string.IsNullOrWhiteSpace(ViewModel.Subscriptions.EditName))
            {
                ViewModel.Subscriptions.EditName = uri.Host;
            }

            ViewModel.Message = "已读取剪贴板订阅地址，请确认名称后点击新增/更新。";
        }
        catch (Exception ex)
        {
            ViewModel.Message = $"读取剪贴板失败: {ex.Message}";
        }
    }

    private async void ImportFromFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker();
            foreach (var extension in new[] { ".yaml", ".yml", ".txt", ".conf" })
            {
                picker.FileTypeFilter.Add(extension);
            }

            PickerHelper.Initialize(picker);
            var file = await picker.PickSingleFileAsync();
            if (file is null)
            {
                return;
            }

            await ViewModel.ImportSubscriptionFileAsync(file.Path);
        }
        catch (Exception ex)
        {
            ViewModel.Message = $"导入订阅文件失败: {ex.Message}";
        }
    }
}
