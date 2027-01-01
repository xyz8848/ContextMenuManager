using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Navigation;
using ContextMenuManager.UI.Services;
using ContextMenuManager.UI.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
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
        private const int WM_NCHITTEST = 0x0084;
        private const int HTCLIENT = 1;

        private readonly ObservableCollection<GlobalSearchEntry> searchResults = new ObservableCollection<GlobalSearchEntry>();
        private IReadOnlyList<GlobalSearchEntry> searchIndex;
        private Task<IReadOnlyList<GlobalSearchEntry>> searchIndexTask;
        private DateTime searchIndexBuiltAt;

#if DEBUG
        /// <summary>骨架屏淡入前的延迟阈值，加载快于该值则不显示骨架，避免闪烁</summary>
        private static readonly int SkeletonDelayMs = int.TryParse(Environment.GetEnvironmentVariable("CMM_SKELETON_DELAY_MS"), out int sd) && sd > 0 ? sd : 200;

        /// <summary>测试钩子：人为放慢页面加载，便于观察骨架屏效果（仅测试环境使用）</summary>
        private static readonly int SlowLoadDelayMs = int.TryParse(Environment.GetEnvironmentVariable("CMM_SLOW_LOAD_MS"), out int sl) ? sl : 0;
#else
        /// <summary>骨架屏淡入前的延迟阈值，加载快于该值则不显示骨架，避免闪烁</summary>
        private const int SkeletonDelayMs = 200;
