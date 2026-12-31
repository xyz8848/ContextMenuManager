using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;

namespace ContextMenuManager.UI.Views
{
    public partial class SettingsPage : UserControl, INavPage
    {
        private static readonly int[] UpdateDays = { 7, 30, 90, -1 };
        private bool initializing = true;

        public SettingsPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.AppSetting;
            lblConfigPath.Text = AppString.Other.ConfigPath;
            lblUpdate.Text = AppString.Other.SetUpdateFrequency;
            lblEngine.Text = AppString.Other.WebSearchEngine;
            lblBackup.Text = AppString.Other.AutoBackup;
            lblTopMost.Text = AppString.Other.TopMost;
            lblProtect.Text = AppString.Other.ProtectOpenItem;
            lblShowFilePath.Text = AppString.Other.ShowFilePath;
            lblHideDisabledItems.Text = AppString.Other.HideDisabledItems;
            lblHideSysStoreItems.Text = AppString.Other.HideSysStoreItems;
            lblOpenMoreRegedit.Text = AppString.Other.OpenMoreRegedit;
            lblOpenMoreExplorer.Text = AppString.Other.OpenMoreExplorer;
            lblWinXSortable.Text = AppString.Other.WinXSortable;
            ConfigPathText.Text = AppConfig.ConfigDir;
            btnOpenConfig.Content = AppString.Menu.FileLocation;
            btnBackupDir.Content = AppString.Menu.FileLocation;
            btnUpdate.Content = AppString.Tip.ImmediatelyCheck;

            ToolTipService.SetToolTip(cmbConfigDir, AppString.Tip.ConfigPath);
            ToolTipService.SetToolTip(btnOpenConfig, AppString.Menu.FileLocation);
            ToolTipService.SetToolTip(btnBackupDir, AppString.Menu.FileLocation);
            ToolTipService.SetToolTip(btnUpdate, AppString.Tip.ImmediatelyCheck);

            cmbConfigDir.Items.Add(AppString.Other.AppDataDir);
            cmbConfigDir.Items.Add(AppString.Other.AppDir);
            cmbUpdate.Items.Add(AppString.Other.OnceAWeek);
            cmbUpdate.Items.Add(AppString.Other.OnceAMonth);
            cmbUpdate.Items.Add(AppString.Other.OnceASeason);
            cmbUpdate.Items.Add(AppString.Other.NeverCheck);
            foreach(string name in AppConfig.EngineUrlsDic.Keys) cmbEngine.Items.Add(name);
            cmbEngine.Items.Add(AppString.Other.CustomEngine);

            BindToggle(tglBackup, value => AppConfig.AutoBackup = value);
            BindToggle(tglTopMost, value =>
            {
                AppConfig.TopMost = value;
                if(Application.Current?.MainWindow is Window window) window.Topmost = value;
            });
            BindToggle(tglProtect, value => AppConfig.ProtectOpenItem = value);
            BindToggle(tglShowFilePath, value => AppConfig.ShowFilePath = value);
            BindToggle(tglHideDisabledItems, value => AppConfig.HideDisabledItems = value);
            BindToggle(tglHideSysStoreItems, value => AppConfig.HideSysStoreItems = value);
            BindToggle(tglOpenMoreRegedit, value => AppConfig.OpenMoreRegedit = value);
            BindToggle(tglOpenMoreExplorer, value => AppConfig.OpenMoreExplorer = value);
            BindToggle(tglWinXSortable, value => AppConfig.WinXSortable = value);
        }

        private void BindToggle(ToggleSwitch toggle, Action<bool> set)
        {
            toggle.Checked += (s, e) => OnToggle(toggle, set);
            toggle.Unchecked += (s, e) => OnToggle(toggle, set);
        }

