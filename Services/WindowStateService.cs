using System.IO;
using System.Text.Json;
using Wihomo.Services;

namespace Wihomo.Services;

public sealed class WindowState
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string LastPage { get; set; } = "overview";
}

/// <summary>窗口位置与最后页面单独保存，避免每次调整窗口都写入 settings.json。</summary>
public sealed class WindowStateService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Wihomo",
        "window-state.json");

    public WindowState Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new WindowState();
            }

            return JsonSerializer.Deserialize<WindowState>(File.ReadAllText(_path), JsonOptions)
                ?? new WindowState();
        }
        catch (IOException)
        {
            return new WindowState();
        }
        catch (JsonException)
        {
            return new WindowState();
        }
    }

    public void Save(WindowState state)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temp = $"{_path}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(temp, JsonSerializer.Serialize(state, JsonOptions));
                File.Move(temp, _path, overwrite: true);
            }
            finally
            {
                try
                {
                    File.Delete(temp);
                }
                catch (IOException)
                {
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
