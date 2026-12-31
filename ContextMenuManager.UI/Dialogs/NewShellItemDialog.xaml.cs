using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;
using System.Windows;

namespace ContextMenuManager.UI.Dialogs
{
    /// <summary>新建 Shell 菜单项：菜单文本、菜单命令、一级/多级</summary>
    public partial class NewShellItemDialog : Wpf.Ui.Controls.FluentWindow
    {
        private static readonly string[] DirScenePaths =
        {
            ShellMenuService.MENUPATH_DIRECTORY,
            ShellMenuService.MENUPATH_BACKGROUND,
            $@"{ShellMenuService.SYSFILEASSPATH}\Directory."
        };

        private static readonly string[] FileObjectsScenePaths =
        {
            ShellMenuService.MENUPATH_FILE,
            ShellMenuService.MENUPATH_FOLDER,
            ShellMenuService.MENUPATH_ALLOBJECTS,
            ShellMenuService.SYSFILEASSPATH,
            ShellMenuService.MENUPATH_UNKNOWN,
            ShellMenuService.MENUPATH_UWPLNK
        };

        private readonly string scenePath;

        public NewShellItemDialog(string scenePath)
        {
            InitializeComponent();
            this.scenePath = scenePath;
            lblText.Text = AppString.Dialog.ItemText;
            lblCommand.Text = AppString.Dialog.ItemCommand;
            btnBrowse.Content = AppString.Dialog.Browse;
            rdoSingle.Content = AppString.Dialog.SingleMenu;
            rdoMulti.Content = AppString.Dialog.MultiMenu;
            btnOk.Content = AppString.Dialog.Ok;
            btnCancel.Content = AppString.Dialog.Cancel;
            Loaded += (s, e) => txtText.Focus();
        }

        public string ItemText => txtText.Text.Trim();
        public string ItemCommand => txtCommand.Text.Trim();
        public bool IsMulti => rdoMulti.IsChecked == true;

        private void MenuType_Changed(object sender, RoutedEventArgs e)
        {
            if(txtCommand == null || btnBrowse == null) return;
            bool enabled = rdoMulti.IsChecked != true;
            txtCommand.IsEnabled = enabled;
            btnBrowse.IsEnabled = enabled;
        }

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                DereferenceLinks = false,
                Filter = $"{AppString.Dialog.Program}|*.exe|{AppString.Dialog.AllFiles}|*"
            };
            if(dlg.ShowDialog(this) != true) return;
            string filePath = dlg.FileName;
            string originalName = Path.GetFileNameWithoutExtension(filePath);
            string arguments = string.Empty;
            string extension = Path.GetExtension(dlg.FileName).ToLower();
            if(extension == ".lnk")
            {
                try
                {
                    using(ShellLink shellLink = new ShellLink(dlg.FileName))
                    {
                        filePath = shellLink.TargetPath;
                        arguments = shellLink.Arguments;
                        extension = Path.GetExtension(filePath)?.ToLower();
                    }
                }
                catch { }
            }

            string command;
            string exePath = extension == null ? null : FileExtension.GetExtentionInfo(FileExtension.AssocStr.Executable, extension);
            if(!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                command = $"\"{exePath}\" \"{filePath}\"";
            }
            else
            {
                command = $"\"{filePath}\"";
            }
            if(!string.IsNullOrWhiteSpace(arguments)) command += " " + arguments;

            if(DirScenePaths.Any(path => scenePath.StartsWith(path, StringComparison.OrdinalIgnoreCase)))
            {
                if(scenePath != ShellMenuService.MENUPATH_BACKGROUND) command += " \"%V\"";
            }
            else if(FileObjectsScenePaths.Any(path => scenePath.StartsWith(path, StringComparison.OrdinalIgnoreCase)))
            {
                command += " \"%1\"";
            }

            if(string.IsNullOrWhiteSpace(txtText.Text)) txtText.Text = originalName;
            txtCommand.Text = command;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if(string.IsNullOrWhiteSpace(txtText.Text))
            {
                lblError.Text = AppString.Message.TextCannotBeEmpty;
                lblError.Visibility = Visibility.Visible;
                txtText.Focus();
                return;
            }
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
