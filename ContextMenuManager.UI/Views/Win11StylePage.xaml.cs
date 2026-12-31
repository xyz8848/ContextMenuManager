using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;

namespace ContextMenuManager.UI.Views
{
    public partial class Win11StylePage : UserControl, INavPage
    {
        private bool loading = true;

        public Win11StylePage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.Win11Menu;
            lblClassicMenu.Text = AppString.Other.Win11ClassicMenu;
            ToolTipService.SetToolTip(tglClassicMenu, AppString.Tip.Win11ClassicMenu);
            tglClassicMenu.Checked += async (s, e) => await OnToggleAsync(true);
            tglClassicMenu.Unchecked += async (s, e) => await OnToggleAsync(false);
        }

        public async Task LoadAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            bool enabled = Win11Menu.IsClassicMenuEnabled;
            loading = true;
            tglClassicMenu.IsChecked = enabled;
            UpdateStatusText(enabled);
            loading = false;
        }

        private async Task OnToggleAsync(bool enabled)
        {
            if(loading) return;
            bool current = !enabled;
            try
            {
                if(enabled) Win11Menu.EnableClassicMenu();
                else Win11Menu.RestoreDefaultMenu();
            }
            catch(Exception ex)
            {
                loading = true;
                tglClassicMenu.IsChecked = current;
                UpdateStatusText(current);
                loading = false;
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            UpdateStatusText(enabled);
            ShellRestartService.RequestRestart();
        }

        private void UpdateStatusText(bool enabled)
        {
            lblStatus.Text = enabled ? AppString.Other.Win11CurrentClassic : AppString.Other.Win11CurrentNew;
        }
    }
}
