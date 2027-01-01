using BluePointLilac.Methods;
using Microsoft.Win32;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace ContextMenuManager.Methods
{
    static class GuidInfo
    {
        public static readonly string[] ClsidPaths =
        {
            @"HKEY_CLASSES_ROOT\CLSID",
            @"HKEY_CLASSES_ROOT\WOW6432Node\CLSID",
            @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Classes\CLSID",
        };

        public struct IconLocation
        {
            public string IconPath { get; set; }
            public int IconIndex { get; set; }
            public string Tostring() => $"{IconPath},{IconIndex}";
        }

        private static readonly IniWriter UserDic = new IniWriter(AppConfig.UserGuidInfosDic);
        private static readonly IniReader WebDic = new IniReader(AppConfig.WebGuidInfosDic);
        private static readonly IniReader AppDic = new IniReader(new System.Text.StringBuilder(Properties.Resources.GuidInfosDic));
        //页面加载、右键菜单分属不同线程，缓存字典必须支持并发读写
        private static readonly ConcurrentDictionary<Guid, IconLocation> IconLocationDic = new ConcurrentDictionary<Guid, IconLocation>();
        private static readonly ConcurrentDictionary<Guid, string> ItemTextDic = new ConcurrentDictionary<Guid, string>();
        private static readonly ConcurrentDictionary<Guid, Image> ItemImageDic = new ConcurrentDictionary<Guid, Image>();
        private static readonly ConcurrentDictionary<Guid, string> FilePathDic = new ConcurrentDictionary<Guid, string>();
        private static readonly ConcurrentDictionary<Guid, string> ClsidPathDic = new ConcurrentDictionary<Guid, string>();
        private static readonly ConcurrentDictionary<Guid, string> UwpNameDic = new ConcurrentDictionary<Guid, string>();

        /// <summary>重新加载字典</summary>
        public static void ReloadDics()
        {
            WebDic.LoadFile(AppConfig.WebGuidInfosDic);
            IconLocationDic.Clear();
            ItemTextDic.Clear();
            ClearImages();
            FilePathDic.Clear();
            ClsidPathDic.Clear();
            UwpNameDic.Clear();
        }

        public static void RemoveDic(Guid guid)
        {
            IconLocationDic.TryRemove(guid, out _);
            ItemTextDic.TryRemove(guid, out _);
            if(ItemImageDic.TryRemove(guid, out Image image)) DisposeImage(image);
            FilePathDic.TryRemove(guid, out _);
            ClsidPathDic.TryRemove(guid, out _);
            UwpNameDic.TryRemove(guid, out _);
        }

        private static void ClearImages()
        {
            foreach(Guid guid in ItemImageDic.Keys)
            {
                if(ItemImageDic.TryRemove(guid, out Image image)) DisposeImage(image);
            }
        }

        /// <summary>释放缓存图标；共享的系统默认图标不归缓存所有</summary>
        private static void DisposeImage(Image image)
        {
            if(image == null || ReferenceEquals(image, AppImage.SystemFile)) return;
            try { image.Dispose(); } catch { }
        }

        private static bool TryGetValue(Guid guid, string key, out string value)
        {
            //用户自定义字典优先
            string section = guid.ToString();
            value = UserDic.GetValue(section, key);
            if(value != string.Empty) return true;
            if(WebDic.TryGetValue(section, key, out value)) return true;
            if(AppDic.TryGetValue(section, key, out value)) return true;
            return false;
        }

        public static string GetFilePath(Guid guid)
        {
            if(guid.Equals(Guid.Empty)) return null;
            return FilePathDic.GetOrAdd(guid, ResolveFilePath);
        }

        private static string ResolveFilePath(Guid guid)
        {
            string filePath = null;
            string uwpName = GetUwpName(guid);
            if(!string.IsNullOrEmpty(uwpName))
            {
                filePath = UwpHelper.GetFilePath(uwpName, guid);
            }
            else
            {
                foreach(string clsidPath in ClsidPaths)
                {
                    using(RegistryKey guidKey = RegistryEx.GetRegistryKey($@"{clsidPath}\{guid:B}"))
                    {
                        if(guidKey == null) continue;
                        foreach(string keyName in new[] { "InprocServer32", "LocalServer32" })
                        {
                            using(RegistryKey key = guidKey.OpenSubKey(keyName))
                            {
                                if(key == null) continue;
                                string value1 = key.GetValue("CodeBase")?.ToString().Replace("file:///", "").Replace('/', '\\');
                                if(File.Exists(value1))
                                {
                                    filePath = value1; break;
                                }
                                string value2 = key.GetValue("")?.ToString();
                                value2 = ObjectPath.ExtractFilePath(value2);
                                if(File.Exists(value2))
                                {
                                    filePath = value2; break;
                                }
                            }
                        }
                        if(File.Exists(filePath))
                        {
                            ClsidPathDic[guid] = guidKey.Name;
                            break;
                        }
                    }
                }
            }
            return filePath;
        }

        public static string GetClsidPath(Guid guid)
        {
            return ClsidPathDic.GetOrAdd(guid, g =>
            {
                foreach(string path in ClsidPaths)
                {
                    using(RegistryKey key = RegistryEx.GetRegistryKey($@"{path}\{g:B}"))
                    {
                        if(key != null) return key.Name;
                    }
                }
                return null;
            });
        }

        public static string GetText(Guid guid)
        {
            if(guid.Equals(Guid.Empty)) return null;
            return ItemTextDic.GetOrAdd(guid, ResolveText);
        }

        private static string ResolveText(Guid guid)
        {
            string itemText;
            if(TryGetValue(guid, "ResText", out itemText))
            {
                itemText = GetAbsStr(guid, itemText, true);
                itemText = ResourceString.GetDirectString(itemText);
            }
            if(itemText.IsNullOrWhiteSpace())
            {
                string uiText = CultureInfo.CurrentUICulture.Name + "-Text";
                TryGetValue(guid, uiText, out itemText);
                if(itemText.IsNullOrWhiteSpace())
                {
                    TryGetValue(guid, "Text", out itemText);
                    itemText = ResourceString.GetDirectString(itemText);
                }
            }
            if(itemText.IsNullOrWhiteSpace())
            {
                foreach(string clsidPath in ClsidPaths)
                {
                    foreach(string value in new[] { "LocalizedString", "InfoTip", "" })
                    {
                        itemText = Registry.GetValue($@"{clsidPath}\{guid:B}", value, null)?.ToString();
                        itemText = ResourceString.GetDirectString(itemText);
                        if(!itemText.IsNullOrWhiteSpace()) break;
                    }
                    if(!itemText.IsNullOrWhiteSpace()) break;
                }
            }
            if(itemText.IsNullOrWhiteSpace())
            {
                string filePath = GetFilePath(guid);
                if(File.Exists(filePath))
                {
                    itemText = FileVersionInfo.GetVersionInfo(filePath).FileDescription;
                    if(itemText.IsNullOrWhiteSpace())
                    {
                        itemText = Path.GetFileName(filePath);
                    }
                }
                else itemText = null;
            }
            return itemText;
        }

        public static Image GetImage(Guid guid)
        {
            return ItemImageDic.GetOrAdd(guid, CreateImage);
        }

        private static Image CreateImage(Guid guid)
        {
            IconLocation location = GetIconLocation(guid);
            string iconPath = location.IconPath;
            int iconIndex = location.IconIndex;
            if(iconPath == null && iconIndex == 0) return AppImage.SystemFile;
            if(Path.GetFileName(iconPath).ToLower() == "shell32.dll" && iconIndex == 0) return AppImage.SystemFile;
            return ResourceIcon.GetIcon(iconPath, iconIndex)?.ToBitmap() ?? AppImage.SystemFile;
        }

        public static IconLocation GetIconLocation(Guid guid)
        {
            if(guid.Equals(Guid.Empty)) return new IconLocation();
            return IconLocationDic.GetOrAdd(guid, ResolveIconLocation);
        }

        private static IconLocation ResolveIconLocation(Guid guid)
        {
            IconLocation location = new IconLocation();
            if(TryGetValue(guid, "Icon", out string value))
            {
                value = GetAbsStr(guid, value, false);
                int index = value.LastIndexOf(',');
                if(int.TryParse(value.Substring(index + 1), out int iconIndex))
                {
                    location.IconPath = value.Substring(0, index);
                    location.IconIndex = iconIndex;
                }
                else location.IconPath = value;
            }
            else location.IconPath = GetFilePath(guid);
            return location;
        }

        public static string GetUwpName(Guid guid)
        {
            if(guid.Equals(Guid.Empty)) return null;
            return UwpNameDic.GetOrAdd(guid, g =>
            {
                TryGetValue(g, "UwpName", out string uwpName);
                return uwpName;
            });
        }

        private static string GetAbsStr(Guid guid, string relStr, bool isName)
        {
            string absStr = relStr;
            if(isName)
            {
                if(!absStr.StartsWith("@")) return absStr;
                else absStr = absStr.Substring(1);
                if(absStr.StartsWith("{*?ms-resource://") && absStr.EndsWith("}"))
                {
                    absStr = "@{" + UwpHelper.GetPackageName(GetUwpName(guid)) + absStr.Substring(2);
                    return absStr;
                }
            }

            string filePath = GetFilePath(guid);
            if(filePath == null) return relStr;
            string dirPath = Path.GetDirectoryName(filePath);
            if(absStr.StartsWith("*"))
            {
                absStr = filePath + absStr.Substring(1);
            }
            else if(absStr.StartsWith(".\\"))
            {
                absStr = dirPath + absStr.Substring(1);
            }
            else if(absStr.StartsWith("..\\"))
            {
                do
                {
                    dirPath = Path.GetDirectoryName(dirPath);
                    absStr = absStr.Substring(3);
                } while(absStr.StartsWith("..\\"));
                absStr = dirPath + "\\" + absStr;
            }
            if(isName) absStr = "@" + absStr;
            return absStr;
        }
    }
}
