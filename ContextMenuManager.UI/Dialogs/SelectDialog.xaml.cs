using ContextMenuManager.Methods;
using System.Windows;

namespace ContextMenuManager.UI.Dialogs
{
    public partial class SelectDialog : Wpf.Ui.Controls.FluentWindow
    {
        public SelectDialog(string title, string[] items, string selected)
        {
            InitializeComponent();
            Title = title;
            ItemList.ItemsSource = items;
            btnOk.Content = AppString.Dialog.Ok;
            btnCancel.Content = AppString.Dialog.Cancel;
            ItemList.SelectedItem = selected;
            if(ItemList.SelectedIndex < 0 && items.Length > 0) ItemList.SelectedIndex = 0;
            Loaded += (s, e) => ItemList.Focus();
        }

        public string SelectedItem => ItemList.SelectedItem as string;

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if(ItemList.SelectedItem == null) return;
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
