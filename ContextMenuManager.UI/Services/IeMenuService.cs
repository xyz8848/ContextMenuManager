using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Media;

namespace ContextMenuManager.UI.Services
{
    public sealed class IeMenuItemData
    {
        public string RegPath { get; init; }
        public string Title { get; init; }
        public string Command { get; init; }
        public string ItemFilePath { get; init; }
        public ImageSource Icon { get; init; }
        public bool IsVisible { get; init; }
    }

    /// <summary>IE 右键菜单扩展（HKCU\SOFTWARE\Microsoft\Internet Explorer\MenuExt）</summary>
    public static class IeMenuService
    {
        public const string IEPath = @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Internet Explorer";
        public static readonly string[] MeParts = { "MenuExt", "-MenuExt" };

        public static List<IeMenuItemData> Load()
        {
            List<IeMenuItemData> list = new List<IeMenuItemData>();
            List<string> names = new List<string>();
            using(RegistryKey ieKey = RegistryEx.GetRegistryKey(IEPath))
            {
                if(ieKey == null) return list;
                foreach(string part in MeParts)
                {
                    using(RegistryKey meKey = ieKey.OpenSubKey(part))
                    {
                        if(meKey == null) continue;
                        foreach(string keyName in meKey.GetSubKeyNames())
                        {
                            if(names.Contains(keyName, StringComparer.OrdinalIgnoreCase)) continue;
                            using(RegistryKey key = meKey.OpenSubKey(keyName))
                            {
                                string command = key?.GetValue("")?.ToString();
                                if(string.IsNullOrEmpty(command)) continue;
                                try { list.Add(CreateItemData(key.Name, keyName, command, part == MeParts[0])); }
                                catch { }
                                names.Add(keyName);
                            }
                        }
                    }
                }
            }
            return list;
        }

        private static IeMenuItemData CreateItemData(string regPath, string keyName, string command, bool visible)
        {
            string filePath = ObjectPath.ExtractFilePath(command);
            Icon icon = null;
            if(!string.IsNullOrEmpty(filePath))
            {
                icon = ResourceIcon.GetIcon(filePath) ?? ResourceIcon.GetExtensionIcon(filePath);
            }
            ImageSource image;
            using(icon) image = IconHelper.FromIcon(icon);
            if(image == null) image = IconHelper.FromImage(AppImage.NotFound);
            return new IeMenuItemData
            {
                RegPath = regPath,
                Title = keyName,
                Command = command,
                ItemFilePath = filePath,
                Icon = image,
                IsVisible = visible
            };
        }

        public static string AddItem(string itemText, string command)
        {
            string regPath = $@"{IEPath}\{MeParts[0]}\{itemText.Replace("\\", "")}";
            Registry.SetValue(regPath, "", command);
            return regPath;
        }

        public static string GetBackupPath(string regPath, bool visible)
        {
            string keyName = RegistryEx.GetKeyName(regPath);
            return $@"{IEPath}\{(visible ? MeParts[1] : MeParts[0])}\{keyName}";
        }

        public static string SetVisible(string regPath, bool visible)
        {
            string targetPath = GetBackupPath(regPath, visible);
            RegistryEx.MoveTo(regPath, targetPath);
            return targetPath;
        }

        /// <summary>重命名注册表项；目标已存在同名项时返回 null</summary>
        public static string Rename(string regPath, string newName)
        {
            string newPath = $@"{RegistryEx.GetParentPath(regPath)}\{newName.Replace("\\", "")}";
            string defaultValue = Registry.GetValue(newPath, "", null)?.ToString();
            if(!string.IsNullOrWhiteSpace(defaultValue)) return null;
            RegistryEx.MoveTo(regPath, newPath);
            return newPath;
        }

        public static void SetCommand(string regPath, string command)
        {
            Registry.SetValue(regPath, "", command);
        }

        public static void Delete(string regPath, bool visible)
        {
            RegistryEx.DeleteKeyTree(regPath);
            RegistryEx.DeleteKeyTree(GetBackupPath(regPath, visible));
        }
    }
}
