using System.Windows;
using WinForms = System.Windows.Forms;

namespace HiminnWorkspace.App;

/// <summary>MainWindow 托盘图标部分（partial）：托盘创建、显示、退出。</summary>
public partial class MainWindow
{
    /// <summary>创建托盘图标（左键显示程序；右键菜单：打开/退出）。</summary>
    private void CreateTrayIcon()
    {
        try
        {
            _trayIcon = new WinForms.NotifyIcon
            {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? string.Empty),
                Visible = true,
                Text = "希敏工作空间",
            };

            var menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("打开", null, (_, _) => ShowFromTray());
            menu.Items.Add("退出", null, (_, _) => ExitFromTray());
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.MouseClick += (_, e) =>
            {
                // 左键：显示程序
                if (e.Button == WinForms.MouseButtons.Left)
                {
                    ShowFromTray();
                }
            };
        }
        catch
        {
            // 托盘创建失败不影响主窗口使用
        }
    }

    /// <summary>显示主窗口并激活（托盘/单实例共用）；同时刷新主页数据（外部导入后可见）。</summary>
    public void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
        HomeView.ReloadFromDisk();
    }

    private void ExitFromTray()
    {
        _exiting = true;
        _trayIcon?.Dispose();
        _trayIcon = null;
        Close();
    }
}
