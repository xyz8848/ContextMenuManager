using System;
using System.Windows;

namespace ContextMenuManager.UI.Services
{
    /// <summary>部分注册表/文件修改需要重启资源管理器后才能生效，由主窗口在底部展示提示条</summary>
    public static class ShellRestartService
    {
        public static event Action RestartRequested;

        public static void RequestRestart()
        {
            RestartRequested?.Invoke();
        }
    }
}
