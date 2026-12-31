using BluePointLilac.Methods;
using ContextMenuManager.Controls;
using ContextMenuManager.Methods;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media;
using System.Xml;

namespace ContextMenuManager.UI.Services
{
    public enum EnhanceMenuKind { Shell, ShellEx }

    /// <summary>“增强菜单”字典中的一项</summary>
    public sealed class EnhanceMenuEntry
    {
        public EnhanceMenuKind Kind { get; init; }
        /// <summary>Shell 项：该项自身的注册表路径；ShellEx 项为空</summary>
        public string RegPath { get; init; }
        /// <summary>ShellEx 项：形如 HKEY_CLASSES_ROOT\*\ShellEx</summary>
        public string ShellExPath { get; init; }
        public Guid Guid { get; init; }
        public string DefaultKeyName { get; init; }
        public string Title { get; init; }
        public string Tip { get; init; }
        public ImageSource Icon { get; init; }
        public bool IsVisible { get; init; }
        internal XmlElement ItemXE { get; init; }
    }

    /// <summary>增强菜单分组（一个场景）</summary>
    public sealed class EnhanceMenuGroup
    {
        public string RegPath { get; init; }
        public string Title { get; init; }
        public ImageSource Icon { get; init; }
        public List<EnhanceMenuEntry> Items { get; init; }
    }

    /// <summary>“增强菜单”字典的解析与注册表读写（与旧版 EnhanceMenusList / EnhanceShellItem 行为一致）</summary>
    public static class EnhanceMenusService
    {
        public static List<EnhanceMenuGroup> Load(bool useUserDic, string filterScenePath)
        {
            List<EnhanceMenuGroup> groups = new List<EnhanceMenuGroup>();
            XmlDocument doc = XmlDicHelper.EnhanceMenusDic[useUserDic ? 1 : 0];
            if(doc?.DocumentElement == null) return groups;
            foreach(XmlNode xn in doc.DocumentElement.ChildNodes)
            {
                try
                {
                    string text = null;
                    string path = xn.SelectSingleNode("RegPath")?.InnerText;
                    foreach(XmlElement textXE in xn.SelectNodes("Text"))
                    {
                        if(XmlDicHelper.JudgeCulture(textXE)) text = ResourceString.GetDirectString(textXE.GetAttribute("Value"));
                    }
                    if(string.IsNullOrEmpty(path) || string.IsNullOrEmpty(text)) continue;
                    if(!string.IsNullOrEmpty(filterScenePath) && !path.Equals(filterScenePath, StringComparison.OrdinalIgnoreCase)) continue;

                    string iconLocation = xn.SelectSingleNode("Icon")?.InnerText;
                    ImageSource groupIcon = null;
                    using(System.Drawing.Icon icon = ResourceIcon.GetIcon(iconLocation))
                    {
                        if(icon != null) groupIcon = IconHelper.FromIcon(icon);
                    }
                    if(groupIcon == null) groupIcon = IconHelper.FromImage(AppImage.NotFound);

                    List<EnhanceMenuEntry> items = new List<EnhanceMenuEntry>();
                    XmlNode shellXN = xn.SelectSingleNode("Shell");
                    XmlNode shellExXN = xn.SelectSingleNode("ShellEx");
                    if(shellXN != null) LoadShellItems(shellXN, path, items);
                    if(shellExXN != null) LoadShellExItems(shellExXN, path, items);
                    if(items.Count == 0) continue;

                    groups.Add(new EnhanceMenuGroup
                    {
                        RegPath = path,
                        Title = text,
                        Icon = groupIcon,
                        Items = items
                    });
                }
                catch { continue; }
            }
            return groups;
        }

