using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Media;

namespace ContextMenuManager.UI.Services
{
    public sealed class OpenWithItemData
    {
        public string RegPath { get; init; }
        public string AppPath { get; init; }
        public string FilePath { get; init; }
        public bool NameEquals { get; init; }
        public string Title { get; init; }
        public ImageSource Icon { get; init; }
        public bool IsVisible { get; init; }
    }

    /// <summary>“打开方式”菜单项（HKEY_CLASSES_ROOT\Applications\*.exe\shell\*\command）</summary>
    public static class OpenWithService
    {
        public static List<OpenWithItemData> Load(CancellationToken token = default)
        {
            List<OpenWithItemData> list = new List<OpenWithItemData>();
            using(RegistryKey root = Registry.ClassesRoot)
            using(RegistryKey appKey = root.OpenSubKey("Applications"))
            {
                if(appKey == null) return list;
                foreach(string appName in appKey.GetSubKeyNames())
                {
                    token.ThrowIfCancellationRequested();
                    if(!appName.Contains('.')) continue;
                    using(RegistryKey shellKey = appKey.OpenSubKey($@"{appName}\shell"))
                    {
                        if(shellKey == null) continue;
                        List<string> names = shellKey.GetSubKeyNames().ToList();
                        //优先尝试 open，但不重复插入已有的 open 项
                        int openIndex = names.FindIndex(name => name.Equals("open", StringComparison.OrdinalIgnoreCase));
                        if(openIndex > 0)
                        {
                            string openName = names[openIndex];
                            names.RemoveAt(openIndex);
                            names.Insert(0, openName);
                        }
                        string keyName = names.Find(name =>
                        {
                            using(RegistryKey cmdKey = shellKey.OpenSubKey(name))
                            {
                                return cmdKey != null && cmdKey.GetValue("NeverDefault") == null;
                            }
                        });
                        if(keyName == null) continue;
                        using(RegistryKey commandKey = shellKey.OpenSubKey($@"{keyName}\command"))
                        {
                            if(commandKey == null) continue;
                            string command = commandKey.GetValue("")?.ToString();
                            if(ObjectPath.ExtractFilePath(command) == null) continue;
                            list.Add(Read(commandKey.Name));
                        }
                    }
                }
            }
            return list;
        }

        /// <summary>读取单个 command 注册表项对应的“打开方式”菜单项信息</summary>
        public static OpenWithItemData Read(string regPath)
        {
            string shellPath = RegistryEx.GetParentPath(regPath);
            string appPath = RegistryEx.GetParentPath(RegistryEx.GetParentPath(shellPath));
            string filePath = ObjectPath.ExtractFilePath(Registry.GetValue(regPath, "", null)?.ToString());
            bool nameEquals = !string.IsNullOrEmpty(filePath)
                && RegistryEx.GetKeyName(appPath).Equals(Path.GetFileName(filePath), StringComparison.OrdinalIgnoreCase);

            string title = null;
            if(nameEquals) title = ResourceString.GetDirectString(Registry.GetValue(appPath, "FriendlyAppName", null)?.ToString());
            if(string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(filePath))
            {
                try { title = FileVersionInfo.GetVersionInfo(filePath).FileDescription; } catch { }
            }
            if(string.IsNullOrEmpty(title)) title = string.IsNullOrEmpty(filePath) ? RegistryEx.GetKeyName(appPath) : Path.GetFileName(filePath);

            ImageSource icon = null;
            if(!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
            {
                try
                {
                    using(Icon icon2 = Icon.ExtractAssociatedIcon(filePath)) icon = IconHelper.FromIcon(icon2);
                }
                catch { }
            }

            return new OpenWithItemData
            {
                RegPath = regPath,
                AppPath = appPath,
                FilePath = filePath,
                NameEquals = nameEquals,
                Title = title,
                Icon = icon,
                IsVisible = Registry.GetValue(appPath, "NoOpenWith", null) == null
            };
        }
    }
}
