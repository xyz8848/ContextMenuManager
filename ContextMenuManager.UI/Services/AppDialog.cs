using System;
using System.Threading.Tasks;
using System.Windows;
using ContextMenuManager.UI.Dialogs;

namespace ContextMenuManager.UI.Services
{
    /// <summary>统一的 Fluent 消息提示、确认、输入与选择对话框</summary>
    public static class AppDialog
    {
        private static Window Owner => Application.Current?.MainWindow;

        public static async Task AlertAsync(string message)
        {
            Wpf.Ui.Controls.MessageBox box = new Wpf.Ui.Controls.MessageBox
            {
                Title = ContextMenuManager.Methods.AppString.General.AppName,
                Content = message,
                Owner = Owner,
                PrimaryButtonText = ContextMenuManager.Methods.AppString.Dialog.Ok,
                IsSecondaryButtonEnabled = false,
                IsCloseButtonEnabled = false
            };
            await box.ShowDialogAsync();
        }

        public static async Task<bool> ConfirmAsync(string message)
        {
            Wpf.Ui.Controls.MessageBox box = new Wpf.Ui.Controls.MessageBox
            {
                Title = ContextMenuManager.Methods.AppString.General.AppName,
                Content = message,
                Owner = Owner,
                PrimaryButtonText = ContextMenuManager.Methods.AppString.Dialog.Ok,
                SecondaryButtonText = ContextMenuManager.Methods.AppString.Dialog.Cancel,
                IsCloseButtonEnabled = false
            };
            Wpf.Ui.Controls.MessageBoxResult result = await box.ShowDialogAsync();
            return result == Wpf.Ui.Controls.MessageBoxResult.Primary;
        }

        public static Task ShowErrorAsync(Exception ex)
        {
            return AlertAsync(ContextMenuManager.Methods.AppString.Message.OperationFailed.Replace("%v1", ex.Message));
        }

        /// <summary>输入框对话框，取消时返回 null</summary>
        public static string Prompt(string title, string hint = null, string initial = null)
        {
            InputDialog dlg = new InputDialog(title, hint, initial) { Owner = Owner };
            return dlg.ShowDialog() == true ? dlg.Value : null;
        }

        /// <summary>单选对话框，取消时返回 null</summary>
        public static string Select(string title, string[] items, string selected = null)
        {
            SelectDialog dlg = new SelectDialog(title, items, selected) { Owner = Owner };
            return dlg.ShowDialog() == true ? dlg.SelectedItem : null;
        }
    }
}
