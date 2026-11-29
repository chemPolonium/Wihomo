using WinRT.Interop;

namespace Wihomo.Views;

internal static class PickerHelper
{
    public static void Initialize(object picker)
    {
        var window = App.CurrentWindow
            ?? throw new InvalidOperationException("主窗口尚未创建。");
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));
    }
}
