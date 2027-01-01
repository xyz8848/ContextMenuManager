using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Xml;

namespace ContextMenuManager.UI.Services
{
    /// <summary>与旧版 ShellList.Scenes 一一对应，枚举名同时用于 UWP 模块字典的场景匹配</summary>
    public enum ShellScene
    {
        File, Folder, Directory, Background, Desktop, Drive, AllObjects, Computer, RecycleBin, Library,
        LnkFile, UwpLnk, ExeFile, UnknownType, CustomExtension, PerceivedType, DirectoryType,
        CommandStore, DragDrop, CustomRegPath, MenuAnalysis, CustomExtensionPerceivedType
    }

    public enum ShellEntryKind { Shell, ShellEx, Uwp, Rule, Jump, GroupHeader }

    /// <summary>一项多值联动的注册表开关规则</summary>
    public sealed class RegRule
    {
        public string RegPath { get; init; }
        public string ValueName { get; init; }
        public RegistryValueKind ValueKind { get; init; } = RegistryValueKind.DWord;
        public object TurnOnValue { get; init; }
        public object TurnOffValue { get; init; }
    }

    /// <summary>菜单列表中的一行（纯数据，后台线程构建）</summary>
    public sealed class ShellMenuEntry
    {
        public ShellEntryKind Kind { get; init; }
        public string RegPath { get; set; }
        public string KeyName { get; set; }
        public Guid Guid { get; set; }
        public string Title { get; init; }
        public string Detail { get; init; }
        public string ToolTip { get; init; }
        public ImageSource Icon { get; init; }
        public bool IsVisible { get; init; }
        public bool IsMultiItem { get; init; }
        public bool IsSubItem { get; init; }
        public bool IsDragDropItem { get; init; }
        public bool IsStoreItem { get; init; }
        public string UwpName { get; init; }
        public string ItemFilePath { get; init; }
        public RegRule[] Rules { get; init; }
        public bool RestartExplorer { get; init; }
        public string JumpKey { get; init; }
        public Action JumpAction { get; init; }
    }

    /// <summary>右键菜单构建时需要的实时状态快照</summary>
    public sealed class ShellEntryState
    {
        public bool IsShellEx { get; init; }
        public bool IsOpenItem { get; init; }
        public bool IsMultiItem { get; init; }
        public bool IsSubItem { get; init; }
        public bool IsStoreItem { get; init; }
        public bool IsDragDropItem { get; init; }
        public Guid Guid { get; init; }
        public bool HasIcon { get; init; }
        public bool HasShield { get; init; }
        public string IconPath { get; init; }
        public int IconIndex { get; init; }
        public string IconLocation { get; init; }
        public string ItemFilePath { get; init; }
        public string Command { get; init; }
        public bool OnlyWithShift { get; init; }
        public bool OnlyInExplorer { get; init; }
        public bool NoWorkingDirectory { get; init; }
        public bool NeverDefault { get; init; }
        public bool ShowAsDisabledIfHidden { get; init; }
        public string Position { get; init; }
        public string ClsidPath { get; init; }
        public bool BlockGuidChecked { get; init; }
    }

    /// <summary>经典右键菜单（Shell / ShellEx / UWP模块 / 规则）的注册表读写逻辑，不依赖具体 UI 框架</summary>
    public static class ShellMenuService
    {
        public const string MENUPATH_FILE = @"HKEY_CLASSES_ROOT\*";
        public const string MENUPATH_FOLDER = @"HKEY_CLASSES_ROOT\Folder";
        public const string MENUPATH_DIRECTORY = @"HKEY_CLASSES_ROOT\Directory";
        public const string MENUPATH_BACKGROUND = @"HKEY_CLASSES_ROOT\Directory\Background";
        public const string MENUPATH_DESKTOP = @"HKEY_CLASSES_ROOT\DesktopBackground";
        public const string MENUPATH_DRIVE = @"HKEY_CLASSES_ROOT\Drive";
        public const string MENUPATH_ALLOBJECTS = @"HKEY_CLASSES_ROOT\AllFilesystemObjects";
        public const string MENUPATH_COMPUTER = @"HKEY_CLASSES_ROOT\CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
        public const string MENUPATH_RECYCLEBIN = @"HKEY_CLASSES_ROOT\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}";
        public const string MENUPATH_LIBRARY = @"HKEY_CLASSES_ROOT\LibraryFolder";
        public const string MENUPATH_LIBRARY_BACKGROUND = @"HKEY_CLASSES_ROOT\LibraryFolder\Background";
        public const string MENUPATH_LIBRARY_USER = @"HKEY_CLASSES_ROOT\UserLibraryFolder";
        public const string MENUPATH_UWPLNK = @"HKEY_CLASSES_ROOT\Launcher.ImmersiveApplication";
        public const string MENUPATH_UNKNOWN = @"HKEY_CLASSES_ROOT\Unknown";
        public const string SYSFILEASSPATH = @"HKEY_CLASSES_ROOT\SystemFileAssociations";
        public const string CommandStorePath = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell";

        private const string LASTKEYPATH = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Applets\Regedit";
        private const string OpenInNewWindowPath = @"HKEY_CLASSES_ROOT\Folder\shell\opennewwindow";
        private const string LM_SMWCPE = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        private const string CU_SMWCPE = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        private const int HideVelocityId = 0x639bc8;

        public static readonly string[] DdhParts = { "DragDropHandlers", "-DragDropHandlers" };
        public static readonly string[] CmhParts = { "ContextMenuHandlers", "-ContextMenuHandlers" };
        public static readonly Guid LnkOpenGuid = new Guid("00021401-0000-0000-c000-000000000046");

        private static readonly Dictionary<string, int> DefaultNameIndexs
            = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { "open", 8496 }, { "edit", 8516 }, { "print", 8497 }, { "find", 8503 },
                { "play", 8498 }, { "runas", 8505 }, { "explore", 8502 }, { "preview", 8499 }
            };

        // 选择器页面跨页面保留的状态（与旧版 ShellList 静态字段行为一致）
        public static string CurrentExtension { get; set; }
        public static string CurrentDirectoryType { get; set; }
        public static string CurrentPerceivedType { get; set; }
        public static string CurrentCustomRegPath { get; set; }
        public static string CurrentFileObjectPath { get; set; }

        public static readonly string[] DirectoryTypes = { "Document", "Image", "Video", "Audio" };
        public static readonly string[] PerceivedTypes = { null, "Text", "Document", "Image", "Video", "Audio", "Compressed", "System" };

        public static string[] PerceivedTypeNames => new[]
        {
            AppString.Dialog.NoPerceivedType, AppString.Dialog.TextFile, AppString.Dialog.DocumentFile, AppString.Dialog.ImageFile,
            AppString.Dialog.VideoFile, AppString.Dialog.AudioFile, AppString.Dialog.CompressedFile, AppString.Dialog.SystemFile
        };

