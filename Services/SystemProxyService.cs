using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Wihomo.Services;

public sealed class SystemProxyService
{
    private const string InternetSettingsPath = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
    private const int InternetOptionSettingsChanged = 39;
    private const int InternetOptionRefresh = 37;

    private ProxySnapshot? _previous;

    public void Enable(string host, int port, bool bypassLocalNetworks = false)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException("系统代理主机不能为空。");
        }

        if (port <= 0)
        {
            throw new InvalidOperationException("系统代理端口必须是正整数。");
        }

        using var key = Registry.CurrentUser.OpenSubKey(InternetSettingsPath, writable: true)
            ?? throw new InvalidOperationException("无法打开 Windows Internet Settings 注册表。");

        _previous ??= ProxySnapshot.Capture(key);
        key.SetValue("ProxyEnable", 1, RegistryValueKind.DWord);
        key.SetValue("ProxyServer", $"{host}:{port}", RegistryValueKind.String);
        key.SetValue("ProxyOverride", BuildProxyOverride(_previous.ProxyOverride, bypassLocalNetworks), RegistryValueKind.String);
        key.DeleteValue("AutoConfigURL", throwOnMissingValue: false);
        RefreshSystemProxy();
    }

    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(InternetSettingsPath, writable: true)
            ?? throw new InvalidOperationException("无法打开 Windows Internet Settings 注册表。");

        if (_previous is not null)
        {
            _previous.Restore(key);
            _previous = null;
        }

        RefreshSystemProxy();
    }

    internal static string BuildProxyOverride(string? existing, bool bypassLocalNetworks)
    {
        var values = new List<string>();
        if (!string.IsNullOrWhiteSpace(existing))
        {
            values.AddRange(existing
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        if (bypassLocalNetworks)
        {
            values.AddRange([
                "<local>",
                "localhost",
                "127.*",
                "10.*",
                "192.168.*",
                "172.16.*",
                "172.17.*",
                "172.18.*",
                "172.19.*",
                "172.20.*",
                "172.21.*",
                "172.22.*",
                "172.23.*",
                "172.24.*",
                "172.25.*",
                "172.26.*",
                "172.27.*",
                "172.28.*",
                "172.29.*",
                "172.30.*",
                "172.31.*",
                "*.local",
                "*.lan",
                "*.home.arpa",
            ]);
        }

        if (values.Count == 0)
        {
            values.Add("<local>");
        }

        return string.Join(';', values.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private sealed record ProxySnapshot(
        int? ProxyEnable,
        string? ProxyServer,
        string? ProxyOverride,
        string? AutoConfigUrl)
    {
        public static ProxySnapshot Capture(RegistryKey key) => new(
            key.GetValue("ProxyEnable") as int?,
            key.GetValue("ProxyServer") as string,
            key.GetValue("ProxyOverride") as string,
            key.GetValue("AutoConfigURL") as string);

        public void Restore(RegistryKey key)
        {
            RestoreValue(key, "ProxyEnable", ProxyEnable, RegistryValueKind.DWord);
            RestoreValue(key, "ProxyServer", ProxyServer, RegistryValueKind.String);
            RestoreValue(key, "ProxyOverride", ProxyOverride, RegistryValueKind.String);
            RestoreValue(key, "AutoConfigURL", AutoConfigUrl, RegistryValueKind.String);
        }

        private static void RestoreValue(RegistryKey key, string name, object? value, RegistryValueKind kind)
        {
            if (value is null)
            {
                key.DeleteValue(name, throwOnMissingValue: false);
            }
            else
            {
                key.SetValue(name, value, kind);
            }
        }
    }

    private static void RefreshSystemProxy()
    {
        if (!InternetSetOption(IntPtr.Zero, InternetOptionSettingsChanged, IntPtr.Zero, 0))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "刷新系统代理设置失败。");
        }

        if (!InternetSetOption(IntPtr.Zero, InternetOptionRefresh, IntPtr.Zero, 0))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "通知系统代理刷新失败。");
        }
    }

    [DllImport("wininet.dll", SetLastError = true)]
    private static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);
}
