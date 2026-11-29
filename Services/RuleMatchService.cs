using System.Net;
using System.Text.RegularExpressions;

namespace Wihomo.Services;

public sealed record RuleMatchResult(
    string? Rule,
    string? Policy,
    int SkippedRules,
    string Message);

/// <summary>
/// 客户端侧规则匹配。只计算不依赖 GEO/RuleSet 数据的常见规则；
/// GEOIP、GEOSITE、RULE-SET 等需要内核数据，结果会明确标注未参与匹配。
/// </summary>
public static class RuleMatchService
{
    private static readonly HashSet<string> UnsupportedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "GEOIP",
        "GEOSITE",
        "RULE-SET",
        "SRC-GEOIP",
        "SRC-IP-CIDR",
        "PROCESS-NAME",
        "PROCESS-PATH",
        "IN-TYPE",
        "NETWORK",
        "DSCP",
        "AND",
        "OR",
        "NOT",
        "SUB-RULE",
    };

    public static RuleMatchResult Match(IReadOnlyList<string> rules, string target, int? port)
    {
        var value = target.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return new RuleMatchResult(null, null, 0, "请输入域名或 IP。");
        }

        var isIp = IPAddress.TryParse(value.Trim('[', ']'), out var address);
        var skipped = 0;

        foreach (var rawRule in rules)
        {
            var rule = rawRule.Trim();
            if (rule.Length == 0
                || rule.StartsWith('#')
                || rule.StartsWith("暂无", StringComparison.Ordinal)
                || rule.StartsWith("内核未运行", StringComparison.Ordinal)
                || rule.StartsWith("读取规则失败", StringComparison.Ordinal))
            {
                continue;
            }

            var parts = rule.Split(',', StringSplitOptions.TrimEntries);
            var type = parts[0].ToUpperInvariant();
            if (type is "MATCH" or "FINAL")
            {
                return new RuleMatchResult(rule, parts.Length >= 2 ? parts[^1] : null, skipped,
                    skipped == 0
                        ? "命中兜底规则。"
                        : $"命中兜底规则；未评估 {skipped} 条需要 GEO/RuleSet/进程数据的规则。");
            }

            if (UnsupportedTypes.Contains(type))
            {
                skipped++;
                continue;
            }

            if (parts.Length < 2 || !Matches(type, parts[1], value, address, isIp, port))
            {
                continue;
            }

            return new RuleMatchResult(rule, parts[^1], skipped,
                skipped == 0
                    ? "命中本地规则。"
                    : $"命中本地规则；未评估 {skipped} 条需要 GEO/RuleSet/进程数据的规则。");
        }

        return new RuleMatchResult(null, null, skipped,
            skipped == 0
                ? "未匹配到规则。"
                : $"未匹配到本地规则；未评估 {skipped} 条需要 GEO/RuleSet/进程数据的规则。");
    }

    private static bool Matches(
        string type,
        string payload,
        string target,
        IPAddress? address,
        bool isIp,
        int? port)
    {
        switch (type)
        {
            case "DOMAIN":
                return string.Equals(target, payload, StringComparison.OrdinalIgnoreCase);
            case "DOMAIN-SUFFIX":
                return string.Equals(target, payload, StringComparison.OrdinalIgnoreCase)
                    || target.EndsWith($".{payload}", StringComparison.OrdinalIgnoreCase);
            case "DOMAIN-KEYWORD":
                return target.Contains(payload, StringComparison.OrdinalIgnoreCase);
            case "DOMAIN-REGEX":
                try
                {
                    return Regex.IsMatch(target, payload, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
                }
                catch (ArgumentException)
                {
                    return false;
                }
            case "IP-CIDR":
            case "IP-CIDR6":
                return isIp && address is not null && CidrContains(payload, address);
            case "DST-PORT":
                return port is not null && int.TryParse(payload, out var expectedPort) && port == expectedPort;
            default:
                return false;
        }
    }

    private static bool CidrContains(string cidr, IPAddress address)
    {
        var separator = cidr.IndexOf('/');
        if (separator <= 0
            || !IPAddress.TryParse(cidr[..separator], out var network)
            || !int.TryParse(cidr[(separator + 1)..], out var prefix))
        {
            return false;
        }

        var networkBytes = network.GetAddressBytes();
        var addressBytes = address.GetAddressBytes();
        if (networkBytes.Length != addressBytes.Length
            || prefix < 0
            || prefix > addressBytes.Length * 8)
        {
            return false;
        }

        var fullBytes = prefix / 8;
        var remainingBits = prefix % 8;
        for (var i = 0; i < fullBytes; i++)
        {
            if (networkBytes[i] != addressBytes[i])
            {
                return false;
            }
        }

        if (remainingBits == 0)
        {
            return true;
        }

        var mask = (byte)(0xFF << (8 - remainingBits));
        return (networkBytes[fullBytes] & mask) == (addressBytes[fullBytes] & mask);
    }
}
