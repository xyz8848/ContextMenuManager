using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;

namespace ContextMenuManager.UI.Views
{
    public partial class SettingsPage : UserControl, INavPage
    {
        private bool initializing = true;

        public SettingsPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.AppSetting;
            lblTopMost.Text = AppString.Other.TopMost;
            lblShowFilePath.Text = AppString.Other.ShowFilePath;
            lblHideDisabledItems.Text = AppString.Other.HideDisabledItems;
            lblOpenMoreRegedit.Text = AppString.Other.OpenMoreRegedit;
            lblOpenMoreExplorer.Text = AppString.Other.OpenMoreExplorer;
            lblConfigPath.Text = AppString.Other.ConfigPath;
            ConfigPathText.Text = AppConfig.ConfigDir;
            btnOpenConfig.Content = AppString.Menu.FileLocation;

            BindToggle(tglTopMost, value => AppConfig.TopMost = value);
            BindToggle(tglShowFilePath, value => AppConfig.ShowFilePath = value);
            BindToggle(tglHideDisabledItems, value => AppConfig.HideDisabledItems = value);
            BindToggle(tglOpenMoreRegedit, value => AppConfig.OpenMoreRegedit = value);
            BindToggle(tglOpenMoreExplorer, value => AppConfig.OpenMoreExplorer = value);
            btnOpenConfig.Click += (s, e) => ExternalProgram.OpenDirectory(AppConfig.ConfigDir);
        }

        private void BindToggle(ToggleSwitch toggle, Action<bool> set)
        {
            toggle.Checked += (s, e) => OnToggle(toggle, set);
            toggle.Unchecked += (s, e) => OnToggle(toggle, set);
        }

        private void OnToggle(ToggleSwitch toggle, Action<bool> set)
        {
            if(initializing) return;
            bool value = toggle.IsChecked == true;
            try
            {
                set(value);
            }
            catch(Exception ex)
            {
                initializing = true;
                toggle.IsChecked = !value;
                initializing = false;
                System.Windows.MessageBox.Show(AppString.Message.OperationFailed.Replace("%v1", ex.Message),
                    AppString.General.AppName, System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        public Task LoadAsync(CancellationToken token)
        {
            initializing = true;
            tglTopMost.IsChecked = AppConfig.TopMost;
            tglShowFilePath.IsChecked = AppConfig.ShowFilePath;
            tglHideDisabledItems.IsChecked = AppConfig.HideDisabledItems;
            tglOpenMoreRegedit.IsChecked = AppConfig.OpenMoreRegedit;
            tglOpenMoreExplorer.IsChecked = AppConfig.OpenMoreExplorer;
            initializing = false;
            return Task.CompletedTask;
        }
    }
}
