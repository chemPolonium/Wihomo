using System.IO;
using System.Text;
using Wihomo.Models;
using YamlDotNet.RepresentationModel;

namespace Wihomo.Services;

public sealed class SubscriptionConfigComposer
{
    public IReadOnlyList<ProxyGroupInfo> GetProxyGroups(string subscriptionContent)
    {
        var root = LoadRoot(subscriptionContent);
        if (!root.Children.TryGetValue(new YamlScalarNode("proxy-groups"), out var groupsNode)
            || groupsNode is not YamlSequenceNode groups)
        {
            return [];
        }

        var result = new List<ProxyGroupInfo>();
        foreach (var groupNode in groups.Children.OfType<YamlMappingNode>())
        {
            var name = GetScalar(groupNode, "name");
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var options = GetStringSequence(groupNode, "proxies");
            result.Add(new ProxyGroupInfo
            {
                Name = name,
                Type = GetScalar(groupNode, "type"),
                Current = options.FirstOrDefault() ?? string.Empty,
                Options = options
            });
        }

        return result;
    }

    public IReadOnlyList<string> GetProxyGroupOrder(string subscriptionContent)
    {
        return GetProxyGroups(subscriptionContent).Select(x => x.Name).ToList();
    }

    public string Compose(string subscriptionContent, AppSettings settings)
    {
        var root = LoadRoot(subscriptionContent);
        ApplyYamlOverride(root, settings.RuleOverrides);
        var activeSubscription = settings.Subscriptions.FirstOrDefault(x =>
            x.Enabled && string.Equals(x.Name, settings.ActiveSubscriptionName, StringComparison.OrdinalIgnoreCase))
            ?? settings.Subscriptions.FirstOrDefault(x => x.Enabled);
        if (activeSubscription?.SkipCertVerify == true)
        {
            SetSkipCertVerifyForAllProxies(root);
        }
        var stream = new YamlStream(new YamlDocument(root));

        SetScalar(root, "mixed-port", Math.Max(settings.Core.MixedPort, 1).ToString());
        SetScalar(root, "socks-port", Math.Max(settings.Core.SocksPort, 1).ToString());
        SetScalar(root, "port", Math.Max(settings.Core.HttpPort, 1).ToString());
        SetScalar(root, "allow-lan", settings.AllowLan ? "true" : "false");
        SetScalar(root, "mode", MihomoConfigBuilder.NormalizeMode(settings.Mode));
        SetScalar(root, "external-controller", $"{settings.Core.ExternalControllerHost}:{settings.Core.ExternalControllerPort}");
        SetScalar(root, "secret", settings.Core.Secret ?? string.Empty);

        var profile = GetOrCreateMap(root, "profile");
        SetScalar(profile, "store-selected", "true");
        SetScalar(profile, "store-fake-ip", "true");

        // TUN 模式已从客户端移除；订阅里若自带 tun 段也一并去掉，避免被动启用。
        RemoveKey(root, "tun");

        if (settings.Dns.Enable)
        {
            var dns = GetOrCreateMap(root, "dns");
            SetScalar(dns, "enable", "true");
            if (string.IsNullOrWhiteSpace(settings.Dns.Listen))
            {
                RemoveKey(dns, "listen");
            }
            else
            {
                SetScalar(dns, "listen", settings.Dns.Listen);
            }
            SetScalar(dns, "ipv6", settings.Dns.Ipv6 ? "true" : "false");
            SetScalar(dns, "enhanced-mode", settings.Dns.EnhancedMode);
            SetScalar(dns, "fake-ip-range", settings.Dns.FakeIpRange);
            SetScalar(dns, "respect-rules", "true");

            var proxyServerNameserver = new YamlSequenceNode();
            proxyServerNameserver.Children.Add(new YamlScalarNode("1.1.1.1"));
            proxyServerNameserver.Children.Add(new YamlScalarNode("8.8.8.8"));
            var existingProxyServerNameserver = FindKeyNode(dns, "proxy-server-nameserver");
            if (existingProxyServerNameserver is not null)
            {
                dns.Children.Remove(existingProxyServerNameserver);
            }
            dns.Children[new YamlScalarNode("proxy-server-nameserver")] = proxyServerNameserver;

            var fakeIpFilterNames = settings.Core.BypassLocalNetworks
                ? settings.Dns.FakeIpFilter
                    .Concat(LocalNetworkBypass.FakeIpFilter)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList()
                : settings.Dns.FakeIpFilter;

            var fakeIpFilter = new YamlSequenceNode();
            foreach (var filter in fakeIpFilterNames)
            {
                fakeIpFilter.Children.Add(new YamlScalarNode(filter));
            }
            var existingFakeIpFilter = FindKeyNode(dns, "fake-ip-filter");
            if (existingFakeIpFilter is not null)
            {
                dns.Children.Remove(existingFakeIpFilter);
            }
            dns.Children[new YamlScalarNode("fake-ip-filter")] = fakeIpFilter;

            var defaultNameserver = new YamlSequenceNode();
            foreach (var ns in settings.Dns.DefaultNameserver)
            {
                defaultNameserver.Children.Add(new YamlScalarNode(ns));
            }
            var existingDefaultNameserver = FindKeyNode(dns, "default-nameserver");
            if (existingDefaultNameserver is not null)
            {
                dns.Children.Remove(existingDefaultNameserver);
            }
            dns.Children[new YamlScalarNode("default-nameserver")] = defaultNameserver;

            var nameserver = new YamlSequenceNode();
            foreach (var ns in settings.Dns.Nameserver)
            {
                nameserver.Children.Add(new YamlScalarNode(ns));
            }
            var existingNameserver = FindKeyNode(dns, "nameserver");
            if (existingNameserver is not null)
            {
                dns.Children.Remove(existingNameserver);
            }
            dns.Children[new YamlScalarNode("nameserver")] = nameserver;

            var fallback = new YamlSequenceNode();
            foreach (var ns in settings.Dns.Fallback)
            {
                fallback.Children.Add(new YamlScalarNode(ns));
            }
            var existingFallback = FindKeyNode(dns, "fallback");
            if (existingFallback is not null)
            {
                dns.Children.Remove(existingFallback);
            }
            dns.Children[new YamlScalarNode("fallback")] = fallback;

            var fallbackFilter = new YamlMappingNode();
            SetScalar(fallbackFilter, "geoip", settings.Dns.FallbackFilterGeoIp ? "true" : "false");
            SetScalar(fallbackFilter, "geoip-code", settings.Dns.FallbackFilterGeoIpCode);
            var fallbackIpFilter = new YamlSequenceNode();
            foreach (var cidr in settings.Dns.FallbackFilterIpCidr)
            {
                fallbackIpFilter.Children.Add(new YamlScalarNode(cidr));
            }
            fallbackFilter.Children[new YamlScalarNode("ipcidr")] = fallbackIpFilter;
            var existingFallbackFilter = FindKeyNode(dns, "fallback-filter");
            if (existingFallbackFilter is not null)
            {
                dns.Children.Remove(existingFallbackFilter);
            }
            dns.Children[new YamlScalarNode("fallback-filter")] = fallbackFilter;

            if (settings.Core.BypassLocalNetworks)
            {
                ApplyLocalBypassNameserverPolicy(dns);
            }
        }
        else
        {
            var dnsKey = FindKeyNode(root, "dns");
            if (dnsKey is not null && root.Children[dnsKey] is YamlMappingNode existingDns)
            {
                // 关闭 DNS 时必须显式禁用订阅自带的 dns 段，否则开关看起来没有生效。
                SetScalar(existingDns, "enable", "false");
            }
        }

        SetScalar(root, "geodata-mode", settings.GeoDataMode ? "true" : "false");
        SetScalar(root, "geo-auto-update", settings.GeoAutoUpdate ? "true" : "false");
        SetScalar(root, "geo-update-interval", Math.Max(settings.GeoUpdateIntervalHours, 1).ToString());

        if (HasAnyGeoxUrl(settings.GeoxUrls))
        {
            var geox = GetOrCreateMap(root, "geox-url");
            if (!string.IsNullOrWhiteSpace(settings.GeoxUrls.GeoIp))
            {
                SetScalar(geox, "geoip", settings.GeoxUrls.GeoIp);
            }
            if (!string.IsNullOrWhiteSpace(settings.GeoxUrls.GeoSite))
            {
                SetScalar(geox, "geosite", settings.GeoxUrls.GeoSite);
            }
            if (!string.IsNullOrWhiteSpace(settings.GeoxUrls.Mmdb))
            {
                SetScalar(geox, "mmdb", settings.GeoxUrls.Mmdb);
            }
            if (!string.IsNullOrWhiteSpace(settings.GeoxUrls.Asn))
            {
                SetScalar(geox, "asn", settings.GeoxUrls.Asn);
            }
        }

        if (settings.Core.BypassLocalNetworks)
        {
            PrependLocalBypassRules(root);
        }

        using var writer = new StringWriter(new StringBuilder());
        stream.Save(writer, assignAnchors: false);
        return writer.ToString();
    }

