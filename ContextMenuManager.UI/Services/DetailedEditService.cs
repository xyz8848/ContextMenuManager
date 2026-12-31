using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Xml;
using Drawing = System.Drawing;

namespace ContextMenuManager.UI.Services
{
    public enum DetailedEditRuleKind { Visible, Number, String }

    /// <summary>详细编辑规则：读写单个菜单设置项的值</summary>
    public abstract class DetailedEditRule
    {
        protected DetailedEditRule(string regPath, string valueName)
        {
            RegPath = regPath;
            ValueName = valueName;
        }

        public string RegPath { get; }
        public string ValueName { get; }
        public abstract object GetValue();
        public abstract void SetValue(object value);
    }

    public sealed class VisibleRegRule : DetailedEditRule
    {
        public sealed class RegRule
        {
            public string RegPath { get; set; }
            public string ValueName { get; set; }
            public RegistryValueKind ValueKind { get; set; }
            public object TurnOnValue { get; set; }
            public object TurnOffValue { get; set; }
        }

        public VisibleRegRule(RegRule[] rules)
            : base(rules.Length > 0 ? rules[0].RegPath : null, rules.Length > 0 ? rules[0].ValueName : null)
        {
            Rules = rules;
        }

        public RegRule[] Rules { get; }

        public override object GetValue()
        {
            for(int i = 0; i < Rules.Length; i++)
            {
                RegRule rule = Rules[i];
                using(RegistryKey key = RegistryEx.GetRegistryKey(rule.RegPath))
                {
                    string value = key?.GetValue(rule.ValueName)?.ToString().ToLower();
                    string turnOnValue = rule.TurnOnValue?.ToString().ToLower();
                    string turnOffValue = rule.TurnOffValue?.ToString().ToLower();
                    if(value == null || key.GetValueKind(rule.ValueName) != rule.ValueKind)
                    {
                        if(i < Rules.Length - 1) continue;
                    }
                    if(value == turnOnValue) return true;
                    if(value == turnOffValue) return false;
                }
            }
            return true;
        }

        public override void SetValue(object value)
        {
            bool visible = (bool)value;
            foreach(RegRule rule in Rules)
            {
                object data = visible ? rule.TurnOnValue : rule.TurnOffValue;
                if(data != null)
                {
                    Registry.SetValue(rule.RegPath, rule.ValueName, data, rule.ValueKind);
                }
                else
                {
                    RegistryEx.DeleteValue(rule.RegPath, rule.ValueName);
                }
            }
        }
    }

    public sealed class NumberRegRule : DetailedEditRule
    {
        public NumberRegRule(string regPath, string valueName, RegistryValueKind valueKind,
            int minValue, int maxValue, int defaultValue)
            : base(regPath, valueName)
        {
            ValueKind = valueKind;
            MinValue = minValue;
            MaxValue = maxValue;
            DefaultValue = defaultValue;
        }

        public RegistryValueKind ValueKind { get; }
        public int MinValue { get; }
        public int MaxValue { get; }
        public int DefaultValue { get; }

        public override object GetValue()
        {
            object value = Registry.GetValue(RegPath, ValueName, null);
            if(value == null) return DefaultValue;
            int num;
            try { num = Convert.ToInt32(value); }
            catch { return DefaultValue; }
            if(num > MaxValue) return MaxValue;
            if(num < MinValue) return MinValue;
            return num;
        }

        public override void SetValue(object value)
        {
            Registry.SetValue(RegPath, ValueName, Convert.ToInt32(value), ValueKind);
        }
    }

    public sealed class StringRegRule : DetailedEditRule
    {
        public StringRegRule(string regPath, string valueName) : base(regPath, valueName) { }

        public override object GetValue()
        {
            return Registry.GetValue(RegPath, ValueName, null)?.ToString();
        }

        public override void SetValue(object value)
        {
            Registry.SetValue(RegPath, ValueName, value?.ToString() ?? string.Empty);
        }
    }

    public sealed class VisibleIniRule : DetailedEditRule
    {
        public VisibleIniRule(string iniPath, string section, string keyName, string turnOnValue, string turnOffValue)
            : base(null, null)
        {
            IniPath = iniPath;
            Section = section;
            KeyName = keyName;
            TurnOnValue = turnOnValue;
            TurnOffValue = turnOffValue;
        }

        public string IniPath { get; }
        public string Section { get; }
        public string KeyName { get; }
        public string TurnOnValue { get; }
        public string TurnOffValue { get; }

        public override object GetValue()
        {
            return new IniWriter(IniPath).GetValue(Section, KeyName) == TurnOnValue;
        }