        private static void LoadShellItems(XmlNode shellXN, string groupPath, List<EnhanceMenuEntry> items)
        {
            foreach(XmlElement itemXE in shellXN.SelectNodes("Item"))
            {
                try
                {
                    if(!XmlDicHelper.FileExists(itemXE)) continue;
                    if(!XmlDicHelper.JudgeCulture(itemXE)) continue;
                    if(!XmlDicHelper.JudgeOSVersion(itemXE)) continue;
                    string keyName = itemXE.GetAttribute("KeyName");
                    if(string.IsNullOrWhiteSpace(keyName)) continue;
                    string regPath = $@"{groupPath}\shell\{keyName}";

                    string text = null;
                    ImageSource image = null;
                    foreach(XmlElement szXE in itemXE.SelectNodes("Value/REG_SZ"))
                    {
                        if(!XmlDicHelper.JudgeCulture(szXE)) continue;
                        if(szXE.HasAttribute("MUIVerb")) text = ResourceString.GetDirectString(szXE.GetAttribute("MUIVerb"));
                        if(szXE.HasAttribute("Icon"))
                        {
                            using(System.Drawing.Icon icon = ResourceIcon.GetIcon(szXE.GetAttribute("Icon")))
                            {
                                image = image ?? IconHelper.FromIcon(icon);
                            }
                        }
                        else if(szXE.HasAttribute("HasLUAShield")) image = image ?? IconHelper.FromImage(AppImage.Shield);
                    }
                    if(image == null)
                    {
                        XmlElement cmdXE = (XmlElement)itemXE.SelectSingleNode("SubKey/Command");
                        if(cmdXE != null)
                        {
                            System.Drawing.Icon icon = null;
                            if(cmdXE.HasAttribute("Default"))
                            {
                                string filePath = ObjectPath.ExtractFilePath(cmdXE.GetAttribute("Default"));
                                icon = ResourceIcon.GetIcon(filePath);
                            }
                            else
                            {
                                XmlNode fileXE = cmdXE.SelectSingleNode("FileName");
                                if(fileXE != null)
                                {
                                    string filePath = ObjectPath.ExtractFilePath(fileXE.InnerText);
                                    icon = ResourceIcon.GetIcon(filePath);
                                }
                            }
                            image = IconHelper.FromIcon(icon);
                            icon?.Dispose();
                        }
                    }
                    if(image == null) image = IconHelper.FromImage(AppImage.NotFound);
                    if(string.IsNullOrWhiteSpace(text)) text = keyName;

                    string tip = string.Empty;
                    foreach(XmlElement tipXE in itemXE.SelectNodes("Tip"))
                    {
                        if(XmlDicHelper.JudgeCulture(tipXE)) tip = tipXE.GetAttribute("Value");
                    }
                    if(itemXE.GetElementsByTagName("CreateFile").Count > 0)
                    {
                        if(!string.IsNullOrWhiteSpace(tip)) tip += "\n";
                        tip += AppString.Tip.CommandFiles;
                    }

                    bool visible;
                    using(RegistryKey key = RegistryEx.GetRegistryKey(regPath)) visible = key != null;

                    items.Add(new EnhanceMenuEntry
                    {
                        Kind = EnhanceMenuKind.Shell,
                        RegPath = regPath,
                        Title = text,
                        Tip = tip,
                        Icon = image,
                        IsVisible = visible,
                        ItemXE = itemXE
                    });
                }
                catch { continue; }
            }
        }

