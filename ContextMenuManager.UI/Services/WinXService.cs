using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Media;

namespace ContextMenuManager.UI.Services
{
    public sealed class WinXItemData
    {
        public string FilePath { get; init; }
        public string Title { get; init; }
        public string Detail { get; init; }
        public ImageSource Icon { get; init; }
        public bool IsVisible { get; init; }
        public string TargetPath { get; init; }
        public string Arguments { get; init; }
        public bool RunAsAdministrator { get; init; }
        public bool CanRunAsAdministrator { get; init; }
    }

    public sealed class WinXGroupData
    {
        public string GroupPath { get; init; }
        public string Title { get; init; }
        public ImageSource Icon { get; init; }
        public bool IsVisible { get; init; }
        public List<WinXItemData> Items { get; init; }
    }

    public sealed class WinXLoadResult
    {
        public List<WinXGroupData> Groups { get; set; }
        public bool Sorted { get; set; }
    }

    /// <summary>Win+X 菜单（%LocalAppData%\Microsoft\Windows\WinX 下的分组目录与快捷方式）</summary>
    public static class WinXService
    {
        public static readonly string WinXPath = Environment.ExpandEnvironmentVariables(@"%LocalAppData%\Microsoft\Windows\WinX");
        public static readonly string DefaultWinXPath = Environment.ExpandEnvironmentVariables(@"%SystemDrive%\Users\Default\AppData\Local\Microsoft\Windows\WinX");

        public static WinXLoadResult Load()
        {
            WinXLoadResult result = new WinXLoadResult { Groups = new List<WinXGroupData>() };
            if(!Directory.Exists(WinXPath)) return result;
            bool sorted = false;
            string[] dirPaths = Directory.GetDirectories(WinXPath);
            Array.Reverse(dirPaths);
            foreach(string dirPath in dirPaths)
            {
                string title = Path.GetFileNameWithoutExtension(dirPath);
                ImageSource groupIcon = null;
                using(Icon icon = ResourceIcon.GetFolderIcon(dirPath)) groupIcon = IconHelper.FromIcon(icon);
                bool groupVisible = (File.GetAttributes(dirPath) & FileAttributes.Hidden) != FileAttributes.Hidden;
                string[] lnkPaths;
                if(AppConfig.WinXSortable)
                {
                    lnkPaths = GetSortedPaths(dirPath, out bool flag);
                    if(flag) sorted = true;
                }
                else
                {
                    lnkPaths = Directory.GetFiles(dirPath, "*.lnk");
                    Array.Reverse(lnkPaths);
                }
                List<WinXItemData> items = new List<WinXItemData>();
                foreach(string path in lnkPaths)
                {
                    try { items.Add(CreateItemData(path)); }
                    catch { }
                }
                result.Groups.Add(new WinXGroupData
                {
                    GroupPath = dirPath,
                    Title = title,
                    Icon = groupIcon,
                    IsVisible = groupVisible,
                    Items = items
                });
            }
            result.Sorted = sorted;
            return result;
        }

        private static WinXItemData CreateItemData(string filePath)
        {
            string title;
            string targetPath;
            string arguments;
            bool runAsAdmin;
            ImageSource image = null;
            using(ShellLink shellLink = new ShellLink(filePath))
            {
                title = shellLink.Description?.Trim();
                targetPath = shellLink.TargetPath;
                arguments = shellLink.Arguments;
                runAsAdmin = shellLink.RunAsAdministrator;

                ShellLink.ICONLOCATION iconLocation = shellLink.IconLocation;
                string iconPath = iconLocation.IconPath;
                int iconIndex = iconLocation.IconIndex;
                if(string.IsNullOrEmpty(iconPath)) iconPath = filePath;
                Icon icon = ResourceIcon.GetIcon(iconPath, iconIndex);
                if(icon == null)
                {
                    string path = File.Exists(targetPath) || Directory.Exists(targetPath) ? targetPath : filePath;
                    if(File.Exists(path)) icon = ResourceIcon.GetExtensionIcon(path);
                    else if(Directory.Exists(path)) icon = ResourceIcon.GetFolderIcon(path);
                }
                using(icon) image = IconHelper.FromIcon(icon);
            }
            if(image == null) image = IconHelper.FromImage(AppImage.NotFound);
            if(string.IsNullOrWhiteSpace(title)) title = DesktopIni.GetLocalizedFileNames(filePath, true);
            if(string.IsNullOrWhiteSpace(title)) title = Path.GetFileNameWithoutExtension(filePath);
            string targetExtension = Path.GetExtension(targetPath)?.ToLower();
            bool canRunAsAdmin = targetExtension == ".exe" || targetExtension == ".bat" || targetExtension == ".cmd";
            string detail = targetPath ?? string.Empty;
            if(!string.IsNullOrWhiteSpace(arguments)) detail = string.IsNullOrWhiteSpace(detail) ? arguments : $"{detail} {arguments}";
            return new WinXItemData
            {
                FilePath = filePath,
                Title = title,
                Detail = detail,
                Icon = image,
                IsVisible = (File.GetAttributes(filePath) & FileAttributes.Hidden) != FileAttributes.Hidden,
                TargetPath = targetPath,
                Arguments = arguments,
                RunAsAdministrator = runAsAdmin,
                CanRunAsAdministrator = canRunAsAdmin
            };
        }