        public override void SetValue(object value)
        {
            bool visible = (bool)value;
            new IniWriter(IniPath).SetValue(Section, KeyName, visible ? TurnOnValue : TurnOffValue);
        }
    }

    public sealed class NumberIniRule : DetailedEditRule
    {
        public NumberIniRule(string iniPath, string section, string keyName, int defaultValue, int minValue, int maxValue)
            : base(null, null)
        {
            IniPath = iniPath;
            Section = section;
            KeyName = keyName;
            DefaultValue = defaultValue;
            MinValue = minValue;
            MaxValue = maxValue;
        }

        public string IniPath { get; }
        public string Section { get; }
        public string KeyName { get; }
        public int MinValue { get; }
        public int MaxValue { get; }
        public int DefaultValue { get; }

        public override object GetValue()
        {
            string value = new IniWriter(IniPath).GetValue(Section, KeyName);
            if(string.IsNullOrWhiteSpace(value)) return DefaultValue;
            int num;
            try { num = Convert.ToInt32(value); }
            catch { return DefaultValue; }
            if(num > MaxValue) return MaxValue;
            if(num < MinValue) return MinValue;
            return num;
        }

        public override void SetValue(object value)
        {
            new IniWriter(IniPath).SetValue(Section, KeyName, Convert.ToInt32(value).ToString());
        }
    }

    public sealed class StringIniRule : DetailedEditRule
    {
        public StringIniRule(string iniPath, string section, string keyName) : base(null, null)
        {
            IniPath = iniPath;
            Section = section;
            KeyName = keyName;
        }

        public string IniPath { get; }
        public string Section { get; }
        public string KeyName { get; }

        public override object GetValue()
        {
            return new IniWriter(IniPath).GetValue(Section, KeyName);
        }

        public override void SetValue(object value)
        {
            new IniWriter(IniPath).SetValue(Section, KeyName, value?.ToString() ?? string.Empty);
        }
    }

    public sealed class DetailedEditItemData
    {
        public string Title { get; init; }
        public string Tip { get; init; }
        public bool RestartExplorer { get; init; }
        public DetailedEditRuleKind Kind { get; init; }
        public DetailedEditRule Rule { get; init; }
        public object Value { get; init; }
    }

    public sealed class DetailedEditGroupData
    {
        public string Title { get; init; }
        public string GroupPath { get; init; }
        public bool IsIniGroup { get; init; }
        public ImageSource Icon { get; init; }
        public string FilePath { get; init; }
        public string ClsidPath { get; init; }
        public List<DetailedEditItemData> Items { get; init; }
    }

    /// <summary>解析 DetailedEditDic.xml 并读取/写入注册表与 ini 设置</summary>
    public static class DetailedEditService
    {
        public static List<DetailedEditGroupData> Load(bool useUserDic, Guid groupGuid)
        {
            List<DetailedEditGroupData> groups = new List<DetailedEditGroupData>();
            XmlDocument doc = XmlDicHelper.DetailedEditDic[useUserDic ? 1 : 0];
            if(doc?.DocumentElement == null) return groups;

            foreach(XmlNode groupXN in doc.DocumentElement.ChildNodes)
            {
                if(groupXN.NodeType != XmlNodeType.Element) continue;
                try
                {
                    DetailedEditGroupData group = ParseGroup(groupXN, groupGuid);
                    if(group != null) groups.Add(group);
                }
                catch { continue; }
            }
            return groups;
        }

