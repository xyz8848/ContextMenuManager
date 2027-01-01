using System;
using System.Collections.Generic;
using System.Reflection;

namespace ContextMenuManager.Methods
{
    static class AppString
    {
        /// <summary>内置基准语言（英文），语言文件缺失的键回退到此处</summary>
        public static LanguageFile BaseLanguage { get; private set; }

        private static LanguageFile UserLanguage;

        /// <summary>显式加载语言文本：用户语言优先，缺失时回退到内置英文基准</summary>
        /// <param name="languagePath">用户语言文件路径，为空时改用languageJson</param>
        /// <param name="languageJson">内嵌语言资源内容，languagePath为空时生效</param>
        public static void Load(string languagePath, string languageJson = null)
        {
            BaseLanguage = LanguageFile.Parse(Properties.Resources.AppLanguageDic, "AppLanguageDic.json");
            UserLanguage = !string.IsNullOrWhiteSpace(languagePath) ? LanguageFile.LoadFile(languagePath)
                : !string.IsNullOrWhiteSpace(languageJson) ? LanguageFile.Parse(languageJson, $"{AppConfig.Language}.json")
                : null;
            List<string> missingKeys = new List<string>();
            foreach(Type type in typeof(AppString).GetNestedTypes())
            {
                foreach(PropertyInfo pi in type.GetProperties())
                {
                    string value = Resolve(type.Name, pi.Name);
                    if(value == null)
                    {
                        missingKeys.Add($"{type.Name}.{pi.Name}");
                        value = string.Empty;
                    }
                    pi.SetValue(null, value, null);
                }
            }
            if(missingKeys.Count > 0)
            {
                throw new InvalidOperationException(
                    "Language resource is incomplete, missing keys: " + string.Join(", ", missingKeys));
            }
        }

        private static string Resolve(string section, string key)
        {
            string value = UserLanguage?.GetString(section, key);
            if(string.IsNullOrWhiteSpace(value)) value = BaseLanguage?.GetString(section, key);
            if(string.IsNullOrWhiteSpace(value)) return null;
            return value;
        }

        /// <summary>常规</summary>
        public static class General
        {
            public static string AppName { get; set; }
            public static string Close { get; set; }
        }

        /// <summary>工具栏</summary>
        public static class ToolBar
        {
            public static string Home { get; set; }
            public static string Win11Menu { get; set; }
            public static string Type { get; set; }
            public static string Rule { get; set; }
            public static string Refresh { get; set; }
            public static string About { get; set; }
        }

        /// <summary>侧边栏</summary>
        public static class SideBar
        {
            public static string File { get; set; }
            public static string Folder { get; set; }
            public static string Directory { get; set; }
            public static string Background { get; set; }
            public static string Desktop { get; set; }
            public static string Drive { get; set; }
            public static string AllObjects { get; set; }
            public static string Computer { get; set; }
            public static string RecycleBin { get; set; }
            public static string Library { get; set; }
            public static string New { get; set; }
            public static string SendTo { get; set; }
            public static string OpenWith { get; set; }
            public static string WinX { get; set; }
            public static string Win11Menu { get; set; }
            public static string Win11NewItems { get; set; }
            public static string LnkFile { get; set; }
            public static string UwpLnk { get; set; }
            public static string ExeFile { get; set; }
            public static string UnknownType { get; set; }
            public static string MenuAnalysis { get; set; }
            public static string CustomExtension { get; set; }
            public static string PerceivedType { get; set; }
            public static string DirectoryType { get; set; }
            public static string EnhanceMenu { get; set; }
            public static string DetailedEdit { get; set; }
            public static string GuidBlocked { get; set; }
            public static string DragDrop { get; set; }
            public static string PublicReferences { get; set; }
            public static string CustomRegPath { get; set; }
            public static string IEMenu { get; set; }
            public static string AppSetting { get; set; }
            public static string AboutApp { get; set; }
            public static string Dictionaries { get; set; }
            public static string AppLanguage { get; set; }
        }

        /// <summary>状态栏</summary>
        public static class StatusBar
        {
            public static string File { get; set; }
            public static string Folder { get; set; }
            public static string Directory { get; set; }
            public static string Background { get; set; }
            public static string Desktop { get; set; }
            public static string Drive { get; set; }
            public static string AllObjects { get; set; }
            public static string Computer { get; set; }
            public static string RecycleBin { get; set; }
            public static string Library { get; set; }
            public static string New { get; set; }
            public static string SendTo { get; set; }
            public static string OpenWith { get; set; }
            public static string WinX { get; set; }
            public static string Win11Menu { get; set; }
            public static string Win11NewItems { get; set; }
            public static string LnkFile { get; set; }
            public static string UwpLnk { get; set; }
            public static string ExeFile { get; set; }
            public static string UnknownType { get; set; }
            public static string MenuAnalysis { get; set; }
            public static string CustomExtension { get; set; }
            public static string PerceivedType { get; set; }
            public static string DirectoryType { get; set; }
            public static string EnhanceMenu { get; set; }
            public static string DetailedEdit { get; set; }
            public static string GuidBlocked { get; set; }
            public static string DragDrop { get; set; }
            public static string PublicReferences { get; set; }
            public static string CustomRegPath { get; set; }
            public static string IEMenu { get; set; }
        }