        public static string[] GetGroupNames()
        {
            List<string> items = new List<string>();
            if(!Directory.Exists(WinXPath)) return items.ToArray();
            DirectoryInfo winxDi = new DirectoryInfo(WinXPath);
            foreach(DirectoryInfo di in winxDi.GetDirectories()) items.Add(di.Name);
            items.Reverse();
            return items.ToArray();
        }

        private static string[] GetSortedPaths(string groupPath, out bool sorted)
        {
            sorted = false;
            List<string> sortedPaths = new List<string>();
            string[] paths = Directory.GetFiles(groupPath, "*.lnk");
            for(int i = paths.Length - 1; i >= 0; i--)
            {
                string srcPath = paths[i];
                string name = Path.GetFileName(srcPath);
                int index = name.IndexOf(" - ");
                if(index >= 2 && int.TryParse(name.Substring(0, index), out int num) && num == i + 1)
                {
                    sortedPaths.Add(srcPath);
                    continue;
                }
                if(index >= 0) name = name.Substring(index + 3);
                string dstPath = $@"{groupPath}\{(i + 1).ToString().PadLeft(2, '0')} - {name}";
                dstPath = ObjectPath.GetNewPathWithIndex(dstPath, ObjectPath.PathType.File);

                string value;
                using(ShellLink srcLnk = new ShellLink(srcPath))
                {
                    value = srcLnk.Description?.Trim();
                }
                if(string.IsNullOrEmpty(value)) value = DesktopIni.GetLocalizedFileNames(srcPath);
                if(string.IsNullOrEmpty(value)) value = Path.GetFileNameWithoutExtension(name);
                DesktopIni.DeleteLocalizedFileNames(srcPath);
                DesktopIni.SetLocalizedFileNames(dstPath, value);
                File.Move(srcPath, dstPath);
                using(ShellLink dstLnk = new ShellLink(dstPath))
                {
                    dstLnk.Description = value;
                    dstLnk.Save();
                }
                sortedPaths.Add(dstPath);
                sorted = true;
            }
            return sortedPaths.ToArray();
        }

        public static string CreateNewGroup()
        {
            string dirPath = ObjectPath.GetNewPathWithIndex($@"{WinXPath}\Group", ObjectPath.PathType.Directory, 1);
            Directory.CreateDirectory(dirPath);
            string iniPath = $@"{dirPath}\desktop.ini";
            File.WriteAllText(iniPath, string.Empty, Encoding.Unicode);
            File.SetAttributes(dirPath, File.GetAttributes(dirPath) | FileAttributes.ReadOnly);
            File.SetAttributes(iniPath, File.GetAttributes(iniPath) | FileAttributes.Hidden | FileAttributes.System);
            return dirPath;
        }

        public static string CreateItem(string groupName, string itemText, string targetPath, string arguments)
        {
            string dirPath = $@"{WinXPath}\{groupName}";
            string workDir = Path.GetDirectoryName(targetPath);
            string extension = Path.GetExtension(targetPath).ToLower();
            string fileName = Path.GetFileNameWithoutExtension(targetPath);
            int count = Directory.GetFiles(dirPath, "*.lnk").Length;
            string index = (count + 1).ToString().PadLeft(2, '0');
            string lnkName = $"{index} - {fileName}.lnk";
            string lnkPath = $@"{dirPath}\{lnkName}";
            using(ShellLink shellLink = new ShellLink(lnkPath))
            {
                if(extension == ".lnk")
                {
                    File.Copy(targetPath, lnkPath);
                    shellLink.Load();
                }
                else
                {
                    shellLink.TargetPath = targetPath;
                    shellLink.Arguments = arguments;
                    shellLink.WorkingDirectory = workDir;
                }
                shellLink.Description = itemText;
                shellLink.Save();
            }
            DesktopIni.SetLocalizedFileNames(lnkPath, itemText);
            WinXHasher.HashLnk(lnkPath);
            return lnkPath;
        }

