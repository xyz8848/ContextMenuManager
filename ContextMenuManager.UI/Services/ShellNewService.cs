using BluePointLilac.Controls;
using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows.Media;
using System.Xml;
using Drawing = System.Drawing;

namespace ContextMenuManager.UI.Services
{
    public sealed class ShellNewItemData
    {
        public string RegPath { get; init; }
        public string Extension { get; init; }
        public string Title { get; init; }
        public ImageSource Icon { get; init; }
        public bool IsVisible { get; init; }
        public bool CanSort { get; init; }
        public bool DefaultBeforeSeparator { get; init; }
        public bool BeforeSeparator { get; init; }
        public bool CanEditData { get; init; }
        public bool CanChangeCommand { get; init; }
        public string Command { get; init; }
        public string InitialData { get; init; }
        public string ItemFilePath { get; init; }
    }

    public sealed class ShellNewLoadResult
    {
        public bool IsLocked { get; init; }
        public List<ShellNewItemData> Items { get; init; }
    }

    /// <summary>“新建”菜单项（ShellNew / -ShellNew）与锁定排序</summary>
    public static class ShellNewService
    {
        public const string ShellNewPath = @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Discardable\PostSetup\ShellNew";
        public const string ClassesValueName = "Classes";

        public static readonly string[] SnParts = { "ShellNew", "-ShellNew" };
        public static readonly string[] UnableSortExtensions = { "Folder", ".library-ms" };
        public static readonly string[] DefaultBeforeSeparatorExtensions = { "Folder", ".library-ms", ".lnk" };
        private static readonly string[] EffectValueNames = { "NullFile", "Data", "FileName", "Directory", "Command" };
        private static readonly string[] UnableEditDataValues = { "Directory", "FileName", "Handler", "Command" };
        private static readonly string[] UnableChangeCommandValues = { "Data", "Directory", "FileName", "Handler" };

