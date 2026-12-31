using ContextMenuManager.Methods;
using Microsoft.Win32;
using System.Windows;

namespace ContextMenuManager.UI.Dialogs
{
    /// <summary>修改快捷方式命令与参数</summary>
    public partial class CommandDialog : Wpf.Ui.Controls.FluentWindow
    {
        public CommandDialog(string command, string arguments)
        {
            InitializeComponent();
            Title = AppString.Menu.ChangeCommand;
            lblCommand.Text = AppString.Dialog.ItemCommand;
            lblArguments.Text = AppString.Dialog.CommandArguments;
            btnBrowse.Content = AppString.Dialog.Browse;
            btnOk.Content = AppString.Dialog.Ok;
            btnCancel.Content = AppString.Dialog.Cancel;
            txtCommand.Text = command ?? string.Empty;
            txtArguments.Text = arguments ?? string.Empty;
        }

        public string Command => txtCommand.Text;
        public string Arguments => txtArguments.Text;

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = $"{AppString.Dialog.Program}|*.exe|{AppString.Dialog.AllFiles}|*.*"
            };
            if(dlg.ShowDialog(this) == true) txtCommand.Text = dlg.FileName;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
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
