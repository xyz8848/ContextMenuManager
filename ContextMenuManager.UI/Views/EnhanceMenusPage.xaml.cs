using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ContextMenuManager.UI.Views
{
    /// <summary>“增强菜单”页面：按字典列出常用右键菜单增强项并一键启停；也作为经典菜单页“增强菜单”按钮的弹窗内容</summary>
    public partial class EnhanceMenusPage : UserControl, INavPage
    {
        private readonly ObservableCollection<object> rows = new ObservableCollection<object>();
        private string filterScenePath;
        private bool useUserDic;
        private bool initialized;
        private bool loading;
        private bool suppressDictChange;

        public EnhanceMenusPage() : this(null, true)
        {
        }

        public EnhanceMenusPage(string filterScenePath, bool embedded = false)
        {
            InitializeComponent();
            this.filterScenePath = filterScenePath;
            if(!embedded)
            {
                TitleText.Text = AppString.SideBar.EnhanceMenu;
                TitleText.Visibility = Visibility.Visible;
                DictBar.Visibility = Visibility.Visible;
                btnRefresh.Visibility = Visibility.Visible;
                lblDict.Text = AppString.Other.SwitchDictionaries;
                suppressDictChange = true;
                cmbDict.Items.Add(AppString.Other.WebDictionaries);
                cmbDict.Items.Add(AppString.Other.UserDictionaries);
                cmbDict.SelectedIndex = 0;
                suppressDictChange = false;
            }
            else
            {
                TitleText.Visibility = Visibility.Collapsed;
                DictBar.Visibility = Visibility.Collapsed;
                Margin = new Thickness(16, 12, 16, 0);
            }
            btnClose.ToolTip = AppString.General.Close;
            RowsHost.ItemsSource = rows;
            if(filterScenePath != null && XmlDicHelper.EnhanceMenuPathDic.TryGetValue(filterScenePath, out bool isUser))
            {
                useUserDic = isUser;
            }
            Loaded += async (s, e) => await EnsureLoadedAsync(CancellationToken.None);
        }

        /// <summary>弹窗模式下右上角关闭按钮被点击</summary>
        public event Action CloseRequested;

        /// <summary>是否显示右上角关闭按钮（弹窗模式下为 true）</summary>
        public bool ShowCloseButton
        {
            get => btnClose.Visibility == Visibility.Visible;
            set => btnClose.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>弹窗使用：设置只显示指定场景的分组</summary>
        public void SetFilter(string scenePath)
        {
            filterScenePath = scenePath;
            if(scenePath != null && XmlDicHelper.EnhanceMenuPathDic.TryGetValue(scenePath, out bool isUser))
            {
                useUserDic = isUser;
            }
        }

        public async Task LoadAsync(CancellationToken token)
        {
            await LoadRowsAsync(token);
        }

        private async Task EnsureLoadedAsync(CancellationToken token)
        {
            if(initialized) return;
            initialized = true;
            try
            {
                await LoadRowsAsync(token);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private async Task LoadRowsAsync(CancellationToken token)
        {
            if(loading) return;
            loading = true;
            try
            {
                bool userDic = useUserDic;
                string filter = filterScenePath;
                List<EnhanceMenuGroup> groups = await Task.Run(() => EnhanceMenusService.Load(userDic, filter), token);
                token.ThrowIfCancellationRequested();
                rows.Clear();
                foreach(EnhanceMenuGroup group in groups)
                {
                    rows.Add(new EnhanceGroupVm
                    {
                        Title = group.Title,
                        Icon = group.Icon,
                        RegPath = group.RegPath,
                        EntryCount = group.Items.Count
                    });
                    foreach(EnhanceMenuEntry entry in group.Items)
                    {
                        if(AppConfig.HideDisabledItems && !entry.IsVisible) continue;
                        rows.Add(new EnhanceRowVm(entry, OnToggleAsync));
                    }
                }
            }
            finally
            {
                loading = false;
            }
        }

        private void btnClose_Click(object sender, RoutedEventArgs e)
        {
            CloseRequested?.Invoke();
        }

        private async void cmbDict_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if(suppressDictChange || cmbDict.SelectedIndex < 0) return;
            useUserDic = cmbDict.SelectedIndex == 1;
            if(!initialized) return;
            try
            {
                await LoadRowsAsync(CancellationToken.None);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private async Task OnToggleAsync(EnhanceRowVm vm, bool visible)
        {
            try
            {
                EnhanceMenuEntry entry = vm.Entry;
                await Task.Run(() => EnhanceMenusService.SetVisible(entry, visible));
                vm.SetVisibleSilently(visible);
            }
            catch(Exception)
            {
                vm.SetVisibleSilently(!visible);
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
        }

        private void Row_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not EnhanceRowVm vm) return;
            e.Handled = true;
            EnhanceMenuEntry entry = vm.Entry;
            string regPath = entry.Kind == EnhanceMenuKind.Shell ? entry.RegPath : entry.ShellExPath;
            ContextMenu menu = new ContextMenu();
            if(!string.IsNullOrEmpty(regPath))
            {
                MenuItem item = new MenuItem { Header = AppString.Menu.RegistryLocation };
                item.Click += (s, args) => ExternalProgram.JumpRegEdit(regPath, null, AppConfig.OpenMoreRegedit);
                menu.Items.Add(item);
            }
            if(menu.Items.Count == 0) return;
            menu.PlacementTarget = (FrameworkElement)sender;
            menu.IsOpen = true;
        }
    }

    public sealed class EnhanceGroupVm
    {
        public string Title { get; init; }
        public ImageSource Icon { get; init; }
        public string RegPath { get; init; }
        public int EntryCount { get; init; }
    }

    public sealed class EnhanceRowVm : INotifyPropertyChanged, IHoverStatusProvider
    {
        private readonly Func<EnhanceRowVm, bool, Task> toggleHandler;
        private bool isVisible;

        public EnhanceRowVm(EnhanceMenuEntry entry, Func<EnhanceRowVm, bool, Task> toggleHandler)
        {
            Entry = entry;
            this.toggleHandler = toggleHandler;
            isVisible = entry.IsVisible;
            Title = entry.Title;
            Tip = entry.Tip;
            Icon = entry.Icon;
        }

        public EnhanceMenuEntry Entry { get; }
        public string Title { get; }
        public string Tip { get; }
        public string HoverStatus => !string.IsNullOrWhiteSpace(Entry.RegPath) ? Entry.RegPath : Entry.ShellExPath;
        public ImageSource Icon { get; }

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

    public sealed class EnhanceRowTemplateSelector : DataTemplateSelector
    {
        public DataTemplate GroupTemplate { get; set; }
        public DataTemplate EntryTemplate { get; set; }

        public override DataTemplate SelectTemplate(object item, DependencyObject container)
        {
            return item is EnhanceGroupVm ? GroupTemplate : EntryTemplate;
        }
    }
}