        private static void LoadShellExItems(XmlNode shellExXN, string groupPath, List<EnhanceMenuEntry> items)
        {
            foreach(XmlNode itemXN in shellExXN.SelectNodes("Item"))
            {
                try
                {
                    if(!XmlDicHelper.FileExists(itemXN)) continue;
                    if(!XmlDicHelper.JudgeCulture(itemXN)) continue;
                    if(!XmlDicHelper.JudgeOSVersion(itemXN)) continue;
                    if(!GuidEx.TryParse(itemXN.SelectSingleNode("Guid")?.InnerText, out Guid guid)) continue;
                    string shellExPath = $@"{groupPath}\ShellEx";
                    ImageSource image;
                    using(System.Drawing.Icon icon = ResourceIcon.GetIcon(itemXN.SelectSingleNode("Icon")?.InnerText))
                    {
                        image = IconHelper.FromIcon(icon);
                    }
                    if(image == null) image = IconHelper.FromImage(AppImage.SystemFile);
                    string text = null;
                    foreach(XmlNode textXE in itemXN.SelectNodes("Text"))
                    {
                        if(XmlDicHelper.JudgeCulture(textXE)) text = ResourceString.GetDirectString(textXE.InnerText);
                    }
                    if(string.IsNullOrWhiteSpace(text)) text = GuidInfo.GetText(guid);
                    string defaultKeyName = itemXN.SelectSingleNode("KeyName")?.InnerText;
                    if(string.IsNullOrWhiteSpace(defaultKeyName)) defaultKeyName = guid.ToString("B");
                    string tip = string.Empty;
                    foreach(XmlElement tipXE in itemXN.SelectNodes("Tip"))
                    {
                        if(XmlDicHelper.JudgeCulture(tipXE)) tip = tipXE.GetAttribute("Text");
                    }
                    bool visible = ShellMenuService.GetShellExPathAndGuids(shellExPath, false).Values.Contains(guid);

                    items.Add(new EnhanceMenuEntry
                    {
                        Kind = EnhanceMenuKind.ShellEx,
                        ShellExPath = shellExPath,
                        Guid = guid,
                        DefaultKeyName = defaultKeyName,
                        Title = text,
                        Tip = tip,
                        Icon = image,
                        IsVisible = visible,
                        ItemXE = itemXN as XmlElement
                    });
                }
                catch { continue; }
            }
        }

        public static void SetVisible(EnhanceMenuEntry entry, bool visible)
        {
            if(entry.Kind == EnhanceMenuKind.Shell)
            {
                if(visible) WriteSubKeysValue(entry.ItemXE, entry.RegPath);
                else RegistryEx.DeleteKeyTree(entry.RegPath);
            }
            else
            {
                if(visible)
                {
                    string regPath = ObjectPath.GetNewPathWithIndex(
                        $@"{entry.ShellExPath}\ContextMenuHandlers\{entry.DefaultKeyName}", ObjectPath.PathType.Registry);
                    Registry.SetValue(regPath, "", entry.Guid.ToString("B"));
                }
                else
                {
                    Dictionary<string, Guid> dic = ShellMenuService.GetShellExPathAndGuids(entry.ShellExPath, false);
                    foreach(KeyValuePair<string, Guid> kv in dic)
                    {
                        if(kv.Value.Equals(entry.Guid)) RegistryEx.DeleteKeyTree(kv.Key);
                    }
                }
            }
        }

        // ===== 以下为旧版 EnhanceShellItem 的按字典写注册表逻辑 =====

        private static void WriteAttributesValue(XmlNode valueXN, string regPath)
        {
            if(valueXN == null) return;
            if(!XmlDicHelper.FileExists(valueXN)) return;
            if(!XmlDicHelper.JudgeCulture(valueXN)) return;
            if(!XmlDicHelper.JudgeOSVersion(valueXN)) return;
            using(RegistryKey key = RegistryEx.GetRegistryKey(regPath, true, true))
            {
                foreach(XmlNode xn in valueXN.ChildNodes)
                {
                    if(xn is XmlComment) continue;
                    if(!XmlDicHelper.FileExists(xn)) continue;
                    if(!XmlDicHelper.JudgeCulture(xn)) continue;
                    if(!XmlDicHelper.JudgeOSVersion(xn)) continue;
                    foreach(XmlAttribute xa in xn.Attributes)
                    {
                        switch(xn.Name)
                        {
                            case "REG_SZ":
                                key.SetValue(xa.Name, Environment.ExpandEnvironmentVariables(xa.Value), RegistryValueKind.String);
                                break;
                            case "REG_EXPAND_SZ":
                                key.SetValue(xa.Name, xa.Value, RegistryValueKind.ExpandString);
                                break;
                            case "REG_BINARY":
                                key.SetValue(xa.Name, XmlDicHelper.ConvertToBinary(xa.Value), RegistryValueKind.Binary);
                                break;
                            case "REG_DWORD":
                                int num = xa.Value.ToLower().StartsWith("0x") ? 16 : 10;
                                key.SetValue(xa.Name, Convert.ToInt32(xa.Value, num), RegistryValueKind.DWord);
                                break;
                        }
                    }
                }
            }
        }

