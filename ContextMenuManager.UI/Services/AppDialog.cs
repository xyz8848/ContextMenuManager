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

        private static System.Windows.Controls.TextBlock CreateMessageText(string message)
        {
            System.Windows.Controls.TextBlock text = new System.Windows.Controls.TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 480
            };
            text.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            return text;
        }

        public static async Task AlertAsync(string message)
        {
            Wpf.Ui.Controls.MessageBox box = new Wpf.Ui.Controls.MessageBox
            {
                Title = ContextMenuManager.Methods.AppString.General.AppName,
                Content = CreateMessageText(message),
                Owner = Owner,
                PrimaryButtonText = ContextMenuManager.Methods.AppString.Dialog.Ok,
                IsSecondaryButtonEnabled = false,
                IsCloseButtonEnabled = false
            };
            await box.ShowDialogAsync();
        }

        public static Task<bool> ConfirmAsync(string message)
        {
            return ConfirmExAsync(message, ContextMenuManager.Methods.AppString.Dialog.Ok,
                ContextMenuManager.Methods.AppString.Dialog.Cancel);
        }

        /// <summary>自定义按钮文字的双按钮确认框，主按钮返回 true</summary>
        public static async Task<bool> ConfirmExAsync(string message, string primaryText, string secondaryText)
        {
            Wpf.Ui.Controls.MessageBox box = new Wpf.Ui.Controls.MessageBox
            {
                Title = ContextMenuManager.Methods.AppString.General.AppName,
                Content = CreateMessageText(message),
                Owner = Owner,
                PrimaryButtonText = primaryText,
                SecondaryButtonText = secondaryText,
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
