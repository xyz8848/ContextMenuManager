using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using Microsoft.Win32;
using System;
using System.Windows;
using System.Windows.Media;

namespace ContextMenuManager.UI.Dialogs
{
    /// <summary>添加/修改/删除用户级 GUID 字典项（对应旧版 AddGuidDicForm）</summary>
    public partial class AddGuidDicDialog : Wpf.Ui.Controls.FluentWindow
    {
        public AddGuidDicDialog(Guid guid)
        {
            InitializeComponent();
            Title = AppString.Dialog.AddGuidDic;
            lblName.Text = AppString.Dialog.ItemText;
            lblIcon.Text = AppString.Menu.ItemIcon;
            btnBrowse.Content = AppString.Dialog.Browse;
            btnDelete.Content = AppString.Dialog.DeleteGuidDic;
            btnDelete.ToolTip = AppString.Tip.DeleteGuidDic;
            btnOk.Content = AppString.Dialog.Ok;
            btnCancel.Content = AppString.Dialog.Cancel;

            txtName.Text = GuidInfo.GetText(guid);
            GuidInfo.IconLocation location = SafeIconLocation(guid);
            IconPath = location.IconPath;
            IconIndex = location.IconIndex;
            using(System.Drawing.Image image = GuidInfo.GetImage(guid))
            {
                imgPreview.Source = IconHelper.FromImage(image);
            }
            UpdateIconPathText();
        }

        public string ItemText => txtName.Text;
        public string IconPath { get; private set; }
        public int IconIndex { get; private set; }
        public bool IsDelete { get; private set; }

        public string IconLocation => string.IsNullOrEmpty(IconPath) ? null : $"{IconPath},{IconIndex}";

        private static GuidInfo.IconLocation SafeIconLocation(Guid guid)
        {
            try { return GuidInfo.GetIconLocation(guid); }
            catch { return new GuidInfo.IconLocation(); }
        }

        private void UpdateIconPathText()
        {
            lblIconPath.Text = string.IsNullOrEmpty(IconPath) ? string.Empty : IconLocation;
        }

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = $"{AppString.Dialog.Program}|*.exe;*.dll;*.ico|{AppString.Dialog.AllFiles}|*.*"
            };
            if(dlg.ShowDialog(this) != true) return;
            string indexInput = AppDialog.Prompt(AppString.Menu.ChangeIcon, AppString.Dialog.IconIndex, IconIndex.ToString());
            if(indexInput == null) return;
            if(!int.TryParse(indexInput.Trim(), out int index)) index = 0;
            using(System.Drawing.Icon icon = ResourceIcon.GetIcon(dlg.FileName, index))
            {
                if(icon == null)
                {
                    ShowError(AppString.Tip.InvalidItem);
                    return;
                }
                imgPreview.Source = IconHelper.FromIcon(icon);
            }
            IconPath = dlg.FileName;
            IconIndex = index;
            UpdateIconPathText();
        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visibility = Visibility.Visible;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if(string.IsNullOrWhiteSpace(txtName.Text))
            {
                ShowError(AppString.Message.TextCannotBeEmpty);
                return;
            }
            string text = ResourceString.GetDirectString(txtName.Text);
            if(string.IsNullOrWhiteSpace(text))
            {
                ShowError(AppString.Message.StringParsingFailed);
                return;
            }
            DialogResult = true;
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            IsDelete = true;
            DialogResult = false;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
