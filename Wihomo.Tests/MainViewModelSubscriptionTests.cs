using System.IO;
using System.Reflection;
using System.Text.Json;
using Wihomo.Models;
using Wihomo.Services;
using Wihomo.Services.Realtime;
using Wihomo.ViewModels;

namespace Wihomo.Tests;

/// <summary>
/// 删除订阅的持久化行为。设置文件落在临时目录，全程不触碰真实 %AppData%，
/// 也不会启动内核（StartCoreOnProgramStart 固定为 false）。
/// </summary>
public class MainViewModelSubscriptionTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _directory;
    private readonly string _settingsPath;
    private readonly MainViewModel _viewModel;

    public MainViewModelSubscriptionTests()
    {
        _directory = Path.Combine(TestPaths.TempRoot, $"wihomo-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _settingsPath = Path.Combine(_directory, "settings.json");
        WriteSettings(TwoSubscriptionSettings(_directory));

        _viewModel = new MainViewModel(
            new SettingsService(_settingsPath),
            new MihomoConfigBuilder(),
            new SubscriptionConfigComposer(),
            new SubscriptionFormatConverter(),
            new MihomoProcessManager(),
            new MihomoApiClient(),
            new SystemProxyService(),
            new WindowsStartupService(),
            new MihomoTelemetry(),
            new DirectUiDispatcher());
    }

    [Fact]
    public async Task 删除活动订阅后立即落盘并清除活动标记()
    {
        await _viewModel.InitializeAsync();
        _viewModel.Subscriptions.SelectedSubscription = _viewModel.Subscriptions.FindByName("主订阅");

        var subscriptionDir = Path.Combine(_directory, "subscriptions");
        Directory.CreateDirectory(subscriptionDir);
        var activePath = Path.Combine(subscriptionDir, "active.yaml");
        var subscriptionPath = Path.Combine(
            subscriptionDir,
            $"{MihomoConfigBuilder.NormalizeName("主订阅")}.yaml");
        File.WriteAllText(activePath, "mixed-port: 1");
        File.WriteAllText(subscriptionPath, "mixed-port: 1");

        await _viewModel.RemoveSubscriptionCommand.ExecuteAsync(null);

        var saved = ReadSettings();
        Assert.Null(saved.Subscriptions.FirstOrDefault(x => x.Name == "主订阅"));
        Assert.NotNull(saved.Subscriptions.FirstOrDefault(x => x.Name == "备用订阅"));
        Assert.Equal(string.Empty, saved.ActiveSubscriptionName);
        Assert.False(File.Exists(activePath));
        Assert.False(File.Exists(subscriptionPath));
        Assert.Equal("订阅已删除。", _viewModel.Message);
    }

    [Fact]
    public async Task 删除非活动订阅保留活动标记()
    {
        await _viewModel.InitializeAsync();
        _viewModel.Subscriptions.SelectedSubscription = _viewModel.Subscriptions.FindByName("备用订阅");

        await _viewModel.RemoveSubscriptionCommand.ExecuteAsync(null);

        var saved = ReadSettings();
        Assert.Null(saved.Subscriptions.FirstOrDefault(x => x.Name == "备用订阅"));
        Assert.Equal("主订阅", saved.ActiveSubscriptionName);
        Assert.True(saved.Subscriptions.Single(x => x.Name == "主订阅").Enabled);
    }

    [Fact]
    public async Task 未选中订阅时报错且不改写设置文件()
    {
        await _viewModel.InitializeAsync();
        var before = File.ReadAllText(_settingsPath);

        await _viewModel.RemoveSubscriptionCommand.ExecuteAsync(null);

        Assert.Contains("请先选择要删除的订阅", _viewModel.Message);
        Assert.Equal(before, File.ReadAllText(_settingsPath));
    }

    [Fact]
    public async Task CloneSettings_深拷贝所有嵌套对象()
    {
        await _viewModel.InitializeAsync();

        var cloneMethod = typeof(MainViewModel).GetMethod(
            "CloneSettings",
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("CloneSettings 方法不存在。");
        var settingsField = typeof(MainViewModel).GetField(
            "_settings",
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("_settings 字段不存在。");

        var original = (AppSettings)settingsField.GetValue(_viewModel)!;
        var clone = (AppSettings)cloneMethod.Invoke(_viewModel, null)!;

        Assert.NotSame(original, clone);
        Assert.NotSame(original.Core, clone.Core);
        Assert.NotSame(original.Dns, clone.Dns);
        Assert.NotSame(original.Dns.FakeIpFilter, clone.Dns.FakeIpFilter);
        Assert.NotSame(original.Dns.DefaultNameserver, clone.Dns.DefaultNameserver);
        Assert.NotSame(original.Dns.Nameserver, clone.Dns.Nameserver);
        Assert.NotSame(original.Dns.Fallback, clone.Dns.Fallback);
        Assert.NotSame(original.Dns.FallbackFilterIpCidr, clone.Dns.FallbackFilterIpCidr);
        Assert.NotSame(original.GeoxUrls, clone.GeoxUrls);
        Assert.NotSame(original.ProxyTest, clone.ProxyTest);
        Assert.NotSame(original.Subscriptions, clone.Subscriptions);
        Assert.NotSame(original.Subscriptions[0], clone.Subscriptions[0]);
        Assert.NotSame(original.SubscriptionRules, clone.SubscriptionRules);
        Assert.NotSame(original.DelayResults, clone.DelayResults);

        clone.Dns.Nameserver.Add("9.9.9.9");
        clone.ProxyTest.Url = "https://changed.example";
        clone.Subscriptions[0].Name = "已修改";
        clone.SubscriptionRules.Add("MATCH,DIRECT");
        clone.DelayResults["node"] = "10 ms";

        Assert.DoesNotContain("9.9.9.9", original.Dns.Nameserver);
        Assert.NotEqual("https://changed.example", original.ProxyTest.Url);
        Assert.DoesNotContain("node", original.DelayResults);
        Assert.NotEqual("已修改", original.Subscriptions[0].Name);
        Assert.Empty(original.SubscriptionRules);
    }

    [Fact]
    public async Task 保存设置会生成内核配置()
    {
        await _viewModel.InitializeAsync();

        var subscriptionDir = Path.Combine(_directory, "subscriptions");
        Directory.CreateDirectory(subscriptionDir);
        File.WriteAllText(Path.Combine(subscriptionDir, "active.yaml"), Fixtures.SubscriptionYaml);

        await _viewModel.SaveSettingsCommand.ExecuteAsync(null);

        var configPath = Path.Combine(_directory, "config.yaml");
        Assert.True(
            File.Exists(configPath),
            _viewModel.Message + Environment.NewLine + string.Join(Environment.NewLine, _viewModel.Logs.Lines));
        Assert.Contains("mixed-port", File.ReadAllText(configPath));
        Assert.Contains("已生成 mihomo 配置文件", _viewModel.Message);
    }

    [Fact]
    public async Task 偏好设置自动保存但不会提交未保存的配置修改()
    {
        await _viewModel.InitializeAsync();

        _viewModel.Settings.StartCoreOnProgramStart = true;
        _viewModel.Settings.ProxyTestUrl = "https://example.com/generate_204";
        _viewModel.Settings.MixedPortText = "7899";

        await Task.Delay(1200);

        var saved = ReadSettings();
        Assert.True(saved.StartCoreOnProgramStart);
        Assert.Equal("https://example.com/generate_204", saved.ProxyTest.Url);
        Assert.Equal(7890, saved.Core.MixedPort);
        Assert.True(_viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task 撤销恢复到最近一次保存的设置()
    {
        await _viewModel.InitializeAsync();
        var originalPort = _viewModel.Settings.MixedPortText;

        _viewModel.Settings.MixedPortText = "7999";
        Assert.True(_viewModel.HasUnsavedChanges);

        _viewModel.UndoChangesCommand.Execute(null);

        Assert.Equal(originalPort, _viewModel.Settings.MixedPortText);
        Assert.False(_viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task 恢复默认只改草稿不立即落盘()
    {
        await _viewModel.InitializeAsync();
        var before = File.ReadAllText(_settingsPath);

        _viewModel.Settings.EnableDns = false;
        _viewModel.RestoreDefaultsCommand.Execute(null);

        Assert.True(_viewModel.Settings.EnableDns);
        Assert.True(_viewModel.HasUnsavedChanges);
        Assert.Equal(before, File.ReadAllText(_settingsPath));
    }

    [Fact]
    public void 订阅按间隔判断是否到期()
    {
        var now = DateTimeOffset.UtcNow;
        var subscription = new SubscriptionItem
        {
            Name = "测试",
            Url = "https://example.com/sub",
            Enabled = true,
            IntervalSeconds = 600,
        };

        Assert.True(MainViewModel.IsSubscriptionDue(subscription, now));

        subscription.LastAttemptAt = now.AddMinutes(-5);
        Assert.False(MainViewModel.IsSubscriptionDue(subscription, now));

        subscription.LastAttemptAt = now.AddMinutes(-11);
        Assert.True(MainViewModel.IsSubscriptionDue(subscription, now));

        subscription.Enabled = false;
        Assert.False(MainViewModel.IsSubscriptionDue(subscription, now));
    }

    [Fact]
    public async Task 订阅URL只接受HTTP和HTTPS()
    {
        await _viewModel.InitializeAsync();
        _viewModel.Subscriptions.EditName = "本地文件";
        _viewModel.Subscriptions.EditUrl = "file:///C:/sub.yaml";
        _viewModel.Subscriptions.EditIntervalText = "3600";

        await _viewModel.AddOrUpdateSubscriptionCommand.ExecuteAsync(null);

        Assert.Contains("订阅 URL 无效", _viewModel.Message);
        Assert.Equal(2, _viewModel.Subscriptions.Items.Count);
    }

    [Fact]
    public async Task 从文件导入本地YAML订阅()
    {
        await _viewModel.InitializeAsync();
        var source = Path.Combine(_directory, "本地导入.yaml");
        await File.WriteAllTextAsync(source, Fixtures.SubscriptionYaml);

        await _viewModel.ImportSubscriptionFileAsync(source);

        var saved = ReadSettings();
        var imported = Assert.Single(saved.Subscriptions.Where(x => x.Name == "本地导入"));
        Assert.Equal(string.Empty, imported.Url);
        Assert.True(File.Exists(Path.Combine(
            _directory,
            "subscriptions",
            $"{MihomoConfigBuilder.NormalizeName("本地导入")}.yaml")));
    }

    [Fact]
    public async Task 导出和导入设置作为草稿恢复()
    {
        await _viewModel.InitializeAsync();
        var exportPath = Path.Combine(_directory, "export.json");
        await _viewModel.ExportSettingsToFileAsync(exportPath);

        _viewModel.Settings.MixedPortText = "9999";
        await _viewModel.ImportSettingsFromFileAsync(exportPath);

        Assert.Equal("7890", _viewModel.Settings.MixedPortText);
        Assert.True(_viewModel.HasUnsavedChanges);
    }

    public void Dispose()
    {
        _viewModel.Dispose();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static AppSettings TwoSubscriptionSettings(string workingDirectory) => new()
    {
        Core = new CoreRuntimeSettings
        {
            // 显式给一个临时工作目录，避免 ApplyDefaults 把空值指到真实的 %LocalAppData%。
            WorkingDirectory = workingDirectory,
        },
        Subscriptions =
        [
            new SubscriptionItem { Name = "主订阅", Url = "https://a/sub", IntervalSeconds = 3600, Enabled = true },
            new SubscriptionItem { Name = "备用订阅", Url = "https://b/sub", IntervalSeconds = 3600, Enabled = false },
        ],
        ActiveSubscriptionName = "主订阅",
        StartCoreOnProgramStart = false,
        StartWithWindows = false,
    };

    private void WriteSettings(AppSettings settings)
    {
        File.WriteAllText(_settingsPath, JsonSerializer.Serialize(settings, JsonOptions));
    }

    private AppSettings ReadSettings()
    {
        return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsPath), JsonOptions)
            ?? throw new InvalidOperationException("设置文件反序列化失败。");
    }
}
