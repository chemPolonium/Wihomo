namespace Wihomo.Models;

public sealed class SubscriptionItem
{
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public int IntervalSeconds { get; set; } = 3600;
    public bool Enabled { get; set; } = true;
    public bool SkipCertVerify { get; set; }
    public long UploadBytes { get; set; }
    public long DownloadBytes { get; set; }
    public long TotalBytes { get; set; }
    public DateTimeOffset? ExpireAt { get; set; }
    public DateTimeOffset? LastUpdatedAt { get; set; }
    public DateTimeOffset? LastAttemptAt { get; set; }
    public string LastUpdateError { get; set; } = string.Empty;
}
