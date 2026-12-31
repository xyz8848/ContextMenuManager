using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System;
using System.Windows.Input;

namespace ContextMenuManager.UI.Dialogs
{
    public partial class DetailedEditDialog : Wpf.Ui.Controls.FluentWindow
    {
        public DetailedEditDialog(Guid groupGuid)
        {
            InitializeComponent();
            Title = AppString.Dialog.DetailedEdit.Replace("%s", GuidInfo.GetText(groupGuid));
            page.SetGroup(groupGuid);
            page.SetEmbedded(true);
            page.CloseRequested += Close;
            PreviewKeyDown += (s, e) =>
            {
                if(e.Key == Key.Escape) Close();
            };
        }
    }
}
