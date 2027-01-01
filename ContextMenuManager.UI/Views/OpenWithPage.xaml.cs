using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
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
    public partial class OpenWithPage : UserControl, INavPage
    {
        private readonly ObservableCollection<OpenWithItemViewModel> items = new ObservableCollection<OpenWithItemViewModel>();

        public OpenWithPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.OpenWith;
            btnAdd.Content = AppString.Other.NewItem;
            ItemsHost.ItemsSource = items;
        }

        public async Task LoadAsync(CancellationToken token)
        {
            List<OpenWithItemViewModel> list = await Task.Run(() => LoadItems(token), token);
            token.ThrowIfCancellationRequested();
            items.Clear();
            foreach(OpenWithItemViewModel vm in list)
            {
                if(AppConfig.HideDisabledItems && !vm.IsVisible) continue;
                items.Add(vm);
            }
        }

        private static List<OpenWithItemViewModel> LoadItems(CancellationToken token)
        {
            List<OpenWithItemViewModel> list = new List<OpenWithItemViewModel>();
            using(RegistryKey root = Registry.ClassesRoot)
            using(RegistryKey appKey = root.OpenSubKey("Applications"))
            {
                if(appKey == null) return list;
                foreach(string appName in appKey.GetSubKeyNames())
                {
                    token.ThrowIfCancellationRequested();
                    if(!appName.Contains('.')) continue;
                    using(RegistryKey shellKey = appKey.OpenSubKey($@"{appName}\shell"))
                    {
                        if(shellKey == null) continue;
                        List<string> names = shellKey.GetSubKeyNames().ToList();
                        //优先尝试 open，但不重复插入已有的 open 项
                        int openIndex = names.FindIndex(name => name.Equals("open", StringComparison.OrdinalIgnoreCase));
                        if(openIndex > 0)
                        {
                            string openName = names[openIndex];
                            names.RemoveAt(openIndex);
                            names.Insert(0, openName);
                        }
                        string keyName = names.Find(name =>
                        {
                            using(RegistryKey cmdKey = shellKey.OpenSubKey(name))
                            {
                                return cmdKey != null && cmdKey.GetValue("NeverDefault") == null;
                            }
                        });
                        if(keyName == null) continue;
                        using(RegistryKey commandKey = shellKey.OpenSubKey($@"{keyName}\command"))
                        {
                            if(commandKey == null) continue;
                            string command = commandKey.GetValue("")?.ToString();
                            if(ObjectPath.ExtractFilePath(command) == null) continue;
                            list.Add(CreateViewModel(commandKey.Name));
                        }
                    }
                }
            }
            return list;
        }

        private static OpenWithItemViewModel CreateViewModel(string regPath)
        {
            string shellPath = RegistryEx.GetParentPath(regPath);
            string appPath = RegistryEx.GetParentPath(RegistryEx.GetParentPath(shellPath));
            string filePath = ObjectPath.ExtractFilePath(Registry.GetValue(regPath, "", null)?.ToString());
            bool nameEquals = !string.IsNullOrEmpty(filePath)
                && RegistryEx.GetKeyName(appPath).Equals(Path.GetFileName(filePath), StringComparison.OrdinalIgnoreCase);

            string title = null;
            if(nameEquals) title = ResourceString.GetDirectString(Registry.GetValue(appPath, "FriendlyAppName", null)?.ToString());
            if(string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(filePath))
            {
                try { title = FileVersionInfo.GetVersionInfo(filePath).FileDescription; } catch { }
            }
            if(string.IsNullOrEmpty(title)) title = string.IsNullOrEmpty(filePath) ? RegistryEx.GetKeyName(appPath) : Path.GetFileName(filePath);

            ImageSource icon = null;
            if(!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
            {
                try
                {
                    using(Icon icon2 = Icon.ExtractAssociatedIcon(filePath)) icon = IconHelper.FromIcon(icon2);
                }
                catch { }
            }

            OpenWithItemViewModel vm = new OpenWithItemViewModel
            {
                RegPath = regPath,
                AppPath = appPath,
                FilePath = filePath,
                NameEquals = nameEquals,
                Title = title,
                Icon = icon,
                ToggleHandler = OnToggleAsync
            };
            vm.SetVisibleSilently(Registry.GetValue(appPath, "NoOpenWith", null) == null);
            return vm;
        }

        private static async Task OnToggleAsync(OpenWithItemViewModel vm, bool visible)
        {
            try
            {
                if(visible) RegistryEx.DeleteValue(vm.AppPath, "NoOpenWith");
                else Registry.SetValue(vm.AppPath, "NoOpenWith", "");
                vm.SetVisibleSilently(visible);
            }
            catch(Exception ex)
            {
                vm.SetVisibleSilently(!visible);
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private void Row_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not OpenWithItemViewModel vm) return;
            ContextMenu menu = new ContextMenu();
            if(vm.NameEquals)
            {
                MenuItem changeText = new MenuItem { Header = AppString.Menu.ChangeText };
                changeText.Click += async (s, a) => await ChangeTextAsync(vm);
                menu.Items.Add(changeText);
                menu.Items.Add(new Separator());
            }
            AddMenuItem(menu, AppString.Menu.RegistryLocation, () => ExternalProgram.JumpRegEdit(vm.RegPath, null, AppConfig.OpenMoreRegedit));
            if(!string.IsNullOrEmpty(vm.FilePath))
            {
                AddMenuItem(menu, AppString.Menu.FileLocation, () => ExternalProgram.JumpExplorer(vm.FilePath, AppConfig.OpenMoreExplorer));
                AddMenuItem(menu, AppString.Menu.FileProperties, () => ExternalProgram.ShowPropertiesDialog(vm.FilePath));
            }
            menu.Items.Add(new Separator());
            AddMenuItem(menu, AppString.Menu.Delete, async () => await DeleteAsync(vm));
            menu.PlacementTarget = (UIElement)sender;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private static void AddMenuItem(ContextMenu menu, string header, Action action)
        {
            MenuItem item = new MenuItem { Header = header };
            item.Click += (s, e) => action();
            menu.Items.Add(item);
        }

        private async Task ChangeTextAsync(OpenWithItemViewModel vm)
        {
            string value = AppDialog.Prompt(AppString.Menu.ChangeText, null, vm.Title);
            if(value == null) return;
            try
            {
                Registry.SetValue(vm.AppPath, "FriendlyAppName", value);
                vm.Title = ResourceString.GetDirectString(value);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private async Task DeleteAsync(OpenWithItemViewModel vm)
        {
            if(!await AppDialog.ConfirmAsync(AppString.Message.ConfirmDelete)) return;
            try
            {
                //连同所在动词项（...\shell\{keyName}）一起删除，避免只删 command 后留下空动词键
                string shellPath = RegistryEx.GetParentPath(RegistryEx.GetParentPath(vm.RegPath));
                RegistryEx.DeleteKeyTree(RegistryEx.GetParentPath(vm.RegPath));
                using(RegistryKey key = RegistryEx.GetRegistryKey(shellPath))
                {
                    if(key != null && key.GetSubKeyNames().Length == 0) RegistryEx.DeleteKeyTree(vm.AppPath);
                }
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            items.Remove(vm);
        }

        private async void btnAdd_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = $"{AppString.Dialog.Program}|*.exe"
            };
            if(dlg.ShowDialog() != true) return;
            string exePath = dlg.FileName;
            string fileName = Path.GetFileName(exePath);
            string appRegPath = $@"{RegistryEx.CLASSES_ROOT}\Applications\{fileName}";
            string commandPath = $@"{appRegPath}\shell\open\command";

            string name = null;
            try { name = FileVersionInfo.GetVersionInfo(exePath).FileDescription; } catch { }
            if(string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(exePath);
            name = AppDialog.Prompt(AppString.Dialog.ItemText, null, name);
            if(string.IsNullOrEmpty(name)) return;

            try
            {
                using(RegistryKey key = RegistryEx.GetRegistryKey(commandPath))
                {
                    string existingPath = ObjectPath.ExtractFilePath(key?.GetValue("")?.ToString());
                    if(exePath.Equals(existingPath, StringComparison.OrdinalIgnoreCase))
                    {
                        await AppDialog.AlertAsync(AppString.Message.HasBeenAdded);
                        return;
                    }
                    string existingName = Path.GetFileName(existingPath);
                    if(fileName.Equals(existingName, StringComparison.OrdinalIgnoreCase))
                    {
                        await AppDialog.AlertAsync(AppString.Message.UnsupportedFilename);
                        return;
                    }
                }
                using(RegistryKey key = RegistryEx.GetRegistryKey(appRegPath, true, true)) key.SetValue("FriendlyAppName", name);
                using(RegistryKey cmdKey = RegistryEx.GetRegistryKey(commandPath, true, true)) cmdKey.SetValue("", $"\"{exePath}\" \"%1\"");
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            items.Add(CreateViewModel(commandPath));
        }
    }

    public sealed class OpenWithItemViewModel : INotifyPropertyChanged, IHoverStatusProvider
    {
        private bool isVisible;
        private string title;

        public string RegPath { get; init; }
        public string AppPath { get; init; }
        public string FilePath { get; init; }
        public string HoverStatus => !string.IsNullOrWhiteSpace(FilePath) ? FilePath : RegPath;
        public bool NameEquals { get; init; }
        public ImageSource Icon { get; init; }
        public Func<OpenWithItemViewModel, bool, Task> ToggleHandler { get; init; }

        public string Title
        {
            get => title;
            set
            {
                if(title == value) return;
                title = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
            }
        }

        public bool IsVisible
        {
            get => isVisible;
            set
            {
                if(isVisible == value) return;
                if(ToggleHandler != null) _ = ToggleHandler(this, value);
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
