using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Navigation;
using ContextMenuManager.UI.Services;
using ContextMenuManager.UI.Views;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Wpf.Ui.Controls;

namespace ContextMenuManager.UI
{
    public partial class MainWindow : FluentWindow
    {
        private CancellationTokenSource pageLoadCts;
        private IReadOnlyList<NavGroup> groups;
        private NavItem selectedItem;
        private bool initialized;

        public MainWindow()
        {
            InitializeComponent();
            AppTitleBar.Title = AppString.General.AppName;
            LoadingText.Text = AppString.Other.Loading;
            RestartBarText.Text = AppString.Other.RestartExplorer;
            btnRestartExplorer.Content = AppString.Dialog.RestartNow;
            btnDismissRestart.Content = AppString.Dialog.Later;
            Topmost = AppConfig.TopMost;
            groups = NavigationTree.Build();
            NavGroups.ItemsSource = groups;
            ShellRestartService.RestartRequested += OnRestartRequested;
            Loaded += MainWindow_Loaded;
        }

        private void OnRestartRequested()
        {
            if(!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(OnRestartRequested));
                return;
            }
            RestartBar.Visibility = Visibility.Visible;
        }

        private void btnRestartExplorer_Click(object sender, RoutedEventArgs e)
        {
            ExternalProgram.RestartExplorer();
            RestartBar.Visibility = Visibility.Collapsed;
        }

        private void btnDismissRestart_Click(object sender, RoutedEventArgs e)
        {
            RestartBar.Visibility = Visibility.Collapsed;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if(initialized) return;
            initialized = true;
            NavItem first = groups.SelectMany(g => g.Items).FirstOrDefault(i => !i.IsSpacer);
            if(first != null) await SelectAsync(first);
        }

        private void NavGroupHeader_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is not NavGroup group) return;
            if(group.IsExpanded)
            {
                group.IsExpanded = false;
                return;
            }
            foreach(NavGroup other in groups)
            {
                if(!ReferenceEquals(other, group)) other.IsExpanded = false;
            }
            group.IsExpanded = true;
        }

        private async void NavItem_Click(object sender, RoutedEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is NavItem item && !item.IsSpacer)
            {
                await SelectAsync(item);
            }
        }

        private async Task SelectAsync(NavItem item)
        {
            if(ReferenceEquals(selectedItem, item)) return;
            if(selectedItem != null)
            {
                selectedItem.IsSelected = false;
                NavGroup oldGroup = groups.FirstOrDefault(g => g.Items.Contains(selectedItem));
                if(oldGroup != null) oldGroup.HasSelection = false;
            }
            NavGroup group = groups.First(g => g.Items.Contains(item));
            foreach(NavGroup other in groups)
            {
                if(!ReferenceEquals(other, group)) other.IsExpanded = false;
            }
            group.IsExpanded = true;
            group.HasSelection = true;
            item.IsSelected = true;
            selectedItem = item;
            await ShowPageAsync(item);
        }

        private async Task ShowPageAsync(NavItem item)
        {
            pageLoadCts?.Cancel();
            pageLoadCts?.Dispose();
            CancellationTokenSource cts = pageLoadCts = new CancellationTokenSource();

            PageHost.Content = null;
            LoadingPanel.Visibility = Visibility.Visible;
            UserControl page = CreatePage(item);
            try
            {
                if(page is INavPage navPage) await navPage.LoadAsync(cts.Token);
            }
            catch(OperationCanceledException)
            {
                return;
            }
            catch(Exception ex)
            {
                if(cts.IsCancellationRequested) return;
                page = new PlaceholderPage(item.Title, ex.Message);
            }
            if(cts.IsCancellationRequested || cts != pageLoadCts) return;
            PageHost.Content = page;
            LoadingPanel.Visibility = Visibility.Collapsed;
        }

        private static UserControl CreatePage(NavItem item)
        {
            switch(item.Key)
            {
                case "Win11.NewItems": return new Win11NewItemsPage();
                case "Win11.Style": return new Win11StylePage();
                case "About.Settings": return new SettingsPage();
                case "About.Language": return new LanguagePage();
                case "About.Dictionaries": return new DictionariesPage();
                case "Rule.GuidBlocked": return new GuidBlockedPage();
                case "Rule.OpenWith": return new OpenWithPage();
                case "About.App": return new AboutPage();
                default: return new PlaceholderPage(item.Title);
            }
        }
    }
}
