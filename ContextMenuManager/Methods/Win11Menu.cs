using BluePointLilac.Methods;
using Microsoft.Win32;

namespace ContextMenuManager.Methods
{
    /// <summary>Windows 11 右键菜单样式设置</summary>
    static class Win11Menu
    {
        private const string ClsidPath = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
        private const string InprocServer32Path = ClsidPath + @"\InprocServer32";

        /// <summary>当前系统是否支持 Windows 11 菜单设置</summary>
        public static bool IsSupported => WinOsVersion.IsWindows11;

        /// <summary>
        /// 是否已启用经典样式右键菜单（即禁用了 Windows 11 新式菜单）
        /// </summary>
        public static bool IsClassicMenuEnabled
        {
            get
            {
                using(RegistryKey key = Registry.CurrentUser.OpenSubKey(InprocServer32Path))
                    return key != null;
            }
        }

        /// <summary>启用经典样式右键菜单（需重启资源管理器后生效）</summary>
        public static void EnableClassicMenu()
        {
            using(RegistryKey key = Registry.CurrentUser.CreateSubKey(InprocServer32Path))
            {
                key?.SetValue(string.Empty, string.Empty, RegistryValueKind.String);
            }
        }

        /// <summary>恢复 Windows 11 默认的新式右键菜单（需重启资源管理器后生效）</summary>
        public static void RestoreDefaultMenu()
        {
            Registry.CurrentUser.DeleteSubKeyTree(ClsidPath, false);
        }
    }
}
