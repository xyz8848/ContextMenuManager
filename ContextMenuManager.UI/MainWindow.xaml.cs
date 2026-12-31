using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Navigation;
using ContextMenuManager.UI.Services;
using ContextMenuManager.UI.Views;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Wpf.Ui.Controls;

namespace ContextMenuManager.UI
{
    public partial class MainWindow : FluentWindow
    {
        private CancellationTokenSource pageLoadCts;
        private IReadOnlyList<NavGroup> groups;
        private NavItem selectedItem;
        private bool initialized;
        private readonly string defaultStatusText;
        private bool pageHoverActive;

        public MainWindow()
        {
            InitializeComponent();
            System.Windows.Media.Imaging.BitmapFrame iconFrame =
                System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/AppIcon.ico", UriKind.Absolute));
            ImageIcon appIcon = new ImageIcon { Source = iconFrame };
            AppTitleBar.Icon = appIcon;
            Icon = iconFrame;
            Title = AppString.General.AppName;
            AppTitleBar.Title = AppString.General.AppName;
            LoadingText.Text = AppString.Other.Loading;
            RestartBarText.Text = AppString.Other.RestartExplorer;
            btnRestartExplorer.Content = AppString.Dialog.RestartNow;
            btnDismissRestart.Content = AppString.Dialog.Later;
            Topmost = AppConfig.TopMost;
            System.Drawing.Size savedSize = AppConfig.MainFormSize;
            if(!savedSize.IsEmpty)
            {
                Width = savedSize.Width;
                Height = savedSize.Height;
            }
            Closing += MainWindow_Closing;
            defaultStatusText = GetDefaultStatusText();
            StatusText.Text = defaultStatusText;
            PageHost.MouseMove += PageHost_MouseMove;
            PageHost.MouseLeave += PageHost_MouseLeave;
            groups = NavigationTree.Build();
            NavGroups.ItemsSource = groups;
            ShellRestartService.RestartRequested += OnRestartRequested;
            NavigationRequest.NavigateRequested += OnNavigateRequested;
            Loaded += MainWindow_Loaded;
        }

        private static string GetDefaultStatusText()
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            string version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? assembly.GetName().Version?.ToString() ?? string.Empty;
            int plus = version.IndexOf('+');
            if(plus >= 0) version = version.Substring(0, plus);
            return string.IsNullOrEmpty(version) ? string.Empty : $"Ver: {version}";
        }

        private void SetStatusText(string text)
        {
            StatusText.Text = string.IsNullOrWhiteSpace(text) ? defaultStatusText : text;
        }

        private void NavItem_MouseEnter(object sender, MouseEventArgs e)
        {
            if((sender as FrameworkElement)?.DataContext is NavItem item && !item.IsSpacer)
            {
                pageHoverActive = false;
                SetStatusText(item.Info);
            }
        }

        private void NavItem_MouseLeave(object sender, MouseEventArgs e)
        {
            if(!pageHoverActive) StatusText.Text = defaultStatusText;
        }

        private void PageHost_MouseMove(object sender, MouseEventArgs e)
        {
            IHoverStatusProvider provider = FindHoverStatusProvider(e.OriginalSource as DependencyObject);
            if(provider != null && AppConfig.ShowFilePath)
            {
                pageHoverActive = true;
                SetStatusText(provider.HoverStatus);
            }
            else if(pageHoverActive)
            {
                pageHoverActive = false;
                StatusText.Text = defaultStatusText;
            }
        }

        private void PageHost_MouseLeave(object sender, MouseEventArgs e)
        {
            pageHoverActive = false;
            StatusText.Text = defaultStatusText;
        }

        private static IHoverStatusProvider FindHoverStatusProvider(DependencyObject source)
        {
            while(source != null)
            {
                if(source is FrameworkElement element && element.DataContext is IHoverStatusProvider provider)
                    return provider;
                source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
            }
            return null;
        }

