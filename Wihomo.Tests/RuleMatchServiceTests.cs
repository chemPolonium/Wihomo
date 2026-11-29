using Wihomo.Services;

namespace Wihomo.Tests;

public sealed class RuleMatchServiceTests
{
    [Fact]
    public void 域名后缀优先命中并记录未评估规则()
    {
        var result = RuleMatchService.Match(
            ["GEOIP,CN,DIRECT", "DOMAIN-SUFFIX,example.com,PROXY", "MATCH,DIRECT"],
            "www.example.com",
            null);

        Assert.Equal("DOMAIN-SUFFIX,example.com,PROXY", result.Rule);
        Assert.Equal("PROXY", result.Policy);
        Assert.Equal(1, result.SkippedRules);
    }

    [Fact]
    public void IP网段和端口规则可匹配()
    {
        var ip = RuleMatchService.Match(
            ["IP-CIDR,10.0.0.0/8,DIRECT", "MATCH,PROXY"],
            "10.1.2.3",
            null);
        Assert.Equal("IP-CIDR,10.0.0.0/8,DIRECT", ip.Rule);

        var port = RuleMatchService.Match(
            ["DST-PORT,443,PROXY", "MATCH,DIRECT"],
            "www.example.com",
            443);
        Assert.Equal("DST-PORT,443,PROXY", port.Rule);
    }

    [Fact]
    public void 未命中时回落到MATCH()
    {
        var result = RuleMatchService.Match(
            ["DOMAIN,example.com,PROXY", "MATCH,DIRECT"],
            "other.example.net",
            null);

        Assert.Equal("MATCH,DIRECT", result.Rule);
        Assert.Equal("DIRECT", result.Policy);
    }

    [Fact]
    public void 空输入返回提示()
    {
        var result = RuleMatchService.Match(["MATCH,DIRECT"], "  ", null);

        Assert.Null(result.Rule);
        Assert.Contains("请输入", result.Message);
    }
}
