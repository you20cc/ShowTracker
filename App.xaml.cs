using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;

namespace ShowTracker;

public partial class App : Application
{
    private const string InstanceMutexName = @"Local\ShowTracker.SingleInstance";
    private const int SwRestore = 9;

    // 必须持有到进程结束，否则互斥体被回收后单实例检测会失效
    private Mutex? _instanceMutex;
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // 只允许运行一个实例：已有实例时把它的窗口拉到前台，本次启动直接退出
        _instanceMutex = new Mutex(true, InstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            ActivateRunningInstance();
            Exit();
            return;
        }

        _window = new MainWindow();
        _window.Activate();
    }

    private static void ActivateRunningInstance()
    {
        var processName = Process.GetCurrentProcess().ProcessName;

        foreach (var process in Process.GetProcessesByName(processName))
        {
            using (process)
            {
                if (process.Id == Environment.ProcessId)
                {
                    continue;
                }

                var handle = process.MainWindowHandle;
                if (handle == IntPtr.Zero)
                {
                    continue;
                }

                ShowWindow(handle, SwRestore);
                SetForegroundWindow(handle);
                return;
            }
        }
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