    /// <summary>内网域名走系统解析；订阅已自行声明的同名条目保持不动。</summary>
    private static void ApplyLocalBypassNameserverPolicy(YamlMappingNode dns)
    {
        var policy = GetOrCreateMap(dns, "nameserver-policy");
        foreach (var (domain, upstream) in LocalNetworkBypass.NameserverPolicy)
        {
            if (FindKeyNode(policy, domain) is null)
            {
                policy.Children[new YamlScalarNode(domain)] = new YamlScalarNode(upstream);
            }
        }
    }

    /// <summary>把直连规则插到订阅规则最前面，订阅中已原样存在的跳过。</summary>
    private static void PrependLocalBypassRules(YamlMappingNode root)
    {
        var keyNode = FindKeyNode(root, "rules");
        if (keyNode is not null && root.Children[keyNode] is not YamlSequenceNode)
        {
            return;
        }

        var rules = keyNode is not null
            ? (YamlSequenceNode)root.Children[keyNode]
            : new YamlSequenceNode();

        var present = rules.Children.OfType<YamlScalarNode>()
            .Select(x => x.Value ?? string.Empty)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var rule in LocalNetworkBypass.Rules.Reverse().Where(x => !present.Contains(x)))
        {
            rules.Children.Insert(0, new YamlScalarNode(rule));
        }

