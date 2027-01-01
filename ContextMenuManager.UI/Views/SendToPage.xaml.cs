using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Dialogs;
using ContextMenuManager.UI.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ContextMenuManager.UI.Views
{
    /// <summary>“发送到”菜单：SendTo 文件夹内容、文件夹位置与相关系统开关</summary>
    public partial class SendToPage : UserControl, INavPage, ISearchFocusTarget
    {
        private readonly ObservableCollection<SendToItemVm> items = new ObservableCollection<SendToItemVm>();
        private readonly ObservableCollection<SendToRuleVm> rules = new ObservableCollection<SendToRuleVm>();

        public SendToPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.SendTo;
            btnNew.Content = AppString.Other.NewItem;
            btnOpenFolderText.Text = AppString.Menu.FileLocation;
            FolderTitle.Text = Path.GetFileNameWithoutExtension(SendToService.SendToPath);
            FolderPathText.Text = SendToService.SendToPath;
            using(Icon icon = ResourceIcon.GetFolderIcon(SendToService.SendToPath)) FolderIcon.Source = IconHelper.FromIcon(icon);
            ItemsHost.ItemsSource = items;
            RulesHost.ItemsSource = rules;
            rules.Add(CreateRuleVm(ResourceString.GetDirectString("@shell32.dll,-9309"), AppImage.Drive,
                AppString.Tip.SendToDrive, SendToService.SendToDriveRules(), true));
            rules.Add(CreateRuleVm(AppString.Other.BuildSendtoMenu, AppImage.SendTo,
                AppString.Tip.BuildSendtoMenu, SendToService.DeferBuildSendToRules(), false));
        }

        private SendToRuleVm CreateRuleVm(string title, System.Drawing.Image image, string tip, RegRule[] rules, bool restart)
        {
            SendToRuleVm vm = new SendToRuleVm
            {
                Title = title,
                Icon = IconHelper.FromImage(image),
                Tip = tip,
                Rules = rules,
                RestartExplorer = restart,
                ToggleHandler = OnRuleToggleAsync
            };
            vm.SetVisibleSilently(ShellMenuService.GetRuleVisible(rules));
            return vm;
        }

        public async Task LoadAsync(CancellationToken token)
        {
            List<SendToEntry> list = await Task.Run(SendToService.Load, token);
            token.ThrowIfCancellationRequested();
            items.Clear();
            foreach(SendToEntry entry in list)
            {
                SendToItemVm vm = new SendToItemVm(entry, OnItemToggleAsync);
                if(AppConfig.HideDisabledItems && !vm.IsVisible) continue;
                items.Add(vm);
            }
        }

        public void FocusItem(string key)
        {
            if(string.IsNullOrEmpty(key)) return;
            SendToItemVm vm = items.FirstOrDefault(i => string.Equals(i.Entry.FilePath, key, StringComparison.OrdinalIgnoreCase));
            if(vm != null) SearchFocusHelper.FocusItem(ItemsHost, vm);
        }

        private async Task ReloadAsync()
        {
            try
            {
                List<SendToEntry> list = await Task.Run(SendToService.Load);
                items.Clear();
                foreach(SendToEntry entry in list)
                {
                    SendToItemVm vm = new SendToItemVm(entry, OnItemToggleAsync);
                    if(AppConfig.HideDisabledItems && !vm.IsVisible) continue;
                    items.Add(vm);
                }
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        // ===== 开关 =====

        private async Task OnItemToggleAsync(SendToItemVm vm, bool visible)
        {
            try
            {
                await Task.Run(() => SendToService.SetVisible(vm.Entry.FilePath, visible));
                vm.SetVisibleSilently(visible);
            }
            catch(Exception)
            {
                vm.SetVisibleSilently(!visible);
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
        }

        private async Task OnRuleToggleAsync(SendToRuleVm vm, bool visible)
        {
            try
            {
                await Task.Run(() => ShellMenuService.SetRuleVisible(vm.Rules, visible));
                vm.SetVisibleSilently(visible);
                if(vm.RestartExplorer) ShellRestartService.RequestRestart();
            }
            catch(Exception)
            {
                vm.SetVisibleSilently(!visible);
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
        }

        // ===== 新建与文件夹 =====

        private async void btnNew_Click(object sender, RoutedEventArgs e)
        {
            NewLnkFileDialog dlg = new NewLnkFileDialog
            {
                Owner = Window.GetWindow(this),
                FileFilter = $"{AppString.Dialog.Program}|*.exe;*.bat;*.cmd;*.vbs;*.vbe;*.js;*.jse;*.wsf"
            };
            if(dlg.ShowDialog() != true) return;
            try
            {
                await Task.Run(() => SendToService.CreateShortcut(dlg.ItemText, dlg.ItemFilePath, dlg.Arguments));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            ExternalProgram.OpenDirectory(SendToService.SendToPath);
        }

        private void FolderRow_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            ContextMenu menu = new ContextMenu();
            MenuItem restore = new MenuItem
            {
                Header = AppString.Menu.RestoreDefault,
                IsEnabled = Directory.Exists(SendToService.DefaultSendToPath)
            };
            restore.Click += async (s, args) => await RestoreDefaultAsync();
            menu.Items.Add(restore);
            menu.PlacementTarget = (FrameworkElement)sender;
            menu.IsOpen = true;
        }

        private async Task RestoreDefaultAsync()
        {
            if(!Directory.Exists(SendToService.DefaultSendToPath)) return;
            if(!await AppDialog.ConfirmAsync(AppString.Message.RestoreDefault)) return;
            try
            {
                await Task.Run(SendToService.RestoreDefault);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        // ===== 行右键菜单 =====

        private void Row_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not SendToItemVm vm) return;
            e.Handled = true;
            SendToEntry entry = vm.Entry;
            ContextMenu menu = new ContextMenu();
            AddAsyncAction(menu.Items, AppString.Menu.ChangeText, () => ChangeTextAsync(vm));
            menu.Items.Add(new Separator());
            AddAsyncAction(menu.Items, AppString.Menu.ChangeIcon, () => ChangeIconAsync(vm));
            menu.Items.Add(new Separator());
            MenuItem admin = new MenuItem
            {
                Header = AppString.Menu.RunAsAdministrator,
                IsCheckable = true,
                IsChecked = entry.RunAsAdministrator,
                IsEnabled = entry.IsShortcut && entry.CanRunAsAdministrator
            };
            admin.Click += async (s, args) => await ToggleRunAsAdminAsync(vm);
            menu.Items.Add(admin);
            menu.Items.Add(new Separator());

            MenuItem details = new MenuItem { Header = AppString.Menu.Details };
            AddAction(details.Items, AppString.Menu.WebSearch, () => OpenWebSearch(entry.Title));
            details.Items.Add(new Separator());
            if(entry.IsShortcut && !string.IsNullOrEmpty(entry.TargetPath))
            {
                AddAsyncAction(details.Items, AppString.Menu.ChangeCommand, () => ChangeCommandAsync(vm));
            }
            if(!string.IsNullOrEmpty(entry.ItemFilePath) && (File.Exists(entry.ItemFilePath) || Directory.Exists(entry.ItemFilePath)))
            {
                AddAction(details.Items, AppString.Menu.FileProperties, () => ExternalProgram.ShowPropertiesDialog(entry.ItemFilePath));
            }
            if(!string.IsNullOrEmpty(entry.ItemFilePath))
            {
                AddAction(details.Items, AppString.Menu.FileLocation, () => ExternalProgram.JumpExplorer(entry.ItemFilePath, AppConfig.OpenMoreExplorer));
            }
            menu.Items.Add(details);
            menu.Items.Add(new Separator());
            AddAsyncAction(menu.Items, AppString.Menu.Delete, () => DeleteAsync(vm));

            menu.PlacementTarget = (FrameworkElement)sender;
            menu.IsOpen = true;
        }

        private void RuleRow_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not SendToRuleVm vm) return;
            e.Handled = true;
            ContextMenu menu = new ContextMenu();
            AddAction(menu.Items, AppString.Menu.RegistryLocation, () =>
            {
                RegRule rule = vm.Rules[0];
                ExternalProgram.JumpRegEdit(rule.RegPath, rule.ValueName, AppConfig.OpenMoreRegedit);
            });
            menu.PlacementTarget = (FrameworkElement)sender;
            menu.IsOpen = true;
        }

        private static void AddAction(ItemCollection items, string header, Action action)
        {
            MenuItem item = new MenuItem { Header = header };
            item.Click += (s, e) => action();
            items.Add(item);
        }

        private static void AddAsyncAction(ItemCollection items, string header, Func<Task> action)
        {
            MenuItem item = new MenuItem { Header = header };
            item.Click += async (s, e) => await action();
            items.Add(item);
        }

        private static void OpenWebSearch(string text)
        {
            ExternalProgram.OpenSearchUrl(AppConfig.EngineUrl, text);
        }

        // ===== 右键操作 =====

        private async Task ChangeTextAsync(SendToItemVm vm)
        {
            string input = vm.Entry.Title;
            while(true)
            {
                input = AppDialog.Prompt(AppString.Menu.ChangeText, null, input);
                if(input == null) return;
                if(input.Length == 0)
                {
                    await AppDialog.AlertAsync(AppString.Message.TextCannotBeEmpty);
                    continue;
                }
                if(ResourceString.GetDirectString(input).Length == 0)
                {
                    await AppDialog.AlertAsync(AppString.Message.StringParsingFailed);
                    continue;
                }
                break;
            }
            try
            {
                await Task.Run(() => SendToService.SetText(vm.Entry.FilePath, input));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        private async Task ChangeIconAsync(SendToItemVm vm)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = $"{AppString.Dialog.Program}|*.exe;*.dll;*.ico|{AppString.Dialog.AllFiles}|*.*"
            };
            if(dlg.ShowDialog(Window.GetWindow(this)) != true) return;
            string indexInput = AppDialog.Prompt(AppString.Menu.ChangeIcon, AppString.Dialog.IconIndex,
                vm.Entry.IconIndex.ToString());
            if(indexInput == null) return;
            if(!int.TryParse(indexInput.Trim(), out int iconIndex)) iconIndex = 0;
            using(Icon icon = ResourceIcon.GetIcon(dlg.FileName, iconIndex))
            {
                if(icon == null) return;
            }
            try
            {
                await Task.Run(() => SendToService.SetIcon(vm.Entry.FilePath, dlg.FileName, iconIndex, vm.Entry.IsShortcut));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            if(!vm.Entry.IsShortcut) ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        private async Task ToggleRunAsAdminAsync(SendToItemVm vm)
        {
            bool value = !vm.Entry.RunAsAdministrator;
            try
            {
                await Task.Run(() => SendToService.SetRunAsAdministrator(vm.Entry.FilePath, value));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task ChangeCommandAsync(SendToItemVm vm)
        {
            CommandDialog dlg = new CommandDialog(vm.Entry.TargetPath, vm.Entry.Arguments)
            {
                Owner = Window.GetWindow(this)
            };
            if(dlg.ShowDialog() != true) return;
            try
            {
                await Task.Run(() => SendToService.SetCommand(vm.Entry.FilePath, dlg.Command, dlg.Arguments));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task DeleteAsync(SendToItemVm vm)
        {
            if(!await AppDialog.ConfirmAsync(AppString.Message.ConfirmDeletePermanently)) return;
            try
            {
                await Task.Run(() => SendToService.Delete(vm.Entry.FilePath));
            }
            catch
            {
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
                return;
            }
            await ReloadAsync();
        }
    }

    public sealed class SendToItemVm : INotifyPropertyChanged, IHoverStatusProvider
    {
        private readonly Func<SendToItemVm, bool, Task> toggleHandler;
        private bool isVisible;

        public SendToItemVm(SendToEntry entry, Func<SendToItemVm, bool, Task> toggleHandler)
        {
            Entry = entry;
            this.toggleHandler = toggleHandler;
            isVisible = entry.IsVisible;
        }

        public SendToEntry Entry { get; }
        public string Title => Entry.Title;
        public string Detail => Entry.Detail;
        public string HoverStatus => !string.IsNullOrWhiteSpace(Entry.ItemFilePath) ? Entry.ItemFilePath : Entry.FilePath;
        public ImageSource Icon => Entry.Icon;

        public bool IsVisible
        {
            get => isVisible;
            set
            {
                if(isVisible == value) return;
                toggleHandler?.Invoke(this, value);
            }
        }

        public void SetVisibleSilently(bool value)
        {
            if(isVisible == value) return;
            isVisible = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    public sealed class SendToRuleVm : INotifyPropertyChanged
    {
        private bool isVisible;

        public string Title { get; init; }
        public string Tip { get; init; }
        public ImageSource Icon { get; init; }
        public RegRule[] Rules { get; init; }
        public bool RestartExplorer { get; init; }
        public Func<SendToRuleVm, bool, Task> ToggleHandler { get; init; }

        public bool IsVisible
        {
            get => isVisible;
            set
            {
                if(isVisible == value) return;
                ToggleHandler?.Invoke(this, value);
            }
        }

        public void SetVisibleSilently(bool value)
        {
            if(isVisible == value) return;
            isVisible = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }
}
