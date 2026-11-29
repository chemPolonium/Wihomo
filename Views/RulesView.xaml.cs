using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Wihomo.Services;

namespace Wihomo.Views;

public sealed partial class RulesView : UserControl
{
    private bool _isRuleMatchOpen;

    public MainViewModel ViewModel { get; }

    public RulesView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    private void RulesSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (RulesPanel is null || OverridesPanel is null || RefreshRulesButton is null)
        {
            return;
        }

        var showOverrides = sender.SelectedItem == OverridesSelectorItem;
        RulesPanel.Visibility = showOverrides ? Visibility.Collapsed : Visibility.Visible;
        OverridesPanel.Visibility = showOverrides ? Visibility.Visible : Visibility.Collapsed;
        RefreshRulesButton.Visibility = showOverrides ? Visibility.Collapsed : Visibility.Visible;
        RulesSearchBox.Visibility = showOverrides ? Visibility.Collapsed : Visibility.Visible;
        MatchRulesButton.Visibility = showOverrides ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void RuleMatch_Click(object sender, RoutedEventArgs e)
    {
        if (_isRuleMatchOpen)
        {
            return;
        }

        _isRuleMatchOpen = true;
        try
        {
            RuleResultText.Text = string.Empty;
            RuleMatchDialog.XamlRoot = XamlRoot;
            await RuleMatchDialog.ShowAsync();
        }
        finally
        {
            _isRuleMatchOpen = false;
        }
    }

    private void RuleMatchDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;

        int? port = null;
        if (!string.IsNullOrWhiteSpace(RulePortBox.Text))
        {
            if (!int.TryParse(RulePortBox.Text.Trim(), out var parsedPort)
                || parsedPort is < 1 or > 65535)
            {
                RuleResultText.Text = "端口必须是 1–65535 之间的数字。";
                return;
            }

            port = parsedPort;
        }

        var result = RuleMatchService.Match(ViewModel.Rules.ActiveRules, RuleTargetBox.Text, port);
        RuleResultText.Text = result.Rule is null
            ? result.Message
            : $"{result.Rule}{Environment.NewLine}策略: {result.Policy}{Environment.NewLine}{result.Message}";
    }

    // WinUI TextBox 没有 AcceptsTab：手动插入制表符，保持 YAML 编辑体验。
    private void OverridesTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Tab)
        {
            return;
        }

        var textBox = OverridesTextBox;
        var start = textBox.SelectionStart;
        textBox.Text = textBox.Text.Insert(start, "\t");
        textBox.SelectionStart = start + 1;
        e.Handled = true;
    }
}