#endif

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
            SearchPlaceholder.Text = AppString.Search.Placeholder;
            SearchClearButton.ToolTip = AppString.Search.Clear;
            SearchResultList.ItemsSource = searchResults;
            PreviewKeyDown += MainWindow_PreviewKeyDown;
            PreviewMouseDown += MainWindow_PreviewMouseDown;
            Deactivated += MainWindow_Deactivated;
            LocationChanged += MainWindow_LocationChanged;
            UpdateSearchBoxVisuals();
            AppTitleBar.WndProcInvoked += OnTitleBarWndProc;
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

        private async void OnNavigateRequested(string key, string focusKey)
        {
            NavItem item = groups.SelectMany(g => g.Items).FirstOrDefault(i => !i.IsSpacer && i.Key == key);
            if(item == null) return;
            bool same = ReferenceEquals(selectedItem, item);
            //刷新按钮等场景：目标就是当前页时必须强制重载；搜索结果带定位键时只定位不重载
            await SelectAsync(item, forceReload: same && string.IsNullOrEmpty(focusKey));
            if(string.IsNullOrEmpty(focusKey)) return;
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);
            if(PageHost.Content is ISearchFocusTarget target) target.FocusItem(focusKey);
        }

        // ===== 全局搜索 =====

        /// <summary>
        /// 搜索框覆盖在标题栏区域上。Wpf.Ui 的 TitleBar 会把标题栏内的命中测试结果置为 HTCAPTION（用于拖动窗口），
        /// 导致左键点不到搜索框；这里对搜索框范围内的 WM_NCHITTEST 返回 HTCLIENT，让点击正常交给 WPF 控件。
        /// </summary>
        private void OnTitleBarWndProc(object sender, HwndProcEventArgs e)
        {
            if(e.Message != WM_NCHITTEST || SearchBoxHost == null || !SearchBoxHost.IsVisible) return;
            if(PresentationSource.FromVisual(SearchBoxHost) == null) return;
            long lParam = e.LParam.ToInt64();
            int x = (short)(lParam & 0xFFFF);
            int y = (short)((lParam >> 16) & 0xFFFF);
            Point point = SearchBoxHost.PointFromScreen(new Point(x, y));
            if(point.X < 0 || point.Y < 0 || point.X >= SearchBoxHost.ActualWidth || point.Y >= SearchBoxHost.ActualHeight) return;
            e.Handled = true;
            e.ReturnValue = new IntPtr(HTCLIENT);
        }

        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if(Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.K || e.Key == Key.F))
            {
                e.Handled = true;
                FocusSearchBox();
                return;
            }
            if(e.Key == Key.Escape && SearchPopup.IsOpen && !SearchBox.IsKeyboardFocused)
            {
                CloseSearchPopup();
                e.Handled = true;
            }
        }

        private void MainWindow_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if(!SearchPopup.IsOpen) return;
            if(e.OriginalSource is DependencyObject source && IsDescendantOf(source, SearchBoxHost)) return;
            CloseSearchPopup();
        }

        private void MainWindow_Deactivated(object sender, EventArgs e)
        {
            CloseSearchPopup();
        }

        private void MainWindow_LocationChanged(object sender, EventArgs e)
        {
            CloseSearchPopup();
        }

        private static bool IsDescendantOf(DependencyObject source, DependencyObject ancestor)
        {
            while(source != null)
            {
                if(ReferenceEquals(source, ancestor)) return true;
                source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
            }
            return false;
        }

        private void FocusSearchBox()
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            UpdateSearchBoxVisuals();
        }

        private void UpdateSearchBoxVisuals()
        {
            bool hasText = !string.IsNullOrEmpty(SearchBox.Text);
            SearchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
            SearchClearButton.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
            SearchHint.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        }

        private void SetSearchBoxFocused(bool focused)
        {
            SearchBoxHost.SetResourceReference(Border.BorderBrushProperty,
                focused ? "AccentFillColorDefaultBrush" : "ControlStrokeColorSecondaryBrush");
        }

        private void SearchBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            SetSearchBoxFocused(true);
            if(searchIndex == null) _ = EnsureSearchIndexAsync(false);
            else if(DateTime.Now - searchIndexBuiltAt > TimeSpan.FromMinutes(1)) _ = EnsureSearchIndexAsync(true);
            if(!string.IsNullOrWhiteSpace(SearchBox.Text))
            {
                OpenSearchPopup();
                ApplySearchFilter();
            }
        }

        private void SearchBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                SetSearchBoxFocused(false);
                if(SearchPopup.IsOpen && !SearchBox.IsKeyboardFocusWithin
                    && !(SearchPopup.Child?.IsKeyboardFocusWithin ?? false))
                {
                    CloseSearchPopup();
                }
            }), DispatcherPriority.Input);
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateSearchBoxVisuals();
            string query = SearchBox.Text.Trim();
            if(query.Length == 0)
            {
                CloseSearchPopup();
                return;
            }
            OpenSearchPopup();
            if(searchIndex == null)
            {
                ShowSearchLoading();
                _ = EnsureSearchIndexAsync(false);
                return;
            }
            ApplySearchFilter();
        }

        private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            switch(e.Key)
            {
                case Key.Down:
                    MoveSearchSelection(1);
                    e.Handled = true;
                    break;
                case Key.Up:
                    MoveSearchSelection(-1);
                    e.Handled = true;
                    break;
                case Key.Enter:
                    if(SearchPopup.IsOpen && SearchResultList.SelectedItem is GlobalSearchEntry entry)
                    {
                        e.Handled = true;
                        ActivateSearchEntry(entry);
                    }
                    break;
                case Key.Escape:
                    e.Handled = true;
                    if(SearchPopup.IsOpen) CloseSearchPopup();
                    else SearchBox.Clear();
                    break;
                case Key.F5:
                    e.Handled = true;
                    _ = EnsureSearchIndexAsync(true);
                    break;
            }
        }

        private void SearchClearButton_Click(object sender, RoutedEventArgs e)
        {
            SearchBox.Clear();
            FocusSearchBox();
        }

        private void SearchResultList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            //在按下时立即激活：避免弹窗因焦点变化在 MouseUp 之前关闭，导致点击结果项无响应
            DependencyObject source = e.OriginalSource as DependencyObject;
            while(source != null && source is not ListBoxItem)
            {
                source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
            }
            if(source is ListBoxItem { DataContext: GlobalSearchEntry entry })
            {
                e.Handled = true;
                ActivateSearchEntry(entry);
            }
        }

        private void MoveSearchSelection(int delta)
        {
            if(!SearchPopup.IsOpen)
            {
                if(string.IsNullOrWhiteSpace(SearchBox.Text)) return;
                OpenSearchPopup();
                ApplySearchFilter();
            }
            int count = searchResults.Count;
            if(count == 0) return;
            int index = SearchResultList.SelectedIndex;
            if(index < 0) index = delta > 0 ? 0 : count - 1;
            else index = Math.Max(0, Math.Min(count - 1, index + delta));
            SearchResultList.SelectedIndex = index;
            SearchResultList.ScrollIntoView(SearchResultList.SelectedItem);
        }

        private void ActivateSearchEntry(GlobalSearchEntry entry)
        {
            if(entry == null) return;
            CloseSearchPopup();
            SearchBox.Clear();
            Keyboard.ClearFocus();
            NavigationRequest.Raise(entry.NavKey, entry.FocusKey);
        }

        private void OpenSearchPopup()
        {
            if(SearchPopup.IsOpen || string.IsNullOrWhiteSpace(SearchBox.Text)) return;
            SearchPopup.IsOpen = true;
        }

        private void CloseSearchPopup()
        {
            if(SearchPopup.IsOpen) SearchPopup.IsOpen = false;
        }

        private void ShowSearchLoading()
        {
            searchResults.Clear();
            SearchStatusText.Text = AppString.Search.Loading;
            SearchResultList.Visibility = Visibility.Collapsed;
        }

        private void ApplySearchFilter()
        {
            if(SearchPopup.IsOpen && string.IsNullOrWhiteSpace(SearchBox.Text)) return;
            if(searchIndex == null)
            {
                ShowSearchLoading();
                return;
            }
            List<GlobalSearchEntry> matches = GlobalSearchService.Search(searchIndex, SearchBox.Text, 200, out int total);
            searchResults.Clear();
            foreach(GlobalSearchEntry entry in matches) searchResults.Add(entry);
            if(total == 0)
            {
                SearchStatusText.Text = AppString.Search.NoResults;
                SearchResultList.Visibility = Visibility.Collapsed;
                return;
            }
            SearchStatusText.Text = AppString.Search.ResultCount.Replace("%s", total.ToString());
            SearchResultList.Visibility = Visibility.Visible;
            SearchResultList.SelectedIndex = matches.Count > 0 ? 0 : -1;
        }

        private Task<IReadOnlyList<GlobalSearchEntry>> StartSearchIndexBuild()
        {
            if(searchIndexTask != null && !searchIndexTask.IsCompleted) return searchIndexTask;
            searchIndexTask = Task.Run(() => GlobalSearchService.BuildIndex());
            return searchIndexTask;
        }

        private async Task EnsureSearchIndexAsync(bool force)
        {
            if(!force && searchIndex != null) return;
            Task<IReadOnlyList<GlobalSearchEntry>> task = StartSearchIndexBuild();
            IReadOnlyList<GlobalSearchEntry> result = null;
            try
            {
                result = await task;
            }
            catch(Exception)
            {
                //索引构建失败时回退为空索引，避免搜索框一直停在加载状态
            }
            if(result != null)
            {
                searchIndex = result;
                searchIndexBuiltAt = DateTime.Now;
            }
            else if(searchIndex == null)
            {
                searchIndex = Array.Empty<GlobalSearchEntry>();
                searchIndexBuiltAt = DateTime.Now;
            }
            if(SearchPopup.IsOpen && !string.IsNullOrWhiteSpace(SearchBox.Text)) ApplySearchFilter();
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
        {
            //不立即Dispose旧令牌源：旧页面LoadAsync可能仍在用该token，待其自身结束在finally释放
            pageLoadCts?.Cancel();
            CancellationTokenSource cts = new CancellationTokenSource();
            pageLoadCts = cts;

            PageHost.Content = null;
            DispatcherTimer skeletonTimer = StartSkeletonTimer(cts);
            try
            {
                UserControl page = CreatePage(item);
#if DEBUG
                if(SlowLoadDelayMs > 0) await Task.Delay(SlowLoadDelayMs);
#endif
                if(page is INavPage navPage) await navPage.LoadAsync(cts.Token);
                if(cts.IsCancellationRequested || !ReferenceEquals(cts, pageLoadCts)) return;
                PageHost.Content = page;
                //页面淡入，衔接骨架屏消失
                page.Opacity = 0;
                page.BeginAnimation(UIElement.OpacityProperty,
                    new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));
            }
            catch(OperationCanceledException)
            {
            }
            catch(Exception ex)
            {
                if(cts.IsCancellationRequested || !ReferenceEquals(cts, pageLoadCts)) return;
                PageHost.Content = new PlaceholderPage(item.Title, ex.Message);
            }
            finally
            {
                skeletonTimer.Stop();
                if(ReferenceEquals(pageLoadCts, cts)) pageLoadCts = null;
                cts.Dispose();
            }
        }

        /// <summary>页面加载超过阈值仍未完成时，向 PageHost 淡入骨架屏占位</summary>
        private DispatcherTimer StartSkeletonTimer(CancellationTokenSource cts)
        {
            DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(SkeletonDelayMs) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                if(cts != pageLoadCts || cts.IsCancellationRequested) return;
                if(PageHost.Content != null) return;
                SkeletonPage skeleton = new SkeletonPage();
                skeleton.Opacity = 0;
                PageHost.Content = skeleton;
                skeleton.BeginAnimation(UIElement.OpacityProperty,
                    new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(100)));
            };
            timer.Start();
            return timer;
        }

        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            pageLoadCts?.Cancel();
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
