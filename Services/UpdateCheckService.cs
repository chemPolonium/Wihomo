using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Wihomo.Services;

/// <summary>只检查 GitHub Release，不自动下载或安装。</summary>
public sealed class UpdateCheckService
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Wihomo-UpdateCheck");
        return client;
    }

    public async Task<string?> GetLatestTagAsync(string repository, CancellationToken cancellationToken = default)
    {
        var release = await Client.GetFromJsonAsync<GitHubRelease>(
            $"https://api.github.com/repos/{repository}/releases/latest",
            cancellationToken);
        return release?.TagName;
    }

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; init; }
    }
}
