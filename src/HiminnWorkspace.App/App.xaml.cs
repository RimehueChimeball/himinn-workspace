using System.Threading;
using System.Windows;
using HiminnWorkspace.App.Dialogs;
using HiminnWorkspace.App.Helpers;
using HiminnWorkspace.App.Services;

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
        // 命令行导入清单：HiminnWorkspace.App.exe --import-list "清单.txt"（供 AI/agent 自动导入）
        if (TryGetListArgument(e.Args) is { } listPath)
        {
            try
            {
                var entries = ImportListService.Read(listPath);
                ImportListService.Import(entries);

                // 已有运行实例时通知其刷新显示
                try
                {
                    using var activate = EventWaitHandle.OpenExisting(ActivateEventName);
                    activate.Set();
                }
                catch
                {
                    // 无运行实例
                }

                Shutdown(0);
            }
            catch
            {
                Shutdown(1);
            }

            return;
        }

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

        RegisterExceptionHandlers();

        base.OnStartup(e);
        LocalizationManager.Initialize();
        ThemeManager.Initialize();
    }

    /// <summary>注册全局异常兜底：记录日志并提示，避免直接闪退。</summary>
    private void RegisterExceptionHandlers()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            ReportCrash("UI", args.Exception);
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                ReportCrash("AppDomain", ex);
            }
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            args.SetObserved();
            ReportCrash("Task", args.Exception);
        };
    }

    /// <summary>解析 --import-list 参数（支持 --import-list "path" 与 --import-list=path）。</summary>
    private static string? TryGetListArgument(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--import-list", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                return args[i + 1];
            }

            if (args[i].StartsWith("--import-list=", StringComparison.OrdinalIgnoreCase))
            {
                return args[i]["--import-list=".Length..];
            }
        }

        return null;
    }

    /// <summary>记录崩溃日志并（尽力）弹出提示对话框。</summary>
    public static void ReportCrash(string source, Exception ex)
    {
        try
        {
            var path = System.IO.Path.Combine(AppPaths.DataDirectory, "crash.log");
            System.IO.Directory.CreateDirectory(AppPaths.DataDirectory);
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {ex}\n----------------\n";
            System.IO.File.AppendAllText(path, line);
        }
        catch
        {
            // 日志失败不阻断
        }

        try
        {
            var main = Application.Current?.MainWindow;
            var message = $"程序遇到未处理的异常（{source}）。\n\n{ex.Message}\n\n详细信息已记录到数据目录 crash.log。";
            AppDialog.Show(main as Window, "希敏工作空间", message);
        }
        catch
        {
            // 弹窗失败忽略（例如已在窗口关闭过程）
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanceMutex?.Dispose();
        _activateEvent?.Dispose();
        base.OnExit(e);
    }

    /// <summary>重启应用：释放单实例锁后启动新进程并退出当前进程。</summary>
    public static void Restart()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe))
        {
            return;
        }

        try
        {
            _instanceMutex?.ReleaseMutex();
            _instanceMutex?.Dispose();
        }
        catch
        {
            // 忽略
        }

        _instanceMutex = null;
        _activateEvent?.Dispose();
        _activateEvent = null;

        Current.Shutdown();

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true });
        }
        catch
        {
            // 忽略
        }
    }
}
