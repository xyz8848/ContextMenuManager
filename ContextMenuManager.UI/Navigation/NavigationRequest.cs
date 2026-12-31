using System;

namespace ContextMenuManager.UI.Navigation
{
    /// <summary>页面内发起跳转到其他导航页（如菜单分析的跳转项）</summary>
    public static class NavigationRequest
    {
        public static event Action<string> NavigateRequested;

        public static void Raise(string navKey)
        {
            if(string.IsNullOrEmpty(navKey)) return;
            NavigateRequested?.Invoke(navKey);
        }
    }
}
