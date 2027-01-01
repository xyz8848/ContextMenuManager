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

namespace ContextMenuManager.UI.Views
{
    /// <summary>IE 浏览器右键菜单扩展项（MenuExt）</summary>
    public partial class IeMenuPage : UserControl, INavPage, ISearchFocusTarget
    {
        private readonly ObservableCollection<IeMenuItemVm> items = new ObservableCollection<IeMenuItemVm>();

        public IeMenuPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.IEMenu;
            btnNew.Content = AppString.Other.NewItem;
            ItemsHost.ItemsSource = items;
        }

        public async Task LoadAsync(CancellationToken token)
        {
            List<IeMenuItemData> list = await Task.Run(IeMenuService.Load, token);
            token.ThrowIfCancellationRequested();
            Apply(list);
        }

        public void FocusItem(string key)
        {
            if(string.IsNullOrEmpty(key)) return;
            IeMenuItemVm vm = items.FirstOrDefault(i => string.Equals(i.RegPath, key, StringComparison.OrdinalIgnoreCase));
            if(vm != null) SearchFocusHelper.FocusItem(ItemsHost, vm);
        }

        private void Apply(List<IeMenuItemData> list)
        {
            items.Clear();
            foreach(IeMenuItemData item in list)
            {
                IeMenuItemVm vm = new IeMenuItemVm(item, OnToggleAsync);
                if(AppConfig.HideDisabledItems && !vm.IsVisible) continue;
                items.Add(vm);
            }
        }

        private async Task ReloadAsync()
        {
            try
            {
                List<IeMenuItemData> list = await Task.Run(IeMenuService.Load);
                Apply(list);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private async Task OnToggleAsync(IeMenuItemVm vm, bool visible)
        {
            try
            {
                string newPath = await Task.Run(() => IeMenuService.SetVisible(vm.RegPath, visible));
                vm.UpdateRegPath(newPath);
                vm.SetVisibleSilently(visible);
            }
            catch(Exception)
            {
                vm.SetVisibleSilently(!visible);
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
        }

        private async void btnNew_Click(object sender, RoutedEventArgs e)
        {
            NewIeItemDialog dlg = new NewIeItemDialog { Owner = Window.GetWindow(this) };
            if(dlg.ShowDialog() != true) return;
            await ReloadAsync();
        }

        private void Row_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not IeMenuItemVm vm) return;
            e.Handled = true;
            ContextMenu menu = new ContextMenu();
            AddAsyncAction(menu.Items, AppString.Menu.ChangeText, () => ChangeTextAsync(vm));
            menu.Items.Add(new Separator());

            MenuItem details = new MenuItem { Header = AppString.Menu.Details };
            AddAction(details.Items, AppString.Menu.WebSearch, () => OpenWebSearch(vm.Title));
            details.Items.Add(new Separator());
            AddAsyncAction(details.Items, AppString.Menu.ChangeCommand, () => ChangeCommandAsync(vm));
            if(!string.IsNullOrEmpty(vm.ItemFilePath) && (File.Exists(vm.ItemFilePath) || Directory.Exists(vm.ItemFilePath)))
            {
                AddAction(details.Items, AppString.Menu.FileProperties, () => ExternalProgram.ShowPropertiesDialog(vm.ItemFilePath));
            }
            if(!string.IsNullOrEmpty(vm.ItemFilePath))
            {
                AddAction(details.Items, AppString.Menu.FileLocation, () => ExternalProgram.JumpExplorer(vm.ItemFilePath, AppConfig.OpenMoreExplorer));
            }
            AddAction(details.Items, AppString.Menu.RegistryLocation,
                () => ExternalProgram.JumpRegEdit(vm.RegPath, null, AppConfig.OpenMoreRegedit));
            if(RegKeyExists(vm.RegPath))
            {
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

        private async Task ChangeTextAsync(IeMenuItemVm vm)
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
            string newPath;
            try
            {
                newPath = await Task.Run(() => IeMenuService.Rename(vm.RegPath, input));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            if(newPath == null)
            {
                await AppDialog.AlertAsync(AppString.Message.HasBeenAdded);
                return;
            }
            await ReloadAsync();
        }

        private async Task ChangeCommandAsync(IeMenuItemVm vm)
        {
            string input = AppDialog.Prompt(AppString.Menu.ChangeCommand, null, vm.Command);
            if(input == null) return;
            try
            {
                await Task.Run(() => IeMenuService.SetCommand(vm.RegPath, input));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task ExportRegistryAsync(IeMenuItemVm vm)
        {
            string date = DateTime.Today.ToString("yyyy-MM-dd");
            string dirPath = Path.Combine(AppConfig.BackupDir, date);
            try { Directory.CreateDirectory(dirPath); } catch { }
            string safeTitle = ObjectPath.RemoveIllegalChars(vm.Title ?? string.Empty);
            if(string.IsNullOrWhiteSpace(safeTitle)) safeTitle = "item";
            SaveFileDialog dlg = new SaveFileDialog
            {
                FileName = $"{safeTitle} - {DateTime.Now:HH.mm.ss}.reg",
                InitialDirectory = dirPath,
                Filter = $"{AppString.Dialog.RegistryFile}|*.reg"
            };
            if(dlg.ShowDialog(Window.GetWindow(this)) != true) return;
            try
            {
                await Task.Run(() => ExternalProgram.ExportRegistry(vm.RegPath, dlg.FileName));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private async Task DeleteAsync(IeMenuItemVm vm)
        {
            string regPath = vm.RegPath;
            bool visible = vm.IsVisible;
            if(AppConfig.AutoBackup)
            {
                if(!await AppDialog.ConfirmAsync(AppString.Message.DeleteButCanRestore)) return;
                if(RegKeyExists(regPath))
                {
                    try
                    {
                        string safeTitle = ObjectPath.RemoveIllegalChars(vm.Title ?? string.Empty);
                        if(string.IsNullOrWhiteSpace(safeTitle)) safeTitle = "item";
                        string filePath = Path.Combine(AppConfig.BackupDir, DateTime.Today.ToString("yyyy-MM-dd"),
                            $"{safeTitle} - {DateTime.Now:HH.mm.ss}.reg");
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
            }
            else
            {
                if(!await AppDialog.ConfirmAsync(AppString.Message.ConfirmDeletePermanently)) return;
            }
            try
            {
                await Task.Run(() => IeMenuService.Delete(regPath, visible));
            }
            catch
            {
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
                return;
            }
            await ReloadAsync();
        }
    }

    public sealed class IeMenuItemVm : INotifyPropertyChanged, IHoverStatusProvider
    {
        private readonly Func<IeMenuItemVm, bool, Task> toggleHandler;
        private bool isVisible;
        private string regPath;

        public IeMenuItemVm(IeMenuItemData data, Func<IeMenuItemVm, bool, Task> toggleHandler)
        {
            Data = data;
            this.toggleHandler = toggleHandler;
            isVisible = data.IsVisible;
            regPath = data.RegPath;
        }

        public IeMenuItemData Data { get; }
        public string Title => Data.Title;
        public string Command => Data.Command;
        public string ItemFilePath => Data.ItemFilePath;
        public ImageSource Icon => Data.Icon;
        public string RegPath => regPath;
        public string HoverStatus => !string.IsNullOrWhiteSpace(ItemFilePath) ? ItemFilePath : RegPath;

        public void UpdateRegPath(string path)
        {
            regPath = path;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RegPath)));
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
}
