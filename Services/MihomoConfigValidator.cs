using System.Diagnostics;
using System.IO;

namespace Wihomo.Services;

/// <summary>
/// 在替换正式配置前调用 `mihomo -t` 做一次解析校验，避免坏配置把正在运行的内核停掉。
/// </summary>
public interface IMihomoConfigValidator
{
    Task ValidateAsync(
        string coreExecutablePath,
        string workingDirectory,
        string configPath,
        CancellationToken cancellationToken = default);
}

public sealed class MihomoConfigValidator : IMihomoConfigValidator
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public async Task ValidateAsync(
        string coreExecutablePath,
        string workingDirectory,
        string configPath,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(coreExecutablePath))
        {
            return;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = coreExecutablePath,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("-t");
        startInfo.ArgumentList.Add("-d");
        startInfo.ArgumentList.Add(workingDirectory);
        startInfo.ArgumentList.Add("-f");
        startInfo.ArgumentList.Add(configPath);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("无法启动 mihomo 配置校验。");

        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            TryKill(process);
            var timeoutOutput = await outputTask;
            var timeoutError = await errorTask;
            var timeoutDetail = string.Join(
                Environment.NewLine,
                new[] { timeoutOutput, timeoutError }
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .SelectMany(x => x.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
                    .TakeLast(4));
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(timeoutDetail)
                    ? "mihomo 配置校验超时。"
                    : $"mihomo 配置校验超时:{Environment.NewLine}{timeoutDetail}");
        }

        var output = await outputTask;
        var error = await errorTask;
        if (process.ExitCode != 0)
        {
            var detail = string.Join(
                Environment.NewLine,
                new[] { output, error }
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .SelectMany(x => x.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
                    .TakeLast(6));
            throw new InvalidOperationException($"mihomo 配置校验失败:{Environment.NewLine}{detail}");
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }
    }
}
