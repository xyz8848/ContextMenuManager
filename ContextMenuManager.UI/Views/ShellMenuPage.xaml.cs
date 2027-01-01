using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Dialogs;
using ContextMenuManager.UI.Navigation;
using ContextMenuManager.UI.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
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
    /// <summary>经典右键菜单页面（Shell / ShellEx / UWP 模块 / 拖拽 / 自选路径 / 菜单分析等场景共用）</summary>
    public partial class ShellMenuPage : UserControl, INavPage, ISearchFocusTarget
    {
        private readonly ShellScene scene;
        private readonly ObservableCollection<object> rows = new ObservableCollection<object>();
        private readonly ObservableCollection<SelectorVm> selectors = new ObservableCollection<SelectorVm>();
        private bool canAddExisting;
        private bool canEnhance;
        private string navKey;
        private CancellationTokenSource contextMenuCts;

        /// <summary>本页对应的导航键，供标题旁的刷新按钮重建页面</summary>
        public string NavKey
        {
            get => navKey;
            set
            {
                navKey = value;
                btnRefresh.NavKey = value;
            }
        }

        public ShellMenuPage(string title, ShellScene scene)
        {
            InitializeComponent();
            this.scene = scene;
            TitleText.Text = title;
            btnNew.Content = AppString.Other.NewItem;
            btnAddExisting.Content = AppString.Tip.AddFromPublic;
            btnEnhanceMenu.Content = AppString.SideBar.EnhanceMenu;
            RowsHost.ItemsSource = rows;
            SelectorHost.ItemsSource = selectors;
        }

        public async Task LoadAsync(CancellationToken token)
        {
            await RefreshAsync(token);
        }

        public void FocusItem(string key)
        {
            if(string.IsNullOrEmpty(key)) return;
            object vm = rows.FirstOrDefault(r => r is ShellEntryVm item
                && string.Equals(GlobalSearchService.GetShellFocusKey(item.Entry), key, StringComparison.OrdinalIgnoreCase));
            if(vm != null) SearchFocusHelper.FocusItem(RowsHost, vm);
        }

        private async Task RefreshAsync(CancellationToken token)
        {
            List<ShellMenuEntry> entries = await Task.Run(() =>
            {
                List<ShellMenuEntry> list = ShellMenuService.Load(scene);
                string scenePath = ShellMenuService.GetScenePath(scene);
                canEnhance = !string.IsNullOrEmpty(scenePath)
                    && XmlDicHelper.EnhanceMenuPathDic.ContainsKey(scenePath);
                canAddExisting = scene != ShellScene.DragDrop && !string.IsNullOrEmpty(scenePath)
                    && !ShellMenuService.CommandStorePath.Equals(ShellMenuService.GetShellPath(scenePath),
                        StringComparison.OrdinalIgnoreCase)
                    && ShellMenuService.LoadStoreItems().Count > 0;
                return list;
            }, token);
            token.ThrowIfCancellationRequested();
            ApplyEntries(entries);
            UpdateHeaderAndSelectors();
        }

        private async Task ReloadAsync()
        {
            try
            {
                await RefreshAsync(CancellationToken.None);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private void ApplyEntries(List<ShellMenuEntry> entries)
        {
            contextMenuCts?.Cancel();
            rows.Clear();
            foreach(ShellMenuEntry entry in entries)
            {
                switch(entry.Kind)
                {
                    case ShellEntryKind.GroupHeader:
                        rows.Add(new ShellGroupVm { Title = entry.Title });
                        break;
                    case ShellEntryKind.Jump:
                        rows.Add(new ShellJumpVm(entry, OnJump));
                        break;
                    default:
                        if(AppConfig.HideDisabledItems && !entry.IsVisible) break;
                        rows.Add(new ShellEntryVm(entry, OnToggleAsync));
                        break;
                }
            }
        }

        private void OnJump(ShellMenuEntry entry)
        {
            entry.JumpAction?.Invoke();
            NavigationRequest.Raise(entry.JumpKey);
        }

        // ===== 头部按钮与选择器 =====

        private void UpdateHeaderAndSelectors()
        {
            string scenePath = ShellMenuService.GetScenePath(scene);
            bool canCreate;
            switch(scene)
            {
                case ShellScene.MenuAnalysis: canCreate = false; break;
                case ShellScene.DragDrop: canCreate = true; break;
                default: canCreate = !string.IsNullOrEmpty(scenePath); break;
            }
            btnNew.Visibility = canCreate ? Visibility.Visible : Visibility.Collapsed;
            btnAddExisting.Visibility = canAddExisting ? Visibility.Visible : Visibility.Collapsed;
            btnEnhanceMenu.Visibility = canEnhance ? Visibility.Visible : Visibility.Collapsed;

            selectors.Clear();
            switch(scene)
            {
                case ShellScene.CustomExtension:
                    selectors.Add(new SelectorVm
                    {
                        Symbol = Wpf.Ui.Controls.SymbolRegular.MultiselectLtr24,
                        Text = ShellMenuService.CurrentExtension == null
                            ? AppString.Dialog.SelectExtension
                            : AppString.Other.CurrentExtension.Replace("%s", ShellMenuService.CurrentExtension),
                        ButtonText = AppString.Dialog.Select,
                        Action = SelectCustomExtensionAsync
                    });
                    if(ShellMenuService.CurrentExtension != null)
                    {
                        string extension = ShellMenuService.CurrentExtension;
                        string perceived = ShellMenuService.GetPerceivedType(extension);
                        selectors.Add(new SelectorVm
                        {
                            Icon = GetExtensionIcon(extension),
                            Symbol = Wpf.Ui.Controls.SymbolRegular.Edit24,
                            Text = AppString.Other.SetPerceivedType.Replace("%s", extension)
                                + " " + ShellMenuService.GetPerceivedTypeName(perceived),
                            ButtonText = AppString.Dialog.Select,
                            Action = SelectExtensionPerceivedTypeAsync
                        });
                    }
                    break;
                case ShellScene.PerceivedType:
                    selectors.Add(new SelectorVm
                    {
                        Icon = IconHelper.FromImage(AppImage.File),
                        Text = ShellMenuService.CurrentPerceivedType == null
                            ? AppString.Dialog.SelectPerceivedType
                            : AppString.Other.CurrentPerceivedType.Replace("%s",
                                ShellMenuService.GetPerceivedTypeName(ShellMenuService.CurrentPerceivedType)),
                        ButtonText = AppString.Dialog.Select,
                        Action = SelectPerceivedTypeAsync
                    });
                    break;
                case ShellScene.DirectoryType:
                    selectors.Add(new SelectorVm
                    {
                        Icon = IconHelper.FromImage(AppImage.Directory),
                        Text = ShellMenuService.CurrentDirectoryType == null
                            ? AppString.Dialog.SelectDirectoryType
                            : AppString.Other.CurrentDirectoryType.Replace("%s",
                                ShellMenuService.GetDirectoryTypeName(ShellMenuService.CurrentDirectoryType)),
                        ButtonText = AppString.Dialog.Select,
                        Action = SelectDirectoryTypeAsync
                    });
                    break;
                case ShellScene.CustomRegPath:
                    selectors.Add(new SelectorVm
                    {
                        Symbol = Wpf.Ui.Controls.SymbolRegular.Edit24,
                        Text = string.IsNullOrEmpty(ShellMenuService.CurrentCustomRegPath)
                            ? AppString.Other.SelectRegPath
                            : AppString.Other.CurrentRegPath + "\n" + ShellMenuService.CurrentCustomRegPath,
                        ButtonText = AppString.Dialog.Select,
                        Action = SelectCustomRegPathAsync
                    });
                    break;
                case ShellScene.DragDrop:
                    selectors.Add(new SelectorVm
                    {
                        Symbol = Wpf.Ui.Controls.SymbolRegular.MultiselectLtr24,
                        Text = AppString.Other.SetDefaultDropEffect + " " + ShellMenuService.GetDropEffectName(),
                        ButtonText = AppString.Dialog.Select,
                        Action = SelectDropEffectAsync
                    });
                    break;
                case ShellScene.MenuAnalysis:
                    selectors.Add(new SelectorVm
                    {
                        Symbol = Wpf.Ui.Controls.SymbolRegular.MultiselectLtr24,
                        Text = string.IsNullOrEmpty(ShellMenuService.CurrentFileObjectPath)
                            ? AppString.Tip.DropOrSelectObject
                            : AppString.Other.CurrentFilePath + "\n" + ShellMenuService.CurrentFileObjectPath,
                        ButtonText = AppString.Dialog.Select,
                        Action = SelectAnalysisObjectAsync
                    });
                    break;
            }
        }

        private async void SelectorButton_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is SelectorVm vm && vm.Action != null)
            {
                await vm.Action();
            }
        }

        private static ImageSource GetExtensionIcon(string extension)
        {
            using(Drawing.Icon icon = ResourceIcon.GetExtensionIcon(extension))
            {
                return IconHelper.FromIcon(icon);
            }
        }

        private async Task SelectCustomExtensionAsync()
        {
            string initial = ShellMenuService.CurrentExtension?.TrimStart('.');
            string input = AppDialog.Prompt(AppString.Dialog.SelectExtension, null, initial);
            if(input == null) return;
            string extension = ObjectPath.RemoveIllegalChars(input.Trim());
            int index = extension.LastIndexOf('.');
            extension = index >= 0 ? extension.Substring(index) : "." + extension;
            if(extension.Length <= 1)
            {
                await AppDialog.AlertAsync(AppString.Message.TextCannotBeEmpty);
                return;
            }
            ShellMenuService.CurrentExtension = extension.ToLower();
            await ReloadAsync();
        }

        private async Task SelectExtensionPerceivedTypeAsync()
        {
            string extension = ShellMenuService.CurrentExtension;
            if(string.IsNullOrEmpty(extension)) return;
            string current = ShellMenuService.GetPerceivedTypeName(ShellMenuService.GetPerceivedType(extension));
            string selected = AppDialog.Select(AppString.Dialog.SelectPerceivedType, ShellMenuService.PerceivedTypeNames, current);
            if(selected == null) return;
            int index = Array.IndexOf(ShellMenuService.PerceivedTypeNames, selected);
            if(index < 0) return;
            try
            {
                await Task.Run(() => ShellMenuService.SetExtensionPerceivedType(extension, ShellMenuService.PerceivedTypes[index]));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task SelectPerceivedTypeAsync()
        {
            string current = ShellMenuService.GetPerceivedTypeName(ShellMenuService.CurrentPerceivedType);
            string selected = AppDialog.Select(AppString.Dialog.SelectPerceivedType, ShellMenuService.PerceivedTypeNames, current);
            if(selected == null) return;
            int index = Array.IndexOf(ShellMenuService.PerceivedTypeNames, selected);
            if(index < 0) return;
            ShellMenuService.CurrentPerceivedType = ShellMenuService.PerceivedTypes[index];
            await ReloadAsync();
        }

        private async Task SelectDirectoryTypeAsync()
        {
            string current = ShellMenuService.GetDirectoryTypeName(ShellMenuService.CurrentDirectoryType);
            string selected = AppDialog.Select(AppString.Dialog.SelectDirectoryType, ShellMenuService.DirectoryTypeNames, current);
            if(selected == null) return;
            int index = Array.IndexOf(ShellMenuService.DirectoryTypeNames, selected);
            if(index < 0) return;
            ShellMenuService.CurrentDirectoryType = ShellMenuService.DirectoryTypes[index];
            await ReloadAsync();
        }

        private async Task SelectDropEffectAsync()
        {
            string selected = AppDialog.Select(AppString.Dialog.SelectDropEffect, ShellMenuService.DropEffectNames,
                ShellMenuService.GetDropEffectName());
            if(selected == null) return;
            int index = Array.IndexOf(ShellMenuService.DropEffectNames, selected);
            if(index < 0) return;
            int effect = index == 1 ? 1 : index == 2 ? 2 : index == 3 ? 4 : 0;
            try
            {
                await Task.Run(() => ShellMenuService.SetDropEffect(effect));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task SelectAnalysisObjectAsync()
        {
            string choice = AppDialog.Select(AppString.Dialog.SelectObjectType,
                new[] { AppString.SideBar.File, AppString.SideBar.Directory });
            if(choice == null) return;
            if(choice == AppString.SideBar.File)
            {
                OpenFileDialog dlg = new OpenFileDialog { DereferenceLinks = false };
                if(dlg.ShowDialog(Window.GetWindow(this)) != true) return;
                ShellMenuService.CurrentFileObjectPath = dlg.FileName;
            }
            else
            {
                OpenFolderDialog dlg = new OpenFolderDialog();
                if(dlg.ShowDialog(Window.GetWindow(this)) != true) return;
                ShellMenuService.CurrentFileObjectPath = dlg.FolderName;
            }
            await ReloadAsync();
        }

        private async Task SelectCustomRegPathAsync()
        {
            if(!await AppDialog.ConfirmAsync(AppString.Message.SelectRegPath)) return;
            Window owner = Window.GetWindow(this);
            owner?.Hide();
            try
            {
                await WaitForRegEditExitAsync();
            }
            catch
            {
                // 忽略启动失败，保持原路径不变
            }
            finally
            {
                if(owner != null)
                {
                    owner.Show();
                    owner.Activate();
                }
            }
            string path = ShellMenuService.ReadRegEditLastKey();
            if(string.IsNullOrEmpty(path)) return;
            ShellMenuService.CurrentCustomRegPath = path;
            await ReloadAsync();
        }

        /// <summary>启动 regedit 并等待其退出（异步，不阻塞消息循环）</summary>
        private static Task WaitForRegEditExitAsync()
        {
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
            try
            {
                Process process = Process.Start(new ProcessStartInfo("regedit.exe", "-m") { UseShellExecute = false });
                if(process == null)
                {
                    tcs.TrySetResult(false);
                    return tcs.Task;
                }
                process.EnableRaisingEvents = true;
                process.Exited += (s, e) =>
                {
                    try { process.Dispose(); } catch { }
                    tcs.TrySetResult(true);
                };
                if(process.HasExited) tcs.TrySetResult(true);
            }
            catch(Exception ex)
            {
                tcs.TrySetException(ex);
            }
            return tcs.Task;
        }

        // ===== 新建 =====

        private async void btnAddExisting_Click(object sender, RoutedEventArgs e)
        {
            string scenePath = ShellMenuService.GetScenePath(scene);
            if(string.IsNullOrEmpty(scenePath)) return;
            List<ShellMenuEntry> storeItems = await Task.Run(ShellMenuService.LoadStoreItems);
            if(storeItems.Count == 0) return;
            StoreItemsDialog dlg = new StoreItemsDialog(storeItems) { Owner = Window.GetWindow(this) };
            if(dlg.ShowDialog() != true) return;
            string[] keyNames = dlg.SelectedKeyNames;
            if(keyNames.Length == 0) return;
            try
            {
                await Task.Run(() => ShellMenuService.CopyStoreItems(scenePath, keyNames));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async void btnEnhanceMenu_Click(object sender, RoutedEventArgs e)
        {
            string scenePath = ShellMenuService.GetScenePath(scene);
            if(string.IsNullOrEmpty(scenePath)) return;
            Dialogs.EnhanceMenusDialog dlg = new Dialogs.EnhanceMenusDialog(scenePath) { Owner = Window.GetWindow(this) };
            dlg.ShowDialog();
            await ReloadAsync();
        }

        private async void btnNew_Click(object sender, RoutedEventArgs e)
        {
            if(scene == ShellScene.DragDrop)
            {
                await AddShellExAsync(true);
                return;
            }
            if(scene == ShellScene.CommandStore)
            {
                await AddShellAsync();
                return;
            }
            string choice = AppDialog.Select(AppString.Dialog.SelectNewItemType, new[] { "Shell", "ShellEx" });
            if(choice == null) return;
            if(choice == "Shell") await AddShellAsync();
            else await AddShellExAsync(false);
        }

        private async Task AddShellAsync()
        {
            string scenePath = ShellMenuService.GetScenePath(scene);
            if(string.IsNullOrEmpty(scenePath)) return;
            NewShellItemDialog dlg = new NewShellItemDialog(scenePath) { Owner = Window.GetWindow(this) };
            if(dlg.ShowDialog() != true) return;
            try
            {
                await Task.Run(() => ShellMenuService.AddShellItem(scenePath, dlg.ItemText, dlg.ItemCommand, dlg.IsMulti));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task AddShellExAsync(bool isDragDrop)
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
            string scenePath = ShellMenuService.GetScenePath(scene);
            if(isDragDrop)
            {
                string[] groupPaths =
                {
                    ShellMenuService.MENUPATH_FOLDER, ShellMenuService.MENUPATH_DIRECTORY,
                    ShellMenuService.MENUPATH_DRIVE, ShellMenuService.MENUPATH_ALLOBJECTS
                };
                string[] groupNames =
                {
                    AppString.SideBar.Folder, AppString.SideBar.Directory,
                    AppString.SideBar.Drive, AppString.SideBar.AllObjects
                };
                string selected = AppDialog.Select(AppString.Dialog.SelectGroup, groupNames);
                if(selected == null) return;
                int index = Array.IndexOf(groupNames, selected);
                if(index < 0) return;
                scenePath = groupPaths[index];
            }
            if(string.IsNullOrEmpty(scenePath)) return;
            string shellExPath = ShellMenuService.GetShellExPath(scenePath);
            bool added;
            try
            {
                added = await Task.Run(() => ShellMenuService.AddShellEx(shellExPath, guid, isDragDrop) != null);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            if(!added)
            {
                await AppDialog.AlertAsync(AppString.Message.HasBeenAdded);
                return;
            }
            await ReloadAsync();
        }

        // ===== 启用/禁用开关 =====

        private async Task OnToggleAsync(ShellEntryVm vm, bool visible)
        {
            ShellMenuEntry entry = vm.Entry;
            try
            {
                if(entry.Kind == ShellEntryKind.ShellEx)
                {
                    if(!visible && entry.Guid.Equals(ShellMenuService.LnkOpenGuid) && AppConfig.ProtectOpenItem)
                    {
                        if(!await AppDialog.ConfirmAsync(AppString.Message.PromptIsOpenItem))
                        {
                            vm.SetVisibleSilently(true);
                            return;
                        }
                    }
                    await Task.Run(() => ShellMenuService.SetShellExVisible(entry, visible));
                }
                else if(entry.Kind == ShellEntryKind.Uwp)
                {
                    await Task.Run(() => ShellMenuService.SetUwpVisible(entry.Guid, visible));
                    ShellRestartService.RequestRestart();
                }
                else if(entry.Kind == ShellEntryKind.Rule)
                {
                    await Task.Run(() => ShellMenuService.SetRuleVisible(entry.Rules, visible));
                    if(entry.RestartExplorer) ShellRestartService.RequestRestart();
                }
                else
                {
                    ShellEntryState state = await Task.Run(() => ShellMenuService.GetState(entry));
                    if(!visible && state.IsOpenItem && AppConfig.ProtectOpenItem)
                    {
                        if(!await AppDialog.ConfirmAsync(AppString.Message.PromptIsOpenItem))
                        {
                            vm.SetVisibleSilently(true);
                            return;
                        }
                    }
                    await Task.Run(() => ShellMenuService.SetShellVisible(entry.RegPath, visible, state.IsSubItem, state.ShowAsDisabledIfHidden));
                }
                vm.SetVisibleSilently(visible);
            }
            catch(Exception)
            {
                vm.SetVisibleSilently(!visible);
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
        }

        // ===== 右键菜单 =====

        private async void Row_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not ShellEntryVm vm) return;
            e.Handled = true;
            FrameworkElement target = (FrameworkElement)sender;
            ShellMenuEntry entry = vm.Entry;
            //新的右键请求或页面刷新会取消旧请求，避免迟到的后台查询弹出过期菜单
            contextMenuCts?.Cancel();
            CancellationTokenSource cts = new CancellationTokenSource();
            contextMenuCts = cts;
            try
            {
                ContextMenu menu = new ContextMenu();
                switch(entry.Kind)
                {
                    case ShellEntryKind.Rule:
                        AddAction(menu.Items, AppString.Menu.RegistryLocation, () =>
                        {
                            RegRule rule = entry.Rules[0];
                            ExternalProgram.JumpRegEdit(rule.RegPath, rule.ValueName, AppConfig.OpenMoreRegedit);
                        });
                        break;
                    case ShellEntryKind.Uwp:
                    case ShellEntryKind.ShellEx:
                        //注册表查询放到后台线程，避免弹出菜单时阻塞UI线程
                        var guidData = await Task.Run(() => (
                            Blocked: ShellMenuService.IsGuidBlocked(entry.Guid),
                            ClsidPath: GuidInfo.GetClsidPath(entry.Guid),
                            RegKeyExists: !string.IsNullOrEmpty(entry.RegPath) && RegKeyExists(entry.RegPath)), cts.Token);
                        if(cts.IsCancellationRequested || !ReferenceEquals(contextMenuCts, cts)) return;
                        BuildGuidMenu(menu, entry, guidData.Blocked,
                            entry.RegPath, entry.ItemFilePath, guidData.ClsidPath, guidData.RegKeyExists);
                        break;
                    default:
                        var shellData = await Task.Run(() => (
                            State: ShellMenuService.GetState(entry),
                            RegKeyExists: !string.IsNullOrEmpty(entry.RegPath) && RegKeyExists(entry.RegPath)), cts.Token);
                        if(cts.IsCancellationRequested || !ReferenceEquals(contextMenuCts, cts)) return;
                        BuildShellMenu(menu, vm, shellData.State, shellData.RegKeyExists);
                        break;
                }
                //菜单打开前确认请求未被取消、目标行仍属于当前列表，避免弹出旧行菜单
                if(cts.IsCancellationRequested || !ReferenceEquals(contextMenuCts, cts)) return;
                if(!rows.Contains(vm) || !target.IsLoaded) return;
                if(menu.Items.Count == 0) return;
                menu.PlacementTarget = target;
                menu.IsOpen = true;
            }
            catch(OperationCanceledException) { }
            catch(Exception ex)
            {
                _ = AppDialog.ShowErrorAsync(ex);
            }
            finally
            {
                if(ReferenceEquals(contextMenuCts, cts)) contextMenuCts = null;
                cts.Dispose();
            }
        }

        private void BuildGuidMenu(ContextMenu menu, ShellMenuEntry entry, bool blocked, string regPath,
            string filePath, string clsidPath, bool regKeyExists)
        {
            ItemCollection items = menu.Items;
            MenuItem guidMenu = new MenuItem { Header = AppString.Menu.HandleGuid };
            AddAsyncAction(guidMenu.Items, AppString.Menu.CopyGuid, () => CopyGuidAsync(entry.Guid));
            AddAsyncAction(guidMenu.Items, AppString.Menu.AddGuidDic, () => EditGuidDicAsync(entry.Guid));
            if(XmlDicHelper.DetailedEditGuidDic.ContainsKey(entry.Guid))
            {
                AddAction(guidMenu.Items, AppString.SideBar.DetailedEdit, () => OpenDetailedEdit(entry.Guid));
            }
            guidMenu.Items.Add(new Separator());
            AddCheckItem(guidMenu.Items, AppString.Menu.BlockGuid, blocked, () => ToggleBlockGuidAsync(entry.Guid, blocked));
            if(!string.IsNullOrEmpty(clsidPath))
            {
                AddAction(guidMenu.Items, AppString.Menu.ClsidLocation,
                    () => ExternalProgram.JumpRegEdit(clsidPath, null, AppConfig.OpenMoreRegedit));
            }
            items.Add(guidMenu);
            items.Add(new Separator());
            AddDetailsMenu(items, entry.Title, regPath, filePath, null, null, regKeyExists);
            items.Add(new Separator());
            AddAsyncAction(items, AppString.Menu.Delete, () => DeleteEntryAsync(entry));
        }

        private void BuildShellMenu(ContextMenu menu, ShellEntryVm vm, ShellEntryState state, bool regKeyExists)
        {
            ShellMenuEntry entry = vm.Entry;
            ItemCollection items = menu.Items;

            AddAsyncAction(items, AppString.Menu.ChangeText, () => ChangeShellTextAsync(vm, state));
            if(state.IsMultiItem)
            {
                AddAction(items, AppString.Tip.EditSubItems, () => OpenSubItemsEditorAsync(entry));
            }
            items.Add(new Separator());

            MenuItem iconMenu = new MenuItem { Header = AppString.Menu.ItemIcon };
            AddAsyncAction(iconMenu.Items, state.HasIcon ? AppString.Menu.ChangeIcon : AppString.Menu.AddIcon,
                () => ChangeShellIconAsync(vm));
            if(state.HasIcon)
            {
                AddAsyncAction(iconMenu.Items, AppString.Menu.DeleteIcon, () => DeleteShellIconAsync(vm));
            }
            AddCheckItem(iconMenu.Items, AppString.Menu.ShieldIcon, state.HasShield, async () =>
            {
                try
                {
                    await Task.Run(() => ShellMenuService.SetShellShield(entry.RegPath, !state.HasShield));
                }
                catch(Exception ex)
                {
                    await AppDialog.ShowErrorAsync(ex);
                    return;
                }
                await ReloadAsync();
            });
            items.Add(iconMenu);

            if(!state.IsSubItem)
            {
                MenuItem positionMenu = new MenuItem { Header = AppString.Menu.ItemPosition };
                AddPositionItem(positionMenu.Items, AppString.Menu.SetDefault, state.Position != "top" && state.Position != "bottom", entry, "default");
                AddPositionItem(positionMenu.Items, AppString.Menu.SetTop, state.Position == "top", entry, "top");
                AddPositionItem(positionMenu.Items, AppString.Menu.SetBottom, state.Position == "bottom", entry, "bottom");
                items.Add(positionMenu);
            }

            MenuItem otherMenu = new MenuItem { Header = AppString.Menu.OtherAttributes };
            AddFlagItem(otherMenu.Items, AppString.Menu.OnlyWithShift, "Extended", state.OnlyWithShift, state, entry, !state.IsSubItem);
            AddFlagItem(otherMenu.Items, AppString.Menu.OnlyInExplorer, "OnlyInBrowserWindow", state.OnlyInExplorer, state, entry, !state.IsSubItem);
            AddFlagItem(otherMenu.Items, AppString.Menu.NoWorkingDirectory, "NoWorkingDirectory", state.NoWorkingDirectory, state, entry, true);
            AddFlagItem(otherMenu.Items, AppString.Menu.NeverDefault, "NeverDefault", state.NeverDefault, state, entry, !state.IsSubItem);
            AddFlagItem(otherMenu.Items, AppString.Menu.ShowAsDisabledIfHidden, "ShowAsDisabledIfHidden", state.ShowAsDisabledIfHidden, state, entry, true);
            if(otherMenu.Items.Count > 0) items.Add(otherMenu);

            AddDetailsMenu(items, entry.Title, entry.RegPath, state.ItemFilePath, state, vm, regKeyExists);

            items.Add(new Separator());
            AddAsyncAction(items, AppString.Menu.Delete, () => DeleteEntryAsync(entry));
        }

        private void AddDetailsMenu(ItemCollection parent, string searchText, string regPath, string filePath,
            ShellEntryState state = null, ShellEntryVm vm = null, bool regKeyExists = false)
        {
            MenuItem detailsMenu = new MenuItem { Header = AppString.Menu.Details };
            AddAction(detailsMenu.Items, AppString.Menu.WebSearch, () => OpenWebSearch(searchText));
            detailsMenu.Items.Add(new Separator());
            if(state != null && vm != null)
            {
                if(!state.IsMultiItem && state.Guid.Equals(Guid.Empty))
                {
                    AddAsyncAction(detailsMenu.Items, AppString.Menu.ChangeCommand, () => ChangeShellCommandAsync(vm, state));
                }
            }
            if(!string.IsNullOrEmpty(filePath))
            {
                AddAction(detailsMenu.Items, AppString.Menu.FileProperties, () => ExternalProgram.ShowPropertiesDialog(filePath));
                AddAction(detailsMenu.Items, AppString.Menu.FileLocation, () => ExternalProgram.JumpExplorer(filePath, AppConfig.OpenMoreExplorer));
            }
            if(!string.IsNullOrEmpty(regPath))
            {
                AddAction(detailsMenu.Items, AppString.Menu.RegistryLocation,
                    () => ExternalProgram.JumpRegEdit(regPath, null, AppConfig.OpenMoreRegedit));
                if(regKeyExists)
                {
                    AddAsyncAction(detailsMenu.Items, AppString.Menu.ExportRegistry, () => ExportRegistryAsync(searchText, regPath));
                }
            }
            if(state != null && !string.IsNullOrEmpty(state.ClsidPath))
            {
                AddAction(detailsMenu.Items, AppString.Menu.ClsidLocation,
                    () => ExternalProgram.JumpRegEdit(state.ClsidPath, null, AppConfig.OpenMoreRegedit));
            }
            parent.Add(detailsMenu);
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

        private static void AddCheckItem(ItemCollection items, string header, bool isChecked, Func<Task> action)
        {
            MenuItem item = new MenuItem { Header = header, IsCheckable = true, IsChecked = isChecked };
            item.Click += async (s, e) => await action();
            items.Add(item);
        }

        private void AddPositionItem(ItemCollection items, string header, bool isChecked, ShellMenuEntry entry, string position)
        {
            MenuItem item = new MenuItem { Header = header, IsCheckable = true, IsChecked = isChecked };
            item.Click += async (s, e) =>
            {
                try
                {
                    await Task.Run(() => ShellMenuService.SetShellPosition(entry.RegPath, position));
                }
                catch(Exception ex)
                {
                    await AppDialog.ShowErrorAsync(ex);
                    return;
                }
                await ReloadAsync();
            };
            items.Add(item);
        }

        private void AddFlagItem(ItemCollection items, string header, string valueName, bool isChecked,
            ShellEntryState state, ShellMenuEntry entry, bool visible)
        {
            if(!visible) return;
            MenuItem item = new MenuItem { Header = header, IsCheckable = true, IsChecked = isChecked };
            item.Click += async (s, e) =>
            {
                if(!await ConfirmProtectOpenAsync(state)) return;
                bool newValue = !isChecked;
                try
                {
                    await Task.Run(() =>
                    {
                        ShellMenuService.SetShellFlag(entry.RegPath, valueName, newValue);
                        if(valueName == "ShowAsDisabledIfHidden" && newValue && entry.IsVisible)
                        {
                            ShellMenuService.SetShellVisible(entry.RegPath, false, state.IsSubItem, true);
                        }
                    });
                }
                catch(Exception ex)
                {
                    await AppDialog.ShowErrorAsync(ex);
                    return;
                }
                await ReloadAsync();
            };
            items.Add(item);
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

        private static async Task<bool> ConfirmProtectOpenAsync(ShellEntryState state)
        {
            if(!state.IsOpenItem || !AppConfig.ProtectOpenItem) return true;
            return await AppDialog.ConfirmAsync(AppString.Message.PromptIsOpenItem);
        }

        private static void OpenWebSearch(string text)
        {
            ExternalProgram.OpenSearchUrl(AppConfig.EngineUrl, text);
        }

        // ===== 右键菜单操作 =====

        private async Task ChangeShellTextAsync(ShellEntryVm vm, ShellEntryState state)
        {
            string input = AppDialog.Prompt(AppString.Menu.ChangeText, null, vm.Title);
            if(input == null) return;
            string display = ResourceString.GetDirectString(input);
            if(string.IsNullOrWhiteSpace(display))
            {
                await AppDialog.AlertAsync(AppString.Message.TextCannotBeEmpty);
                return;
            }
            if(display.Length >= 80)
            {
                await AppDialog.AlertAsync(AppString.Message.TextLengthCannotExceed80);
                return;
            }
            if(!await ConfirmProtectOpenAsync(state)) return;
            try
            {
                await Task.Run(() => Registry.SetValue(vm.Entry.RegPath, "MUIVerb", input));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async void OpenSubItemsEditorAsync(ShellMenuEntry entry)
        {
            Dialogs.ShellSubMenuDialog dlg = new Dialogs.ShellSubMenuDialog(entry.RegPath, entry.Title)
            {
                Owner = Window.GetWindow(this)
            };
            dlg.ShowDialog();
            await ReloadAsync();
        }

        private void DetailedEditButton_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is ShellEntryVm vm && vm.HasDetailedEdit)
            {
                OpenDetailedEdit(vm.Entry.Guid);
            }
        }

        private void SubItemsButton_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is ShellEntryVm vm
                && vm.Entry.Kind == ShellEntryKind.Shell && vm.Entry.IsMultiItem)
            {
                OpenSubItemsEditorAsync(vm.Entry);
            }
        }

        private async Task ChangeShellIconAsync(ShellEntryVm vm)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = $"{AppString.Dialog.Program}|*.exe;*.dll;*.ico|{AppString.Dialog.AllFiles}|*.*"
            };
            if(dlg.ShowDialog(Window.GetWindow(this)) != true) return;
            string indexInput = AppDialog.Prompt(AppString.Menu.ChangeIcon, AppString.Dialog.IconIndex, "0");
            if(indexInput == null) return;
            if(!int.TryParse(indexInput.Trim(), out int iconIndex)) iconIndex = 0;
            try
            {
                string location = $"{dlg.FileName},{iconIndex}";
                await Task.Run(() => ShellMenuService.SetShellIcon(vm.Entry.RegPath, location));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task DeleteShellIconAsync(ShellEntryVm vm)
        {
            try
            {
                await Task.Run(() =>
                {
                    ShellMenuService.SetShellIcon(vm.Entry.RegPath, null);
                    ShellMenuService.SetShellShield(vm.Entry.RegPath, false);
                });
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task ChangeShellCommandAsync(ShellEntryVm vm, ShellEntryState state)
        {
            string input = AppDialog.Prompt(AppString.Menu.ChangeCommand, null, state.Command);
            if(input == null) return;
            if(!await ConfirmProtectOpenAsync(state)) return;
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

        private static async Task CopyGuidAsync(Guid guid)
        {
            string text = guid.ToString("B");
            try { Clipboard.SetText(text); } catch { }
            await AppDialog.AlertAsync($"{AppString.Message.CopiedToClipboard}\n{text}");
        }

        private void OpenDetailedEdit(Guid guid)
        {
            Dialogs.DetailedEditDialog dlg = new Dialogs.DetailedEditDialog(guid) { Owner = Window.GetWindow(this) };
            dlg.ShowDialog();
        }

        private async Task EditGuidDicAsync(Guid guid)
        {
            AddGuidDicDialog dlg = new AddGuidDicDialog(guid) { Owner = Window.GetWindow(this) };
            bool ok = dlg.ShowDialog() == true;
            if(!ok)
            {
                if(!dlg.IsDelete) return;
                try
                {
                    await Task.Run(() => GuidDicService.Delete(guid));
                }
                catch(Exception ex)
                {
                    await AppDialog.ShowErrorAsync(ex);
                    return;
                }
                await ReloadAsync();
                return;
            }
            string text = ResourceString.GetDirectString(dlg.ItemText);
            try
            {
                await Task.Run(() => GuidDicService.Save(guid, text, dlg.IconLocation));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            await ReloadAsync();
        }

        private async Task ToggleBlockGuidAsync(Guid guid, bool currentlyBlocked)
        {
            bool block = !currentlyBlocked;
            if(block && guid.Equals(ShellMenuService.LnkOpenGuid) && AppConfig.ProtectOpenItem)
            {
                if(!await AppDialog.ConfirmAsync(AppString.Message.PromptIsOpenItem)) return;
            }
            try
            {
                await Task.Run(() =>
                {
                    foreach(string path in GuidBlockedPaths.BlockedPaths)
                    {
                        if(block) Registry.SetValue(path, guid.ToString("B"), string.Empty);
                        else RegistryEx.DeleteValue(path, guid.ToString("B"));
                    }
                });
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
                return;
            }
            ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        private async Task ExportRegistryAsync(string title, string regPath)
        {
            string date = DateTime.Today.ToString("yyyy-MM-dd");
            string dirPath = Path.Combine(AppConfig.BackupDir, date);
            try { Directory.CreateDirectory(dirPath); } catch { }
            string safeTitle = ObjectPath.RemoveIllegalChars(title ?? string.Empty);
            if(string.IsNullOrWhiteSpace(safeTitle)) safeTitle = "item";
            string time = DateTime.Now.ToString("HH.mm.ss");
            SaveFileDialog dlg = new SaveFileDialog
            {
                FileName = $"{safeTitle} - {time}.reg",
                InitialDirectory = dirPath,
                Filter = $"{AppString.Dialog.RegistryFile}|*.reg"
            };
            if(dlg.ShowDialog(Window.GetWindow(this)) != true) return;
            try
            {
                await Task.Run(() => ExternalProgram.ExportRegistry(regPath, dlg.FileName));
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private async Task DeleteEntryAsync(ShellMenuEntry entry)
        {
            if(entry.IsStoreItem)
            {
                if(!await AppDialog.ConfirmAsync(AppString.Message.ConfirmDeleteReferenced)) return;
            }
            if(entry.Kind == ShellEntryKind.Uwp)
            {
                if(!await AppDialog.ConfirmAsync(AppString.Message.ConfirmHideUwp)) return;
            }
            else if(entry.Kind == ShellEntryKind.Shell || entry.Kind == ShellEntryKind.ShellEx)
            {
                if(AppConfig.AutoBackup)
                {
                    if(!await AppDialog.ConfirmAsync(AppString.Message.DeleteButCanRestore)) return;
                    if(!string.IsNullOrEmpty(entry.RegPath) && await Task.Run(() => RegKeyExists(entry.RegPath)))
                    {
                        try
                        {
                            string safeTitle = ObjectPath.RemoveIllegalChars(entry.Title ?? string.Empty);
                            if(string.IsNullOrWhiteSpace(safeTitle)) safeTitle = "item";
                            string filePath = Path.Combine(AppConfig.BackupDir, DateTime.Today.ToString("yyyy-MM-dd"),
                                $"{safeTitle} - {DateTime.Now:HH.mm.ss}.reg");
                            await Task.Run(() =>
                            {
                                Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                                ExternalProgram.ExportRegistry(entry.RegPath, filePath);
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
            }
            try
            {
                await Task.Run(() => ShellMenuService.DeleteEntry(entry));
            }
            catch
            {
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
                return;
            }
            if(entry.Kind == ShellEntryKind.Uwp) ShellRestartService.RequestRestart();
            await ReloadAsync();
        }

        // ===== 跳转行 =====

        private void JumpRow_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is ShellJumpVm vm) vm.Invoke();
        }
    }

    public sealed class SelectorVm
    {
        public ImageSource Icon { get; init; }
        /// <summary>内置符号图标（Wpf.Ui）：仅在 Icon 为空时显示的替代图标</summary>
        public Wpf.Ui.Controls.SymbolRegular? Symbol { get; init; }
        public bool HasSymbol => Symbol != null;
        public string Text { get; init; }
        public string ButtonText { get; init; }
        public Func<Task> Action { get; init; }
    }

    public sealed class ShellGroupVm
    {
        public string Title { get; init; }
    }

    public sealed class ShellJumpVm
    {
        private readonly Action<ShellMenuEntry> click;

        public ShellJumpVm(ShellMenuEntry entry, Action<ShellMenuEntry> click)
        {
            Entry = entry;
            Title = entry.Title;
            Icon = entry.Icon;
            this.click = click;
        }

        public ShellMenuEntry Entry { get; }
        public string Title { get; }
        public ImageSource Icon { get; }
        public void Invoke() => click?.Invoke(Entry);
    }

    public sealed class ShellEntryVm : INotifyPropertyChanged, IHoverStatusProvider
    {
        private readonly Func<ShellEntryVm, bool, Task> toggleHandler;
        private bool isVisible;

        public ShellEntryVm(ShellMenuEntry entry, Func<ShellEntryVm, bool, Task> toggleHandler)
        {
            Entry = entry;
            this.toggleHandler = toggleHandler;
            isVisible = entry.IsVisible;
            Title = entry.Title;
            Detail = entry.Detail ?? string.Empty;
            ToolTip = entry.ToolTip;
            Icon = entry.Icon;
            bool multi = entry.IsMultiItem && entry.Kind == ShellEntryKind.Shell;
            BadgeText = multi ? AppString.Dialog.MultiMenu : string.Empty;
            BadgeVisibility = multi ? Visibility.Visible : Visibility.Collapsed;
            ToggleVisibility = entry.Kind == ShellEntryKind.Shell || entry.Kind == ShellEntryKind.ShellEx
                || entry.Kind == ShellEntryKind.Uwp || entry.Kind == ShellEntryKind.Rule
                ? Visibility.Visible : Visibility.Collapsed;
        }

        public ShellMenuEntry Entry { get; }
        public string Title { get; }
        public string Detail { get; }
        public string ToolTip { get; }
        public string HoverStatus => !string.IsNullOrWhiteSpace(Entry.ItemFilePath) ? Entry.ItemFilePath
            : (!string.IsNullOrWhiteSpace(Entry.RegPath) ? Entry.RegPath : ToolTip);
        public ImageSource Icon { get; }
        public string BadgeText { get; }
        public Visibility BadgeVisibility { get; }
        public Visibility ToggleVisibility { get; }
        public bool HasSubItems => Entry.Kind == ShellEntryKind.Shell && Entry.IsMultiItem;
        public Visibility SubItemsVisibility => HasSubItems ? Visibility.Visible : Visibility.Collapsed;
        public string SubItemsToolTip => AppString.Tip.EditSubItems;
        public bool HasDetailedEdit => (Entry.Kind == ShellEntryKind.ShellEx || Entry.Kind == ShellEntryKind.Uwp)
            && XmlDicHelper.DetailedEditGuidDic.ContainsKey(Entry.Guid);
        public Visibility DetailedEditVisibility => HasDetailedEdit ? Visibility.Visible : Visibility.Collapsed;
        public string DetailedEditToolTip => AppString.SideBar.DetailedEdit;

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

    public sealed class ShellRowTemplateSelector : DataTemplateSelector
    {
        public DataTemplate EntryTemplate { get; set; }
        public DataTemplate GroupTemplate { get; set; }
        public DataTemplate JumpTemplate { get; set; }

        public override DataTemplate SelectTemplate(object item, DependencyObject container)
        {
            if(item is ShellGroupVm) return GroupTemplate;
            if(item is ShellJumpVm) return JumpTemplate;
            return EntryTemplate;
        }
    }
}
