using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace ContextMenuManager.UI.Views
{
    /// <summary>全局搜索跳转后滚动到目标菜单行并短暂高亮</summary>
    public static class SearchFocusHelper
    {
        public static void FocusItem(ItemsControl host, object item)
        {
            if(host == null || item == null) return;
            host.UpdateLayout();
            if(host.ItemContainerGenerator.ContainerFromItem(item) is not FrameworkElement container) return;
            container.BringIntoView();
            Highlight(FindDescendant<Border>(container));
        }

        /// <summary>用于嵌套列表（如 Win+X 分组内的子项），在可视化树中查找包含该项的 ItemsControl</summary>
        public static void FocusNested(FrameworkElement root, object item)
        {
            if(root == null || item == null) return;
            root.UpdateLayout();
            foreach(ItemsControl host in FindDescendants<ItemsControl>(root))
            {
                if(host.Items.Contains(item))
                {
                    FocusItem(host, item);
                    return;
                }
            }
        }

        private static void Highlight(Border border)
        {
            if(border == null) return;
            Brush accent = Application.Current?.TryFindResource("AccentFillColorDefaultBrush") as Brush;
            if(accent == null) return;
            object oldBrush = border.ReadLocalValue(Border.BorderBrushProperty);
            Thickness oldThickness = border.BorderThickness;
            border.BorderBrush = accent;
            border.BorderThickness = new Thickness(2);
            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(1800)
            };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                if(oldBrush == DependencyProperty.UnsetValue) border.ClearValue(Border.BorderBrushProperty);
                else border.SetValue(Border.BorderBrushProperty, oldBrush);
                border.BorderThickness = oldThickness;
            };
            timer.Start();
        }

        private static T FindDescendant<T>(DependencyObject root) where T : DependencyObject
        {
            foreach(T item in FindDescendants<T>(root)) return item;
            return null;
        }

        private static IEnumerable<T> FindDescendants<T>(DependencyObject root) where T : DependencyObject
        {
            if(root == null) yield break;
            int count = VisualTreeHelper.GetChildrenCount(root);
            for(int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if(child is T match) yield return match;
                foreach(T descendant in FindDescendants<T>(child)) yield return descendant;
            }
        }
    }
}
