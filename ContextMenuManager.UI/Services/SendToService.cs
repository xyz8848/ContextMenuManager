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
    public sealed class SendToEntry
    {
        public string FilePath { get; init; }
        public string Title { get; init; }
        public string Detail { get; init; }
        public ImageSource Icon { get; init; }
        public bool IsVisible { get; init; }
        public bool IsShortcut { get; init; }
        public string ItemFilePath { get; init; }
        public string IconLocation { get; init; }
        public string IconPath { get; init; }
        public int IconIndex { get; init; }
        public string TargetPath { get; init; }
        public string Arguments { get; init; }
        public bool RunAsAdministrator { get; init; }
        public bool CanRunAsAdministrator { get; init; }
    }

    /// <summary>“发送到”菜单项（%AppData%\Microsoft\Windows\SendTo 下的文件与快捷方式）</summary>
    public static class SendToService
    {
        public static readonly string SendToPath = Environment.ExpandEnvironmentVariables(@"%AppData%\Microsoft\Windows\SendTo");
        public static readonly string DefaultSendToPath = Environment.ExpandEnvironmentVariables(@"%SystemDrive%\Users\Default\AppData\Roaming\Microsoft\Windows\SendTo");

        private const string LM_SMWCPE = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        private const string CU_SMWCPE = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        private const string LM_SMWCE = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer";
        private const string CU_SMWCE = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer";

        public static RegRule[] SendToDriveRules() => new[]
        {
            new RegRule { RegPath = LM_SMWCPE, ValueName = "NoDrivesInSendToMenu", TurnOnValue = null, TurnOffValue = 1 },
            new RegRule { RegPath = CU_SMWCPE, ValueName = "NoDrivesInSendToMenu", TurnOnValue = null, TurnOffValue = 1 }
        };

        public static RegRule[] DeferBuildSendToRules() => new[]
        {
            new RegRule { RegPath = LM_SMWCE, ValueName = "DelaySendToMenuBuild", TurnOnValue = null, TurnOffValue = 1 },
            new RegRule { RegPath = CU_SMWCE, ValueName = "DelaySendToMenuBuild", TurnOnValue = null, TurnOffValue = 1 }
        };

        public static List<SendToEntry> Load()
        {
            List<SendToEntry> list = new List<SendToEntry>();
            if(!Directory.Exists(SendToPath)) return list;
            foreach(string path in Directory.GetFileSystemEntries(SendToPath))
            {
                if(Path.GetFileName(path).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                try { list.Add(CreateEntry(path)); }
                catch { }
            }
            return list.OrderBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private static SendToEntry CreateEntry(string filePath)
        {
            string extension = Path.GetExtension(filePath);
            bool isShortcut = extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase);
            string targetPath = null;
            string arguments = null;
            string iconLocation = null;
            bool runAsAdmin = false;
            bool canRunAsAdmin = false;

            if(isShortcut)
            {
                using(ShellLink shellLink = new ShellLink(filePath))
                {
                    targetPath = shellLink.TargetPath;
                    arguments = shellLink.Arguments;
                    ShellLink.ICONLOCATION iconLoc = shellLink.IconLocation;
                    string iconPath = iconLoc.IconPath;
                    int iconIndex = iconLoc.IconIndex;
                    if(string.IsNullOrEmpty(iconPath)) iconPath = targetPath;
                    iconLocation = $@"{iconPath},{iconIndex}";
                    runAsAdmin = shellLink.RunAsAdministrator;
                    string targetExtension = Path.GetExtension(targetPath)?.ToLower();
                    canRunAsAdmin = targetExtension == ".exe" || targetExtension == ".bat" || targetExtension == ".cmd";
                }
            }
            else
            {
                try
                {
                    using(RegistryKey root = Registry.ClassesRoot)
                    using(RegistryKey extensionKey = root.OpenSubKey(extension))
                    {
                        string guidPath = extensionKey?.GetValue("")?.ToString();
                        if(!string.IsNullOrEmpty(guidPath))
                        {
                            using(RegistryKey guidKey = root.OpenSubKey($@"{guidPath}\DefaultIcon"))
                            {
                                iconLocation = guidKey?.GetValue("")?.ToString();
                            }
                        }
                    }
                }
                catch { }
            }

            string itemFilePath = GetItemFilePath(filePath, extension, isShortcut, targetPath);
            string title = DesktopIni.GetLocalizedFileNames(filePath, true);
            if(string.IsNullOrEmpty(title)) title = Path.GetFileNameWithoutExtension(filePath);
            if(string.IsNullOrEmpty(title)) title = extension;
            bool visible = (File.GetAttributes(filePath) & FileAttributes.Hidden) != FileAttributes.Hidden;

            Icon icon = ResourceIcon.GetIcon(iconLocation, out string resolvedPath, out int resolvedIndex);
            if(icon == null)
            {
                if(isShortcut)
                {
                    if(File.Exists(itemFilePath)) icon = ResourceIcon.GetExtensionIcon(itemFilePath);
                    else if(Directory.Exists(itemFilePath)) icon = ResourceIcon.GetFolderIcon(itemFilePath);
                }
                if(icon == null) icon = ResourceIcon.GetExtensionIcon(extension);
            }
            ImageSource image;
            using(icon) image = IconHelper.FromIcon(icon);

            return new SendToEntry
            {
                FilePath = filePath,
                Title = title,
                Detail = itemFilePath ?? string.Empty,
                Icon = image,
                IsVisible = visible,
                IsShortcut = isShortcut,
                ItemFilePath = itemFilePath,
                IconLocation = iconLocation,
                IconPath = resolvedPath,
                IconIndex = resolvedIndex,
                TargetPath = targetPath,
                Arguments = arguments,
                RunAsAdministrator = runAsAdmin,
                CanRunAsAdministrator = canRunAsAdmin
            };
        }

        private static string GetItemFilePath(string filePath, string extension, bool isShortcut, string targetPath)
        {
            string path = targetPath;
            if(!isShortcut)
            {
                try
                {
                    using(RegistryKey root = Registry.ClassesRoot)
                    using(RegistryKey extKey = root.OpenSubKey(extension))
                    {
                        string guidPath = extKey?.GetValue("")?.ToString();
                        if(!string.IsNullOrEmpty(guidPath))
                        {
                            using(RegistryKey ipsKey = root.OpenSubKey($@"{guidPath}\InProcServer32"))
                            {
                                path = ipsKey?.GetValue("")?.ToString();
                            }
                        }
                    }
                }
                catch { }
            }
            if(!File.Exists(path) && !Directory.Exists(path)) path = filePath;
            return path;
        }

        public static void SetVisible(string filePath, bool visible)
        {
            FileAttributes attributes = File.GetAttributes(filePath);
            if(visible) attributes &= ~FileAttributes.Hidden;
            else attributes |= FileAttributes.Hidden;
            File.SetAttributes(filePath, attributes);
        }

        public static void SetText(string filePath, string text)
        {
            DesktopIni.SetLocalizedFileNames(filePath, text);
        }

        public static void SetIcon(string filePath, string iconPath, int iconIndex, bool isShortcut)
        {
            if(isShortcut)
            {
                using(ShellLink shellLink = new ShellLink(filePath))
                {
                    shellLink.IconLocation = new ShellLink.ICONLOCATION { IconPath = iconPath, IconIndex = iconIndex };
                    shellLink.Save();
                }
            }
            else
            {
                string extension = Path.GetExtension(filePath);
                using(RegistryKey root = Registry.ClassesRoot)
                using(RegistryKey extensionKey = root.OpenSubKey(extension))
                {
                    string guidPath = extensionKey?.GetValue("")?.ToString();
                    if(string.IsNullOrEmpty(guidPath)) return;
                    string regPath = $@"{root.Name}\{guidPath}\DefaultIcon";
                    RegTrustedInstaller.ExecuteWithFullControl(regPath, () => Registry.SetValue(regPath, "", $"{iconPath},{iconIndex}"));
                }
            }
        }

        public static void SetRunAsAdministrator(string filePath, bool value)
        {
            using(ShellLink shellLink = new ShellLink(filePath))
            {
                shellLink.RunAsAdministrator = value;
                shellLink.Save();
            }
        }

        public static void SetCommand(string filePath, string command, string arguments)
        {
            using(ShellLink shellLink = new ShellLink(filePath))
            {
                shellLink.TargetPath = command;
                shellLink.Arguments = arguments;
                shellLink.Save();
            }
        }

        public static void Delete(string filePath)
        {
            File.Delete(filePath);
            DesktopIni.DeleteLocalizedFileNames(filePath);
        }

        public static string CreateShortcut(string itemText, string targetPath, string arguments)
        {
            string lnkPath = $@"{SendToPath}\{ObjectPath.RemoveIllegalChars(itemText)}.lnk";
            lnkPath = ObjectPath.GetNewPathWithIndex(lnkPath, ObjectPath.PathType.File);
            using(ShellLink shellLink = new ShellLink(lnkPath))
            {
                shellLink.TargetPath = targetPath;
                shellLink.WorkingDirectory = Path.GetDirectoryName(targetPath);
                shellLink.Arguments = arguments;
                shellLink.Save();
            }
            DesktopIni.SetLocalizedFileNames(lnkPath, itemText);
            return lnkPath;
        }

        public static void RestoreDefault()
        {
            //删除用户目录前先完整备份，避免误操作无法找回
            AppBackup.BackUpDirectory(SendToPath, "SendTo");
            File.SetAttributes(SendToPath, FileAttributes.Normal);
            if(Directory.Exists(SendToPath)) Directory.Delete(SendToPath, true);
            Directory.CreateDirectory(SendToPath);
            File.SetAttributes(SendToPath, File.GetAttributes(DefaultSendToPath));
            foreach(string srcPath in Directory.GetFiles(DefaultSendToPath))
            {
                string dstPath = $@"{SendToPath}\{Path.GetFileName(srcPath)}";
                File.Copy(srcPath, dstPath);
            }
        }
    }
}
