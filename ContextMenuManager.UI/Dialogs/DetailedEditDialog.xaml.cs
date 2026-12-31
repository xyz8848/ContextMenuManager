using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System;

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
        }
    }
}
