using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Dialogs;
using ContextMenuManager.UI.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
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
    /// <summary>Win+X 菜单：分组的快捷方式管理（含排序、分组切换等）</summary>
    public partial class WinXPage : UserControl, INavPage, ISearchFocusTarget
    {
        private readonly ObservableCollection<WinXGroupVm> groups = new ObservableCollection<WinXGroupVm>();

        public WinXPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.WinX;
            btnNew.Content = AppString.Other.NewItem;
            btnNewGroup.Content = AppString.Tip.CreateGroup;
            GroupsHost.ItemsSource = groups;
        }

        public async Task LoadAsync(CancellationToken token)
        {
            WinXLoadResult result = await Task.Run(WinXService.Load, token);
            token.ThrowIfCancellationRequested();
            Apply(result);
        }

        public void FocusItem(string key)
        {
            if(string.IsNullOrEmpty(key)) return;
            WinXItemVm vm = groups.SelectMany(g => g.Children)
                .FirstOrDefault(i => string.Equals(i.FilePath, key, StringComparison.OrdinalIgnoreCase));
            if(vm == null) return;
            vm.Group.IsExpanded = true;
            SearchFocusHelper.FocusNested(this, vm);
        }

        private void Apply(WinXLoadResult result)
        {
            bool sortable = AppConfig.WinXSortable;
            groups.Clear();
            foreach(WinXGroupData group in result.Groups)
            {
                WinXGroupVm groupVm = new WinXGroupVm(group, OnGroupToggleAsync);
                if(AppConfig.HideDisabledItems && !groupVm.IsVisible) continue;
                foreach(WinXItemData item in group.Items)
                {
                    WinXItemVm itemVm = new WinXItemVm(item, groupVm, sortable, OnItemToggleAsync);
                    if(AppConfig.HideDisabledItems && !itemVm.IsVisible) continue;
                    groupVm.Children.Add(itemVm);
                }
                groups.Add(groupVm);
            }
        }

        private async Task ReloadAsync()
        {
            try
            {
                WinXLoadResult result = await Task.Run(WinXService.Load);
                Apply(result);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        // ===== 开关与折叠 =====

        private async Task OnGroupToggleAsync(WinXGroupVm vm, bool visible)
        {
            try
            {
                await Task.Run(() => WinXService.SetGroupVisible(vm.GroupPath, visible));
                vm.SetVisibleSilently(visible);
                if(Directory.Exists(vm.GroupPath) && Directory.GetFiles(vm.GroupPath).Length > 0)
                {
                    ShellRestartService.RequestRestart();
                }
            }
            catch(Exception)
            {
                vm.SetVisibleSilently(!visible);
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
        }

        private async Task OnItemToggleAsync(WinXItemVm vm, bool visible)
        {
            try
            {
                await Task.Run(() => WinXService.SetVisible(vm.FilePath, visible));
                vm.SetVisibleSilently(visible);
                ShellRestartService.RequestRestart();
            }
            catch(Exception)
            {
                vm.SetVisibleSilently(!visible);
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
        }

        private void GroupFold_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is WinXGroupVm vm)
            {
                vm.IsExpanded = !vm.IsExpanded;
            }
        }

        // ===== 新建 =====

        private async void btnNew_Click(object sender, RoutedEventArgs e)
        {
            NewLnkFileDialog dlg = new NewLnkFileDialog
            {
                Owner = Window.GetWindow(this),
                FileFilter = $"{AppString.Dialog.AllFiles}|*.*"
            };
            if(dlg.ShowDialog() != true) return;
            string[] groupNames = WinXService.GetGroupNames();
            if(groupNames.Length == 0) return;
            string groupName = AppDialog.Select(AppString.Dialog.SelectGroup, groupNames);
            if(groupName == null) return;
            try
            {
                await Task.Run(() => WinXService.CreateItem(groupName, dlg.ItemText, dlg.ItemFilePath, dlg.Arguments));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        private async void btnNewGroup_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await Task.Run(WinXService.CreateNewGroup);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        // ===== 右键菜单 =====

        private void Group_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not WinXGroupVm vm) return;
            e.Handled = true;
            ContextMenu menu = new ContextMenu();
            AddAsyncAction(menu.Items, AppString.Menu.ChangeText, () => ChangeGroupTextAsync(vm));
            MenuItem restore = new MenuItem
            {
                Header = AppString.Menu.RestoreDefault,
                IsEnabled = Directory.Exists(WinXService.GetDefaultGroupPath(vm.Title))
            };
            restore.Click += async (s, args) => await RestoreDefaultGroupAsync(vm);
            menu.Items.Add(restore);
            menu.Items.Add(new Separator());
            AddAction(menu.Items, AppString.Menu.FoldAll, () => SetAllExpanded(false));
            AddAction(menu.Items, AppString.Menu.UnfoldAll, () => SetAllExpanded(true));
            menu.Items.Add(new Separator());
            AddAsyncAction(menu.Items, AppString.Menu.Delete, () => DeleteGroupAsync(vm));
            menu.PlacementTarget = (FrameworkElement)sender;
            menu.IsOpen = true;
        }

        private void Item_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not WinXItemVm vm) return;
            e.Handled = true;
            WinXItemData item = vm.Data;
            ContextMenu menu = new ContextMenu();
            AddAsyncAction(menu.Items, AppString.Menu.ChangeText, () => ChangeItemTextAsync(vm));
            AddAsyncAction(menu.Items, AppString.Menu.ChangeGroup, () => ChangeItemGroupAsync(vm));
            menu.Items.Add(new Separator());
            MenuItem admin = new MenuItem
            {
                Header = AppString.Menu.RunAsAdministrator,
                IsCheckable = true,
                IsChecked = item.RunAsAdministrator,
                IsEnabled = item.CanRunAsAdministrator
            };
            admin.Click += async (s, args) => await ToggleRunAsAdminAsync(vm);
            menu.Items.Add(admin);
            menu.Items.Add(new Separator());

            MenuItem details = new MenuItem { Header = AppString.Menu.Details };
            AddAction(details.Items, AppString.Menu.WebSearch, () => OpenWebSearch(item.Title));
            details.Items.Add(new Separator());
            if(!string.IsNullOrEmpty(item.TargetPath))
            {
                AddAsyncAction(details.Items, AppString.Menu.ChangeCommand, () => ChangeCommandAsync(vm));
            }
            if(!string.IsNullOrEmpty(item.TargetPath) && (File.Exists(item.TargetPath) || Directory.Exists(item.TargetPath)))
            {
                AddAction(details.Items, AppString.Menu.FileProperties, () => ExternalProgram.ShowPropertiesDialog(item.TargetPath));
            }
            if(!string.IsNullOrEmpty(item.TargetPath))
            {
                AddAction(details.Items, AppString.Menu.FileLocation, () => ExternalProgram.JumpExplorer(item.TargetPath, AppConfig.OpenMoreExplorer));
            }
            menu.Items.Add(details);
            menu.Items.Add(new Separator());
            AddAsyncAction(menu.Items, AppString.Menu.Delete, () => DeleteItemAsync(vm));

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

        private void SetAllExpanded(bool expanded)
        {
            foreach(WinXGroupVm group in groups) group.IsExpanded = expanded;
        }

        // ===== 排序 =====

        private async void MoveUp_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is WinXItemVm vm) await MoveItemAsync(vm, true);
        }

        private async void MoveDown_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is WinXItemVm vm) await MoveItemAsync(vm, false);
        }

        private async Task MoveItemAsync(WinXItemVm vm, bool isUp)
        {
            WinXGroupVm group = vm.Group;
            int index = group.Children.IndexOf(vm);
            int targetIndex = index + (isUp ? -1 : 1);
            if(index < 0 || targetIndex < 0 || targetIndex >= group.Children.Count) return;
            WinXItemVm other = group.Children[targetIndex];
            try
            {
                await Task.Run(() => WinXService.SwapItems(vm.FilePath, other.FilePath, out _, out _));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        // ===== 分组右键操作 =====

        private async Task ChangeGroupTextAsync(WinXGroupVm vm)
        {
            string input = vm.Title;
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
                await Task.Run(() => WinXService.RenameGroup(vm.GroupPath, input));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        private async Task RestoreDefaultGroupAsync(WinXGroupVm vm)
        {
            if(!Directory.Exists(WinXService.GetDefaultGroupPath(vm.Title))) return;
            if(!await AppDialog.ConfirmAsync(AppString.Message.RestoreDefault)) return;
            try
            {
                await Task.Run(() => WinXService.RestoreDefaultGroup(vm.GroupPath));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        private async Task DeleteGroupAsync(WinXGroupVm vm)
        {
            bool hasItems = Directory.Exists(vm.GroupPath) && Directory.GetFiles(vm.GroupPath, "*.lnk").Length > 0;
            if(hasItems && !await AppDialog.ConfirmAsync(AppString.Message.DeleteGroup)) return;
            try
            {
                await Task.Run(() => WinXService.DeleteGroup(vm.GroupPath));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            if(hasItems) ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        // ===== 项右键操作 =====

        private async Task ChangeItemTextAsync(WinXItemVm vm)
        {
            string input = vm.Data.Title;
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
                await Task.Run(() => WinXService.SetText(vm.FilePath, input));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        private async Task ChangeItemGroupAsync(WinXItemVm vm)
        {
            string[] groupNames = WinXService.GetGroupNames();
            string selected = AppDialog.Select(AppString.Dialog.SelectGroup, groupNames, vm.Group.Title);
            if(selected == null || selected == vm.Group.Title) return;
            try
            {
                await Task.Run(() => WinXService.ChangeGroup(vm.FilePath, selected));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        private async Task ToggleRunAsAdminAsync(WinXItemVm vm)
        {
            bool value = !vm.Data.RunAsAdministrator;
            try
            {
                await Task.Run(() => WinXService.SetRunAsAdministrator(vm.FilePath, value));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        private async Task ChangeCommandAsync(WinXItemVm vm)
        {
            CommandDialog dlg = new CommandDialog(vm.Data.TargetPath, vm.Data.Arguments)
            {
                Owner = Window.GetWindow(this)
            };
            if(dlg.ShowDialog() != true) return;
            try
            {
                await Task.Run(() => WinXService.SetCommand(vm.FilePath, dlg.Command, dlg.Arguments));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        private async Task DeleteItemAsync(WinXItemVm vm)
        {
            if(!await AppDialog.ConfirmAsync(AppString.Message.ConfirmDeletePermanently)) return;
            try
            {
                await Task.Run(() => WinXService.DeleteItem(vm.FilePath));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            ShellRestartService.RequestRestart();
            await ReloadAsync();
        }
    }

    public sealed class WinXGroupVm : INotifyPropertyChanged, IHoverStatusProvider
    {
        private readonly Func<WinXGroupVm, bool, Task> toggleHandler;
        private bool isVisible;
        private bool isExpanded = true;

        public WinXGroupVm(WinXGroupData data, Func<WinXGroupVm, bool, Task> toggleHandler)
        {
            Data = data;
            this.toggleHandler = toggleHandler;
            isVisible = data.IsVisible;
            Children = new ObservableCollection<WinXItemVm>();
        }

        public WinXGroupData Data { get; }
        public string GroupPath => Data.GroupPath;
        public string HoverStatus => GroupPath;
        public string Title => Data.Title;
        public ImageSource Icon => Data.Icon;
        public ObservableCollection<WinXItemVm> Children { get; }
        public Visibility ChildrenVisibility => isExpanded ? Visibility.Visible : Visibility.Collapsed;

        public bool IsExpanded
        {
            get => isExpanded;
            set
            {
                if(isExpanded == value) return;
                isExpanded = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ChildrenVisibility)));
            }
        }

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

    public sealed class WinXItemVm : INotifyPropertyChanged, IHoverStatusProvider
    {
        private readonly Func<WinXItemVm, bool, Task> toggleHandler;
        private bool isVisible;

        public WinXItemVm(WinXItemData data, WinXGroupVm group, bool sortable, Func<WinXItemVm, bool, Task> toggleHandler)
        {
            Data = data;
            Group = group;
            this.toggleHandler = toggleHandler;
            isVisible = data.IsVisible;
            MoveVisibility = sortable ? Visibility.Visible : Visibility.Collapsed;
        }

        public WinXItemData Data { get; }
        public WinXGroupVm Group { get; }
        public string FilePath => Data.FilePath;
        public string HoverStatus => FilePath;
        public string Title => Data.Title;
        public string Detail => Data.Detail;
        public ImageSource Icon => Data.Icon;
        public Visibility MoveVisibility { get; }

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
}