        public static void SetText(string filePath, string text)
        {
            using(ShellLink shellLink = new ShellLink(filePath))
            {
                shellLink.Description = text;
                shellLink.Save();
            }
            DesktopIni.SetLocalizedFileNames(filePath, text);
        }

        public static void SetVisible(string filePath, bool visible)
        {
            FileAttributes attributes = File.GetAttributes(filePath);
            if(visible) attributes &= ~FileAttributes.Hidden;
            else attributes |= FileAttributes.Hidden;
            File.SetAttributes(filePath, attributes);
        }

        public static void SetGroupVisible(string groupPath, bool visible)
        {
            FileAttributes attributes = File.GetAttributes(groupPath);
            if(visible) attributes &= ~FileAttributes.Hidden;
            else attributes |= FileAttributes.Hidden;
            File.SetAttributes(groupPath, attributes);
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
            WinXHasher.HashLnk(filePath);
        }

        public static void DeleteItem(string filePath)
        {
            File.Delete(filePath);
            DesktopIni.DeleteLocalizedFileNames(filePath);
        }

        public static string ChangeGroup(string filePath, string targetGroupName)
        {
            string dirPath = $@"{WinXPath}\{targetGroupName}";
            int count = Directory.GetFiles(dirPath, "*.lnk").Length;
            string num = (count + 1).ToString().PadLeft(2, '0');
            string partName = Path.GetFileName(filePath);
            int index = partName.IndexOf(" - ");
            if(index > 0) partName = partName.Substring(index + 3);
            string lnkPath = $@"{dirPath}\{num} - {partName}";
            lnkPath = ObjectPath.GetNewPathWithIndex(lnkPath, ObjectPath.PathType.File);
            string text = DesktopIni.GetLocalizedFileNames(filePath);
            DesktopIni.DeleteLocalizedFileNames(filePath);
            if(!string.IsNullOrEmpty(text)) DesktopIni.SetLocalizedFileNames(lnkPath, text);
            File.Move(filePath, lnkPath);
            return lnkPath;
        }

        /// <summary>交换两个相邻项的文件名序号（保持其他内容不变），用于 Win+X 排序</summary>
        public static void SwapItems(string filePathA, string filePathB, out string newPathA, out string newPathB)
        {
            string fileNameA = Path.GetFileName(filePathA);
            string fileNameB = Path.GetFileName(filePathB);
            string nameA = DesktopIni.GetLocalizedFileNames(filePathA);
            string nameB = DesktopIni.GetLocalizedFileNames(filePathB);
            DesktopIni.DeleteLocalizedFileNames(filePathA);
            DesktopIni.DeleteLocalizedFileNames(filePathB);
            string newNameA = $"{fileNameB.Substring(0, 2)}{fileNameA.Substring(2)}";
            string newNameB = $"{fileNameA.Substring(0, 2)}{fileNameB.Substring(2)}";
            string dirPath = Path.GetDirectoryName(filePathA);
            newPathA = ObjectPath.GetNewPathWithIndex($@"{dirPath}\{newNameA}", ObjectPath.PathType.File);
            newPathB = ObjectPath.GetNewPathWithIndex($@"{dirPath}\{newNameB}", ObjectPath.PathType.File);
            File.Move(filePathA, newPathA);
            File.Move(filePathB, newPathB);
            if(!string.IsNullOrEmpty(nameA)) DesktopIni.SetLocalizedFileNames(newPathA, nameA);
            if(!string.IsNullOrEmpty(nameB)) DesktopIni.SetLocalizedFileNames(newPathB, nameB);
        }

        public static string RenameGroup(string groupPath, string newName)
        {
            string newPath = $@"{WinXPath}\{ObjectPath.RemoveIllegalChars(newName)}";
            Directory.Move(groupPath, newPath);
            return newPath;
        }

        public static string GetDefaultGroupPath(string groupName) => $@"{DefaultWinXPath}\{groupName}";

        public static void RestoreDefaultGroup(string groupPath)
        {
            string groupName = Path.GetFileNameWithoutExtension(groupPath);
            string defaultPath = GetDefaultGroupPath(groupName);
            if(!Directory.Exists(defaultPath)) return;
            File.SetAttributes(groupPath, FileAttributes.Normal);
            Directory.Delete(groupPath, true);
            Directory.CreateDirectory(groupPath);
            File.SetAttributes(groupPath, File.GetAttributes(defaultPath));
            foreach(string srcPath in Directory.GetFiles(defaultPath))
            {
                string dstPath = $@"{groupPath}\{Path.GetFileName(srcPath)}";
                File.Copy(srcPath, dstPath);
            }
        }

        public static void DeleteGroup(string groupPath)
        {
            File.SetAttributes(groupPath, FileAttributes.Normal);
            Directory.Delete(groupPath, true);
        }
    }
}
