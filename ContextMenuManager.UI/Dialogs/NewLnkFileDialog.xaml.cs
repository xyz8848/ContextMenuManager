using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using Microsoft.Win32;
using System;
using System.IO;
using System.Windows;

namespace ContextMenuManager.UI.Dialogs
{
    /// <summary>新建发送到/Win+X 快捷方式：目标路径、参数与显示名称</summary>
    public partial class NewLnkFileDialog : Wpf.Ui.Controls.FluentWindow
    {
        public NewLnkFileDialog()
        {
            InitializeComponent();
            Title = AppString.Other.NewItem;
            lblText.Text = AppString.Dialog.ItemText;
            lblCommand.Text = AppString.Dialog.ItemCommand;
            lblArguments.Text = AppString.Dialog.CommandArguments;
            btnBrowse.Content = AppString.Dialog.Browse;
            rdoFile.Content = AppString.SideBar.File;
            rdoFolder.Content = AppString.SideBar.Folder;
            btnOk.Content = AppString.Dialog.Ok;
            btnCancel.Content = AppString.Dialog.Cancel;
            Loaded += (s, e) => txtText.Focus();
        }

        public string FileFilter { get; set; }
        public string ItemText => txtText.Text;
        public string ItemFilePath => txtFilePath.Text;
        public string Arguments => txtArguments.Text;

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            if(rdoFile.IsChecked == true) BrowseFile();
            else BrowseFolder();
        }

        private void BrowseFile()
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = FileFilter,
                //取消获取lnk目标路径，可选中UWP快捷方式
                DereferenceLinks = false
            };
            if(dlg.ShowDialog(this) != true) return;
            string filePath = dlg.FileName;
            string arguments = null;
            string extension = Path.GetExtension(filePath).ToLower();
            if(extension == ".lnk")
            {
                try
                {
                    using(ShellLink shortcut = new ShellLink(filePath))
                    {
                        if(File.Exists(shortcut.TargetPath))
                        {
                            filePath = shortcut.TargetPath;
                            arguments = shortcut.Arguments;
                        }
                    }
                }
                catch { }
            }
            txtFilePath.Text = filePath;
            if(arguments != null) txtArguments.Text = arguments;
            txtText.Text = Path.GetFileNameWithoutExtension(dlg.FileName);
        }

        private void BrowseFolder()
        {
            OpenFolderDialog dlg = new OpenFolderDialog();
            if(Directory.Exists(txtFilePath.Text)) dlg.InitialDirectory = txtFilePath.Text;
            if(dlg.ShowDialog(this) != true) return;
            txtFilePath.Text = dlg.FolderName;
            txtText.Text = Path.GetFileNameWithoutExtension(dlg.FolderName);
        }

        private void txtFilePath_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if(txtFilePath == null) return;
            string filePath = txtFilePath.Text;
            if(Path.GetExtension(filePath).ToLower() != ".lnk") return;
            try
            {
                using(ShellLink shortcut = new ShellLink(filePath))
                {
                    if(File.Exists(shortcut.TargetPath))
                    {
                        string targetPath = shortcut.TargetPath;
                        //避免递归触发 TextChanged
                        txtFilePath.TextChanged -= txtFilePath_TextChanged;
                        txtFilePath.Text = targetPath;
                        txtFilePath.TextChanged += txtFilePath_TextChanged;
                    }
                }
            }
            catch { }
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            string error;
            if(string.IsNullOrWhiteSpace(ItemText)) error = AppString.Message.TextCannotBeEmpty;
            else if(string.IsNullOrWhiteSpace(ItemFilePath)) error = AppString.Message.CommandCannotBeEmpty;
            else if(rdoFile.IsChecked == true && !ObjectPath.GetFullFilePath(ItemFilePath, out _)) error = AppString.Message.FileNotExists;
            else if(rdoFolder.IsChecked == true && !Directory.Exists(ItemFilePath)) error = AppString.Message.FolderNotExists;
            else
            {
                DialogResult = true;
                Close();
                return;
            }
            lblError.Text = error;
            lblError.Visibility = Visibility.Visible;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
