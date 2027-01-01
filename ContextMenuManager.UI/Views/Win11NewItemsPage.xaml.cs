using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;

namespace ContextMenuManager.UI.Views
{
    public partial class Win11NewItemsPage : UserControl, INavPage, ISearchFocusTarget
    {
        public Win11NewItemsPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.Win11NewItems;
            EmptyText.Text = AppString.Other.Win11NoNewMenuItems;
        }

        public async Task LoadAsync(CancellationToken token)
        {
            // 注册表枚举与逐项状态读取放到后台线程，界面保持响应
            List<Win11ItemViewModel> list = await Task.Run(() =>
            {
                List<Win11NewMenuItem> items = Win11Menu.GetNewMenuItems();
                token.ThrowIfCancellationRequested();
                List<Win11ItemViewModel> vms = new List<Win11ItemViewModel>();
                foreach(Win11NewMenuItem item in items)
                {
                    token.ThrowIfCancellationRequested();
                    Win11ItemViewModel vm = new Win11ItemViewModel(item.Clsid, item.Label, item.DllPath, OnToggle);
                    vm.SetAllowedSilently(!Win11Menu.IsNewMenuItemBlocked(item.Clsid));
                    vms.Add(vm);
                }
                return vms;
            }, token);
            token.ThrowIfCancellationRequested();
            ItemsHost.ItemsSource = list;
            EmptyText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        public void FocusItem(string key)
        {
            if(string.IsNullOrEmpty(key)) return;
            Win11ItemViewModel vm = ItemsHost.Items.OfType<Win11ItemViewModel>()
                .FirstOrDefault(i => string.Equals(i.Clsid, key, StringComparison.OrdinalIgnoreCase));
            if(vm != null) SearchFocusHelper.FocusItem(ItemsHost, vm);
        }

        private void OnToggle(Win11ItemViewModel vm, bool allowed)
        {
            bool blocked = !allowed;
            try
            {
                Win11Menu.SetNewMenuItemBlocked(vm.Clsid, blocked, vm.Label);
                vm.SetAllowedSilently(allowed);
                InfoBar.IsOpen = false;
                ShellRestartService.RequestRestart();
            }
            catch(Exception ex)
            {
                vm.SetAllowedSilently(!allowed);
                ShowInfo(InfoBarSeverity.Error, AppString.Message.OperationFailed.Replace("%v1", ex.Message));
            }
        }

        private void ShowInfo(InfoBarSeverity severity, string message)
        {
            InfoBar.Severity = severity;
            InfoBar.Message = message;
            InfoBar.IsOpen = true;
        }
    }

    public sealed class Win11ItemViewModel : INotifyPropertyChanged
    {
        private readonly Action<Win11ItemViewModel, bool> apply;
        private bool isAllowed;

        public Win11ItemViewModel(string clsid, string label, string detail, Action<Win11ItemViewModel, bool> apply)
        {
            Clsid = clsid;
            Label = label;
            Detail = detail;
            this.apply = apply;
        }

        public string Clsid { get; }
        public string Label { get; }
        public string Detail { get; }

        public bool IsAllowed
        {
            get => isAllowed;
            set
            {
                if(isAllowed == value) return;
                apply?.Invoke(this, value);
            }
        }

        public void SetAllowedSilently(bool value)
        {
            if(isAllowed == value) return;
            isAllowed = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsAllowed)));
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }
}
