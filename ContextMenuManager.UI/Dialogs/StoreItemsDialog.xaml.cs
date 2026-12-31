using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace ContextMenuManager.UI.Dialogs
{
    /// <summary>从公共引用（CommandStore）中勾选要复制到当前场景的 Shell 项</summary>
    public partial class StoreItemsDialog : Wpf.Ui.Controls.FluentWindow
    {
        private readonly ObservableCollection<StoreItemVm> items = new ObservableCollection<StoreItemVm>();
        private bool suppressAll;

        public StoreItemsDialog(List<ShellMenuEntry> entries, string title = null)
        {
            InitializeComponent();
            Title = title ?? AppString.Tip.AddFromPublic;
            lblTitle.Text = Title;
            chkAll.Content = AppString.Dialog.SelectAll;
            btnOk.Content = AppString.Dialog.Ok;
            btnCancel.Content = AppString.Dialog.Cancel;
            foreach(ShellMenuEntry entry in entries)
            {
                StoreItemVm vm = new StoreItemVm(entry);
                vm.SelectionChanged += OnItemSelectionChanged;
                items.Add(vm);
            }
            ItemsHost.ItemsSource = items;
        }

        public string[] SelectedKeyNames
        {
            get
            {
                List<string> names = new List<string>();
                foreach(StoreItemVm vm in items)
                {
                    if(vm.IsSelected) names.Add(vm.Entry.KeyName);
                }
                return names.ToArray();
            }
        }

        private void OnItemSelectionChanged()
        {
            if(suppressAll) return;
            bool all = items.Count > 0;
            foreach(StoreItemVm vm in items) if(!vm.IsSelected) { all = false; break; }
            suppressAll = true;
            chkAll.IsChecked = all;
            suppressAll = false;
        }

        private void chkAll_Click(object sender, RoutedEventArgs e)
        {
            bool check = chkAll.IsChecked == true;
            suppressAll = true;
            foreach(StoreItemVm vm in items) vm.IsSelected = check;
            suppressAll = false;
        }

        private void Row_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is StoreItemVm vm) vm.IsSelected = !vm.IsSelected;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }

    public sealed class StoreItemVm : INotifyPropertyChanged
    {
        private bool isSelected;

        public StoreItemVm(ShellMenuEntry entry)
        {
            Entry = entry;
            Title = entry.Title;
            Detail = entry.Detail;
            Icon = entry.Icon;
        }

        public ShellMenuEntry Entry { get; }
        public string Title { get; }
        public string Detail { get; }
        public ImageSource Icon { get; }

        public bool IsSelected
        {
            get => isSelected;
            set
            {
                if(isSelected == value) return;
                isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                SelectionChanged?.Invoke();
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        public event System.Action SelectionChanged;
    }
}
