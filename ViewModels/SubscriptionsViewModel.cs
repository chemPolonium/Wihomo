using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using Wihomo.Models;
using Wihomo.Services;

namespace Wihomo.ViewModels;

public sealed class SubscriptionRowViewModel(SubscriptionItem item)
{
    public SubscriptionItem Item { get; } = item;

    public string Status => Item.Enabled ? "★ 活动" : "停用";

    public string Name => Item.Name;

    public string Used => SettingsParsing.FormatBytes(Item.UploadBytes + Item.DownloadBytes);

    public string Total => Item.TotalBytes > 0 ? SettingsParsing.FormatBytes(Item.TotalBytes) : "-";

    public string Expires => Item.ExpireAt?.ToString("yyyy-MM-dd", CultureInfo.CurrentCulture) ?? "-";

    public string Updated => Item.LastUpdatedAt is { } updated
        ? updated.ToLocalTime().ToString("MM-dd HH:mm", CultureInfo.CurrentCulture)
        : string.IsNullOrWhiteSpace(Item.LastUpdateError) ? "未更新" : "更新失败";

    public string UpdatedToolTip => string.IsNullOrWhiteSpace(Item.LastUpdateError)
        ? Updated
        : $"上次更新: {Updated}\n{Item.LastUpdateError}";
}

/// <summary>
/// 订阅列表与编辑区。选中项按对象身份而非列表索引回查，
/// 因此刷新导致的重排或改名不会再让选中项错位。
/// </summary>
public sealed partial class SubscriptionsViewModel : ObservableObject
{
    [ObservableProperty] private SubscriptionRowViewModel? _selectedSubscription;
    [ObservableProperty] private string _editName = string.Empty;
    [ObservableProperty] private string _editUrl = string.Empty;
    [ObservableProperty] private string _editIntervalText = "3600";
    [ObservableProperty] private bool _editSkipCertVerify;

    public ObservableCollection<SubscriptionRowViewModel> Items { get; } = [];

    public bool HasSelection => SelectedSubscription is not null;

    public bool IsEmpty => Items.Count == 0;

    public string ActiveSubscriptionSummary { get; private set; } = "未激活订阅";

    private bool _isRestoringSelection;

    public void Load(AppSettings settings)
    {
        var selectedName = SelectedSubscription?.Name;
        var isEditing = IsEditingExisting(selectedName);

        RestoreRows(settings.Subscriptions, selectedName);

        if (!isEditing || SelectedSubscription is null)
        {
            EditName = string.Empty;
            EditUrl = string.Empty;
            EditSkipCertVerify = false;
        }
    }

    /// <summary>行的显示值是从 SubscriptionItem 投影出来的只读快照，值变化后按行重建以刷新 DataGrid。</summary>
    public void RefreshCells()
    {
        var selectedName = SelectedSubscription?.Name;
        RestoreRows(Items.Select(x => x.Item).ToList(), selectedName);
    }

    private void RestoreRows(IEnumerable<SubscriptionItem> subscriptions, string? selectedName)
    {
        _isRestoringSelection = true;
        try
        {
            Items.Clear();
            foreach (var subscription in subscriptions)
            {
                Items.Add(new SubscriptionRowViewModel(subscription));
            }

            SelectedSubscription = FindByName(selectedName);
        }
        finally
        {
            _isRestoringSelection = false;
        }

        OnPropertyChanged(nameof(IsEmpty));
        UpdateActiveSummary();
    }

    private void UpdateActiveSummary()
    {
        var active = Items.FirstOrDefault(x => x.Item.Enabled);
        ActiveSubscriptionSummary = active is null
            ? "未激活订阅"
            : $"{active.Name} · 已用 {active.Used} / {active.Total} · 到期 {active.Expires} · 更新 {active.Updated}";
        OnPropertyChanged(nameof(ActiveSubscriptionSummary));
    }

    public void AddNew(SubscriptionItem subscription)
    {
        Items.Add(new SubscriptionRowViewModel(subscription));
    }

    public SubscriptionRowViewModel? FindByName(string? name)
    {
        if (name is null)
        {
            return null;
        }

        return Items.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private bool IsEditingExisting(string? selectedName)
    {
        return selectedName is not null
            && string.Equals(EditName, selectedName, StringComparison.Ordinal);
    }

    partial void OnSelectedSubscriptionChanged(SubscriptionRowViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelection));

        if (value is null || _isRestoringSelection)
        {
            return;
        }

        EditName = value.Item.Name;
        EditUrl = value.Item.Url;
        EditIntervalText = value.Item.IntervalSeconds.ToString(CultureInfo.InvariantCulture);
        EditSkipCertVerify = value.Item.SkipCertVerify;
    }
}
