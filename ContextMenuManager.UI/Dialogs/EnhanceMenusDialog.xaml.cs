using ContextMenuManager.Methods;
using System.Windows;

namespace ContextMenuManager.UI.Dialogs
{
    public partial class EnhanceMenusDialog : Wpf.Ui.Controls.FluentWindow
    {
        public EnhanceMenusDialog(string scenePath)
        {
            InitializeComponent();
            Title = AppString.SideBar.EnhanceMenu;
            page.SetFilter(scenePath);
            page.ShowCloseButton = true;
            page.CloseRequested += Close;
        }
    }
}