        if (keyNode is null)
        {
            root.Children[new YamlScalarNode("rules")] = rules;
        }
    }

    private static void SetSkipCertVerifyForAllProxies(YamlMappingNode root)
    {
        if (!root.Children.TryGetValue(new YamlScalarNode("proxies"), out var proxiesNode)
            || proxiesNode is not YamlSequenceNode proxies)
        {
            return;
        }

        foreach (var proxyNode in proxies.Children.OfType<YamlMappingNode>())
        {
            SetScalar(proxyNode, "skip-cert-verify", "true");
        }
    }

    private static string DecodeSubscriptionText(string content)    {
        var normalized = content.Trim();
        if (!LooksLikeBase64(normalized))
        {
            return content;
        }

        try
        {
            var cleaned = new string(normalized.Where(c => !char.IsWhiteSpace(c)).ToArray());
            var remainder = cleaned.Length % 4;
            if (remainder == 2)
            {
                cleaned += "==";
            }
            else if (remainder == 3)
            {
                cleaned += "=";
            }
            else if (remainder == 1)
            {
                return content;
            }

            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(cleaned));
            return decoded.Contains('\0') ? content : decoded;
        }
        catch
        {
            return content;
        }
    }

    private static YamlMappingNode LoadRoot(string subscriptionContent)
    {
        var stream = new YamlStream();
        using var reader = new StringReader(DecodeSubscriptionText(subscriptionContent));
        stream.Load(reader);

        if (stream.Documents.Count == 0 || stream.Documents[0].RootNode is not YamlMappingNode root)
        {
            throw new InvalidOperationException("订阅内容不是有效的 YAML 配置。");
        }

        return root;
    }

    private static void ApplyYamlOverride(YamlMappingNode target, string overrideText)
    {
        if (string.IsNullOrWhiteSpace(overrideText))
        {
            return;
        }

        var stream = new YamlStream();
        using var reader = new StringReader(overrideText);
        stream.Load(reader);

        if (stream.Documents.Count == 0)
        {
            return;
        }

        if (stream.Documents[0].RootNode is not YamlMappingNode overrideRoot)
        {
            throw new InvalidOperationException("YAML 覆写必须是一个顶级映射对象。");
        }

        DeepMerge(target, overrideRoot);
    }

    private static void DeepMerge(YamlMappingNode target, YamlMappingNode overlay)
    {
        foreach (var pair in overlay.Children)
        {
            if (pair.Key is not YamlScalarNode { Value: { } rawKey })
            {
                throw new InvalidOperationException("YAML 覆写仅支持文本键名。");
            }

            var operation = ParseOverrideKey(rawKey);
            var existingKeyNode = FindKeyNode(target, operation.Key);

            if (operation.SequenceMode != SequenceMergeMode.Replace
                && existingKeyNode is not null
                && target.Children.TryGetValue(existingKeyNode, out var existingSequenceNode)
                && existingSequenceNode is YamlSequenceNode existingSequence
                && pair.Value is YamlSequenceNode overlaySequence)
            {
                target.Children.Remove(existingKeyNode);
                target.Children[new YamlScalarNode(operation.Key)] = MergeSequences(existingSequence, overlaySequence, operation.SequenceMode);
                continue;
            }

            if (!operation.ForceReplace
                && existingKeyNode is not null
                && target.Children.TryGetValue(existingKeyNode, out var existingNode)
                && existingNode is YamlMappingNode existingMap
                && pair.Value is YamlMappingNode overlayMap)
            {
                DeepMerge(existingMap, overlayMap);
                continue;
            }

            // Remove existing key first to avoid duplicate keys
            if (existingKeyNode is not null)
            {
                target.Children.Remove(existingKeyNode);
            }

            target.Children[new YamlScalarNode(operation.Key)] = pair.Value;
        }
    }

    private static YamlSequenceNode MergeSequences(
        YamlSequenceNode existing,
        YamlSequenceNode overlay,
        SequenceMergeMode mode)
    {
        var merged = new YamlSequenceNode();
        var first = mode == SequenceMergeMode.Prepend ? overlay.Children : existing.Children;
        var second = mode == SequenceMergeMode.Prepend ? existing.Children : overlay.Children;

        foreach (var item in first)
        {
            merged.Add(item);
        }
        foreach (var item in second)
        {
            merged.Add(item);
        }

        return merged;
    }

    private static OverrideKeyOperation ParseOverrideKey(string rawKey)
    {
        if (rawKey.Length >= 2 && rawKey[0] == '<' && rawKey[^1] == '>')
        {
            return new OverrideKeyOperation(rawKey[1..^1], false, SequenceMergeMode.Replace);
        }

        var key = rawKey;
        var forceReplace = key.EndsWith('!');
        if (forceReplace)
        {
            key = key[..^1];
        }

        if (key.StartsWith('+'))
        {
            return new OverrideKeyOperation(key[1..], forceReplace, SequenceMergeMode.Prepend);
        }

        if (key.EndsWith('+'))
        {
            return new OverrideKeyOperation(key[..^1], forceReplace, SequenceMergeMode.Append);
        }

        return new OverrideKeyOperation(key, forceReplace, SequenceMergeMode.Replace);
    }

    private static string GetScalar(YamlMappingNode node, string key)
    {
        return node.Children.TryGetValue(new YamlScalarNode(key), out var value)
            && value is YamlScalarNode scalar
            ? scalar.Value ?? string.Empty
            : string.Empty;
    }

    private static List<string> GetStringSequence(YamlMappingNode node, string key)
    {
        if (!node.Children.TryGetValue(new YamlScalarNode(key), out var value)
            || value is not YamlSequenceNode sequence)
        {
            return [];
        }

        return sequence.Children
            .OfType<YamlScalarNode>()
            .Select(x => x.Value)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Cast<string>()
            .ToList();
    }

    private static bool LooksLikeBase64(string text)
    {
        if (text.Length < 20)
        {
            return false;
        }

        foreach (var ch in text)
        {
            if (!char.IsLetterOrDigit(ch) && ch != '+' && ch != '/' && ch != '='
                && ch != '\n' && ch != '\r' && ch != ' ' && ch != '\t')
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasAnyGeoxUrl(GeoxUrlSettings geox)
    {
        return !string.IsNullOrWhiteSpace(geox.GeoIp)
            || !string.IsNullOrWhiteSpace(geox.GeoSite)
            || !string.IsNullOrWhiteSpace(geox.Mmdb)
            || !string.IsNullOrWhiteSpace(geox.Asn);
    }

    private static YamlMappingNode GetOrCreateMap(YamlMappingNode parent, string key)
    {
        var existingKey = FindKeyNode(parent, key);
        if (existingKey is not null
            && parent.Children.TryGetValue(existingKey, out var child)
            && child is YamlMappingNode existingMap)
        {
            return existingMap;
        }

        var keyNode = new YamlScalarNode(key);
        var created = new YamlMappingNode();
        parent.Children[keyNode] = created;
        return created;
    }

    private static void SetScalar(YamlMappingNode node, string key, string value)
    {
        // YamlMappingNode uses reference equality for keys.
        // Must find and remove existing key node first to avoid duplicate keys.
        var existingKey = FindKeyNode(node, key);
        if (existingKey is not null)
        {
            node.Children.Remove(existingKey);
        }

        node.Children[new YamlScalarNode(key)] = new YamlScalarNode(value);
    }

    private static void RemoveKey(YamlMappingNode node, string key)
    {
        var keyNode = FindKeyNode(node, key);
        if (keyNode is not null)
        {
            node.Children.Remove(keyNode);
        }
    }

    private static YamlScalarNode? FindKeyNode(YamlMappingNode node, string key)
    {
        foreach (var child in node.Children)
        {
            if (child.Key is YamlScalarNode scalar
                && string.Equals(scalar.Value, key, StringComparison.Ordinal))
            {
                return scalar;
            }
        }

        return null;
    }

    private sealed record OverrideKeyOperation(string Key, bool ForceReplace, SequenceMergeMode SequenceMode);

    private enum SequenceMergeMode
    {
        Replace,
        Prepend,
        Append
    }
}