        private static DetailedEditGroupData ParseGroup(XmlNode groupXN, Guid groupGuid)
        {
            List<Guid> guids = new List<Guid>();
            XmlNodeList guidList = groupXN.SelectNodes("Guid");
            foreach(XmlNode guidXN in guidList)
            {
                if(!GuidEx.TryParse(guidXN.InnerText, out Guid guid)) continue;
                if(!File.Exists(GuidInfo.GetFilePath(guid))) continue;
                if(groupGuid != Guid.Empty && groupGuid != guid) continue;
                guids.Add(guid);
            }
            if(guidList.Count > 0 && guids.Count == 0) return null;

            bool isIniGroup = groupXN.SelectSingleNode("IsIniGroup") != null;
            string groupPath = groupXN.SelectSingleNode(isIniGroup ? "FilePath" : "RegPath")?.InnerText;
            ObjectPath.PathType pathType = isIniGroup ? ObjectPath.PathType.File : ObjectPath.PathType.Registry;
            if(pathType == ObjectPath.PathType.File && !string.IsNullOrEmpty(groupPath))
            {
                groupPath = Environment.ExpandEnvironmentVariables(groupPath);
            }

            string title = null;
            foreach(XmlElement textXE in groupXN.SelectNodes("Text"))
            {
                if(XmlDicHelper.JudgeCulture(textXE)) title = ResourceString.GetDirectString(textXE.GetAttribute("Value"));
            }

            ImageSource icon = null;
            if(pathType == ObjectPath.PathType.File)
            {
                if(string.IsNullOrWhiteSpace(title)) title = Path.GetFileNameWithoutExtension(groupPath);
                if(!string.IsNullOrEmpty(groupPath) && File.Exists(groupPath))
                {
                    try
                    {
                        using(Drawing.Icon extIcon = ResourceIcon.GetExtensionIcon(groupPath))
                        {
                            icon = IconHelper.FromIcon(extIcon);
                        }
                    }
                    catch { }
                }
            }

            string filePath = null;
            string clsidPath = null;
            if(guids.Count > 0)
            {
                Guid firstGuid = guids[0];
                if(string.IsNullOrWhiteSpace(title)) title = GuidInfo.GetText(firstGuid);
                try
                {
                    Drawing.Image image = GuidInfo.GetImage(firstGuid);
                    ImageSource source = IconHelper.FromImage(image);
                    if(source != null) icon = source;
                }
                catch { }
                filePath = GuidInfo.GetFilePath(firstGuid);
                clsidPath = GuidInfo.GetClsidPath(firstGuid);
            }

            XmlNode iconXN = groupXN.SelectSingleNode("Icon");
            if(iconXN != null && !string.IsNullOrWhiteSpace(iconXN.InnerText))
            {
                try
                {
                    using(Drawing.Icon customIcon = ResourceIcon.GetIcon(iconXN.InnerText))
                    {
                        if(customIcon != null) icon = IconHelper.FromIcon(customIcon);
                    }
                }
                catch { }
            }

            List<DetailedEditItemData> items = ParseItems(groupXN, isIniGroup, groupPath);
            if(items.Count == 0) return null;

            return new DetailedEditGroupData
            {
                Title = title ?? string.Empty,
                GroupPath = groupPath,
                IsIniGroup = isIniGroup,
                Icon = icon,
                FilePath = filePath,
                ClsidPath = clsidPath,
                Items = items
            };
        }

