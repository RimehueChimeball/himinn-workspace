using System.Threading;
using System.Windows;
using HiminnWorkspace.App.Helpers;

namespace HiminnWorkspace.App;

/// <summary>应用入口：单实例运行 + 启动时应用已保存的主题。</summary>
public partial class App : Application
{
    private const string MutexName = "HiminnWorkspace.SingleInstance";
    private const string ActivateEventName = "HiminnWorkspace.Activate";

    private static Mutex? _instanceMutex;
    private static EventWaitHandle? _activateEvent;

    protected override void OnStartup(StartupEventArgs e)
    {
        _instanceMutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            // 已有实例：通知它显示窗口后退出
            try
            {
                using var activate = EventWaitHandle.OpenExisting(ActivateEventName);
                activate.Set();
            }
            catch
            {
                // 忽略
            }

            Shutdown(0);
            return;
        }

        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        _ = Task.Run(() =>
        {
            try
            {
                while (true)
                {
                    _activateEvent.WaitOne();
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (MainWindow is MainWindow window)
                        {
                            window.ShowFromTray();
                        }
                    });
                }
            }
            catch
            {
                // 事件关闭时退出监听
            }
        });

        base.OnStartup(e);
        LocalizationManager.Initialize();
        ThemeManager.Initialize();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanceMutex?.Dispose();
        _activateEvent?.Dispose();
        base.OnExit(e);
    }
}
