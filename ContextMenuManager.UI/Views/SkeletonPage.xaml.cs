using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ContextMenuManager.UI.Views
{
    /// <summary>页面加载时的骨架占位屏：灰条 + 流光动画，加载完成后被真实页面替换</summary>
    public partial class SkeletonPage : UserControl
    {
        /// <summary>骨架行的占位条宽度（模拟真实列表行的文字长度差异）</summary>
        private sealed class SkeletonRow
        {
            public double Bar1 { get; }
            public double Bar2 { get; }

            public SkeletonRow(double bar1, double bar2)
            {
                Bar1 = bar1;
                Bar2 = bar2;
            }
        }

        private static readonly SkeletonRow[] Rows =
        {
            new SkeletonRow(220, 150),
            new SkeletonRow(260, 110),
            new SkeletonRow(180, 200),
            new SkeletonRow(240, 130),
            new SkeletonRow(200, 170),
            new SkeletonRow(260, 120),
            new SkeletonRow(190, 160),
            new SkeletonRow(230, 140),
            new SkeletonRow(210, 180),
        };

        public SkeletonPage()
        {
            InitializeComponent();
            RowsHost.ItemsSource = Rows;
            StartShimmer();
        }

        /// <summary>驱动高光停止点从左向右往复扫过所有占位条</summary>
        private void StartShimmer()
        {
            if(Resources["ShimmerBrush"] is not LinearGradientBrush brush) return;
            if(brush.IsFrozen)
            {
                brush = brush.Clone();
                Resources["ShimmerBrush"] = brush;
            }
            DoubleAnimation animation = new DoubleAnimation(-0.4, 1.6, new Duration(TimeSpan.FromSeconds(1.6)));
            animation.RepeatBehavior = RepeatBehavior.Forever;
            brush.GradientStops[1].BeginAnimation(GradientStop.OffsetProperty, animation);
        }
    }
}
