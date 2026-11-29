using Wihomo.Models;
using Wihomo.Services;
using Wihomo.Tests.Golden;

namespace Wihomo.Tests;

public class MihomoConfigBuilderGoldenTests
{
    [Fact]
    public void Build_DefaultsNoSubscription_MatchesGolden()
    {
        var actual = new MihomoConfigBuilder().Build(Fixtures.DefaultsNoSubscription());
        GoldenMaster.Verify(nameof(Build_DefaultsNoSubscription_MatchesGolden), actual);
    }

    [Fact]
    public void Build_TwoProvidersCustomRules_MatchesGolden()
    {
        var actual = new MihomoConfigBuilder()
            .Build(Fixtures.TwoProvidersCustomRules(), Fixtures.LocalProviderKeys());
        GoldenMaster.Verify(nameof(Build_TwoProvidersCustomRules_MatchesGolden), actual);
    }

    [Fact]
    public void Build_DnsOffBlankGeoxPortsClamped_MatchesGolden()
    {
        var actual = new MihomoConfigBuilder().Build(Fixtures.DnsOffBlankGeoxPortsClamped());
        GoldenMaster.Verify(nameof(Build_DnsOffBlankGeoxPortsClamped_MatchesGolden), actual);
    }

    [Fact]
    public void Build_EscapingEdgeCases_MatchesGolden()
    {
        var actual = new MihomoConfigBuilder().Build(Fixtures.EscapingEdgeCases());
        GoldenMaster.Verify(nameof(Build_EscapingEdgeCases_MatchesGolden), actual);
    }

    [Fact]
    public void Build_LocalBypass_MatchesGolden()
    {
        var actual = new MihomoConfigBuilder().Build(Fixtures.LocalBypass());
        GoldenMaster.Verify(nameof(Build_LocalBypass_MatchesGolden), actual);
    }
}

public class SubscriptionConfigComposerGoldenTests
{
    [Fact]
    public void Compose_Basic_MatchesGolden()
    {
        var actual = new SubscriptionConfigComposer().Compose(Fixtures.SubscriptionYaml, Fixtures.ComposeBase());
        GoldenMaster.Verify(nameof(Compose_Basic_MatchesGolden), actual);
    }

    [Fact]
    public void Compose_AllOverrideOperators_MatchesGolden()
    {
        var actual = new SubscriptionConfigComposer()
            .Compose(Fixtures.SubscriptionYaml, Fixtures.ComposeWithOverrides());
        GoldenMaster.Verify(nameof(Compose_AllOverrideOperators_MatchesGolden), actual);
    }

    [Fact]
    public void Compose_LocalBypass_MatchesGolden()
    {
        var actual = new SubscriptionConfigComposer()
            .Compose(Fixtures.SubscriptionYaml, Fixtures.ComposeLocalBypass());
        GoldenMaster.Verify(nameof(Compose_LocalBypass_MatchesGolden), actual);
    }

    [Fact]
    public void Compose_RemovesTunSectionFromSubscription()
    {
        var yaml = Fixtures.SubscriptionYaml + "\ntun:\n  enable: true\n  stack: system\n";

        var result = new SubscriptionConfigComposer().Compose(yaml, Fixtures.ComposeBase());

        Assert.DoesNotContain("tun:", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Compose_关闭DNS时覆盖订阅自带的dns开关()
    {
        var settings = Fixtures.ComposeBase();
        settings.Dns.Enable = false;

        var result = new SubscriptionConfigComposer().Compose(Fixtures.SubscriptionYaml, settings);

        Assert.Contains("  enable: false", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Compose_空DNS监听地址时不写入listen()
    {
        var settings = Fixtures.ComposeBase();
        settings.Dns.Enable = true;
        settings.Dns.Listen = string.Empty;

        var result = new SubscriptionConfigComposer().Compose(Fixtures.SubscriptionYaml, settings);

        Assert.DoesNotContain("listen:", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Compose_开启跳过证书校验时覆盖代理节点()
    {
        var settings = Fixtures.ComposeBase();
        settings.Subscriptions.Add(new SubscriptionItem
        {
            Name = "测试订阅",
            Enabled = true,
            SkipCertVerify = true,
        });
        settings.ActiveSubscriptionName = "测试订阅";

        var result = new SubscriptionConfigComposer().Compose(Fixtures.SubscriptionYaml, settings);

        Assert.Contains("skip-cert-verify: true", result, StringComparison.Ordinal);
    }
}
