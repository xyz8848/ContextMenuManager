using ContextMenuManager.Methods;
using System.Windows;

namespace ContextMenuManager.UI.Dialogs
{
    public partial class InputDialog : Wpf.Ui.Controls.FluentWindow
    {
        public InputDialog(string title, string hint, string initial)
        {
            InitializeComponent();
            Title = title;
            if(!string.IsNullOrEmpty(hint))
            {
                lblHint.Text = hint;
                lblHint.Visibility = Visibility.Visible;
            }
            txtValue.Text = initial ?? string.Empty;
            btnOk.Content = AppString.Dialog.Ok;
            btnCancel.Content = AppString.Dialog.Cancel;
            Loaded += (s, e) =>
            {
                txtValue.Focus();
                txtValue.SelectAll();
            };
        }

        public string Value => txtValue.Text;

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
