using System;

namespace ContextMenuManager.UI.Navigation
{
    /// <summary>页面内发起跳转到其他导航页（如菜单分析的跳转项、全局搜索结果）</summary>
    public static class NavigationRequest
    {
        /// <summary>导航键，以及可选的页面内定位键（来自全局搜索时用于高亮具体菜单项）</summary>
        public static event Action<string, string> NavigateRequested;

        public static void Raise(string navKey, string focusKey = null)
        {
            if(string.IsNullOrEmpty(navKey)) return;
            NavigateRequested?.Invoke(navKey, focusKey);
        }
    }
}