        public static string[] DirectoryTypeNames => new[]
        {
            AppString.Dialog.DocumentDirectory, AppString.Dialog.ImageDirectory,
            AppString.Dialog.VideoDirectory, AppString.Dialog.AudioDirectory
        };

        public static string[] DropEffectNames => new[]
        {
            AppString.Dialog.DefaultDropEffect, AppString.Dialog.CopyDropEffect,
            AppString.Dialog.MoveDropEffect, AppString.Dialog.CreateLinkDropEffect
        };

        public static string GetDirectoryTypeName(string directoryType)
        {
            if(directoryType == null) return null;
            int index = Array.FindIndex(DirectoryTypes, type => directoryType.Equals(type, StringComparison.OrdinalIgnoreCase));
            return index >= 0 ? DirectoryTypeNames[index] : null;
        }

        public static string GetPerceivedTypeName(string perceivedType)
        {
            int index = 0;
            if(perceivedType != null)
            {
                index = Array.FindIndex(PerceivedTypes, type => perceivedType.Equals(type, StringComparison.OrdinalIgnoreCase));
            }
            if(index < 0) index = 0;
            return PerceivedTypeNames[index];
        }

        public static string GetShellPath(string scenePath) => $@"{scenePath}\shell";
        public static string GetShellExPath(string scenePath) => $@"{scenePath}\ShellEx";
        public static string GetSysAssExtPath(string typeName) => typeName != null ? $@"{SYSFILEASSPATH}\{typeName}" : null;
        public static string GetOpenModePath(string extension)
        {
            string mode = FileExtension.GetOpenMode(extension);
            return mode != null ? $@"{RegistryEx.CLASSES_ROOT}\{mode}" : null;
        }

        public static string GetPerceivedType(string extension)
        {
            if(string.IsNullOrEmpty(extension)) return null;
            return Registry.GetValue($@"{RegistryEx.CLASSES_ROOT}\{extension}", "PerceivedType", null)?.ToString();
        }

        public static void SetExtensionPerceivedType(string extension, string perceivedType)
        {
            string path = $@"{RegistryEx.CLASSES_ROOT}\{extension}";
            if(perceivedType == null) RegistryEx.DeleteValue(path, "PerceivedType");
            else Registry.SetValue(path, "PerceivedType", perceivedType, RegistryValueKind.String);
        }

        public static string GetScenePath(ShellScene scene)
        {
            switch(scene)
            {
                case ShellScene.File: return MENUPATH_FILE;
                case ShellScene.Folder: return MENUPATH_FOLDER;
                case ShellScene.Directory: return MENUPATH_DIRECTORY;
                case ShellScene.Background: return MENUPATH_BACKGROUND;
                case ShellScene.Desktop: return MENUPATH_DESKTOP;
                case ShellScene.Drive: return MENUPATH_DRIVE;
                case ShellScene.AllObjects: return MENUPATH_ALLOBJECTS;
                case ShellScene.Computer: return MENUPATH_COMPUTER;
                case ShellScene.RecycleBin: return MENUPATH_RECYCLEBIN;
                case ShellScene.Library: return MENUPATH_LIBRARY;
                case ShellScene.LnkFile: return GetOpenModePath(".lnk");
                case ShellScene.UwpLnk: return MENUPATH_UWPLNK;
                case ShellScene.ExeFile: return GetSysAssExtPath(".exe");
                case ShellScene.UnknownType: return MENUPATH_UNKNOWN;
                case ShellScene.CustomExtension:
                    return string.Equals(CurrentExtension, ".lnk", StringComparison.OrdinalIgnoreCase)
                        ? GetOpenModePath(".lnk") : GetSysAssExtPath(CurrentExtension);
                case ShellScene.PerceivedType: return GetSysAssExtPath(CurrentPerceivedType);
                case ShellScene.DirectoryType:
                    return CurrentDirectoryType == null ? null : GetSysAssExtPath($"Directory.{CurrentDirectoryType}");
                case ShellScene.CommandStore: return CommandStorePath;
                case ShellScene.CustomRegPath: return CurrentCustomRegPath;
                default: return null;
            }
        }

        public static List<ShellMenuEntry> Load(ShellScene scene)
        {
            List<ShellMenuEntry> list = new List<ShellMenuEntry>();
            switch(scene)
            {
                case ShellScene.MenuAnalysis:
                    LoadAnalysis(list);
                    return list;
                case ShellScene.DragDrop:
                    LoadDragDrop(list);
                    return list;
            }
            bool isStore = scene == ShellScene.CommandStore;
            if(scene == ShellScene.Library)
            {
                AddItemsForPath(list, MENUPATH_LIBRARY);
                AddItemsForPath(list, MENUPATH_LIBRARY_BACKGROUND);
                AddItemsForPath(list, MENUPATH_LIBRARY_USER);
            }
            else
            {
                AddItemsForPath(list, GetScenePath(scene), isStore);
            }
            if(scene == ShellScene.ExeFile)
            {
                AddItemsForPath(list, GetOpenModePath(".exe"));
            }
            if(scene == ShellScene.CustomExtension && !string.IsNullOrEmpty(CurrentExtension))
            {
                AddItemsForPath(list, GetOpenModePath(CurrentExtension));
            }
            AddUwpItems(list, scene);
            switch(scene)
            {
                case ShellScene.Background:
                    list.Add(CreateRuleEntry(AppString.Other.CustomFolder, AppImage.Folder, AppString.Tip.CustomFolder, CustomFolderRules(), true));
                    break;
                case ShellScene.Computer:
                    list.Add(CreateRuleEntry($"{ResourceString.GetDirectString("@AppResolver.dll,-8556")} && {ResourceString.GetDirectString("@AppResolver.dll,-8557")}",
                        AppImage.NetworkDrive, null, NetworkDriveRules(), true));
                    break;
                case ShellScene.RecycleBin:
                    list.Add(CreateRuleEntry(ResourceString.GetDirectString("@AppResolver.dll,-8553"),
                        AppImage.RecycleBin, null, RecycleBinRules(), true));
                    break;
            }
            return list;
        }

        private static void AddItemsForPath(List<ShellMenuEntry> list, string scenePath, bool isStore = false)
        {
            if(string.IsNullOrEmpty(scenePath)) return;
            AddShellItems(list, GetShellPath(scenePath), isStore);
            AddShellExItems(list, GetShellExPath(scenePath), false);
        }

