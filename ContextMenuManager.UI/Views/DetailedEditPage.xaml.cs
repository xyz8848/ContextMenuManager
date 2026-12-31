using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using Microsoft.Win32;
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
    /// <summary>“详细编辑”页面：按字典列出系统与其他程序的内部菜单设置并直接读写</summary>
    public partial class DetailedEditPage : UserControl, INavPage
    {
        private readonly ObservableCollection<DetailedEditGroupVm> groups = new ObservableCollection<DetailedEditGroupVm>();
        private bool useUserDic;
        private Guid groupGuid = Guid.Empty;
        private bool initialized;
        private bool loading;
        private bool suppressDictChange;

        public DetailedEditPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.DetailedEdit;
            lblDict.Text = AppString.Other.SwitchDictionaries;
            suppressDictChange = true;
            cmbDict.Items.Add(AppString.Other.WebDictionaries);
            cmbDict.Items.Add(AppString.Other.UserDictionaries);
            cmbDict.SelectedIndex = 0;
            suppressDictChange = false;
            GroupsHost.ItemsSource = groups;
            Loaded += OnLoaded;
        }

        /// <summary>按指定 GUID 过滤分组并选用对应字典（供弹窗使用）</summary>
        public void SetGroup(Guid guid)
        {
            groupGuid = guid;
            useUserDic = XmlDicHelper.DetailedEditGuidDic.TryGetValue(guid, out bool isUser) && isUser;
            suppressDictChange = true;
            cmbDict.SelectedIndex = useUserDic ? 1 : 0;
            suppressDictChange = false;
        }

        /// <summary>嵌入弹窗时隐藏页面标题并显示关闭按钮</summary>
        public void SetEmbedded(bool embedded)
        {
            TitleText.Visibility = embedded ? Visibility.Collapsed : Visibility.Visible;
            btnRefresh.Visibility = embedded ? Visibility.Collapsed : Visibility.Visible;
            if(embedded)
            {
                Margin = new Thickness(16, 12, 16, 0);
                ShowCloseButton = true;
                btnClose.ToolTip = Methods.AppString.General.Close;
            }
        }

        /// <summary>请求关闭宿主弹窗（仅当显示关闭按钮时可用）</summary>
        public event Action CloseRequested;

        public bool ShowCloseButton
        {
            get => btnClose.Visibility == Visibility.Visible;
            set => btnClose.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }

        private void btnClose_Click(object sender, RoutedEventArgs e)
        {
            CloseRequested?.Invoke();
        }

        public async Task LoadAsync(CancellationToken token)
        {
            initialized = true;
            await LoadGroupsAsync(token);
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if(initialized) return;
            try
            {
                await LoadAsync(CancellationToken.None);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        private async Task LoadGroupsAsync(CancellationToken token)
        {
            if(loading) return;
            loading = true;
            try
            {
                bool userDic = useUserDic;
                Guid guid = groupGuid;
                List<DetailedEditGroupData> data = await Task.Run(() => DetailedEditService.Load(userDic, guid), token);
                token.ThrowIfCancellationRequested();
                groups.Clear();
                foreach(DetailedEditGroupData group in data)
                {
                    groups.Add(new DetailedEditGroupVm(group, OnVisibleToggleAsync, OnNumberChangedAsync));
                }
            }
            finally
            {
                loading = false;
            }
        }

        private async void cmbDict_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if(suppressDictChange || cmbDict.SelectedIndex < 0) return;
            bool value = cmbDict.SelectedIndex == 1;
            if(value == useUserDic) return;
            useUserDic = value;
            if(!initialized) return;
            try
            {
                await LoadGroupsAsync(CancellationToken.None);
            }
            catch(Exception ex)
            {
                await AppDialog.ShowErrorAsync(ex);
            }
        }

        // ===== 值变更 =====

        private async Task OnVisibleToggleAsync(DetailedEditItemVm vm, bool visible)
        {
            try
            {
                await Task.Run(() => vm.Data.Rule.SetValue(visible));
                vm.SetVisibleSilently(visible);
                if(vm.Data.RestartExplorer) ShellRestartService.RequestRestart();
            }
            catch(Exception)
            {
                vm.SetVisibleSilently(!visible);
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
        }

        private async Task OnNumberChangedAsync(DetailedEditItemVm vm, int value)
        {
            try
            {
                await Task.Run(() => vm.Data.Rule.SetValue(value));
                vm.SetNumberSilently(value);
                if(vm.Data.RestartExplorer) ShellRestartService.RequestRestart();
            }
            catch(Exception)
            {
                vm.RefreshNumber();
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
        }

        private async void StringValue_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not DetailedEditItemVm vm) return;
            string input = AppDialog.Prompt(AppString.Menu.ChangeText, null, vm.StringValue ?? string.Empty);
            if(input == null) return;
            try
            {
                await Task.Run(() => vm.Data.Rule.SetValue(input));
                vm.SetStringSilently(input);
                if(vm.Data.RestartExplorer) ShellRestartService.RequestRestart();
            }
            catch(Exception)
            {
                await AppDialog.AlertAsync(AppString.Message.AuthorityProtection);
            }
        }

        // ===== 分组折叠与打开位置 =====

        private void GroupFold_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is DetailedEditGroupVm vm) vm.IsExpanded = !vm.IsExpanded;
        }

        private void SetAllExpanded(bool expanded)
        {
            foreach(DetailedEditGroupVm group in groups) group.IsExpanded = expanded;
        }

        private void OpenPath_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not DetailedEditGroupVm vm) return;
            string path = vm.GroupPath;
            if(string.IsNullOrEmpty(path)) return;
            if(!vm.Data.IsIniGroup)
            {
                ExternalProgram.JumpRegEdit(path, null, AppConfig.OpenMoreRegedit);
            }
            else
            {
                ExternalProgram.JumpExplorer(path, AppConfig.OpenMoreExplorer);
            }
        }

        // ===== 右键菜单 =====

        private void Group_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not DetailedEditGroupVm vm) return;
            e.Handled = true;
            ContextMenu menu = new ContextMenu();
            AddAction(menu.Items, AppString.Menu.FoldAll, () => SetAllExpanded(false));
            AddAction(menu.Items, AppString.Menu.UnfoldAll, () => SetAllExpanded(true));
            bool hasFile = !string.IsNullOrEmpty(vm.Data.FilePath);
            bool hasClsid = !string.IsNullOrEmpty(vm.Data.ClsidPath);
            if(hasFile)
            {
                menu.Items.Add(new Separator());
                string filePath = vm.Data.FilePath;
                AddAction(menu.Items, AppString.Menu.FileLocation,
                    () => ExternalProgram.JumpExplorer(filePath, AppConfig.OpenMoreExplorer));
            }
            if(hasClsid)
            {
                if(!hasFile) menu.Items.Add(new Separator());
                string clsidPath = vm.Data.ClsidPath;
                AddAction(menu.Items, AppString.Menu.ClsidLocation,
                    () => ExternalProgram.JumpRegEdit(clsidPath, null, AppConfig.OpenMoreRegedit));
            }
            menu.PlacementTarget = (FrameworkElement)sender;
            menu.IsOpen = true;
        }

        private void Item_ContextMenu(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not DetailedEditItemVm vm) return;
            e.Handled = true;
            ContextMenu menu = new ContextMenu();
            AddAction(menu.Items, AppString.Menu.WebSearch, () => OpenWebSearch($"{vm.GroupTitle} {vm.Title}"));
            string regPath = vm.Data.Rule.RegPath;
            if(!string.IsNullOrEmpty(regPath) && RegKeyExists(regPath))
            {
                menu.Items.Add(new Separator());
                string valueName = vm.Data.Rule.ValueName;
                AddAction(menu.Items, AppString.Menu.RegistryLocation,
                    () => ExternalProgram.JumpRegEdit(regPath, valueName, AppConfig.OpenMoreRegedit));
            }
            menu.PlacementTarget = (FrameworkElement)sender;
            menu.IsOpen = true;
        }

        private static void AddAction(ItemCollection items, string header, Action action)
        {
            MenuItem item = new MenuItem { Header = header };
            item.Click += (s, e) => action();
            items.Add(item);
        }

        private static void OpenWebSearch(string text)
        {
            string url = AppConfig.EngineUrl.Replace("%s", text ?? string.Empty);
            ExternalProgram.OpenWebUrl(url);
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
    }

    public sealed class DetailedEditGroupVm : INotifyPropertyChanged, IHoverStatusProvider
    {
        private bool isExpanded = true;

        public DetailedEditGroupVm(DetailedEditGroupData data,
            Func<DetailedEditItemVm, bool, Task> visibleHandler,
            Func<DetailedEditItemVm, int, Task> numberHandler)
        {
            Data = data;
            Items = new ObservableCollection<DetailedEditItemVm>();
            foreach(DetailedEditItemData item in data.Items)
            {
                Items.Add(new DetailedEditItemVm(item, data.Title, visibleHandler, numberHandler));
            }
        }

        public DetailedEditGroupData Data { get; }
        public string Title => Data.Title;
        public ImageSource Icon => Data.Icon;
        public string GroupPath => Data.GroupPath;
        public string HoverStatus => GroupPath;
        public ObservableCollection<DetailedEditItemVm> Items { get; }

        public Visibility OpenPathVisibility => string.IsNullOrEmpty(Data.GroupPath) ? Visibility.Collapsed : Visibility.Visible;
        public string OpenPathText => Data.IsIniGroup
            ? AppString.Menu.FileLocation : AppString.Menu.RegistryLocation;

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

        public event PropertyChangedEventHandler PropertyChanged;
    }

    public sealed class DetailedEditItemVm : INotifyPropertyChanged
    {
        private readonly Func<DetailedEditItemVm, bool, Task> visibleHandler;
        private readonly Func<DetailedEditItemVm, int, Task> numberHandler;
        private bool isVisible;
        private int number;
        private double numberValue;
        private string stringValue = string.Empty;

        public DetailedEditItemVm(DetailedEditItemData data, string groupTitle,
            Func<DetailedEditItemVm, bool, Task> visibleHandler,
            Func<DetailedEditItemVm, int, Task> numberHandler)
        {
            Data = data;
            GroupTitle = groupTitle ?? string.Empty;
            this.visibleHandler = visibleHandler;
            this.numberHandler = numberHandler;
            switch(data.Kind)
            {
                case DetailedEditRuleKind.Visible:
                    isVisible = data.Value is bool visible && visible;
                    break;
                case DetailedEditRuleKind.Number:
                    number = data.Value is int value ? value : 0;
                    numberValue = number;
                    if(data.Rule is NumberRegRule regRule)
                    {
                        NumberMin = regRule.MinValue;
                        NumberMax = regRule.MaxValue;
                    }
                    else if(data.Rule is NumberIniRule iniRule)
                    {
                        NumberMin = iniRule.MinValue;
                        NumberMax = iniRule.MaxValue;
                    }
                    break;
                case DetailedEditRuleKind.String:
                    stringValue = data.Value?.ToString() ?? string.Empty;
                    break;
            }
        }

        public DetailedEditItemData Data { get; }
        public string GroupTitle { get; }
        public string Title => Data.Title;
        public string Tip => Data.Tip;

        public Visibility VisibleVisibility => Data.Kind == DetailedEditRuleKind.Visible ? Visibility.Visible : Visibility.Collapsed;
        public Visibility NumberVisibility => Data.Kind == DetailedEditRuleKind.Number ? Visibility.Visible : Visibility.Collapsed;
        public Visibility StringVisibility => Data.Kind == DetailedEditRuleKind.String ? Visibility.Visible : Visibility.Collapsed;

        public bool IsVisible
        {
            get => isVisible;
            set
            {
                if(isVisible == value) return;
                _ = visibleHandler?.Invoke(this, value);
            }
        }

        public void SetVisibleSilently(bool value)
        {
            if(isVisible == value) return;
            isVisible = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
        }

        public double NumberMin { get; }
        public double NumberMax { get; }
        public int Number => number;

        public double NumberValue
        {
            get => numberValue;
            set
            {
                if(double.IsNaN(value) || double.IsInfinity(value))
                {
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NumberValue)));
                    return;
                }
                double min = Math.Min(NumberMin, NumberMax);
                double max = Math.Max(NumberMin, NumberMax);
                double clamped = Math.Max(min, Math.Min(max, value));
                int v = (int)Math.Round(clamped);
                if(v == number)
                {
                    if(Math.Abs(numberValue - v) > 0.0001)
                    {
                        numberValue = v;
                        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NumberValue)));
                    }
                    return;
                }
                _ = numberHandler?.Invoke(this, v);
            }
        }

        public void SetNumberSilently(int value)
        {
            number = value;
            numberValue = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NumberValue)));
        }

        public void RefreshNumber()
        {
            numberValue = number;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NumberValue)));
        }

        public string StringValue => stringValue;
        public string StringDisplay => string.IsNullOrEmpty(stringValue) ? " " : stringValue;

        public void SetStringSilently(string value)
        {
            stringValue = value ?? string.Empty;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StringValue)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StringDisplay)));
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }
}