        private static void WriteSubKeysValue(XmlNode keyXN, string regPath)
        {
            if(keyXN == null) return;
            if(!XmlDicHelper.FileExists(keyXN)) return;
            if(!XmlDicHelper.JudgeCulture(keyXN)) return;
            if(!XmlDicHelper.JudgeOSVersion(keyXN)) return;
            string defaultValue = ((XmlElement)keyXN).GetAttribute("Default");
            if(!string.IsNullOrWhiteSpace(defaultValue))
            {
                defaultValue = Environment.ExpandEnvironmentVariables(defaultValue);
                Registry.SetValue(regPath, "", defaultValue);
            }
            else if(keyXN.Name == "Command")
            {
                //按照规则 Command 节点无默认值则创建文件
                WriteCommandValue(keyXN, regPath);
            }
            WriteAttributesValue(keyXN.SelectSingleNode("Value"), regPath);

            XmlNode subKeyXN = keyXN.SelectSingleNode("SubKey");
            if(subKeyXN != null)
            {
                foreach(XmlNode xn in subKeyXN.ChildNodes)
                {
                    if(xn is XmlComment) continue;
                    WriteSubKeysValue(xn, $@"{regPath}\{xn.Name}");
                }
            }
        }

        private static void WriteCommandValue(XmlNode cmdXE, string regPath)
        {
            XmlElement fnXE = (XmlElement)cmdXE.SelectSingleNode("FileName");
            XmlElement argXE = (XmlElement)cmdXE.SelectSingleNode("Arguments");
            XmlElement seXE = (XmlElement)cmdXE.SelectSingleNode("ShellExecute");

            string command;
            string fileName = fnXE?.InnerText.Trim();
            string arguments = argXE?.InnerText.Trim();
            if(string.IsNullOrEmpty(fileName)) fileName = CreateCommandFile(fnXE);
            if(string.IsNullOrEmpty(arguments)) arguments = CreateCommandFile(argXE);
            fileName = Environment.ExpandEnvironmentVariables(fileName);
            arguments = Environment.ExpandEnvironmentVariables(arguments);
            string prefix = argXE?.GetAttribute("Prefix");
            string suffix = argXE?.GetAttribute("Suffix");
            arguments = prefix + arguments + suffix;
            if(seXE != null)
            {
                string verb = seXE.HasAttribute("Verb") ? seXE.GetAttribute("Verb") : "open";
                int windowStyle = seXE.HasAttribute("WindowStyle") ? Convert.ToInt32(seXE.GetAttribute("WindowStyle")) : 1;
                string directory = Environment.ExpandEnvironmentVariables(seXE.GetAttribute("Directory"));
                command = ShellExecuteDialog.GetCommand(fileName, arguments, verb, windowStyle, directory);
            }
            else
            {
                command = fileName;
                if(arguments != string.Empty) command += $" {arguments}";
            }
            Registry.SetValue(regPath, "", command);
        }

        private static string CreateCommandFile(XmlNode xe)
        {
            string path = string.Empty;
            if(xe == null) return path;
            foreach(XmlElement cfXE in xe.SelectNodes("CreateFile"))
            {
                if(!XmlDicHelper.FileExists(cfXE)) continue;
                if(!XmlDicHelper.JudgeCulture(cfXE)) continue;
                if(!XmlDicHelper.JudgeOSVersion(cfXE)) continue;
                string fileName = cfXE.GetAttribute("FileName");
                string content = cfXE.GetAttribute("Content");
                string extension = Path.GetExtension(fileName).ToLower();
                string filePath = $@"{AppConfig.ProgramsDir}\{fileName}";
                if(path == string.Empty) path = filePath;
                Encoding encoding;
                switch(extension)
                {
                    case ".bat":
                    case ".cmd":
                        encoding = Encoding.Default;
                        break;
                    default:
                        encoding = Encoding.Unicode;
                        break;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                File.Delete(filePath);
                File.WriteAllText(filePath, content, encoding);
            }
            return path;
        }
    }
}