        private static void AddShellItems(List<ShellMenuEntry> list, string shellPath, bool isStore)
        {
            try
            {
                using(RegistryKey shellKey = RegistryEx.GetRegistryKey(shellPath))
                {
                    if(shellKey == null) return;
                    foreach(string keyName in shellKey.GetSubKeyNames())
                    {
                        if(isStore && AppConfig.HideSysStoreItems
                            && keyName.StartsWith("Windows.", StringComparison.OrdinalIgnoreCase)) continue;
                        try { list.Add(CreateShellEntry($@"{shellPath}\{keyName}", isStore)); }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private static void AddShellExItems(List<ShellMenuEntry> list, string shellExPath, bool isDragDrop)
        {
            try
            {
                using(RegistryKey shellExKey = RegistryEx.GetRegistryKey(shellExPath))
                {
                    if(shellExKey == null) return;
                }
                Dictionary<string, Guid> dic = GetShellExPathAndGuids(shellExPath, isDragDrop);
                List<string> names = new List<string>();
                foreach(string path in dic.Keys)
                {
                    string keyName = RegistryEx.GetKeyName(path);
                    if(names.Contains(keyName)) continue;
                    names.Add(keyName);
                    try { list.Add(CreateShellExEntry(path, dic[path], isDragDrop)); }
                    catch { }
                }
            }
            catch { }
        }

        private static ShellMenuEntry CreateShellEntry(string regPath, bool isStore)
        {
            string keyName = RegistryEx.GetKeyName(regPath);
            bool isMulti = IsShellMultiItem(regPath);
            string title = GetShellItemText(regPath, keyName, isMulti);
            string command = isMulti ? null : GetShellCommand(regPath);
            bool visible = IsShellVisible(regPath, false);
            return new ShellMenuEntry
            {
                Kind = ShellEntryKind.Shell,
                RegPath = regPath,
                KeyName = keyName,
                Title = title,
                Detail = command ?? string.Empty,
                Icon = GetShellIcon(regPath),
                IsVisible = visible,
                IsMultiItem = isMulti,
                IsStoreItem = isStore
            };
        }

        private static ShellMenuEntry CreateShellExEntry(string regPath, Guid guid, bool isDragDrop)
        {
            string keyName = RegistryEx.GetKeyName(regPath);
            string parentPath = RegistryEx.GetParentPath(regPath);
            string parentKeyName = RegistryEx.GetKeyName(parentPath);
            string[] parts = isDragDrop ? DdhParts : CmhParts;
            bool visible = parentKeyName.Equals(parts[0], StringComparison.OrdinalIgnoreCase);
            string title = GuidInfo.GetText(guid);
            if(string.IsNullOrEmpty(title))
            {
                string defaultValue = Registry.GetValue(regPath, "", null)?.ToString();
                title = keyName.Equals(guid.ToString("B"), StringComparison.OrdinalIgnoreCase)
                    ? (defaultValue ?? keyName) : keyName;
            }
            return new ShellMenuEntry
            {
                Kind = ShellEntryKind.ShellEx,
                RegPath = regPath,
                KeyName = keyName,
                Guid = guid,
                Title = title,
                Detail = regPath,
                Icon = GetGuidIcon(guid),
                IsVisible = visible,
                IsDragDropItem = isDragDrop
            };
        }

        private static void LoadDragDrop(List<ShellMenuEntry> list)
        {
            (string ScenePath, string Title, System.Drawing.Image Image)[] groups =
            {
                (MENUPATH_FOLDER, AppString.SideBar.Folder, AppImage.Folder),
                (MENUPATH_DIRECTORY, AppString.SideBar.Directory, AppImage.Directory),
                (MENUPATH_DRIVE, AppString.SideBar.Drive, AppImage.Drive),
                (MENUPATH_ALLOBJECTS, AppString.SideBar.AllObjects, AppImage.AllObjects)
            };
            foreach(var group in groups)
            {
                string shellExPath = GetShellExPath(group.ScenePath);
                list.Add(new ShellMenuEntry
                {
                    Kind = ShellEntryKind.GroupHeader,
                    RegPath = shellExPath,
                    Title = group.Title,
                    Icon = IconHelper.FromImage(group.Image)
                });
                AddShellExItems(list, shellExPath, true);
            }
        }

        private static void AddUwpItems(List<ShellMenuEntry> list, ShellScene scene)
        {
            try
            {
                foreach(XmlDocument doc in XmlDicHelper.UwpModeItemsDic)
                {
                    if(doc?.DocumentElement == null) continue;
                    foreach(XmlNode sceneXN in doc.DocumentElement.ChildNodes)
                    {
                        if(sceneXN.Name != scene.ToString()) continue;
                        foreach(XmlElement itemXE in sceneXN.ChildNodes)
                        {
                            if(!GuidEx.TryParse(itemXE.GetAttribute("Guid"), out Guid guid)) continue;
                            if(list.Any(e => e.Kind == ShellEntryKind.Uwp && e.Guid == guid)) continue;
                            string filePath = GuidInfo.GetFilePath(guid);
                            if(filePath == null) continue;
                            string uwpName = GuidInfo.GetUwpName(guid);
                            if(string.IsNullOrEmpty(uwpName)) continue;
                            string regPath = UwpHelper.GetRegPath(uwpName, guid);
                            string title = GuidInfo.GetText(guid);
                            list.Add(new ShellMenuEntry
                            {
                                Kind = ShellEntryKind.Uwp,
                                Guid = guid,
                                UwpName = uwpName,
                                RegPath = regPath,
                                ItemFilePath = filePath,
                                Title = string.IsNullOrEmpty(title) ? guid.ToString("B") : title,
                                Detail = regPath ?? string.Empty,
                                Icon = GetGuidIcon(guid),
                                IsVisible = GetUwpVisible(guid)
                            });
                        }
                    }
                }
            }
            catch { }
        }

        private static bool GetUwpVisible(Guid guid)
        {
            foreach(string path in GuidBlockedPaths.BlockedPaths)
            {
                try
                {
                    using(RegistryKey key = RegistryEx.GetRegistryKey(path))
                    {
                        if(key?.GetValue(guid.ToString("B")) != null) return false;
                    }
                }
                catch { }
            }
            return true;
        }

        public static void SetUwpVisible(Guid guid, bool visible)
        {
            if(visible)
            {
                //取消屏蔽时清理两个可能的历史位置
                foreach(string path in GuidBlockedPaths.BlockedPaths) RegistryEx.DeleteValue(path, guid.ToString("B"));
            }
            else
            {
                //与Win11菜单统一，写入当前用户的 Shell Extensions\Blocked 进行屏蔽
                Win11Menu.SetNewMenuItemBlocked(guid.ToString("B").ToUpperInvariant(), true, GuidInfo.GetText(guid));
            }
        }

        public static bool IsGuidBlocked(Guid guid)
        {
            foreach(string path in GuidBlockedPaths.BlockedPaths)
            {
                try
                {
                    using(RegistryKey key = RegistryEx.GetRegistryKey(path))
                    {
                        if(key?.GetValue(guid.ToString("B")) != null) return true;
                    }
                }
                catch { }
            }
            return false;
        }

        private static ShellMenuEntry CreateRuleEntry(string title, System.Drawing.Image image, string tip,
            RegRule[] rules, bool restartExplorer)
        {
            return new ShellMenuEntry
            {
                Kind = ShellEntryKind.Rule,
                Title = title,
                ToolTip = tip,
                Icon = IconHelper.FromImage(image),
                Rules = rules,
                RestartExplorer = restartExplorer,
                IsVisible = GetRuleVisible(rules)
            };
        }

        public static RegRule[] CustomFolderRules() => new[]
        {
            new RegRule { RegPath = LM_SMWCPE, ValueName = "NoCustomizeThisFolder", TurnOnValue = null, TurnOffValue = 1 },
            new RegRule { RegPath = LM_SMWCPE, ValueName = "NoCustomizeWebView", TurnOnValue = null, TurnOffValue = 1 },
            new RegRule { RegPath = CU_SMWCPE, ValueName = "NoCustomizeThisFolder", TurnOnValue = null, TurnOffValue = 1 },
            new RegRule { RegPath = CU_SMWCPE, ValueName = "NoCustomizeWebView", TurnOnValue = null, TurnOffValue = 1 }
        };

        public static RegRule[] NetworkDriveRules() => new[]
        {
            new RegRule { RegPath = LM_SMWCPE, ValueName = "NoNetConnectDisconnect", TurnOnValue = null, TurnOffValue = 1 },
            new RegRule { RegPath = CU_SMWCPE, ValueName = "NoNetConnectDisconnect", TurnOnValue = null, TurnOffValue = 1 }
        };

        public static RegRule[] RecycleBinRules() => new[]
        {
            new RegRule { RegPath = LM_SMWCPE, ValueName = "NoPropertiesRecycleBin", TurnOnValue = null, TurnOffValue = 1 },
            new RegRule { RegPath = CU_SMWCPE, ValueName = "NoPropertiesRecycleBin", TurnOnValue = null, TurnOffValue = 1 }
        };

        public static bool GetRuleVisible(RegRule[] rules)
        {
            for(int i = 0; i < rules.Length; i++)
            {
                RegRule rule = rules[i];
                using(RegistryKey key = RegistryEx.GetRegistryKey(rule.RegPath))
                {
                    string value = key?.GetValue(rule.ValueName)?.ToString().ToLower();
                    string turnOnValue = rule.TurnOnValue?.ToString().ToLower();
                    string turnOffValue = rule.TurnOffValue?.ToString().ToLower();
                    if(value == null || key.GetValueKind(rule.ValueName) != rule.ValueKind)
                    {
                        if(i < rules.Length - 1) continue;
                    }
                    if(value == turnOnValue) return true;
                    if(value == turnOffValue) return false;
                }
            }
            return true;
        }

        public static void SetRuleVisible(RegRule[] rules, bool visible)
        {
            foreach(RegRule rule in rules)
            {
                object data = visible ? rule.TurnOnValue : rule.TurnOffValue;
                if(data != null) Registry.SetValue(rule.RegPath, rule.ValueName, data, rule.ValueKind);
                else RegistryEx.DeleteValue(rule.RegPath, rule.ValueName);
            }
        }

        private static int GetDropEffect()
        {
            string[] paths = { MENUPATH_FILE, MENUPATH_ALLOBJECTS, MENUPATH_FOLDER, MENUPATH_DIRECTORY };
            foreach(string path in paths)
            {
                object value = Registry.GetValue(path, "DefaultDropEffect", null);
                if(value != null)
                {
                    try
                    {
                        switch(Convert.ToInt32(value))
                        {
                            case 1: return 1;
                            case 2: return 2;
                            case 4: return 4;
                        }
                    }
                    catch { }
                }
            }
            return 0;
        }

        public static void SetDropEffect(int effect)
        {
            string[] paths = { MENUPATH_FILE, MENUPATH_ALLOBJECTS, MENUPATH_FOLDER, MENUPATH_DIRECTORY };
            object data = effect == 1 ? 1 : effect == 2 ? 2 : effect == 4 ? 4 : 0;
            foreach(string path in paths) Registry.SetValue(path, "DefaultDropEffect", data, RegistryValueKind.DWord);
        }

        public static string GetDropEffectName()
        {
            switch(GetDropEffect())
            {
                case 1: return DropEffectNames[1];
                case 2: return DropEffectNames[2];
                case 4: return DropEffectNames[3];
                default: return DropEffectNames[0];
            }
        }

        // ===== Shell 项读取与修改 =====

        private static string GetShellCommand(string regPath)
            => Registry.GetValue($@"{regPath}\command", "", null)?.ToString();

        public static bool IsShellMultiItem(string regPath)
        {
            object value = Registry.GetValue(regPath, "SubCommands", null);
            if(value != null) return true;
            value = Registry.GetValue(regPath, "ExtendedSubCommandsKey", null);
            return !string.IsNullOrEmpty(value?.ToString());
        }

        private static string GetShellItemText(string regPath, string keyName, bool isMulti)
        {
            // 菜单名称优先级别：MUIVerb > 默认值 > 特殊键值名 > 项名
            List<string> valueNames = new List<string> { "MUIVerb" };
            if(!isMulti) valueNames.Add("");
            foreach(string valueName in valueNames)
            {
                string name = Registry.GetValue(regPath, valueName, null)?.ToString();
                if(string.IsNullOrEmpty(name)) continue;
                name = ResourceString.GetDirectString(name);
                if(!string.IsNullOrEmpty(name)) return name;
            }
            if(DefaultNameIndexs.TryGetValue(keyName, out int index))
            {
                string name = ResourceString.GetDirectString($"@windows.storage.dll,-{index}");
                if(!string.IsNullOrEmpty(name)) return name;
            }
            return keyName;
        }

        private static bool IsShellVisible(string regPath, bool isSubItem)
        {
            if(Convert.ToInt32(Registry.GetValue(regPath, "HideBasedOnVelocityId", 0)) == HideVelocityId) return false;
            if(!isSubItem)
            {
                if(Registry.GetValue(regPath, "LegacyDisable", null) != null) return false;
                if(Registry.GetValue(regPath, "ProgrammaticAccessOnly", null) != null) return false;
                if(Convert.ToInt32(Registry.GetValue(regPath, "CommandFlags", 0)) % 16 >= 8) return false;
            }
            return true;
        }

        public static void SetShellVisible(string regPath, bool visible, bool isSubItem, bool showAsDisabledIfHidden)
        {
            void DeleteHideValues()
            {
                RegistryEx.DeleteValue(regPath, "LegacyDisable");
                RegistryEx.DeleteValue(regPath, "ProgrammaticAccessOnly");
                if(Convert.ToInt32(Registry.GetValue(regPath, "CommandFlags", 0)) % 16 >= 8)
                {
                    RegistryEx.DeleteValue(regPath, "CommandFlags");
                }
            }

            if(visible)
            {
                RegistryEx.DeleteValue(regPath, "HideBasedOnVelocityId");
                DeleteHideValues();
            }
            else
            {
                Registry.SetValue(regPath, "HideBasedOnVelocityId", HideVelocityId);
                if(!isSubItem)
                {
                    // LegacyDisable 作用于文件夹的“在新窗口中打开”时会使 Win+E 异常，跳过该键值
                    if(!regPath.StartsWith(OpenInNewWindowPath, StringComparison.OrdinalIgnoreCase))
                    {
                        Registry.SetValue(regPath, "LegacyDisable", string.Empty);
                    }
                    Registry.SetValue(regPath, "ProgrammaticAccessOnly", string.Empty);
                }
                if(showAsDisabledIfHidden) DeleteHideValues();
            }
        }

        public static void SetShellFlag(string regPath, string valueName, bool value)
        {
            if(value) Registry.SetValue(regPath, valueName, string.Empty);
            else RegistryEx.DeleteValue(regPath, valueName);
        }

        public static void SetShellPosition(string regPath, string position)
        {
            if(string.IsNullOrEmpty(position) || position == "default") RegistryEx.DeleteValue(regPath, "Position");
            else Registry.SetValue(regPath, "Position", position);
        }

        public static void SetShellIcon(string regPath, string iconLocation)
        {
            if(iconLocation != null) Registry.SetValue(regPath, "Icon", iconLocation);
            else RegistryEx.DeleteValue(regPath, "Icon");
        }

        public static void SetShellShield(string regPath, bool value)
        {
            if(value) Registry.SetValue(regPath, "HasLUAShield", string.Empty);
            else RegistryEx.DeleteValue(regPath, "HasLUAShield");
        }

        public static void SetShellCommand(string regPath, string command)
        {
            Registry.SetValue($@"{regPath}\command", "", command);
        }

        public static ImageSource GetShellIcon(string regPath)
        {
            string iconLocation = Registry.GetValue(regPath, "Icon", null)?.ToString();
            bool hasShield = Registry.GetValue(regPath, "HasLUAShield", null) != null;
            Guid guid = GetShellGuid(regPath);
            string itemFilePath = GuidInfo.GetFilePath(guid) ?? ObjectPath.ExtractFilePath(GetShellCommand(regPath));
            Icon icon = null;
            string iconPath = null;
            int iconIndex = 0;
            if(iconLocation != null)
            {
                icon = ResourceIcon.GetIcon(iconLocation, out iconPath, out iconIndex);
                if(icon == null && string.Equals(Path.GetExtension(iconPath), ".exe", StringComparison.OrdinalIgnoreCase))
                {
                    icon = ResourceIcon.GetIcon(iconPath = "imageres.dll", iconIndex = -15);
                }
            }
            else if(hasShield) icon = ResourceIcon.GetIcon("imageres.dll", -78);
            else if(!string.IsNullOrEmpty(itemFilePath)) icon = ResourceIcon.GetIcon(itemFilePath, 0);
            if(icon == null && !string.IsNullOrEmpty(itemFilePath)) icon = ResourceIcon.GetExtensionIcon(itemFilePath);
            if(icon == null) icon = ResourceIcon.GetIcon("imageres.dll", -2);
            if(icon == null) return null;
            using(icon) return IconHelper.FromIcon(icon);
        }

        private static Guid GetShellGuid(string regPath)
        {
            (string Path, string ValueName)[] items =
            {
                ($@"{regPath}\command", "DelegateExecute"),
                ($@"{regPath}\DropTarget", "CLSID"),
                (regPath, "ExplorerCommandHandler")
            };
            foreach(var item in items)
            {
                string value = Registry.GetValue(item.Path, item.ValueName, null)?.ToString();
                if(GuidEx.TryParse(value, out Guid guid)) return guid;
            }
            return Guid.Empty;
        }

        public static void ResolveIconLocation(string iconLocation, out string iconPath, out int iconIndex)
        {
            iconPath = iconLocation;
            iconIndex = 0;
            if(string.IsNullOrWhiteSpace(iconLocation)) return;
            int index = iconLocation.LastIndexOf(',');
            if(index > 0 && int.TryParse(iconLocation.Substring(index + 1), out int value))
            {
                iconPath = iconLocation.Substring(0, index);
                iconIndex = value;
            }
        }

        // ===== 右键菜单状态快照 =====

        public static ShellEntryState GetState(ShellMenuEntry entry)
        {
            if(entry.Kind == ShellEntryKind.ShellEx)
            {
                return new ShellEntryState
                {
                    IsShellEx = true,
                    Guid = entry.Guid,
                    IsDragDropItem = entry.IsDragDropItem,
                    ItemFilePath = GuidInfo.GetFilePath(entry.Guid),
                    ClsidPath = GuidInfo.GetClsidPath(entry.Guid),
                    BlockGuidChecked = IsGuidBlocked(entry.Guid),
                    IsOpenItem = entry.Guid.Equals(LnkOpenGuid)
                };
            }
            string regPath = entry.RegPath;
            bool isMulti = IsShellMultiItem(regPath);
            string iconLocation = Registry.GetValue(regPath, "Icon", null)?.ToString();
            bool hasShield = Registry.GetValue(regPath, "HasLUAShield", null) != null;
            Guid guid = GetShellGuid(regPath);
            string command = isMulti ? null : GetShellCommand(regPath);
            string itemFilePath = GuidInfo.GetFilePath(guid) ?? ObjectPath.ExtractFilePath(command);
            string iconPath = null;
            int iconIndex = 0;
            if(!string.IsNullOrWhiteSpace(iconLocation)) ResolveIconLocation(iconLocation, out iconPath, out iconIndex);
            else if(hasShield) { iconPath = "imageres.dll"; iconIndex = -78; }
            else if(!string.IsNullOrEmpty(itemFilePath)) { iconPath = itemFilePath; iconIndex = 0; }
            string keyName = entry.KeyName ?? RegistryEx.GetKeyName(regPath);
            return new ShellEntryState
            {
                Guid = guid,
                IsOpenItem = entry.Kind == ShellEntryKind.Shell && keyName.Equals("open", StringComparison.OrdinalIgnoreCase),
                IsMultiItem = isMulti,
                IsSubItem = entry.IsSubItem,
                IsStoreItem = entry.IsStoreItem,
                HasIcon = !string.IsNullOrWhiteSpace(iconLocation) || hasShield,
                HasShield = hasShield,
                IconLocation = iconLocation,
                IconPath = iconPath,
                IconIndex = iconIndex,
                ItemFilePath = itemFilePath,
                Command = command,
                OnlyWithShift = Registry.GetValue(regPath, "Extended", null) != null,
                OnlyInExplorer = Registry.GetValue(regPath, "OnlyInBrowserWindow", null) != null,
                NoWorkingDirectory = Registry.GetValue(regPath, "NoWorkingDirectory", null) != null,
                NeverDefault = Registry.GetValue(regPath, "NeverDefault", null) != null,
                ShowAsDisabledIfHidden = Registry.GetValue(regPath, "ShowAsDisabledIfHidden", null) != null,
                Position = Registry.GetValue(regPath, "Position", null)?.ToString()?.ToLower(),
                ClsidPath = GuidInfo.GetClsidPath(guid)
            };
        }

        // ===== 新建 / 删除 =====

        /// <summary>公共引用（CommandStore）中可复制的 Shell 项，受“隐藏系统商店项”设置过滤</summary>
        public static List<ShellMenuEntry> LoadStoreItems()
        {
            List<ShellMenuEntry> list = new List<ShellMenuEntry>();
            try
            {
                using(RegistryKey key = RegistryEx.GetRegistryKey(CommandStorePath))
                {
                    if(key == null) return list;
                    foreach(string keyName in key.GetSubKeyNames())
                    {
                        if(AppConfig.HideSysStoreItems
                            && keyName.StartsWith("Windows.", StringComparison.OrdinalIgnoreCase)) continue;
                        try { list.Add(CreateShellEntry($@"{CommandStorePath}\{keyName}", true)); }
                        catch { }
                    }
                }
            }
            catch { }
            return list;
        }

        /// <summary>把公共引用中的项复制到当前场景的 shell 下（同名时自动加序号）</summary>
        public static void CopyStoreItems(string scenePath, IEnumerable<string> keyNames)
        {
            string shellPath = GetShellPath(scenePath);
            foreach(string keyName in keyNames)
            {
                string srcPath = $@"{CommandStorePath}\{keyName}";
                string dstPath = ObjectPath.GetNewPathWithIndex($@"{shellPath}\{keyName}", ObjectPath.PathType.Registry);
                RegistryEx.CopyTo(srcPath, dstPath);
            }
        }

        public static string AddShellItem(string scenePath, string text, string command, bool isMulti)
            => AddShellItemAt(GetShellPath(scenePath), text, command, isMulti);

        /// <summary>在指定shell键下新建菜单项（同名自动加序号），返回新项注册表路径</summary>
        public static string AddShellItemAt(string shellPath, string text, string command, bool isMulti)
        {
            using(RegistryKey shellKey = RegistryEx.GetRegistryKey(shellPath, true, true))
            {
                string newPath = ObjectPath.GetNewPathWithIndex($@"{shellPath}\Item", ObjectPath.PathType.Registry, 0);
                string keyName = RegistryEx.GetKeyName(newPath);
                using(RegistryKey key = shellKey.CreateSubKey(keyName, true))
                {
                    key.SetValue("MUIVerb", text);
                    if(isMulti) key.SetValue("SubCommands", string.Empty);
                    else if(!string.IsNullOrWhiteSpace(command))
                    {
                        key.CreateSubKey("command", true).SetValue("", command);
                    }
                }
                return newPath;
            }
        }

        public static Dictionary<string, Guid> GetShellExPathAndGuids(string shellExPath, bool isDragDrop)
        {
            Dictionary<string, Guid> dic = new Dictionary<string, Guid>();
            string[] parts = isDragDrop ? DdhParts : CmhParts;
            foreach(string part in parts)
            {
                try
                {
                    using(RegistryKey cmKey = RegistryEx.GetRegistryKey($@"{shellExPath}\{part}"))
                    {
                        if(cmKey == null) continue;
                        foreach(string keyName in cmKey.GetSubKeyNames())
                        {
                            try
                            {
                                using(RegistryKey key = cmKey.OpenSubKey(keyName))
                                {
                                    if(key == null) continue;
                                    if(!GuidEx.TryParse(key.GetValue("")?.ToString(), out Guid guid))
                                    {
                                        GuidEx.TryParse(keyName, out guid);
                                    }
                                    if(!guid.Equals(Guid.Empty) && !dic.ContainsKey(key.Name))
                                    {
                                        dic.Add(key.Name, guid);
                                    }
                                }
                            }
                            catch { continue; }
                        }
                    }
                }
                catch { }
            }
            return dic;
        }

        /// <summary>添加 ShellEx 项，已存在时返回 null</summary>
        public static string AddShellEx(string shellExPath, Guid guid, bool isDragDrop)
        {
            if(GetShellExPathAndGuids(shellExPath, isDragDrop).Values.Contains(guid)) return null;
            string part = isDragDrop ? DdhParts[0] : CmhParts[0];
            string regPath = $@"{shellExPath}\{part}\{guid:B}";
            Registry.SetValue(regPath, "", guid.ToString("B"));
            return regPath;
        }

        public static string SetShellExVisible(ShellMenuEntry entry, bool visible)
        {
            string parent = RegistryEx.GetParentPath(entry.RegPath);
            string shellExPath = RegistryEx.GetParentPath(parent);
            string[] parts = entry.IsDragDropItem ? DdhParts : CmhParts;
            string target = $@"{shellExPath}\{(visible ? parts[0] : parts[1])}\{entry.KeyName}";
            RegistryEx.MoveTo(entry.RegPath, target);
            entry.RegPath = target;
            return target;
        }

        public static void DeleteEntry(ShellMenuEntry entry)
        {
            if(entry.Kind == ShellEntryKind.Shell)
            {
                RegistryEx.DeleteKeyTree(entry.RegPath, true);
            }
            else if(entry.Kind == ShellEntryKind.ShellEx)
            {
                string parent = RegistryEx.GetParentPath(entry.RegPath);
                string shellExPath = RegistryEx.GetParentPath(parent);
                string[] parts = entry.IsDragDropItem ? DdhParts : CmhParts;
                string other = $@"{shellExPath}\{(entry.IsVisible ? parts[1] : parts[0])}\{entry.KeyName}";
                RegistryEx.DeleteKeyTree(other);
                RegistryEx.DeleteKeyTree(entry.RegPath);
            }
            else if(entry.Kind == ShellEntryKind.Uwp)
            {
                //UWP菜单项属于应用包注册，不能删除PackagedCom键，删除等同屏蔽隐藏
                SetUwpVisible(entry.Guid, false);
            }
        }

        // ===== 多级菜单子项 =====

        /// <summary>多级菜单子项模式：公有（SubCommands按序引用公共命令仓库）或私有（shell子键下的实体项）</summary>
        public enum ShellSubMenuMode
        {
            Public,
            Private
        }

        /// <summary>多级菜单子项（纯数据，后台线程构建）</summary>
        public sealed class ShellSubItemEntry
        {
            public string Title { get; init; }
            public ImageSource Icon { get; init; }
            /// <summary>Shell子项的注册表路径，分隔符与无效项为null</summary>
            public string RegPath { get; init; }
            /// <summary>公有模式下SubCommands列表中的名称，私有模式下为子键名</summary>
            public string KeyName { get; init; }
            public bool IsSeparator { get; init; }
            public bool IsInvalid { get; init; }
            public bool IsMultiItem { get; init; }
            /// <summary>菜单命令，多级菜单为null</summary>
            public string Command { get; init; }

            public bool IsShellItem => !IsSeparator && !IsInvalid;
        }

        /// <summary>获取子项模式；SubCommands为空且shell下无子键时返回null，需询问用户</summary>
        public static ShellSubMenuMode? GetSubMenuMode(string parentPath)
        {
            string value = Registry.GetValue(parentPath, "SubCommands", null)?.ToString();
            if(value != null)
            {
                if(!string.IsNullOrWhiteSpace(value)) return ShellSubMenuMode.Public;
                using(RegistryKey shellKey = RegistryEx.GetRegistryKey($@"{parentPath}\shell"))
                {
                    if(shellKey != null && shellKey.GetSubKeyNames().Length > 0) return ShellSubMenuMode.Private;
                }
                return null;
            }
            return ShellSubMenuMode.Private;
        }

        /// <summary>子项所在的shell键：有ExtendedSubCommandsKey时为其指向的键，否则为父项下的shell</summary>
        public static string GetSubShellPath(string parentPath)
        {
            string sck = Registry.GetValue(parentPath, "ExtendedSubCommandsKey", null)?.ToString();
            return string.IsNullOrWhiteSpace(sck) ? $@"{parentPath}\shell" : $@"{RegistryEx.CLASSES_ROOT}\{sck}\shell";
        }

        /// <summary>子项所处环境路径，用于新建对话框补全命令参数</summary>
        public static string GetSubScenePath(string parentPath)
            => RegistryEx.GetParentPath(RegistryEx.GetParentPath(parentPath));

        /// <summary>公有模式下SubCommands引用的项目名（有序）</summary>
        public static List<string> LoadSubItemOrder(string parentPath)
        {
            List<string> names = new List<string>();
            string value = Registry.GetValue(parentPath, "SubCommands", null)?.ToString() ?? string.Empty;
            foreach(string part in value.Split(';'))
            {
                string name = part.TrimStart();
                if(!string.IsNullOrEmpty(name)) names.Add(name);
            }
            return names;
        }

        public static void SaveSubItemOrder(string parentPath, IEnumerable<string> keyNames)
            => Registry.SetValue(parentPath, "SubCommands", string.Join(";", keyNames.ToArray()));

        /// <summary>加载多级菜单子项列表（有序）</summary>
        public static List<ShellSubItemEntry> LoadSubItems(string parentPath, ShellSubMenuMode mode)
        {
            List<ShellSubItemEntry> list = new List<ShellSubItemEntry>();
            if(mode == ShellSubMenuMode.Public)
            {
                foreach(string keyName in LoadSubItemOrder(parentPath))
                {
                    if(keyName == "|")
                    {
                        list.Add(new ShellSubItemEntry { KeyName = keyName, IsSeparator = true, Title = AppString.Other.Separator });
                        continue;
                    }
                    string regPath = $@"{CommandStorePath}\{keyName}";
                    using(RegistryKey key = RegistryEx.GetRegistryKey(regPath))
                    {
                        if(key == null)
                        {
                            list.Add(new ShellSubItemEntry { KeyName = keyName, IsInvalid = true,
                                Title = $"{AppString.Other.InvalidItem} {keyName}" });
                            continue;
                        }
                    }
                    list.Add(CreateSubItemEntry(regPath, keyName, true));
                }
                return list;
            }

            string shellPath = GetSubShellPath(parentPath);
            using(RegistryKey shellKey = RegistryEx.GetRegistryKey(shellPath))
            {
                if(shellKey == null) return list;
                foreach(string keyName in shellKey.GetSubKeyNames())
                {
                    string regPath = $@"{shellPath}\{keyName}";
                    if(Convert.ToInt32(Registry.GetValue(regPath, "CommandFlags", 0)) % 16 >= 8)
                    {
                        list.Add(new ShellSubItemEntry { KeyName = keyName, RegPath = regPath,
                            IsSeparator = true, Title = AppString.Other.Separator });
                        continue;
                    }
                    //与旧版一致：无名称的子项补写MUIVerb，否则资源管理器不显示
                    if(Registry.GetValue(regPath, "MUIVerb", null) == null
                        && string.IsNullOrEmpty(Registry.GetValue(regPath, "", null)?.ToString()))
                    {
                        Registry.SetValue(regPath, "MUIVerb", keyName);
                    }
                    list.Add(CreateSubItemEntry(regPath, keyName, false));
                }
            }
            return list;
        }

        private static ShellSubItemEntry CreateSubItemEntry(string regPath, string keyName, bool isStore)
        {
            ShellMenuEntry entry = CreateShellEntry(regPath, isStore);
            return new ShellSubItemEntry
            {
                KeyName = keyName,
                RegPath = regPath,
                Title = entry.Title,
                Icon = entry.Icon,
                IsMultiItem = entry.IsMultiItem,
                Command = entry.IsMultiItem ? null : entry.Detail
            };
        }

        /// <summary>母菜单shell键下的兄弟项目，供私有模式"从母菜单复制"</summary>
        public static List<ShellMenuEntry> LoadParentShellItems(string parentShellPath, string excludeKeyName)
        {
            List<ShellMenuEntry> list = new List<ShellMenuEntry>();
            using(RegistryKey shellKey = RegistryEx.GetRegistryKey(parentShellPath))
            {
                if(shellKey == null) return list;
                foreach(string keyName in shellKey.GetSubKeyNames())
                {
                    if(keyName.Equals(excludeKeyName, StringComparison.OrdinalIgnoreCase)) continue;
                    try { list.Add(CreateShellEntry($@"{parentShellPath}\{keyName}", false)); }
                    catch { }
                }
            }
            return list;
        }

        /// <summary>把shell键下的项目复制到目标shell键（同名自动加序号）</summary>
        public static void CopyShellItems(string srcShellPath, string dstShellPath, IEnumerable<string> keyNames)
        {
            foreach(string keyName in keyNames)
            {
                string dstPath = ObjectPath.GetNewPathWithIndex($@"{dstShellPath}\{keyName}", ObjectPath.PathType.Registry);
                RegistryEx.CopyTo($@"{srcShellPath}\{keyName}", dstPath);
            }
        }

        /// <summary>交换两个相邻子项的注册表位置（私有模式排序）</summary>
        public static void MoveShellItems(string regPath1, string regPath2)
        {
            string tempPath = ObjectPath.GetNewPathWithIndex(regPath1, ObjectPath.PathType.Registry);
            RegistryEx.MoveTo(regPath1, tempPath);
            RegistryEx.MoveTo(regPath2, regPath1);
            RegistryEx.MoveTo(tempPath, regPath2);
        }

        /// <summary>私有模式下新建分隔符（CommandFlags低4位为8的空项），返回其注册表路径</summary>
        public static string AddSubItemSeparator(string shellPath, string neighborPath)
        {
            string basePath = string.IsNullOrEmpty(neighborPath) ? $@"{shellPath}\Item" : neighborPath;
            string regPath = ObjectPath.GetNewPathWithIndex(basePath, ObjectPath.PathType.Registry);
            Registry.SetValue(regPath, "CommandFlags", 0x8, RegistryValueKind.DWord);
            return regPath;
        }

        /// <summary>设置子项显示名称（MUIVerb）</summary>
        public static void SetShellText(string regPath, string text)
            => Registry.SetValue(regPath, "MUIVerb", text);

        // ===== 菜单分析 =====

        private static void LoadAnalysis(List<ShellMenuEntry> list)
        {
            if(string.IsNullOrEmpty(CurrentFileObjectPath)) return;

            void AddJump(string title, ImageSource icon, string navKey, Action apply = null)
            {
                list.Add(new ShellMenuEntry
                {
                    Kind = ShellEntryKind.Jump,
                    Title = title,
                    Icon = icon,
                    JumpKey = navKey,
                    JumpAction = apply
                });
            }

            string JumpText(params string[] parts) => string.Join("  ›  ", parts);

            ImageSource IconOf(System.Drawing.Image image) => IconHelper.FromImage(image);
            ImageSource ExtIcon(string extension)
            {
                using(Icon icon = ResourceIcon.GetExtensionIcon(extension))
                {
                    return IconHelper.FromIcon(icon);
                }
            }

            void AddFileItems(string filePath)
            {
                string extension = Path.GetExtension(filePath).ToLower();
                if(extension == string.Empty) extension = ".";
                string perceivedType = GetPerceivedType(extension);
                string perceivedTypeName = GetPerceivedTypeName(perceivedType);
                AddJump(JumpText(AppString.ToolBar.Home, AppString.SideBar.File), IconOf(AppImage.File), "Classic.File");
                AddJump(JumpText(AppString.ToolBar.Home, AppString.SideBar.AllObjects), IconOf(AppImage.AllObjects), "Classic.AllObjects");
                if(extension == ".exe")
                {
                    AddJump(JumpText(AppString.ToolBar.Type, AppString.SideBar.ExeFile), ExtIcon(extension), "Type.ExeFile");
                }
                else
                {
                    AddJump(JumpText(AppString.ToolBar.Type, AppString.SideBar.CustomExtension, extension),
                        ExtIcon(extension), "Type.CustomExtension", () => CurrentExtension = extension);
                }
                if(FileExtension.GetOpenMode(extension) == null)
                {
                    AddJump(JumpText(AppString.ToolBar.Type, AppString.SideBar.UnknownType), IconOf(AppImage.NotFound), "Type.UnknownType");
                }
                if(perceivedType != null)
                {
                    AddJump(JumpText(AppString.ToolBar.Type, AppString.SideBar.PerceivedType, perceivedTypeName),
                        IconOf(AppImage.File), "Type.PerceivedType", () => CurrentPerceivedType = perceivedType);
                }
            }

            void AddDirItems(string dirPath)
            {
                if(!dirPath.EndsWith(":\\"))
                {
                    AddJump(JumpText(AppString.ToolBar.Home, AppString.SideBar.Folder), IconOf(AppImage.Folder), "Classic.Folder");
                    AddJump(JumpText(AppString.ToolBar.Home, AppString.SideBar.Directory), IconOf(AppImage.Directory), "Classic.Directory");
                    AddJump(JumpText(AppString.ToolBar.Home, AppString.SideBar.AllObjects), IconOf(AppImage.AllObjects), "Classic.AllObjects");
                    AddJump(JumpText(AppString.ToolBar.Type, AppString.SideBar.DirectoryType), IconOf(AppImage.Directory), "Type.DirectoryType");
                }
                else
                {
                    AddJump(JumpText(AppString.ToolBar.Home, AppString.SideBar.Folder), IconOf(AppImage.Folder), "Classic.Folder");
                    AddJump(JumpText(AppString.ToolBar.Home, AppString.SideBar.Drive), IconOf(AppImage.Drive), "Classic.Drive");
                }
            }

            if(File.Exists(CurrentFileObjectPath))
            {
                string extension = Path.GetExtension(CurrentFileObjectPath).ToLower();
                if(extension == ".lnk")
                {
                    try
                    {
                        using(ShellLink shellLink = new ShellLink(CurrentFileObjectPath))
                        {
                            string targetPath = shellLink.TargetPath;
                            if(File.Exists(targetPath)) AddFileItems(targetPath);
                            else if(Directory.Exists(targetPath)) AddDirItems(targetPath);
                        }
                    }
                    catch { }
                    AddJump(JumpText(AppString.ToolBar.Type, AppString.SideBar.LnkFile), IconOf(AppImage.LnkFile), "Type.LnkFile");
                }
                else AddFileItems(CurrentFileObjectPath);
            }
            else if(Directory.Exists(CurrentFileObjectPath)) AddDirItems(CurrentFileObjectPath);
        }

        private static ImageSource GetGuidIcon(Guid guid)
        {
            try
            {
                return IconHelper.FromImage(GuidInfo.GetImage(guid));
            }
            catch
            {
                return null;
            }
        }

        /// <summary>读取 regedit 退出后最后停留的注册表项路径</summary>
        public static string ReadRegEditLastKey()
        {
            string lastKey = Registry.GetValue(LASTKEYPATH, "LastKey", string.Empty)?.ToString();
            if(string.IsNullOrEmpty(lastKey)) return null;
            int index = lastKey.IndexOf('\\');
            return index == -1 ? null : lastKey.Substring(index + 1);
        }
    }
}
