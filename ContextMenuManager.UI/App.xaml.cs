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
    }
}
