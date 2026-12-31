using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using Microsoft.Win32;
using System.IO;
using System.Windows;

namespace ContextMenuManager.UI.Dialogs
{
    /// <summary>新建 IE 右键菜单扩展项</summary>
    public partial class NewIeItemDialog : Wpf.Ui.Controls.FluentWindow
    {
        public NewIeItemDialog()
        {
            InitializeComponent();
            Title = AppString.Other.NewItem;
            lblText.Text = AppString.Dialog.ItemText;
            lblCommand.Text = AppString.Dialog.ItemCommand;
            lblArguments.Text = AppString.Dialog.CommandArguments;
            btnBrowse.Content = AppString.Dialog.Browse;
            btnOk.Content = AppString.Dialog.Ok;
            btnCancel.Content = AppString.Dialog.Cancel;
            Loaded += (s, e) => txtText.Focus();
        }

        private string ItemText => txtText.Text.Trim();
        private string ItemFilePath => txtFilePath.Text.Trim();
        private string Arguments => txtArguments.Text.Trim();

        /// <summary>与旧版 NewItemForm.ItemCommand 保持一致</summary>
        private string ItemCommand
        {
            get
            {
                string filePath = ItemFilePath;
                string arguments = Arguments;
                if(string.IsNullOrWhiteSpace(arguments)) return filePath;
                if(string.IsNullOrWhiteSpace(filePath)) return arguments;
                if(filePath.Contains(" ")) filePath = $"\"{filePath}\"";
                if(!arguments.Contains("\"")) arguments = $"\"{arguments}\"";
                return $"{filePath} {arguments}";
            }
        }

        public string RegPath { get; private set; }

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog();
            if(dlg.ShowDialog(this) != true) return;
            txtFilePath.Text = dlg.FileName;
            txtText.Text = Path.GetFileNameWithoutExtension(dlg.FileName);
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            string error = null;
            if(string.IsNullOrWhiteSpace(ItemText)) error = AppString.Message.TextCannotBeEmpty;
            else if(string.IsNullOrWhiteSpace(ItemCommand)) error = AppString.Message.CommandCannotBeEmpty;
            if(error != null)
            {
                lblError.Text = error;
                lblError.Visibility = Visibility.Visible;
                return;
            }
            RegPath = IeMenuService.AddItem(ItemText, ItemCommand);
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
