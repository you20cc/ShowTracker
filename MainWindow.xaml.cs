using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace ShowTracker;

public sealed partial class MainWindow : Window
{
    private const int LogicalWidth = 1120;
    private const int LogicalHeight = 760;

    public MainWindow()
    {
        InitializeComponent();
        RootFrame.Navigate(typeof(MainPage));
        ApplyFixedSizeAndCenter();
        ApplyTitleBarColors();
        ApplyWindowIcon();
    }

    private void ApplyWindowIcon()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "app.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }
    }

    private void ApplyTitleBarColors()
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        // 标题栏与页面背景保持同一种灰色
        var barColor = Windows.UI.Color.FromArgb(255, 0x2B, 0x2B, 0x2B);
        var titleBar = AppWindow.TitleBar;

        titleBar.BackgroundColor = barColor;
        titleBar.ForegroundColor = Microsoft.UI.Colors.White;
        titleBar.InactiveBackgroundColor = barColor;
        titleBar.InactiveForegroundColor = Microsoft.UI.Colors.Gray;

        titleBar.ButtonBackgroundColor = barColor;
        titleBar.ButtonForegroundColor = Microsoft.UI.Colors.White;
        titleBar.ButtonInactiveBackgroundColor = barColor;
        titleBar.ButtonInactiveForegroundColor = Microsoft.UI.Colors.Gray;
        titleBar.ButtonHoverBackgroundColor = Windows.UI.Color.FromArgb(255, 0x3F, 0x3F, 0x3F);
        titleBar.ButtonHoverForegroundColor = Microsoft.UI.Colors.White;
        titleBar.ButtonPressedBackgroundColor = Windows.UI.Color.FromArgb(255, 0x50, 0x50, 0x50);
    }

    private void ApplyFixedSizeAndCenter()
    {
        // 固定窗口大小，禁止拉伸和最大化
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
        }

        // AppWindow 用的是物理像素，按当前 DPI 换算，保证不同缩放下界面大小一致
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var scale = GetDpiForWindow(hwnd) / 96.0;
        var width = (int)(LogicalWidth * scale);
        var height = (int)(LogicalHeight * scale);

        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var x = workArea.X + Math.Max(0, (workArea.Width - width) / 2);
        var y = workArea.Y + Math.Max(0, (workArea.Height - height) / 2);

        AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);
}
