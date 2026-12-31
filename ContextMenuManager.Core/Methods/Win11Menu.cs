using BluePointLilac.Methods;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ContextMenuManager.Methods
{
    /// <summary>Windows 11 右键菜单样式设置</summary>
    static class Win11Menu
    {
        private const string DefaultClsidPath = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
        private const string PackagedComPath = @"Software\Classes\PackagedCom\Package";
        private const string DefaultBlockedPath = @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";

        /// <summary>注册表路径覆写，仅供单元测试指向专用临时子键，避免污染真实用户配置</summary>
        internal static string ClsidPathOverride { get; set; }
        internal static string BlockedPathOverride { get; set; }

        private static string ClsidPath => ClsidPathOverride ?? DefaultClsidPath;
        private static string InprocServer32Path => ClsidPath + @"\InprocServer32";
        private static string BlockedPath => BlockedPathOverride ?? DefaultBlockedPath;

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
                if(key == null) throw new InvalidOperationException("Failed to create registry key: " + InprocServer32Path);
                key.SetValue(string.Empty, string.Empty, RegistryValueKind.String);
                //校验默认值确实写入了空REG_SZ，这是Explorer回退经典菜单的关键
                if(!string.Equals(key.GetValue(null) as string, string.Empty, StringComparison.Ordinal))
                    throw new InvalidOperationException("Failed to write empty default value: " + InprocServer32Path);
            }
        }

        /// <summary>恢复 Windows 11 默认的新式右键菜单（需重启资源管理器后生效）</summary>
        public static void RestoreDefaultMenu()
        {
            //DeleteSubKeyTree失败时自身会抛异常，无需事后校验
            Registry.CurrentUser.DeleteSubKeyTree(ClsidPath, false);
        }

        /// <summary>
        /// 获取通过 PackagedCom 注册到 Windows 11 新式右键菜单的项目。
        /// 仅收集带 DllPath 的进程内 COM 组件，纯进程外服务器不是菜单项。
        /// </summary>
        public static List<Win11NewMenuItem> GetNewMenuItems()
        {
            List<Win11NewMenuItem> items = new List<Win11NewMenuItem>();
            HashSet<string> clsidSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(RegistryKey root in new[] { Registry.LocalMachine, Registry.CurrentUser })
            {
                using(RegistryKey packageKey = root.OpenSubKey(PackagedComPath))
                {
                    if(packageKey == null) continue;
                    foreach(string packageName in packageKey.GetSubKeyNames())
                    {
                        using(RegistryKey classKey = packageKey.OpenSubKey(packageName + @"\Class"))
                        {
                            if(classKey == null) continue;
                            foreach(string subName in classKey.GetSubKeyNames())
                            {
                                if(!Guid.TryParse(subName, out Guid guid)) continue;
                                string clsid = guid.ToString("B").ToUpperInvariant();
                                if(clsidSet.Contains(clsid)) continue;
                                using(RegistryKey itemKey = classKey.OpenSubKey(subName))
                                {
                                    string dllPath = itemKey?.GetValue("DllPath") as string;
                                    if(string.IsNullOrWhiteSpace(dllPath)) continue;
                                    string serverId = itemKey.GetValue("ServerId")?.ToString() ?? "0";
                                    string displayName = null, appName = null;
                                    using(RegistryKey serverKey = packageKey.OpenSubKey($@"{packageName}\Server\{serverId}"))
                                    {
                                        if(serverKey != null)
                                        {
                                            displayName = serverKey.GetValue("DisplayName") as string;
                                            appName = serverKey.GetValue("ApplicationDisplayName") as string;
                                        }
                                    }
                                    items.Add(new Win11NewMenuItem
                                    {
                                        Clsid = clsid,
                                        PackageName = packageName,
                                        DllPath = dllPath,
                                        DisplayName = Win11NewMenuItem.ResolveName(displayName, packageName),
                                        AppName = Win11NewMenuItem.ResolveName(appName, null)
                                    });
                                    clsidSet.Add(clsid);
                                }
                            }
                        }
                    }
                }
            }
            //已按Label排序，逐组检查重名项并给它们附带CLSID便于区分
            List<Win11NewMenuItem> sorted = items.OrderBy(item => item.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach(IGrouping<string, Win11NewMenuItem> group in sorted.GroupBy(item => item.Label, StringComparer.CurrentCultureIgnoreCase))
            {
                if(group.Count() > 1)
                {
                    foreach(Win11NewMenuItem item in group) item.ShowClsid = true;
                }
            }
            return sorted;
        }

        /// <summary>新菜单项是否已在当前用户的 Shell Extensions\Blocked 中屏蔽</summary>
        public static bool IsNewMenuItemBlocked(string clsid)
        {
            using(RegistryKey key = Registry.CurrentUser.OpenSubKey(BlockedPath))
            {
                if(key == null) return false;
                return key.GetValueNames().Contains(clsid, StringComparer.OrdinalIgnoreCase);
            }
        }

        /// <summary>屏蔽或恢复 Windows 11 新菜单项（需重启资源管理器后生效）</summary>
        public static void SetNewMenuItemBlocked(string clsid, bool blocked, string description)
        {
            if(blocked)
            {
                using(RegistryKey key = Registry.CurrentUser.CreateSubKey(BlockedPath))
                {
                    if(key == null) throw new InvalidOperationException("Failed to create registry key: " + BlockedPath);
                    key.SetValue(clsid, description ?? string.Empty, RegistryValueKind.String);
                }
            }
            else
            {
                using(RegistryKey key = Registry.CurrentUser.OpenSubKey(BlockedPath, true))
                {
                    if(key != null) key.DeleteValue(clsid, false);
                }
            }
            if(IsNewMenuItemBlocked(clsid) != blocked)
            {
                throw new InvalidOperationException("Registry verification failed for " + clsid);
            }
        }
    }

    /// <summary>Windows 11 新式右键菜单中的一个应用包项目</summary>
    sealed class Win11NewMenuItem
    {
        public string Clsid { get; set; }
        public string PackageName { get; set; }
        public string DllPath { get; set; }
        public string DisplayName { get; set; }
        public string AppName { get; set; }
        public bool ShowClsid { get; set; }

        public string Label
        {
            get
            {
                string name;
                if(string.IsNullOrEmpty(AppName)) name = DisplayName;
                else if(string.IsNullOrEmpty(DisplayName)) name = AppName;
                else if(string.Equals(AppName, DisplayName, StringComparison.OrdinalIgnoreCase)) name = DisplayName;
                else if(DisplayName.IndexOf(AppName, StringComparison.OrdinalIgnoreCase) >= 0) name = DisplayName;
                else name = $"{DisplayName} ({AppName})";
                return ShowClsid ? $"{name} [{Clsid.Substring(1, 8)}]" : name;
            }
        }

        /// <summary>解析显示名，间接资源字符串（@{...}）无法直接显示，回退到备用名称</summary>
        internal static string ResolveName(string value, string fallbackPackageName)
        {
            if(string.IsNullOrWhiteSpace(value) || value.StartsWith("@{"))
            {
                if(string.IsNullOrEmpty(fallbackPackageName)) return null;
                int index = fallbackPackageName.IndexOf('_');
                return index > 0 ? fallbackPackageName.Substring(0, index) : fallbackPackageName;
            }
            return value.Trim();
        }
    }
}
