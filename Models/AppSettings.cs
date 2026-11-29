namespace Wihomo.Models;

public sealed class AppSettings
{
    public CoreRuntimeSettings Core { get; set; } = new();
    public List<SubscriptionItem> Subscriptions { get; set; } = [];
    public string ActiveSubscriptionName { get; set; } = string.Empty;
    public List<string> SubscriptionRules { get; set; } = [];
    public GeoxUrlSettings GeoxUrls { get; set; } = new();
    public DnsSettings Dns { get; set; } = new();
    public ProxyTestSettings ProxyTest { get; set; } = new();
    public string RuleOverrides { get; set; } = string.Empty;
    public int StatsRefreshSeconds { get; set; } = 2;
    public bool StartCoreOnProgramStart { get; set; }
    public bool StartWithWindows { get; set; }
    public bool CloseToTray { get; set; } = true;
    public string Mode { get; set; } = "rule";
    public bool AllowLan { get; set; }
    public bool SkipCertVerify { get; set; }
    public Dictionary<string, string> DelayResults { get; set; } = new(StringComparer.Ordinal);
    public bool GeoDataMode { get; set; }
    public bool GeoAutoUpdate { get; set; } = true;
    public int GeoUpdateIntervalHours { get; set; } = 24;
}
