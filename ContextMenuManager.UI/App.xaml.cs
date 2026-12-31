using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System;
using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace ContextMenuManager.UI
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            //注入WPF退出方式，供SingleInstance.Restart使用；WinForms的Application.Exit对WPF无效
            SingleInstance.ExitApplication = Shutdown;
            if(SingleInstance.IsRunning())
            {
                Shutdown();
                return;
            }
            try
            {
                AppString.Load(AppConfig.LanguagePath);
                XmlDicHelper.ReloadDics();
                GuidInfo.ReloadDics();
            }
            catch(Exception ex)
            {
                System.Windows.MessageBox.Show(ex.Message, "ContextMenuManager",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                Shutdown();
                return;
            }
            ApplicationThemeManager.Apply(ApplicationTheme.Light, WindowBackdropType.Mica, true);
            new MainWindow().Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            //WinForms的Application.ApplicationExit事件在WPF下不会触发，改为手动清理空目录
            AppConfig.CleanupEmptyDirectories();
            base.OnExit(e);
        }
    }
}