        /// <summary>程序内右键菜单</summary>
        public static class Menu
        {
            public static string ChangeText { get; set; }
            public static string ItemIcon { get; set; }
            public static string ChangeIcon { get; set; }
            public static string AddIcon { get; set; }
            public static string DeleteIcon { get; set; }
            public static string ShieldIcon { get; set; }
            public static string ItemPosition { get; set; }
            public static string SetDefault { get; set; }
            public static string SetTop { get; set; }
            public static string SetBottom { get; set; }
            public static string OtherAttributes { get; set; }
            public static string OnlyWithShift { get; set; }
            public static string OnlyInExplorer { get; set; }
            public static string NoWorkingDirectory { get; set; }
            public static string NeverDefault { get; set; }
            public static string ShowAsDisabledIfHidden { get; set; }
            public static string Details { get; set; }
            public static string WebSearch { get; set; }
            public static string ChangeCommand { get; set; }
            public static string RunAsAdministrator { get; set; }
            public static string FileProperties { get; set; }
            public static string FileLocation { get; set; }
            public static string RegistryLocation { get; set; }
            public static string ExportRegistry { get; set; }
            public static string Delete { get; set; }
            public static string DeleteReference { get; set; }
            public static string HandleGuid { get; set; }
            public static string CopyGuid { get; set; }
            public static string BlockGuid { get; set; }
            public static string AddGuidDic { get; set; }
            public static string ClsidLocation { get; set; }
            public static string InitialData { get; set; }
            public static string BeforeSeparator { get; set; }
            public static string ChangeGroup { get; set; }
            public static string RestoreDefault { get; set; }
            public static string Edit { get; set; }
            public static string Save { get; set; }
            public static string FoldAll { get; set; }
            public static string UnfoldAll { get; set; }
        }

        /// <summary>对话框子窗口</summary>
        public static class Dialog
        {
            public static string Browse { get; set; }
            public static string Select { get; set; }
            public static string IconIndex { get; set; }
            public static string Program { get; set; }
            public static string AllFiles { get; set; }
            public static string RegistryFile { get; set; }
            public static string ItemText { get; set; }
            public static string ItemCommand { get; set; }
            public static string CommandArguments { get; set; }
            public static string SingleMenu { get; set; }
            public static string MultiMenu { get; set; }
            public static string Public { get; set; }
            public static string Private { get; set; }
            public static string SelectAll { get; set; }
            public static string InputGuid { get; set; }
            public static string AddGuidDic { get; set; }
            public static string DeleteGuidDic { get; set; }
            public static string NoPerceivedType { get; set; }
            public static string TextFile { get; set; }
            public static string DocumentFile { get; set; }
            public static string ImageFile { get; set; }
            public static string VideoFile { get; set; }
            public static string AudioFile { get; set; }
            public static string CompressedFile { get; set; }
            public static string SystemFile { get; set; }
            public static string DocumentDirectory { get; set; }
            public static string ImageDirectory { get; set; }
            public static string VideoDirectory { get; set; }
            public static string AudioDirectory { get; set; }
            public static string EditSubItems { get; set; }
            public static string AddReference { get; set; }
            public static string AddFromParentMenu { get; set; }
            public static string AddSeparator { get; set; }
            public static string DetailedEdit { get; set; }
            public static string CheckReference { get; set; }
            public static string CheckCopy { get; set; }
            public static string SelectExtension { get; set; }
            public static string SelectPerceivedType { get; set; }
            public static string SelectDirectoryType { get; set; }
            public static string SelectNewItemType { get; set; }
            public static string SelectGroup { get; set; }
            public static string SelectObjectType { get; set; }
            public static string SelectDropEffect { get; set; }
            public static string DefaultDropEffect { get; set; }
            public static string CopyDropEffect { get; set; }
            public static string MoveDropEffect { get; set; }
            public static string CreateLinkDropEffect { get; set; }
            public static string Ok { get; set; }
            public static string Cancel { get; set; }
            public static string RestartNow { get; set; }
            public static string Later { get; set; }
        }

