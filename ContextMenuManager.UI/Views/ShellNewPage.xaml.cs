using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Dialogs;
using ContextMenuManager.UI.Services;
using Microsoft.Win32;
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
using Drawing = System.Drawing;

namespace ContextMenuManager.UI.Views
{
    /// <summary>“新建”菜单：管理扩展名的 ShellNew 项、锁定与排序</summary>
    public partial class ShellNewPage : UserControl, INavPage, ISearchFocusTarget
    {
        private readonly ObservableCollection<ShellNewItemVm> beforeItems = new ObservableCollection<ShellNewItemVm>();
        private readonly ObservableCollection<ShellNewItemVm> afterItems = new ObservableCollection<ShellNewItemVm>();
        private bool locked;
        private bool suppressLockEvent;
        private bool adding;

        public ShellNewPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.New;
            btnNew.Content = AppString.Other.NewItem;
            LockTitleText.Text = AppString.Other.LockNewMenu;
            LockRow.ToolTip = AppString.Tip.LockNewMenu;
            SeparatorText.Text = AppString.Other.Separator;
            LockIcon.Source = IconHelper.FromImage(AppImage.Lock);
            BeforeHost.ItemsSource = beforeItems;
            AfterHost.ItemsSource = afterItems;
        }

        public async Task LoadAsync(CancellationToken token)
        {
            ShellNewLoadResult result = await Task.Run(ShellNewService.Load, token);
            token.ThrowIfCancellationRequested();
            ApplyResult(result);
        }

        public void FocusItem(string key)
        {
            if(string.IsNullOrEmpty(key)) return;
            ShellNewItemVm vm = beforeItems.Concat(afterItems)
                .FirstOrDefault(i => string.Equals(i.Data.Extension, key, StringComparison.OrdinalIgnoreCase));
            if(vm == null) return;
            SearchFocusHelper.FocusItem(beforeItems.Contains(vm) ? BeforeHost : AfterHost, vm);
        }

        private void ApplyResult(ShellNewLoadResult result)
        {
            locked = result.IsLocked;
            suppressLockEvent = true;
            tglLock.IsChecked = locked;
            suppressLockEvent = false;
            beforeItems.Clear();
            afterItems.Clear();
            foreach(ShellNewItemData data in result.Items)
            {
                ShellNewItemVm vm = new ShellNewItemVm(data, locked, OnItemToggleAsync);
                if(AppConfig.HideDisabledItems && !vm.IsVisible) continue;
                if(data.BeforeSeparator) beforeItems.Add(vm);
                else afterItems.Add(vm);
            }
        }

        private async Task ReloadAsync()
        {
            try
            {
                ShellNewLoadResult result = await Task.Run(ShellNewService.Load);
                ApplyResult(result);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private List<string> CurrentOrder()
        {
            return beforeItems.Concat(afterItems).Select(vm => vm.Data.Extension).ToList();
        }

        // ===== 锁定与排序 =====

        private async void tglLock_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if(suppressLockEvent) return;
            bool value = tglLock.IsChecked == true;
            if(value == locked) return;
            List<string> order = locked ? null : CurrentOrder();
            try
            {
                await Task.Run(() => ShellNewService.SetLocked(value, order));
            }
            catch(Exception)
            {
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
            await ReloadAsync();
        }

        private async void MoveUp_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is ShellNewItemVm vm) await MoveItemAsync(vm, true);
        }

