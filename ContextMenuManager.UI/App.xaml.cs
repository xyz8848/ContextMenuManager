using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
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
            RegisterGlobalExceptionHandlers();
            if(SingleInstance.IsRunning())
            {
                Shutdown();
                return;
            }
            string languageLoadError = null;
            try
            {
                try
                {
                    AppString.Load(AppConfig.LanguagePath, AppConfig.LanguageJson);
                }
                catch(InvalidDataException ex) when(!string.IsNullOrEmpty(AppConfig.LanguagePath))
                {
                    //磁盘上的用户语言文件损坏或文件名与language字段不符时不阻断启动，回退到内置语言并提示
                    string fallbackJson = null;
                    if(!string.IsNullOrEmpty(AppConfig.Language))
                    {
                        AppConfig.EmbeddedLanguages.TryGetValue(AppConfig.Language, out fallbackJson);
                    }
                    AppString.Load(null, fallbackJson);
                    languageLoadError = ex.Message;
                }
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
            if(languageLoadError != null)
            {
                System.Windows.MessageBox.Show(
                    AppString.Message.InvalidLanguageFallback.Replace("%v1", languageLoadError),
                    AppString.General.AppName, System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            }
            ApplicationThemeManager.Apply(ApplicationTheme.Light, WindowBackdropType.Mica, true);
            new MainWindow().Show();
        }

        /// <summary>注册全局异常兜底：未处理异常统一弹错误提示，替代WPF默认的崩溃退出</summary>
        private void RegisterGlobalExceptionHandlers()
        {
            //注入Core层异常上报，JumpRegEdit等外部程序调用失败时弹提示而不崩溃
            ExternalProgram.ReportError = ex => _ = ShowUnhandledErrorAsync(ex);
            //UI线程异常：async void事件处理器、事件回调等未捕获异常都汇入此处
            DispatcherUnhandledException += (s, e) =>
            {
                e.Handled = true;
                _ = ShowUnhandledErrorAsync(e.Exception);
            };
            //未被观察的后台任务异常，.NET 4.5起默认不会崩进程，标记已观察并提示
            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                e.SetObserved();
                Dispatcher.BeginInvoke(() => _ = ShowUnhandledErrorAsync(e.Exception));
            };
            //非UI线程致命异常，进程即将退出，尽力弹原生提示说明原因
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                if(!e.IsTerminating) return;
                try
                {
                    Exception ex = e.ExceptionObject as Exception;
                    System.Windows.MessageBox.Show(AppString.Message.OperationFailed.Replace("%v1", ex?.Message ?? ""),
                        AppString.General.AppName, System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                }
                catch { }
            };
        }

        /// <summary>优先用Fluent错误对话框提示，对话框不可用时回退原生消息框</summary>
        private static async Task ShowUnhandledErrorAsync(Exception ex)
        {
            try
            {
                Window owner = Application.Current?.MainWindow;
                if(owner != null && owner.IsLoaded)
                {
                    await AppDialog.ShowErrorAsync(ex);
                    return;
                }
            }
            catch { }
            try
            {
                System.Windows.MessageBox.Show(AppString.Message.OperationFailed.Replace("%v1", ex?.Message ?? ""),
                    AppString.General.AppName, System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
            catch { }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            //WinForms的Application.ApplicationExit事件在WPF下不会触发，改为手动清理空目录
            AppConfig.CleanupEmptyDirectories();
            base.OnExit(e);
        }
    }
}
