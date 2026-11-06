using System.Windows;
using HiminnWorkspace.App.Helpers;

namespace HiminnWorkspace.App;

/// <summary>应用入口：启动时应用已保存的主题。</summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        LocalizationManager.Initialize();
        ThemeManager.Initialize();
    }
}