        private static List<DetailedEditItemData> ParseItems(XmlNode groupXN, bool isIniGroup, string groupPath)
        {
            List<DetailedEditItemData> items = new List<DetailedEditItemData>();
            string GetRuleFullRegPath(string regPath)
            {
                if(string.IsNullOrEmpty(regPath)) regPath = groupPath;
                else if(regPath.StartsWith("\\")) regPath = groupPath + regPath;
                return regPath;
            }

            foreach(XmlElement itemXE in groupXN.SelectNodes("Item"))
            {
                try
                {
                    if(!XmlDicHelper.JudgeOSVersion(itemXE)) continue;

                    string itemText = string.Empty;
                    string itemTip = null;
                    foreach(XmlElement textXE in itemXE.SelectNodes("Text"))
                    {
                        if(XmlDicHelper.JudgeCulture(textXE))
                        {
                            itemText = ResourceString.GetDirectString(textXE.GetAttribute("Value")) ?? string.Empty;
                        }
                    }
                    foreach(XmlElement tipXE in itemXE.SelectNodes("Tip"))
                    {
                        if(XmlDicHelper.JudgeCulture(tipXE)) itemTip = ResourceString.GetDirectString(tipXE.GetAttribute("Value"));
                    }
                    bool restartExplorer = itemXE.SelectSingleNode("RestartExplorer") != null;
                    bool isNumber = itemXE.SelectSingleNode("IsNumberItem") != null;
                    bool isString = itemXE.SelectSingleNode("IsStringItem") != null;

                    int defaultValue = 0, maxValue = 0, minValue = 0;
                    XmlElement numberRuleXE = null;
                    if(isNumber)
                    {
                        numberRuleXE = itemXE.SelectSingleNode("Rule") as XmlElement;
                        if(numberRuleXE == null) continue;
                        defaultValue = numberRuleXE.HasAttribute("Default") ? Convert.ToInt32(numberRuleXE.GetAttribute("Default")) : 0;
                        maxValue = numberRuleXE.HasAttribute("Max") ? Convert.ToInt32(numberRuleXE.GetAttribute("Max")) : int.MaxValue;
                        minValue = numberRuleXE.HasAttribute("Min") ? Convert.ToInt32(numberRuleXE.GetAttribute("Min")) : int.MinValue;
                    }

                    DetailedEditRuleKind kind;
                    DetailedEditRule rule;
                    if(isIniGroup)
                    {
                        XmlElement ruleXE = itemXE.SelectSingleNode("Rule") as XmlElement;
                        if(ruleXE == null) continue;
                        string iniPath = ruleXE.GetAttribute("FilePath");
                        if(string.IsNullOrWhiteSpace(iniPath)) iniPath = groupPath;
                        else iniPath = Environment.ExpandEnvironmentVariables(iniPath);
                        string section = ruleXE.GetAttribute("Section");
                        string keyName = ruleXE.GetAttribute("KeyName");
                        if(isNumber)
                        {
                            kind = DetailedEditRuleKind.Number;
                            rule = new NumberIniRule(iniPath, section, keyName, defaultValue, minValue, maxValue);
                        }
                        else if(isString)
                        {
                            kind = DetailedEditRuleKind.String;
                            rule = new StringIniRule(iniPath, section, keyName);
                        }
                        else
                        {
                            kind = DetailedEditRuleKind.Visible;
                            rule = new VisibleIniRule(iniPath, section, keyName,
                                ruleXE.HasAttribute("On") ? ruleXE.GetAttribute("On") : null,
                                ruleXE.HasAttribute("Off") ? ruleXE.GetAttribute("Off") : null);
                        }
                    }
                    else if(isNumber)
                    {
                        kind = DetailedEditRuleKind.Number;
                        rule = new NumberRegRule(
                            GetRuleFullRegPath(numberRuleXE.GetAttribute("RegPath")),
                            numberRuleXE.GetAttribute("ValueName"),
                            XmlDicHelper.GetValueKind(numberRuleXE.GetAttribute("ValueKind"), RegistryValueKind.DWord),
                            minValue, maxValue, defaultValue);
                    }
                    else if(isString)
                    {
                        XmlElement ruleXE = itemXE.SelectSingleNode("Rule") as XmlElement;
                        if(ruleXE == null) continue;
                        kind = DetailedEditRuleKind.String;
                        rule = new StringRegRule(GetRuleFullRegPath(ruleXE.GetAttribute("RegPath")), ruleXE.GetAttribute("ValueName"));
                    }
                    else
                    {
                        XmlNodeList ruleXNList = itemXE.SelectNodes("Rule");
                        VisibleRegRule.RegRule[] rules = new VisibleRegRule.RegRule[ruleXNList.Count];
                        for(int i = 0; i < ruleXNList.Count; i++)
                        {
                            XmlElement ruleXE = (XmlElement)ruleXNList[i];
                            RegistryValueKind valueKind = XmlDicHelper.GetValueKind(ruleXE.GetAttribute("ValueKind"), RegistryValueKind.DWord);
                            VisibleRegRule.RegRule regRule = new VisibleRegRule.RegRule
                            {
                                RegPath = GetRuleFullRegPath(ruleXE.GetAttribute("RegPath")),
                                ValueName = ruleXE.GetAttribute("ValueName"),
                                ValueKind = valueKind
                            };
                            string turnOn = ruleXE.HasAttribute("On") ? ruleXE.GetAttribute("On") : null;
                            string turnOff = ruleXE.HasAttribute("Off") ? ruleXE.GetAttribute("Off") : null;
                            switch(valueKind)
                            {
                                case RegistryValueKind.Binary:
                                    regRule.TurnOnValue = turnOn != null ? XmlDicHelper.ConvertToBinary(turnOn) : null;
                                    regRule.TurnOffValue = turnOff != null ? XmlDicHelper.ConvertToBinary(turnOff) : null;
                                    break;
                                case RegistryValueKind.DWord:
                                    regRule.TurnOnValue = turnOn == null ? null : (object)Convert.ToInt32(turnOn);
                                    regRule.TurnOffValue = turnOff == null ? null : (object)Convert.ToInt32(turnOff);
                                    break;
                                default:
                                    regRule.TurnOnValue = turnOn;
                                    regRule.TurnOffValue = turnOff;
                                    break;
                            }
                            rules[i] = regRule;
                        }
                        kind = DetailedEditRuleKind.Visible;
                        rule = new VisibleRegRule(rules);
                    }

                    items.Add(new DetailedEditItemData
                    {
                        Title = itemText,
                        Tip = itemTip,
                        RestartExplorer = restartExplorer,
                        Kind = kind,
                        Rule = rule,
                        Value = rule.GetValue()
                    });
                }
                catch { continue; }
            }
            return items;
        }
    }
}
