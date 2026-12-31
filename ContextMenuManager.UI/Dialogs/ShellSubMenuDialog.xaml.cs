using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ContextMenuManager.UI.Dialogs
{
    /// <summary>多级菜单子项编辑器（移植自旧版ShellSubMenuDialog与SubItemsForm）</summary>
    public partial class ShellSubMenuDialog : Wpf.Ui.Controls.FluentWindow
    {
        /// <summary>系统限制子菜单命令项最多16个</summary>
        private const int MaxSubItemCount = 16;

        private readonly ObservableCollection<ShellSubItemVm> items = new ObservableCollection<ShellSubItemVm>();
        private readonly string parentPath;
        private readonly string parentTitle;
        private ShellMenuService.ShellSubMenuMode mode;

        public ShellSubMenuDialog(string parentPath, string parentTitle)
        {
            InitializeComponent();
            this.parentPath = parentPath;
            this.parentTitle = parentTitle;
            btnAddNew.Content = AppString.Other.NewItem;
            btnAddRef.Content = AppString.Dialog.AddReference;
            btnAddSep.Content = AppString.Dialog.AddSeparator;
            btnAddSep.ToolTip = AppString.Tip.AddSeparator;
            btnClose.ToolTip = AppString.General.Close;
            ItemsHost.ItemsSource = items;
            Loaded += async (s, e) => await InitializeAsync();
            PreviewKeyDown += (s, e) =>
            {
                if(e.Key == Key.Escape) Close();
            };
        }

        private void btnClose_Click(object sender, RoutedEventArgs e) => Close();

        private async Task InitializeAsync()
        {
            ShellMenuService.ShellSubMenuMode? resolved = ShellMenuService.GetSubMenuMode(parentPath);
            if(resolved == null)
            {
                //与旧版一致：SubCommands为空且无子键时，由用户选择公有或私有模式
                string[] options = { AppString.Dialog.Private, AppString.Dialog.Public };
                SelectDialog dlg = new SelectDialog(AppString.Message.SelectSubMenuMode, options, options[0]) { Owner = this };
                if(dlg.ShowDialog() != true)
                {
                    Close();
                    return;
                }
                resolved = dlg.SelectedItem == options[1]
                    ? ShellMenuService.ShellSubMenuMode.Public : ShellMenuService.ShellSubMenuMode.Private;
            }
            mode = resolved.Value;
            bool isPublic = mode == ShellMenuService.ShellSubMenuMode.Public;
            btnAddRef.Content = isPublic ? AppString.Dialog.AddReference : AppString.Dialog.AddFromParentMenu;
            btnAddRef.ToolTip = isPublic ? AppString.Tip.AddReference : AppString.Tip.AddFromParentMenu;
            string modeText = isPublic ? AppString.Dialog.Public : AppString.Dialog.Private;
            lblTitle.Text = AppString.Dialog.EditSubItems.Replace("%s", parentTitle) + $" ({modeText})";
            Title = lblTitle.Text;
            await ReloadAsync();
        }

        private async Task ReloadAsync()
        {
            List<ShellMenuService.ShellSubItemEntry> list =
                await Task.Run(() => ShellMenuService.LoadSubItems(parentPath, mode));
            items.Clear();
            for(int i = 0; i < list.Count; i++)
            {
                items.Add(new ShellSubItemVm(list[i], i > 0, i < list.Count - 1));
            }
        }

        private ShellSubItemVm VmOf(object sender) => (sender as FrameworkElement)?.DataContext as ShellSubItemVm;

        private bool CanAddMore()
        {
            if(items.Count(vm => vm.Entry.IsShellItem) < MaxSubItemCount) return true;
            _ = AppDialog.AlertAsync(AppString.Message.CannotAddNewItem);
            return false;
        }

        private async void btnAddNew_Click(object sender, RoutedEventArgs e)
        {
            if(!CanAddMore()) return;
            NewShellItemDialog dlg = new NewShellItemDialog(ShellMenuService.GetSubScenePath(parentPath)) { Owner = this };
            if(dlg.ShowDialog() != true) return;
            try
            {
                await Task.Run(() =>
                {
                    if(mode == ShellMenuService.ShellSubMenuMode.Public)
                    {
                        string keyName = RegistryEx.GetKeyName(ShellMenuService.AddShellItemAt(
                            ShellMenuService.CommandStorePath, dlg.ItemText, dlg.ItemCommand, dlg.IsMulti));
                        List<string> names = ShellMenuService.LoadSubItemOrder(parentPath);
                        names.Add(keyName);
                        ShellMenuService.SaveSubItemOrder(parentPath, names);
                    }
                    else
                    {
                        ShellMenuService.AddShellItemAt(ShellMenuService.GetSubShellPath(parentPath),
                            dlg.ItemText, dlg.ItemCommand, dlg.IsMulti);
                    }
                });
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async void btnAddRef_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if(mode == ShellMenuService.ShellSubMenuMode.Public)
                {
                    if(!CanAddMore()) return;
                    List<string> names = ShellMenuService.LoadSubItemOrder(parentPath);
                    List<ShellMenuEntry> storeItems = ShellMenuService.LoadStoreItems()
                        .Where(entry => !names.Contains(entry.KeyName)).ToList();
                    StoreItemsDialog dlg = new StoreItemsDialog(storeItems) { Owner = this };
                    if(dlg.ShowDialog() != true) return;
                    int quota = MaxSubItemCount - items.Count(vm => vm.Entry.IsShellItem);
                    List<string> added = dlg.SelectedKeyNames.Take(quota).ToList();
                    if(added.Count == 0) return;
                    names.AddRange(added);
                    await Task.Run(() => ShellMenuService.SaveSubItemOrder(parentPath, names));
                }
                else
                {
                    if(!CanAddMore()) return;
                    string parentShellPath = RegistryEx.GetParentPath(parentPath);
                    string parentKeyName = RegistryEx.GetKeyName(parentPath);
                    List<ShellMenuEntry> entries = ShellMenuService.LoadParentShellItems(parentShellPath, parentKeyName);
                    if(entries.Count == 0) return;
                    StoreItemsDialog dlg = new StoreItemsDialog(entries, AppString.Tip.AddFromParentMenu) { Owner = this };
                    if(dlg.ShowDialog() != true) return;
                    string shellPath = ShellMenuService.GetSubShellPath(parentPath);
                    await Task.Run(() => ShellMenuService.CopyShellItems(parentShellPath, shellPath, dlg.SelectedKeyNames));
                }
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async void btnAddSep_Click(object sender, RoutedEventArgs e)
        {
            //与旧版一致：末尾已是分隔符时不再添加
            bool lastIsSeparator = items.Count > 0 && items[items.Count - 1].Entry.IsSeparator;
            if(mode == ShellMenuService.ShellSubMenuMode.Public && lastIsSeparator) return;
            try
            {
                await Task.Run(() =>
                {
                    if(mode == ShellMenuService.ShellSubMenuMode.Public)
                    {
                        List<string> names = ShellMenuService.LoadSubItemOrder(parentPath);
                        names.Add("|");
                        ShellMenuService.SaveSubItemOrder(parentPath, names);
                    }
                    else
                    {
                        if(lastIsSeparator) return;
                        string neighbor = null;
                        for(int i = items.Count - 1; i >= 0; i--)
                        {
                            if(items[i].Entry.IsShellItem) { neighbor = items[i].Entry.RegPath; break; }
                        }
                        ShellMenuService.AddSubItemSeparator(ShellMenuService.GetSubShellPath(parentPath), neighbor);
                    }
                });
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async void MoveUp_Click(object sender, RoutedEventArgs e) => await MoveAsync(VmOf(sender), true);
        private async void MoveDown_Click(object sender, RoutedEventArgs e) => await MoveAsync(VmOf(sender), false);

        private async Task MoveAsync(ShellSubItemVm vm, bool isUp)
        {
            if(vm == null) return;
            int index = items.IndexOf(vm);
            int target = index + (isUp ? -1 : 1);
            if(target < 0 || target >= items.Count) return;
            try
            {
                if(mode == ShellMenuService.ShellSubMenuMode.Public)
                {
                    //items列表与SubCommands顺序一一对应，直接交换名称
                    List<string> names = ShellMenuService.LoadSubItemOrder(parentPath);
                    string temp = names[index];
                    names[index] = names[target];
                    names[target] = temp;
                    await Task.Run(() => ShellMenuService.SaveSubItemOrder(parentPath, names));
                }
                else
                {
                    string path1 = vm.Entry.RegPath;
                    string path2 = items[target].Entry.RegPath;
                    await Task.Run(() => ShellMenuService.MoveShellItems(path1, path2));
                }
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async void Delete_Click(object sender, RoutedEventArgs e) => await DeleteAsync(VmOf(sender));

        private async Task DeleteAsync(ShellSubItemVm vm)
        {
            if(vm == null) return;
            try
            {
                if(mode == ShellMenuService.ShellSubMenuMode.Public)
                {
                    //公有模式仅移除引用，命令仓库中的项目本体保留
                    if(vm.Entry.IsShellItem && !await AppDialog.ConfirmAsync(AppString.Message.ConfirmDeleteReference)) return;
                    List<string> names = ShellMenuService.LoadSubItemOrder(parentPath);
                    names.Remove(vm.Entry.KeyName);
                    await Task.Run(() => ShellMenuService.SaveSubItemOrder(parentPath, names));
                }
                else
                {
                    await Task.Run(() => RegistryEx.DeleteKeyTree(vm.Entry.RegPath));
                }
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private void Row_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if(e.ClickCount != 2) return;
            if(VmOf(sender) is ShellSubItemVm vm && vm.Entry.IsShellItem && vm.Entry.IsMultiItem)
            {
                OpenSubItems(vm);
            }
        }

        private void Row_ContextMenu(object sender, RoutedEventArgs e)
        {
            if(VmOf(sender) is not ShellSubItemVm vm) return;
            ContextMenu menu = new ContextMenu();
            if(vm.Entry.IsShellItem)
            {
                AddMenuItem(menu.Items, AppString.Menu.ChangeText, () => _ = ChangeTextAsync(vm));
                AddMenuItem(menu.Items, AppString.Menu.ChangeIcon, () => _ = ChangeIconAsync(vm));
                if(vm.Entry.Command != null)
                {
                    AddMenuItem(menu.Items, AppString.Menu.ChangeCommand, () => _ = ChangeCommandAsync(vm));
                }
                if(vm.Entry.IsMultiItem)
                {
                    AddMenuItem(menu.Items, AppString.Tip.EditSubItems, () => OpenSubItems(vm));
                }
                menu.Items.Add(new Separator());
            }
            AddMenuItem(menu.Items, AppString.Menu.Delete, () => _ = DeleteAsync(vm));
            menu.PlacementTarget = (FrameworkElement)sender;
            menu.IsOpen = true;
        }

        private static void AddMenuItem(ItemCollection items, string header, Action action)
        {
            MenuItem item = new MenuItem { Header = header };
            item.Click += (s, args) => action();
            items.Add(item);
        }

        private async Task ChangeTextAsync(ShellSubItemVm vm)
        {
            string input = AppDialog.Prompt(AppString.Menu.ChangeText, null, vm.Title);
            if(input == null) return;
            if(string.IsNullOrWhiteSpace(input))
            {
                await AppDialog.AlertAsync(AppString.Message.TextCannotBeEmpty);
                return;
            }
            try
            {
                await Task.Run(() => ShellMenuService.SetShellText(vm.Entry.RegPath, input));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task ChangeIconAsync(ShellSubItemVm vm)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = $"{AppString.Dialog.Program}|*.exe;*.dll;*.ico|{AppString.Dialog.AllFiles}|*.*"
            };
            if(dlg.ShowDialog(this) != true) return;
            string indexInput = AppDialog.Prompt(AppString.Menu.ChangeIcon, AppString.Dialog.IconIndex, "0");
            if(indexInput == null) return;
            if(!int.TryParse(indexInput.Trim(), out int iconIndex)) iconIndex = 0;
            try
            {
                await Task.Run(() => ShellMenuService.SetShellIcon(vm.Entry.RegPath, $"{dlg.FileName},{iconIndex}"));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task ChangeCommandAsync(ShellSubItemVm vm)
        {
            string input = AppDialog.Prompt(AppString.Menu.ChangeCommand, null, vm.Entry.Command);
            if(input == null) return;
            try
            {
                await Task.Run(() => ShellMenuService.SetShellCommand(vm.Entry.RegPath, input));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async void OpenSubItems(ShellSubItemVm vm)
        {
            ShellSubMenuDialog dlg = new ShellSubMenuDialog(vm.Entry.RegPath, vm.Title) { Owner = this };
            dlg.ShowDialog();
            await ReloadAsync();
        }
    }

    /// <summary>子项编辑器中的一行</summary>
    public sealed class ShellSubItemVm
    {
        public ShellSubItemVm(ShellMenuService.ShellSubItemEntry entry, bool canMoveUp, bool canMoveDown)
        {
            Entry = entry;
            Title = entry.Title;
            Icon = entry.Icon;
            CanMoveUp = canMoveUp;
            CanMoveDown = canMoveDown;
            BadgeText = entry.IsMultiItem ? AppString.Dialog.MultiMenu : string.Empty;
        }

        public ShellMenuService.ShellSubItemEntry Entry { get; }
        public string Title { get; }
        public ImageSource Icon { get; }
        public Visibility IconVisibility => Icon == null ? Visibility.Collapsed : Visibility.Visible;
        public string BadgeText { get; }
        public Visibility BadgeVisibility => string.IsNullOrEmpty(BadgeText) ? Visibility.Collapsed : Visibility.Visible;
        public bool CanMoveUp { get; }
        public bool CanMoveDown { get; }
    }
}