        public static ShellNewLoadResult Load()
        {
            bool locked = IsLocked();
            List<string> extensions = new List<string>();
            if(locked)
            {
                object value = Registry.GetValue(ShellNewPath, ClassesValueName, null);
                if(value is string[] classes) extensions.AddRange(classes.Where(name => !string.IsNullOrWhiteSpace(name)));
                else if(value is string single && !string.IsNullOrWhiteSpace(single)) extensions.Add(single);
            }
            else
            {
                extensions.Add("Folder");
                try
                {
                    using(RegistryKey root = Registry.ClassesRoot)
                    {
                        extensions.AddRange(root.GetSubKeyNames().Where(name => name.StartsWith(".")));
                    }
                }
                catch { }
            }

            //不可排序的扩展名固定在最前面
            foreach(string extension in UnableSortExtensions)
            {
                int index = extensions.FindIndex(e => string.Equals(e, extension, StringComparison.OrdinalIgnoreCase));
                if(index <= 0) continue;
                string ext = extensions[index];
                extensions.RemoveAt(index);
                extensions.Insert(0, ext);
            }

            List<ShellNewItemData> items = new List<ShellNewItemData>();
            try
            {
                using(RegistryKey root = Registry.ClassesRoot)
                {
                    foreach(string extension in extensions)
                    {
                        using(RegistryKey extKey = root.OpenSubKey(extension))
                        {
                            if(extKey == null) continue;
                            string defaultOpenMode = extKey.GetValue("")?.ToString();
                            if(string.IsNullOrEmpty(defaultOpenMode) || defaultOpenMode.Length > 255) continue;
                            using(RegistryKey openModeKey = root.OpenSubKey(defaultOpenMode))
                            {
                                if(openModeKey == null) continue;
                                string value1 = ResourceString.GetDirectString(openModeKey.GetValue("FriendlyTypeName")?.ToString());
                                string value2 = openModeKey.GetValue("")?.ToString();
                                if(string.IsNullOrWhiteSpace(value1) && string.IsNullOrWhiteSpace(value2)) continue;
                            }
                            using(RegistryKey tKey = extKey.OpenSubKey(defaultOpenMode))
                            {
                                foreach(string part in SnParts)
                                {
                                    string snPart = tKey != null ? $@"{defaultOpenMode}\{part}" : part;
                                    using(RegistryKey snKey = extKey.OpenSubKey(snPart))
                                    {
                                        if(snKey == null) continue;
                                        if(!EffectValueNames.Any(valueName => snKey.GetValue(valueName) != null)) continue;
                                        try { items.Add(CreateItem(extension, snKey.Name)); }
                                        catch { }
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            return new ShellNewLoadResult { IsLocked = locked, Items = items };
        }

        private static ShellNewItemData CreateItem(string extension, string regPath)
        {
            string defaultOpenMode = GetDefaultOpenMode(extension);
            string defaultOpenModePath = string.IsNullOrEmpty(defaultOpenMode)
                ? null : $@"{RegistryEx.CLASSES_ROOT}\{defaultOpenMode}";

            string title = ResolveTitle(regPath, defaultOpenModePath);

            string itemFilePath = GetItemFilePath(extension);
            string iconLocation = Registry.GetValue(regPath, "IconPath", null)?.ToString();
            if(string.IsNullOrWhiteSpace(iconLocation))
            {
                string openMode = GetOpenMode(extension);
                if(!string.IsNullOrEmpty(openMode))
                {
                    iconLocation = Registry.GetValue($@"{RegistryEx.CLASSES_ROOT}\{openMode}\DefaultIcon", "", null)?.ToString();
                }
            }
            if(string.IsNullOrWhiteSpace(iconLocation)) iconLocation = itemFilePath;

            ImageSource image = null;
            Drawing.Icon icon = null;
            try
            {
                if(string.IsNullOrEmpty(iconLocation) || iconLocation.StartsWith("@"))
                {
                    icon = ResourceIcon.GetExtensionIcon(extension);
                }
                else
                {
                    icon = ResourceIcon.GetIcon(iconLocation, out _, out _);
                    if(icon == null) icon = ResourceIcon.GetIcon("imageres.dll", -2);
                }
                image = IconHelper.FromIcon(icon);
            }
            catch { }
            finally { icon?.Dispose(); }

            bool canEditData = UnableEditDataValues.All(valueName => Registry.GetValue(regPath, valueName, null) == null);
            bool canChangeCommand = UnableChangeCommandValues.All(valueName => Registry.GetValue(regPath, valueName, null) == null);

            return new ShellNewItemData
            {
                RegPath = regPath,
                Extension = extension,
                Title = title ?? extension,
                Icon = image,
                IsVisible = RegistryEx.GetKeyName(regPath).Equals(SnParts[0], StringComparison.OrdinalIgnoreCase),
                CanSort = !UnableSortExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase),
                DefaultBeforeSeparator = DefaultBeforeSeparatorExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase),
                BeforeSeparator = DefaultBeforeSeparatorExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase)
                    || Registry.GetValue($@"{regPath}\Config", "BeforeSeparator", null) != null,
                CanEditData = canEditData,
                CanChangeCommand = canChangeCommand,
                Command = Registry.GetValue(regPath, "Command", null)?.ToString(),
                InitialData = Registry.GetValue(regPath, "Data", null)?.ToString(),
                ItemFilePath = itemFilePath
            };
        }

        private static string ResolveTitle(string regPath, string defaultOpenModePath)
        {
            string name = Registry.GetValue(regPath, "MenuText", null)?.ToString();
            if(name != null && name.StartsWith("@"))
            {
                name = ResourceString.GetDirectString(name);
                if(!string.IsNullOrEmpty(name)) return name;
            }
            if(defaultOpenModePath == null) return null;
            name = Registry.GetValue(defaultOpenModePath, "FriendlyTypeName", null)?.ToString();
            name = ResourceString.GetDirectString(name);
            if(!string.IsNullOrEmpty(name)) return name;
            name = Registry.GetValue(defaultOpenModePath, "", null)?.ToString();
            if(!string.IsNullOrEmpty(name)) return name;
            return null;
        }

        public static string GetOpenMode(string extension)
        {
            try { return FileExtension.GetOpenMode(extension); }
            catch { return null; }
        }

        private static string GetDefaultOpenMode(string extension)
        {
            try
            {
                string mode = Registry.GetValue($@"{RegistryEx.CLASSES_ROOT}\{extension}", "", null)?.ToString();
                return string.IsNullOrWhiteSpace(mode) ? null : mode;
            }
            catch { return null; }
        }

        private static string GetItemFilePath(string extension)
        {
            try
            {
                string filePath = FileExtension.GetExtentionInfo(FileExtension.AssocStr.Executable, extension);
                if(!string.IsNullOrEmpty(filePath) && File.Exists(filePath)) return filePath;
                string openMode = GetOpenMode(extension);
                if(string.IsNullOrEmpty(openMode)) return null;
                string openModePath = $@"{RegistryEx.CLASSES_ROOT}\{openMode}";
                using(RegistryKey oKey = RegistryEx.GetRegistryKey(openModePath))
                {
                    if(oKey == null) return null;
                    using(RegistryKey aKey = oKey.OpenSubKey("Application"))
                    {
                        string uwp = aKey?.GetValue("AppUserModelID")?.ToString();
                        if(uwp != null) return "shell:AppsFolder\\" + uwp;
                    }
                    using(RegistryKey cKey = oKey.OpenSubKey("CLSID"))
                    {
                        string value = cKey?.GetValue("")?.ToString();
                        if(GuidEx.TryParse(value, out Guid guid))
                        {
                            filePath = GuidInfo.GetFilePath(guid);
                            if(filePath != null) return filePath;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        // ===== 锁定与排序 =====

        public static bool IsLocked()
        {
            try
            {
                using(RegistryKey key = RegistryEx.GetRegistryKey(ShellNewPath))
                {
                    if(key == null) return false;
                    RegistrySecurity security = key.GetAccessControl();
                    foreach(RegistryAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                    {
                        if(rule.AccessControlType == AccessControlType.Deny && IsEveryone(rule))
                        {
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        /// <summary>通过SID判断是否为Everyone，避免依赖本地化后的账户名</summary>
        private static bool IsEveryone(RegistryAccessRule rule)
        {
            return rule.IdentityReference is SecurityIdentifier sid
                && sid.IsWellKnown(WellKnownSidType.WorldSid);
        }

        private static void Lock()
        {
            using(RegistryKey exist = RegistryEx.GetRegistryKey(ShellNewPath, true, true)) { }
            using(RegistryKey key = RegistryEx.GetRegistryKey(ShellNewPath,
                RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.ReadPermissions | RegistryRights.ChangePermissions))
            {
                if(key == null) throw new InvalidOperationException("Cannot open the ShellNew registry key.");
                //在现有DACL上追加Deny规则，保留该键原有的显式ACE
                RegistrySecurity security = key.GetAccessControl();
                RegistryAccessRule rule = new RegistryAccessRule(
                    new SecurityIdentifier(WellKnownSidType.WorldSid, null),
                    RegistryRights.Delete | RegistryRights.WriteKey, AccessControlType.Deny);
                security.AddAccessRule(rule);
                key.SetAccessControl(security);
            }
        }

        private static void UnLock()
        {
            using(RegistryKey key = RegistryEx.GetRegistryKey(ShellNewPath,
                RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.ReadPermissions | RegistryRights.ChangePermissions))
            {
                if(key == null) return;
                RegistrySecurity security = key.GetAccessControl();
                List<RegistryAccessRule> denyRules = new List<RegistryAccessRule>();
                foreach(RegistryAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                {
                    if(rule.AccessControlType == AccessControlType.Deny && IsEveryone(rule))
                    {
                        denyRules.Add(rule);
                    }
                }
                if(denyRules.Count == 0) return;
                foreach(RegistryAccessRule rule in denyRules) security.RemoveAccessRule(rule);
                key.SetAccessControl(security);
            }
        }

        private static void WriteClasses(IEnumerable<string> extensions)
        {
            string[] classes = extensions.Where(extension => !string.IsNullOrWhiteSpace(extension)).ToArray();
            using(RegistryKey key = RegistryEx.GetRegistryKey(ShellNewPath, true, true))
            {
                if(key == null) throw new InvalidOperationException("Cannot create the ShellNew registry key.");
                key.SetValue(ClassesValueName, classes, RegistryValueKind.MultiString);
            }
        }

        /// <summary>恢复原始Classes值，用于SetLocked失败回滚</summary>
        private static void RestoreClasses(object original)
        {
            if(original is string[] classes)
            {
                using(RegistryKey key = RegistryEx.GetRegistryKey(ShellNewPath, true, true))
                {
                    key?.SetValue(ClassesValueName, classes, RegistryValueKind.MultiString);
                }
            }
            else if(original is string text)
            {
                using(RegistryKey key = RegistryEx.GetRegistryKey(ShellNewPath, true, true))
                {
                    key?.SetValue(ClassesValueName, text, RegistryValueKind.String);
                }
            }
            else
            {
                using(RegistryKey key = RegistryEx.GetRegistryKey(ShellNewPath, true))
                {
                    key?.DeleteValue(ClassesValueName, false);
                }
            }
        }

        /// <summary>启用/关闭锁定；启用时按当前显示顺序写入 Classes 并锁定注册表权限</summary>
        /// <remarks>中途失败时回滚Classes与ACL，避免留下已写Classes但未加锁的半锁状态</remarks>
        public static void SetLocked(bool locked, IEnumerable<string> orderedExtensions)
        {
            bool wasLocked = IsLocked();
            object originalClasses = Registry.GetValue(ShellNewPath, ClassesValueName, null);
            try
            {
                if(wasLocked) UnLock();
                if(locked)
                {
                    WriteClasses(orderedExtensions);
                    Lock();
                }
            }
            catch
            {
                try
                {
                    //尽量恢复到调用前状态
                    if(IsLocked()) UnLock();
                    RestoreClasses(originalClasses);
                    if(wasLocked) Lock();
                }
                catch { /* 回滚失败保留原始异常 */ }
                throw;
            }
        }

        // ===== 菜单项操作 =====

        public static string GetOppositePath(string regPath)
        {
            bool visible = RegistryEx.GetKeyName(regPath).Equals(SnParts[0], StringComparison.OrdinalIgnoreCase);
            return $@"{RegistryEx.GetParentPath(regPath)}\{(visible ? SnParts[1] : SnParts[0])}";
        }

        public static string SetVisible(string regPath, bool visible)
        {
            string target = $@"{RegistryEx.GetParentPath(regPath)}\{(visible ? SnParts[0] : SnParts[1])}";
            if(string.Equals(regPath, target, StringComparison.OrdinalIgnoreCase)) return regPath;
            RegistryEx.MoveTo(regPath, target);
            return target;
        }

        public static void SetText(string regPath, string extension, string text)
        {
            RegistryEx.DeleteValue(regPath, "MenuText");
            string defaultOpenMode = GetDefaultOpenMode(extension);
            if(string.IsNullOrEmpty(defaultOpenMode)) return;
            Registry.SetValue($@"{RegistryEx.CLASSES_ROOT}\{defaultOpenMode}", "FriendlyTypeName", text);
        }

        public static void SetIcon(string regPath, string iconLocation)
        {
            Registry.SetValue(regPath, "IconPath", iconLocation ?? string.Empty);
        }

        public static void SetCommand(string regPath, string command)
        {
            if(string.IsNullOrWhiteSpace(command))
            {
                if(Registry.GetValue(regPath, "NullFile", null) != null)
                {
                    RegistryEx.DeleteValue(regPath, "Command");
                }
            }
            else
            {
                Registry.SetValue(regPath, "Command", command);
            }
        }

        public static void SetInitialData(string regPath, string value)
        {
            Registry.SetValue(regPath, "Data", value);
        }

        public static void SetBeforeSeparator(string regPath, bool value)
        {
            string configPath = $@"{regPath}\Config";
            if(value)
            {
                Registry.SetValue(configPath, "BeforeSeparator", "");
                return;
            }
            using(RegistryKey snKey = RegistryEx.GetRegistryKey(regPath, true))
            {
                if(snKey == null) return;
                using(RegistryKey cKey = snKey.OpenSubKey("Config", true))
                {
                    if(cKey == null) return;
                    cKey.DeleteValue("BeforeSeparator", false);
                    if(cKey.GetValueNames().Length == 0 && cKey.GetSubKeyNames().Length == 0)
                    {
                        snKey.DeleteSubKey("Config");
                    }
                }
            }
        }

        public static void Delete(string regPath)
        {
            string opposite = GetOppositePath(regPath);
            RegistryEx.DeleteKeyTree(regPath);
            RegistryEx.DeleteKeyTree(opposite);
        }

        // ===== 新增 =====

        /// <summary>获取指定扩展名的内嵌ShellNew模板数据，无匹配模板则返回null</summary>
        public static byte[] GetShellNewData(string extension)
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            foreach(string name in assembly.GetManifestResourceNames())
            {
                if(!name.StartsWith("ShellNew\\", StringComparison.OrdinalIgnoreCase)) continue;
                if(!Path.GetExtension(name).Equals(extension, StringComparison.OrdinalIgnoreCase)) continue;
                using(Stream stream = assembly.GetManifestResourceStream(name))
                using(MemoryStream memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    return memory.ToArray();
                }
            }
            return null;
        }

        public static ShellNewItemData Add(string extension, string openMode, byte[] data)
        {
            using(RegistryKey root = Registry.ClassesRoot)
            {
                using(RegistryKey exKey = root.OpenSubKey(extension, true) ?? root.CreateSubKey(extension, true))
                {
                    if(exKey == null) throw new InvalidOperationException(AppString.Message.NoOpenModeExtension);
                    string defaultOpenMode = exKey.GetValue("")?.ToString();
                    if(string.IsNullOrEmpty(defaultOpenMode) && !string.IsNullOrEmpty(openMode))
                    {
                        exKey.SetValue("", openMode);
                        defaultOpenMode = openMode;
                    }
                    using(RegistryKey snKey = exKey.CreateSubKey("ShellNew", true))
                    {
                        if(snKey == null) throw new InvalidOperationException(extension);
                        if(data != null) snKey.SetValue("Data", data, RegistryValueKind.Binary);
                        else snKey.SetValue("NullFile", "", RegistryValueKind.String);
                        string regPath = snKey.Name;
                        string defaultOpenModePath = string.IsNullOrEmpty(defaultOpenMode)
                            ? null : $@"{RegistryEx.CLASSES_ROOT}\{defaultOpenMode}";
                        if(string.IsNullOrWhiteSpace(ResolveTitle(regPath, defaultOpenModePath)))
                        {
                            string friendly = FileExtension.GetExtentionInfo(FileExtension.AssocStr.FriendlyDocName, extension);
                            if(!string.IsNullOrWhiteSpace(friendly)) SetText(regPath, extension, friendly);
                        }
                        return CreateItem(extension, regPath);
                    }
                }
            }
        }
    }
}
