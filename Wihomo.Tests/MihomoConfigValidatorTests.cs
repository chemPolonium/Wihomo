using System.IO;
using Wihomo.Services;

namespace Wihomo.Tests;

public sealed class MihomoConfigValidatorTests : IDisposable
{
    private readonly string _directory;

    public MihomoConfigValidatorTests()
    {
        _directory = Path.Combine(TestPaths.TempRoot, "wihomo-validate-" + Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public async Task 合法配置通过校验()
    {
        var path = Path.Combine(_directory, "config.yaml");
        await File.WriteAllTextAsync(path, """
            mixed-port: 18090
            external-controller: 127.0.0.1:19090
            mode: rule
            rules:
              - MATCH,DIRECT
            """);

        await new MihomoConfigValidator().ValidateAsync(ResolveCorePath(), _directory, path);
    }

    [Fact]
    public async Task 非法配置返回可读错误()
    {
        var path = Path.Combine(_directory, "config.yaml");
        await File.WriteAllTextAsync(path, "mixed-port: [");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new MihomoConfigValidator().ValidateAsync(ResolveCorePath(), _directory, path));

        Assert.Contains("配置校验失败", error.Message);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static string ResolveCorePath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Wihomo.csproj")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName
            ?? throw new InvalidOperationException("无法定位仓库根目录。");
        return Path.Combine(root, "assets", "core", "mihomo-windows-amd64-v3.exe");
    }
}
