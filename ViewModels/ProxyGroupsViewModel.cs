using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using Wihomo.Models;

namespace Wihomo.ViewModels;

public sealed partial class ProxyMemberViewModel(string nodeName) : ObservableObject
{
    public string NodeName { get; } = nodeName;

    [ObservableProperty] private string _delay = "未测试";
}

public sealed class ProxyGroupViewModel(ProxyGroupInfo info, bool showCurrentInHeader)
{
    public ProxyGroupInfo Info { get; } = info;

    public string Name => Info.Name;

    public string Type => Info.Type;

    public string Current => Info.Current;

    public ObservableCollection<ProxyMemberViewModel> Members { get; } = [];

    /// <summary>内核在线时展示当前节点，离线读订阅缓存时没有可信的当前值。</summary>
    public string Display => showCurrentInHeader
        ? $"{Name} [{Type}] -> {Current}"
        : $"{Name} [{Type}]";

    /// <summary>列表第二行：协议类型与当前节点。</summary>
    public string Subtitle => string.IsNullOrWhiteSpace(Current) ? Type : $"{Type} · {Current}";

    public ProxyMemberViewModel? LoadMembers(IEnumerable<string> options, Func<string, string> delayOf, string? preferred)
    {
        Members.Clear();
        foreach (var option in options)
        {
            Members.Add(new ProxyMemberViewModel(option) { Delay = delayOf(option) });
        }

        var target = preferred ?? Current;
        return Members.FirstOrDefault(x => string.Equals(x.NodeName, target, StringComparison.Ordinal));
    }
}

/// <summary>
/// 代理组与成员。选择状态按组对象身份保存，刷新导致的重排不会再丢失用户选中项。
/// </summary>
public sealed partial class ProxyGroupsViewModel : ObservableObject
{
    [ObservableProperty] private ProxyGroupViewModel? _selectedGroup;
    [ObservableProperty] private ProxyMemberViewModel? _selectedMember;
    [ObservableProperty] private string _selectedGroupStatusText = "当前组: -";
    [ObservableProperty] private string _currentSelectionText = "当前选择: -";
    [ObservableProperty] private string _allDelayStatusText = "等待测速";
    [ObservableProperty] private bool _isTestingAllDelays;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private bool _sortByDelay;

    private Func<string, string> _delayOf = _ => "未测试";

    public ObservableCollection<ProxyGroupViewModel> Groups { get; } = [];

    public ObservableCollection<ProxyGroupViewModel> VisibleGroups { get; } = [];

    public ObservableCollection<ProxyMemberViewModel> VisibleMembers { get; } = [];

    public bool IsEmpty => Groups.Count == 0;

    public bool CanSelectMembers => SelectedGroup is { } group
        && string.Equals(group.Type, "select", StringComparison.OrdinalIgnoreCase);

    partial void OnSearchTextChanged(string value)
    {
        RefreshVisibleGroups();
        RefreshVisibleMembers();
    }

    partial void OnSortByDelayChanged(bool value) => RefreshVisibleMembers();

    public void Replace(IReadOnlyList<ProxyGroupInfo> groups, Func<string, string> delayOf, bool showCurrentInHeader)
    {
        var selectedName = SelectedGroup?.Name;
        _delayOf = delayOf;

        Groups.Clear();
        foreach (var group in groups)
        {
            Groups.Add(new ProxyGroupViewModel(group, showCurrentInHeader));
        }

        SelectedGroup = Groups.FirstOrDefault(x => string.Equals(x.Name, selectedName, StringComparison.Ordinal))
            ?? Groups.FirstOrDefault();
        RefreshVisibleGroups();
        RefreshVisibleMembers();
        OnPropertyChanged(nameof(IsEmpty));
    }

    public void Clear()
    {
        Groups.Clear();
        VisibleGroups.Clear();
        VisibleMembers.Clear();
        _delayOf = _ => "未测试";
        SelectedGroup = null;
        SelectedMember = null;
        SelectedGroupStatusText = "当前组: -";
        CurrentSelectionText = "当前选择: -";
        IsTestingAllDelays = false;
        OnPropertyChanged(nameof(IsEmpty));
    }

    /// <summary>测速结果落地后刷新当前组的延迟列，并保持所选节点不变。</summary>
    public void RefreshDelays(Func<string, string> delayOf)
    {
        _delayOf = delayOf;
        if (SelectedGroup is null)
        {
            return;
        }

        SelectedMember = SelectedGroup.LoadMembers(SelectedGroup.Info.Options, delayOf, SelectedMember?.NodeName);
        RefreshVisibleMembers();
    }

    /// <summary>就地改写已加载的节点行，供逐项返回的测速使用，避免整表重建。</summary>
    public void SetDelay(string nodeName, string delayText)
    {
        foreach (var member in Groups.SelectMany(x => x.Members))
        {
            if (string.Equals(member.NodeName, nodeName, StringComparison.Ordinal))
            {
                member.Delay = delayText;
            }
        }
    }

    private void RefreshVisibleGroups()
    {
        var query = SearchText.Trim();
        var selected = SelectedGroup;

        VisibleGroups.Clear();
        foreach (var group in Groups)
        {
            if (string.IsNullOrWhiteSpace(query)
                || group.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || group.Type.Contains(query, StringComparison.OrdinalIgnoreCase)
                || group.Current.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                VisibleGroups.Add(group);
            }
        }

        if (selected is not null && !VisibleGroups.Contains(selected))
        {
            SelectedGroup = VisibleGroups.FirstOrDefault();
        }
        else if (selected is null && VisibleGroups.Count > 0)
        {
            SelectedGroup = VisibleGroups[0];
        }
    }

    private void RefreshVisibleMembers()
    {
        var selectedMember = SelectedMember;
        var query = SearchText.Trim();
        var groupMatches = string.IsNullOrWhiteSpace(query)
            || (SelectedGroup?.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);

        VisibleMembers.Clear();
        if (SelectedGroup is not null)
        {
            var members = SelectedGroup.Members
                .Where(member => groupMatches || member.NodeName.Contains(query, StringComparison.OrdinalIgnoreCase));
            if (SortByDelay)
            {
                members = members
                    .OrderBy(member => DelayOrder(member.Delay))
                    .ThenBy(member => member.NodeName, StringComparer.OrdinalIgnoreCase);
            }

            foreach (var member in members)
            {
                VisibleMembers.Add(member);
            }
        }

        if (selectedMember is not null && VisibleMembers.Contains(selectedMember))
        {
            SelectedMember = selectedMember;
        }
        else
        {
            SelectedMember = VisibleMembers.FirstOrDefault(x =>
                string.Equals(x.NodeName, SelectedGroup?.Current, StringComparison.Ordinal))
                ?? VisibleMembers.FirstOrDefault();
        }
    }

    private static int DelayOrder(string delay)
    {
        var value = delay.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return int.TryParse(value, out var milliseconds) ? milliseconds : int.MaxValue;
    }

    partial void OnSelectedGroupChanged(ProxyGroupViewModel? value)
    {
        OnPropertyChanged(nameof(CanSelectMembers));

        if (value is null)
        {
            SelectedMember = null;
            VisibleMembers.Clear();
            SelectedGroupStatusText = "当前组: -";
            CurrentSelectionText = "当前选择: -";
            return;
        }

        SelectedGroupStatusText = $"当前组: {value.Name} ({value.Type})";
        CurrentSelectionText = $"当前选择: {value.Current}";
        SelectedMember = value.LoadMembers(value.Info.Options, _delayOf, preferred: null);
        RefreshVisibleMembers();
    }
}
