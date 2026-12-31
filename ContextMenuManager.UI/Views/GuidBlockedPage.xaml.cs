using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Dialogs;
using ContextMenuManager.UI.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ContextMenuManager.UI.Views
{
    public partial class GuidBlockedPage : UserControl, INavPage
    {
        private readonly ObservableCollection<GuidBlockedItemViewModel> items = new ObservableCollection<GuidBlockedItemViewModel>();

        public GuidBlockedPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.GuidBlocked;
            btnAdd.Content = AppString.Other.AddGuidBlockedItem;
            ItemsHost.ItemsSource = items;
        }

        public async Task LoadAsync(CancellationToken token)
        {
            List<string> values = await Task.Run(() =>
            {
                List<string> list = new List<string>();
                foreach(string path in GuidBlockedPaths.BlockedPaths)
                {
                    using(RegistryKey key = RegistryEx.GetRegistryKey(path))
                    {
                        if(key == null) continue;
                        foreach(string value in key.GetValueNames())
                        {
                            if(!list.Contains(value, StringComparer.OrdinalIgnoreCase)) list.Add(value);
                        }
                    }
                }
                return list;
            }, token);
            token.ThrowIfCancellationRequested();
            items.Clear();
            foreach(string value in values) items.Add(CreateViewModel(value));
        }

        private static GuidBlockedItemViewModel CreateViewModel(string value)
        {
            bool valid = GuidEx.TryParse(value, out Guid guid);
            string title = valid ? GuidInfo.GetText(guid) : AppString.Message.MalformedGuid;
            if(string.IsNullOrWhiteSpace(title)) title = value;
            string detail = title.Equals(value, StringComparison.OrdinalIgnoreCase) ? "" : value;
            string filePath = valid ? GuidInfo.GetFilePath(guid) : null;
            ImageSource icon = null;
            if(valid)
            {
                using(System.Drawing.Image img = GuidInfo.GetImage(guid))
                {
                    icon = IconHelper.FromImage(img);
                }
            }
            return new GuidBlockedItemViewModel
            {
                Value = value,
                Title = title,
                Detail = detail,
                FilePath = filePath,
                Icon = icon,
                Guid = valid ? guid : Guid.Empty,
                HasGuid = valid
            };
        }

        private async void btnAdd_Click(object sender, RoutedEventArgs e)
        {
            string initial = null;
            try
            {
                if(GuidEx.TryParse(Clipboard.GetText(), out Guid clip)) initial = clip.ToString();
            }
            catch { }
            string input = AppDialog.Prompt(AppString.Dialog.InputGuid, null, initial);
            if(input == null) return;
            if(!GuidEx.TryParse(input, out Guid guid))
            {
                await AppDialog.AlertAsync(AppString.Message.MalformedGuid);
                return;
            }
            string value = guid.ToString("B");
            if(items.Any(i => i.Value.Equals(value, StringComparison.OrdinalIgnoreCase)))
            {
                await AppDialog.AlertAsync(AppString.Message.HasBeenAdded);
                return;
            }
            try
            {
                foreach(string path in GuidBlockedPaths.BlockedPaths) Registry.SetValue(path, value, "");
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            items.Insert(0, CreateViewModel(value));
            ShellRestartService.RequestRestart();
        }

        private void Row_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not GuidBlockedItemViewModel vm) return;
            ContextMenu menu = new ContextMenu();
            AddMenuItem(menu, AppString.Menu.CopyGuid, () => CopyText(vm.Value));
            if(vm.HasGuid)
            {
                AddMenuItem(menu, AppString.Menu.AddGuidDic, async () => await EditGuidDicAsync(vm));
            }
            AddMenuItem(menu, AppString.Menu.RegistryLocation, () => JumpRegistry(vm));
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

        private static void CopyText(string text)
        {
            try { Clipboard.SetText(text); } catch { }
        }

        private static void JumpRegistry(GuidBlockedItemViewModel vm)
        {
            foreach(string path in GuidBlockedPaths.BlockedPaths)
            {
                using(RegistryKey key = RegistryEx.GetRegistryKey(path))
                {
                    if(key == null) continue;
                    if(key.GetValueNames().Contains(vm.Value, StringComparer.OrdinalIgnoreCase))
                    {
                        ExternalProgram.JumpRegEdit(path, vm.Value, AppConfig.OpenMoreRegedit);
                        return;
                    }
                }
            }
            if(vm.HasGuid)
            {
                string clsidPath = GuidInfo.GetClsidPath(vm.Guid);
                if(clsidPath != null) ExternalProgram.JumpRegEdit(clsidPath, null, AppConfig.OpenMoreRegedit);
            }
        }

        private async Task EditGuidDicAsync(GuidBlockedItemViewModel vm)
        {
            AddGuidDicDialog dlg = new AddGuidDicDialog(vm.Guid) { Owner = Window.GetWindow(this) };
            bool ok = dlg.ShowDialog() == true;
            if(!ok)
            {
                if(!dlg.IsDelete) return;
                try
                {
                    await Task.Run(() => GuidDicService.Delete(vm.Guid));
                }
                catch(Exception ex)
                {
                    await AppDialog.ShowErrorAsync(ex);
                    return;
                }
                await LoadAsync(CancellationToken.None);
                return;
            }
            string text = ResourceString.GetDirectString(dlg.ItemText);
            try
            {
                await Task.Run(() => GuidDicService.Save(vm.Guid, text, dlg.IconLocation));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await LoadAsync(CancellationToken.None);
        }

        private async Task DeleteAsync(GuidBlockedItemViewModel vm)
        {
            if(!await AppDialog.ConfirmAsync(AppString.Message.ConfirmDelete)) return;
            try
            {
                foreach(string path in GuidBlockedPaths.BlockedPaths) RegistryEx.DeleteValue(path, vm.Value);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            items.Remove(vm);
            if(vm.HasGuid) ShellRestartService.RequestRestart();
        }
    }

    public sealed class GuidBlockedItemViewModel : IHoverStatusProvider
    {
        public string Value { get; init; }
        public string Title { get; init; }
        public string Detail { get; init; }
        public string FilePath { get; init; }
        public string HoverStatus => FilePath;
        public ImageSource Icon { get; init; }
        public Guid Guid { get; init; }
        public bool HasGuid { get; init; }
    }
}
