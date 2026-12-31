using ContextMenuManager.Methods;
using ContextMenuManager.UI.Navigation;
using System;
using System.Windows;

namespace ContextMenuManager.UI.Views
{
    /// <summary>页面标题旁的刷新按钮：按 NavKey 重新发起导航，由主窗口重建当前页面并重新加载数据</summary>
    public class PageRefreshButton : Wpf.Ui.Controls.Button
    {
        public static readonly DependencyProperty NavKeyProperty = DependencyProperty.Register(
            nameof(NavKey), typeof(string), typeof(PageRefreshButton), new PropertyMetadata(null));

        /// <summary>当前页面对应的导航键，为空时点击无效</summary>
        public string NavKey
        {
            get => (string)GetValue(NavKeyProperty);
            set => SetValue(NavKeyProperty, value);
        }

        public PageRefreshButton()
        {
            Appearance = Wpf.Ui.Controls.ControlAppearance.Transparent;
            Padding = new Thickness(6);
            VerticalAlignment = VerticalAlignment.Center;
            Content = new Wpf.Ui.Controls.SymbolIcon { Symbol = Wpf.Ui.Controls.SymbolRegular.ArrowClockwise24 };
            ToolTip = AppString.ToolBar.Refresh;
            Click += (s, e) => NavigationRequest.Raise(NavKey);
        }
    }
}
