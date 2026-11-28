using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Wihomo.ViewModels;

namespace Wihomo.Views;

public sealed partial class LogsView : UserControl
{
    private readonly List<string> _allLines = [];
    private readonly ObservableCollection<string> _lines = [];

    public MainViewModel ViewModel { get; }

    public LogsView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        LogsList.ItemsSource = _lines;
        viewModel.Logs.LineAppended += AppendLine;
        viewModel.Logs.Cleared += ClearLines;
        viewModel.Logs.ReplayTo(AppendLine);
    }

    private void AppendLine(string line)
    {
        _allLines.Add(line);
        while (_allLines.Count > LogsViewModel.MaxLines)
        {
            _allLines.RemoveAt(0);
        }

        if (Matches(line))
        {
            _lines.Add(line);
        }

        ScrollToEndIfNeeded();
    }

    private void ClearLines()
    {
        _allLines.Clear();
        _lines.Clear();
    }

    private void LogSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        RebuildFilteredLines();
    }

    private void LogLevelFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RebuildFilteredLines();
    }

    private void RebuildFilteredLines()
    {
        if (LogsList is null)
        {
            return;
        }

        _lines.Clear();
        foreach (var line in _allLines)
        {
            if (Matches(line))
            {
                _lines.Add(line);
            }
        }

        ScrollToEndIfNeeded();
    }

    private bool Matches(string line)
    {
        var query = LogSearchBox?.Text?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(query)
            && !line.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return (LogLevelFilter?.SelectedIndex ?? 0) switch
        {
            1 => !line.Contains("level=", StringComparison.OrdinalIgnoreCase)
                || line.Contains("level=info", StringComparison.OrdinalIgnoreCase)
                || line.Contains("level=debug", StringComparison.OrdinalIgnoreCase),
            2 => line.Contains("level=warning", StringComparison.OrdinalIgnoreCase)
                || line.Contains("level=warn", StringComparison.OrdinalIgnoreCase),
            3 => line.Contains("level=error", StringComparison.OrdinalIgnoreCase)
                || line.Contains("level=fatal", StringComparison.OrdinalIgnoreCase)
                || line.Contains("错误", StringComparison.OrdinalIgnoreCase),
            _ => true,
        };
    }

    private void ScrollToEndIfNeeded()
    {
        if (PauseScrollCheckBox?.IsChecked == true || _lines.Count == 0)
        {
            return;
        }

        LogsList.ScrollIntoView(_lines[^1]);
    }

    private void CopyLogs_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(string.Join(Environment.NewLine, _lines));
        Clipboard.SetContent(package);
    }
}