        private async void OnNavigateRequested(string key)
        {
            NavItem item = groups.SelectMany(g => g.Items).FirstOrDefault(i => !i.IsSpacer && i.Key == key);
            if(item == null) return;
            //刷新按钮等场景：目标就是当前页时必须强制重载，否则会被"已选中"短路
            await SelectAsync(item, forceReload: ReferenceEquals(selectedItem, item));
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
            UpdateService.PeriodicCheck();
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

        private async Task SelectAsync(NavItem item, bool forceReload = false)
        {
            if(ReferenceEquals(selectedItem, item))
            {
                if(forceReload) await ShowPageAsync(item);
                return;
            }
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
            pageHoverActive = false;
            StatusText.Text = defaultStatusText;
            await ShowPageAsync(item);
        }

        private async Task ShowPageAsync(NavItem item)
        {            pageLoadCts?.Cancel();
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

        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if(WindowState == WindowState.Normal)
            {
                AppConfig.MainFormSize = new System.Drawing.Size((int)ActualWidth, (int)ActualHeight);
            }
            else if(WindowState == WindowState.Maximized)
            {
                AppConfig.MainFormSize = new System.Drawing.Size((int)RestoreBounds.Width, (int)RestoreBounds.Height);
            }
        }

        private static UserControl CreatePage(NavItem item)
        {
            ShellScene scene;
            switch(item.Key)
            {
                case "Win11.NewItems": return new Win11NewItemsPage();
                case "Win11.Style": return new Win11StylePage();
                case "About.Settings": return new SettingsPage();
                case "About.Language": return new LanguagePage();
                case "About.Dictionaries": return new DictionariesPage();
                case "Rule.GuidBlocked": return new GuidBlockedPage();
                case "Rule.EnhanceMenu": return new EnhanceMenusPage(null, false);
                case "Rule.DetailedEdit": return new DetailedEditPage();
                case "Rule.OpenWith": return new OpenWithPage();
                case "Rule.IEMenu": return new IeMenuPage();
                case "Rule.WinX": return new WinXPage();
                case "About.App": return new AboutPage();
                case "Classic.SendTo": return new SendToPage();
                case "Classic.New": return new ShellNewPage();
                case "Classic.File": scene = ShellScene.File; break;
                case "Classic.Folder": scene = ShellScene.Folder; break;
                case "Classic.Directory": scene = ShellScene.Directory; break;
                case "Classic.Background": scene = ShellScene.Background; break;
                case "Classic.Desktop": scene = ShellScene.Desktop; break;
                case "Classic.Drive": scene = ShellScene.Drive; break;
                case "Classic.AllObjects": scene = ShellScene.AllObjects; break;
                case "Classic.Computer": scene = ShellScene.Computer; break;
                case "Classic.RecycleBin": scene = ShellScene.RecycleBin; break;
                case "Classic.Library": scene = ShellScene.Library; break;
                case "Type.LnkFile": scene = ShellScene.LnkFile; break;
                case "Type.UwpLnk": scene = ShellScene.UwpLnk; break;
                case "Type.ExeFile": scene = ShellScene.ExeFile; break;
                case "Type.CustomExtension": scene = ShellScene.CustomExtension; break;
                case "Type.PerceivedType": scene = ShellScene.PerceivedType; break;
                case "Type.DirectoryType": scene = ShellScene.DirectoryType; break;
                case "Type.UnknownType": scene = ShellScene.UnknownType; break;
                case "Type.MenuAnalysis": scene = ShellScene.MenuAnalysis; break;
                case "Rule.DragDrop": scene = ShellScene.DragDrop; break;
                case "Rule.PublicReferences": scene = ShellScene.CommandStore; break;
                case "Rule.CustomRegPath": scene = ShellScene.CustomRegPath; break;
                default: return new PlaceholderPage(item.Title);
            }
            return new ShellMenuPage(item.Title, scene) { NavKey = item.Key };
        }
    }
}
