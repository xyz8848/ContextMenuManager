using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using Microsoft.Win32;
using System.Collections.Generic;
using System.Windows;

namespace ContextMenuManager.UI.Dialogs
{
    /// <summary>选择或输入文件扩展名（可编辑下拉框）</summary>
    public partial class SelectExtensionDialog : Wpf.Ui.Controls.FluentWindow
    {
        public SelectExtensionDialog()
        {
            InitializeComponent();
            Title = AppString.Dialog.SelectExtension;
            btnOk.Content = AppString.Dialog.Ok;
            btnCancel.Content = AppString.Dialog.Cancel;
            List<string> items = new List<string>();
            try
            {
                using(RegistryKey key = RegistryEx.GetRegistryKey(FileExtension.FILEEXTSPATH))
                {
                    if(key != null)
                    {
                        foreach(string keyName in key.GetSubKeyNames())
                        {
                            if(keyName.StartsWith(".")) items.Add(keyName.Substring(1));
                        }
                    }
                }
            }
            catch { }
            cmbExtension.ItemsSource = items;
            Loaded += (s, e) => cmbExtension.Focus();
        }

        public string Extension { get; private set; }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            string text = (cmbExtension.Text ?? string.Empty).Trim();
            text = ObjectPath.RemoveIllegalChars(text);
            int index = text.LastIndexOf('.');
            Extension = index >= 0 ? text.Substring(index) : $".{text}";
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