        /// <summary>消息</summary>
        public static class Message
        {
            public static string TextCannotBeEmpty { get; set; }
            public static string CommandCannotBeEmpty { get; set; }
            public static string StringParsingFailed { get; set; }
            public static string TextLengthCannotExceed80 { get; set; }
            public static string ConfirmDeletePermanently { get; set; }
            public static string DeleteButCanRestore { get; set; }
            public static string ConfirmDeleteReference { get; set; }
            public static string ConfirmDelete { get; set; }
            public static string ConfirmDeleteReferenced { get; set; }
            public static string ConfirmHideUwp { get; set; }
            public static string CannotAddNewItem { get; set; }
            public static string VistaUnsupportedMulti { get; set; }
            public static string CannotHideSubItem { get; set; }
            public static string UnsupportedFilename { get; set; }
            public static string NoOpenModeExtension { get; set; }
            public static string CannotChangePath { get; set; }
            public static string CopiedToClipboard { get; set; }
            public static string MalformedGuid { get; set; }
            public static string HasBeenAdded { get; set; }
            public static string EditInitialData { get; set; }
            public static string PromptIsOpenItem { get; set; }
            public static string SelectRegPath { get; set; }
            public static string RestartApp { get; set; }
            public static string UpdateInfo { get; set; }
            public static string GoToDownload { get; set; }
            public static string FileNotExists { get; set; }
            public static string FolderNotExists { get; set; }
            public static string VersionIsLatest { get; set; }
            public static string AuthorityProtection { get; set; }
            public static string RestoreDefault { get; set; }
            public static string DeleteGroup { get; set; }
            public static string WebDataReadFailed { get; set; }
            public static string OperationFailed { get; set; }
            public static string InvalidLanguageFallback { get; set; }
            public static string UpdateDataInvalid { get; set; }
            public static string OpenWebUrl { get; set; }
            public static string SelectSubMenuMode { get; set; }
        }

        /// <summary>提示文本</summary>
        public static class Tip
        {
            public static string RestartExplorer { get; set; }
            public static string CustomFolder { get; set; }
            public static string SendToDrive { get; set; }
            public static string BuildSendtoMenu { get; set; }
            public static string EditSubItems { get; set; }
            public static string InvalidItem { get; set; }
            public static string AddSeparator { get; set; }
            public static string AddReference { get; set; }
            public static string AddFromPublic { get; set; }
            public static string AddFromParentMenu { get; set; }
            public static string DeleteGuidDic { get; set; }
            public static string LockNewMenu { get; set; }
            public static string CommandFiles { get; set; }
            public static string CreateGroup { get; set; }
            public static string DropOrSelectObject { get; set; }
            public static string ImmediatelyCheck { get; set; }
            public static string Win11ClassicMenu { get; set; }
            public static string Win11NewMenuItem { get; set; }
        }

        /// <summary>全局搜索</summary>
        public static class Search
        {
            public static string Placeholder { get; set; }
            public static string Loading { get; set; }
            public static string NoResults { get; set; }
            public static string ResultCount { get; set; }
            public static string Clear { get; set; }
        }

        /// <summary>其他文本</summary>
        public static class Other
        {
            public static string CustomFolder { get; set; }
            public static string BuildSendtoMenu { get; set; }
            public static string NewItem { get; set; }
            public static string AddGuidBlockedItem { get; set; }
            public static string CurrentExtension { get; set; }
            public static string CurrentPerceivedType { get; set; }
            public static string CurrentDirectoryType { get; set; }
            public static string CurrentFilePath { get; set; }
            public static string CurrentRegPath { get; set; }
            public static string SelectRegPath { get; set; }
            public static string InvalidItem { get; set; }
            public static string Separator { get; set; }
            public static string LockNewMenu { get; set; }
            public static string RestartExplorer { get; set; }
            public static string WebDictionaries { get; set; }
            public static string SwitchDictionaries { get; set; }
            public static string UserDictionaries { get; set; }
            public static string DictionaryDescription { get; set; }
            public static string GuidInfosDictionary { get; set; }
            public static string UwpMode { get; set; }
            public static string AboutApp { get; set; }
            public static string Dictionaries { get; set; }
            public static string ConfigPath { get; set; }
            public static string AutoBackup { get; set; }
            public static string SetUpdateFrequency { get; set; }
            public static string OnceADay { get; set; }
            public static string OnceAWeek { get; set; }
            public static string OnceAMonth { get; set; }
            public static string OnceASeason { get; set; }
            public static string NeverCheck { get; set; }
            public static string ProtectOpenItem { get; set; }
            public static string WebSearchEngine { get; set; }
            public static string CustomEngine { get; set; }
            public static string SetCustomEngine { get; set; }
            public static string WinXSortable { get; set; }
            public static string Win11ClassicMenu { get; set; }
            public static string Win11CurrentClassic { get; set; }
            public static string Win11CurrentNew { get; set; }
            public static string Win11NoNewMenuItems { get; set; }
            public static string Loading { get; set; }
            public static string NotMigrated { get; set; }
            public static string ShowFilePath { get; set; }
            public static string OpenMoreRegedit { get; set; }
            public static string OpenMoreExplorer { get; set; }
            public static string HideDisabledItems { get; set; }
            public static string HideSysStoreItems { get; set; }
            public static string SetPerceivedType { get; set; }
            public static string SetDefaultDropEffect { get; set; }
            public static string TopMost { get; set; }
        }
    }
}