        private async void OnToggle(ToggleSwitch toggle, Action<bool> set)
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
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private async void cmbConfigDir_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if(initializing) return;
            int index = cmbConfigDir.SelectedIndex;
            if(index < 0) return;
            string newPath = index == 0 ? AppConfig.AppDataConfigDir : AppConfig.AppConfigDir;
            if(string.Equals(newPath, AppConfig.ConfigDir, StringComparison.OrdinalIgnoreCase)) return;
            if(!await AppDialog.ConfirmAsync(AppString.Message.RestartApp))
            {
                SetConfigIndex();
                return;
            }
            try
            {
                DirectoryEx.CopyTo(AppConfig.ConfigDir, newPath);
                Directory.Delete(AppConfig.ConfigDir, true);
                SingleInstance.Restart();
            }
            catch(Exception ex)
            {
                SetConfigIndex();
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private void cmbUpdate_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if(initializing) return;
            int index = cmbUpdate.SelectedIndex;
            if(index < 0 || index >= UpdateDays.Length) return;
            try
            {
                AppConfig.UpdateFrequency = UpdateDays[index];
            }
            catch(Exception ex)
            {
                SetUpdateIndex();
                _ = AppDialog.ShowErrorAsync(ex);
            }
        }

        private async void cmbEngine_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if(initializing) return;
            int index = cmbEngine.SelectedIndex;
            if(index < 0) return;
            try
            {
                if(index == cmbEngine.Items.Count - 1)
                {
                    string url = AppDialog.Prompt(AppString.Other.SetCustomEngine, null, AppConfig.EngineUrl);
                    if(!string.IsNullOrWhiteSpace(url)) AppConfig.EngineUrl = url.Trim();
                }
                else if(AppConfig.EngineUrlsDic.TryGetValue(cmbEngine.Items[index].ToString(), out string url))
                {
                    AppConfig.EngineUrl = url;
                }
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
            SetEngineIndex();
        }

        private async void btnUpdate_Click(object sender, RoutedEventArgs e)
        {
            btnUpdate.IsEnabled = false;
            try
            {
                await UpdateService.CheckManuallyAsync();
            }
            finally
            {
                btnUpdate.IsEnabled = true;
            }
        }

        private void btnOpenConfig_Click(object sender, RoutedEventArgs e)
        {
            ExternalProgram.OpenDirectory(AppConfig.ConfigDir);
        }

        private void btnBackupDir_Click(object sender, RoutedEventArgs e)
        {
            ExternalProgram.OpenDirectory(AppConfig.BackupDir);
        }

        private void SetConfigIndex()
        {
            bool old = initializing;
            initializing = true;
            cmbConfigDir.SelectedIndex = AppConfig.SaveToAppDir ? 1 : 0;
            initializing = old;
        }

        private void SetUpdateIndex()
        {
            int index = 1;
            switch(AppConfig.UpdateFrequency)
            {
                case 7: index = 0; break;
                case 90: index = 2; break;
                case -1: index = 3; break;
            }
            bool old = initializing;
            initializing = true;
            cmbUpdate.SelectedIndex = index;
            initializing = old;
        }

        private void SetEngineIndex()
        {
            int index = cmbEngine.Items.Count - 1;
            string[] urls = new string[AppConfig.EngineUrlsDic.Count];
            AppConfig.EngineUrlsDic.Values.CopyTo(urls, 0);
            for(int i = 0; i < urls.Length; i++)
            {
                if(AppConfig.EngineUrl.Equals(urls[i])) index = i;
            }
            bool old = initializing;
            initializing = true;
            cmbEngine.SelectedIndex = index;
            initializing = old;
        }

        public Task LoadAsync(CancellationToken token)
        {
            initializing = true;
            ConfigPathText.Text = AppConfig.ConfigDir;
            SetConfigIndex();
            SetUpdateIndex();
            SetEngineIndex();
            tglBackup.IsChecked = AppConfig.AutoBackup;
            tglTopMost.IsChecked = AppConfig.TopMost;
            tglProtect.IsChecked = AppConfig.ProtectOpenItem;
            tglShowFilePath.IsChecked = AppConfig.ShowFilePath;
            tglHideDisabledItems.IsChecked = AppConfig.HideDisabledItems;
            tglHideSysStoreItems.IsChecked = AppConfig.HideSysStoreItems;
            tglOpenMoreRegedit.IsChecked = AppConfig.OpenMoreRegedit;
            tglOpenMoreExplorer.IsChecked = AppConfig.OpenMoreExplorer;
            tglWinXSortable.IsChecked = AppConfig.WinXSortable;
            initializing = false;
            return Task.CompletedTask;
        }
    }
}