        private async void MoveDown_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is ShellNewItemVm vm) await MoveItemAsync(vm, false);
        }

        private async Task MoveItemAsync(ShellNewItemVm vm, bool isUp)
        {
            ObservableCollection<ShellNewItemVm> list = beforeItems.Contains(vm) ? beforeItems : afterItems;
            int index = list.IndexOf(vm);
            int target = index + (isUp ? -1 : 1);
            if(target < 0 || target >= list.Count) return;
            if(!list[target].Data.CanSort) return;
            list.Move(index, target);
            try
            {
                List<string> order = CurrentOrder();
                await Task.Run(() => ShellNewService.SetLocked(true, order));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                await ReloadAsync();
            }
        }

        // ===== 开关 =====

        private async Task OnItemToggleAsync(ShellNewItemVm vm, bool visible)
        {
            try
            {
                await Task.Run(() => ShellNewService.SetVisible(vm.Data.RegPath, visible));
                vm.SetVisibleSilently(visible);
            }
            catch(Exception)
            {
                vm.SetVisibleSilently(!visible);
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
            await ReloadAsync();
        }

        // ===== 新建 =====

        private async void btnNew_Click(object sender, RoutedEventArgs e)
        {
            if(adding) return;
            SelectExtensionDialog dlg = new SelectExtensionDialog { Owner = Window.GetWindow(this) };
            if(dlg.ShowDialog() != true) return;
            string extension = dlg.Extension;
            if(string.IsNullOrEmpty(extension) || extension == ".") return;

            string openMode = await Task.Run(() => ShellNewService.GetOpenMode(extension));
            if(string.IsNullOrEmpty(openMode))
            {
                if(await AppDialog.ConfirmAsync(AppString.Message.NoOpenModeExtension))
                {
                    ExternalProgram.ShowOpenWithDialog(extension);
                }
                return;
            }

            foreach(ShellNewItemVm vm in beforeItems.Concat(afterItems))
            {
                if(vm.Data.Extension.Equals(extension, StringComparison.OrdinalIgnoreCase))
                {
                    await AppDialog.AlertAsync(AppString.Message.HasBeenAdded);
                    return;
                }
            }

            adding = true;
            try
            {
                byte[] bytes = null;
                await Task.Run(() =>
                {
                    bytes = ShellNewService.GetShellNewData(extension);
                });

                List<string> order = CurrentOrder();
                bool isLocked = locked;
                try
                {
                    await Task.Run(() =>
                    {
                        ShellNewItemData item = ShellNewService.Add(extension, openMode, bytes);
                        if(isLocked)
                        {
                            order.Add(item.Extension);
                            ShellNewService.SetLocked(true, order);
                        }
                    });
                }
                catch(Exception ex)
                {
                    await AppDialog.ShowErrorAsync(ex);
                }
            }
            finally
            {
                adding = false;
            }
            await ReloadAsync();
        }

        // ===== 右键菜单 =====

        private void LockRow_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            ContextMenu menu = new ContextMenu();
            AddAction(menu.Items, AppString.Menu.WebSearch,
                () => OpenWebSearch($"{AppString.Other.LockNewMenu} ShellNew"));
            menu.Items.Add(new Separator());
            AddAction(menu.Items, AppString.Menu.RegistryLocation,
                () => ExternalProgram.JumpRegEdit(ShellNewService.ShellNewPath, ShellNewService.ClassesValueName, AppConfig.OpenMoreRegedit));
            menu.PlacementTarget = (FrameworkElement)sender;
            menu.IsOpen = true;
        }

        private void Item_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not ShellNewItemVm vm) return;
            e.Handled = true;
            ShellNewItemData data = vm.Data;
            ContextMenu menu = new ContextMenu();

            AddAsyncAction(menu.Items, AppString.Menu.ChangeText, () => ChangeTextAsync(vm));
            menu.Items.Add(new Separator());
            AddAsyncAction(menu.Items, AppString.Menu.ChangeIcon, () => ChangeIconAsync(vm));
            menu.Items.Add(new Separator());

            MenuItem otherMenu = new MenuItem { Header = AppString.Menu.OtherAttributes };
            MenuItem beforeItem = new MenuItem
            {
                Header = AppString.Menu.BeforeSeparator,
                IsCheckable = true,
                IsChecked = data.BeforeSeparator,
                IsEnabled = !data.DefaultBeforeSeparator
            };
            beforeItem.Click += async (s, args) => await ToggleBeforeSeparatorAsync(vm);
            otherMenu.Items.Add(beforeItem);
            if(data.CanEditData)
            {
                AddAsyncAction(otherMenu.Items, AppString.Menu.InitialData, () => EditInitialDataAsync(vm));
            }
            menu.Items.Add(otherMenu);
            menu.Items.Add(new Separator());

            MenuItem details = new MenuItem { Header = AppString.Menu.Details };
            AddAction(details.Items, AppString.Menu.WebSearch, () => OpenWebSearch($"{AppString.SideBar.New} {vm.Title}"));
            details.Items.Add(new Separator());
            if(data.CanChangeCommand)
            {
                AddAsyncAction(details.Items, AppString.Menu.ChangeCommand, () => ChangeCommandAsync(vm));
            }
            if(!string.IsNullOrEmpty(data.ItemFilePath))
            {
                if(File.Exists(data.ItemFilePath) || Directory.Exists(data.ItemFilePath))
                {
                    AddAction(details.Items, AppString.Menu.FileProperties,
                        () => ExternalProgram.ShowPropertiesDialog(data.ItemFilePath));
                }
                AddAction(details.Items, AppString.Menu.FileLocation,
                    () => ExternalProgram.JumpExplorer(data.ItemFilePath, AppConfig.OpenMoreExplorer));
            }
            if(RegKeyExists(data.RegPath))
            {
                AddAction(details.Items, AppString.Menu.RegistryLocation,
                    () => ExternalProgram.JumpRegEdit(data.RegPath, null, AppConfig.OpenMoreRegedit));
                AddAsyncAction(details.Items, AppString.Menu.ExportRegistry, () => ExportRegistryAsync(vm));
            }
            menu.Items.Add(details);
            menu.Items.Add(new Separator());
            AddAsyncAction(menu.Items, AppString.Menu.Delete, () => DeleteAsync(vm));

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

        private static bool RegKeyExists(string regPath)
        {
            try
            {
                using(RegistryKey key = RegistryEx.GetRegistryKey(regPath)) return key != null;
            }
            catch
            {
                return false;
            }
        }

        // ===== 菜单操作 =====

        private async Task ChangeTextAsync(ShellNewItemVm vm)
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
                await Task.Run(() => ShellNewService.SetText(vm.Data.RegPath, vm.Data.Extension, input));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task ChangeIconAsync(ShellNewItemVm vm)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = $"{AppString.Dialog.Program}|*.exe;*.dll;*.ico|{AppString.Dialog.AllFiles}|*.*"
            };
            if(dlg.ShowDialog(Window.GetWindow(this)) != true) return;
            string indexInput = AppDialog.Prompt(AppString.Menu.ChangeIcon, AppString.Dialog.IconIndex, "0");
            if(indexInput == null) return;
            if(!int.TryParse(indexInput.Trim(), out int iconIndex)) iconIndex = 0;
            using(Drawing.Icon icon = ResourceIcon.GetIcon(dlg.FileName, iconIndex))
            {
                if(icon == null) return;
            }
            try
            {
                string location = $"{dlg.FileName},{iconIndex}";
                await Task.Run(() => ShellNewService.SetIcon(vm.Data.RegPath, location));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task EditInitialDataAsync(ShellNewItemVm vm)
        {
            if(!await AppDialog.ConfirmAsync(AppString.Message.EditInitialData)) return;
            string value = AppDialog.Prompt(AppString.Menu.InitialData, null, vm.Data.InitialData);
            if(value == null) return;
            try
            {
                await Task.Run(() => ShellNewService.SetInitialData(vm.Data.RegPath, value));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task ChangeCommandAsync(ShellNewItemVm vm)
        {
            string input = AppDialog.Prompt(AppString.Menu.ChangeCommand, null, vm.Data.Command);
            if(input == null) return;
            try
            {
                await Task.Run(() => ShellNewService.SetCommand(vm.Data.RegPath, input));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task ToggleBeforeSeparatorAsync(ShellNewItemVm vm)
        {
            bool value = !vm.Data.BeforeSeparator;
            List<string> order = CurrentOrder();
            order.RemoveAll(e => e.Equals(vm.Data.Extension, StringComparison.OrdinalIgnoreCase));
            int index = beforeItems.Count(v => !ReferenceEquals(v, vm));
            if(index > order.Count) index = order.Count;
            order.Insert(index, vm.Data.Extension);
            bool isLocked = locked;
            try
            {
                await Task.Run(() =>
                {
                    ShellNewService.SetBeforeSeparator(vm.Data.RegPath, value);
                    if(isLocked) ShellNewService.SetLocked(true, order);
                });
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task ExportRegistryAsync(ShellNewItemVm vm)
        {
            string date = DateTime.Today.ToString("yyyy-MM-dd");
            string dirPath = Path.Combine(AppConfig.BackupDir, date);
            try { Directory.CreateDirectory(dirPath); } catch { }
            string safeTitle = ObjectPath.RemoveIllegalChars(vm.Title ?? string.Empty);
            if(string.IsNullOrWhiteSpace(safeTitle)) safeTitle = vm.Data.Extension;
            SaveFileDialog dlg = new SaveFileDialog
            {
                FileName = $"{safeTitle} - {DateTime.Now:HH.mm.ss}.reg",
                InitialDirectory = dirPath,
                Filter = $"{AppString.Dialog.RegistryFile}|*.reg"
            };
            if(dlg.ShowDialog(Window.GetWindow(this)) != true) return;
            try
            {
                string regPath = vm.Data.RegPath;
                await Task.Run(() => ExternalProgram.ExportRegistry(regPath, dlg.FileName));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private async Task DeleteAsync(ShellNewItemVm vm)
        {
            if(AppConfig.AutoBackup)
            {
                if(!await AppDialog.ConfirmAsync(AppString.Message.DeleteButCanRestore)) return;
                try
                {
                    string safeTitle = ObjectPath.RemoveIllegalChars(vm.Title ?? string.Empty);
                    if(string.IsNullOrWhiteSpace(safeTitle)) safeTitle = vm.Data.Extension;
                    string filePath = Path.Combine(AppConfig.BackupDir, DateTime.Today.ToString("yyyy-MM-dd"),
                        $"{safeTitle} - {DateTime.Now:HH.mm.ss}.reg");
                    string regPath = vm.Data.RegPath;
                    await Task.Run(() =>
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                        ExternalProgram.ExportRegistry(regPath, filePath);
                    });
                }
                catch(Exception ex)
                {
                    await AppDialog.ShowErrorAsync(ex);
                    return;
                }
            }
            else
            {
                if(!await AppDialog.ConfirmAsync(AppString.Message.ConfirmDeletePermanently)) return;
            }

            List<string> order = CurrentOrder();
            order.RemoveAll(e => e.Equals(vm.Data.Extension, StringComparison.OrdinalIgnoreCase));
            bool isLocked = locked;
            try
            {
                await Task.Run(() =>
                {
                    ShellNewService.Delete(vm.Data.RegPath);
                    if(isLocked) ShellNewService.SetLocked(true, order);
                });
            }
            catch(Exception)
            {
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
                return;
            }
            await ReloadAsync();
        }
    }

    public sealed class ShellNewItemVm : INotifyPropertyChanged, IHoverStatusProvider
    {
        private readonly Func<ShellNewItemVm, bool, Task> toggleHandler;
        private bool isVisible;
        private readonly bool showMove;

        public ShellNewItemVm(ShellNewItemData data, bool locked, Func<ShellNewItemVm, bool, Task> toggleHandler)
        {
            Data = data;
            this.toggleHandler = toggleHandler;
            isVisible = data.IsVisible;
            showMove = locked && data.CanSort;
        }

        public ShellNewItemData Data { get; }
        public string Title => Data.Title;
        public string RegPath => Data.RegPath;
        public string HoverStatus => !string.IsNullOrWhiteSpace(ItemFilePath) ? ItemFilePath : RegPath;
        public string Detail => Data.Extension;
        public ImageSource Icon => Data.Icon;
        public bool BeforeSeparator => Data.BeforeSeparator;
        public bool DefaultBeforeSeparator => Data.DefaultBeforeSeparator;
        public bool CanEditData => Data.CanEditData;
        public bool CanChangeCommand => Data.CanChangeCommand;
        public string Command => Data.Command;
        public string InitialData => Data.InitialData;
        public string ItemFilePath => Data.ItemFilePath;
        public Visibility MoveVisibility => showMove ? Visibility.Visible : Visibility.Collapsed;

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
