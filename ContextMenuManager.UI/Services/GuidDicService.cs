using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System;

namespace ContextMenuManager.UI.Services
{
    /// <summary>用户级 GUID 字典（GuidInfosDic.ini）的读写</summary>
    public static class GuidDicService
    {
        public static bool HasUserEntry(Guid guid)
        {
            try
            {
                IniReader reader = new IniReader(AppConfig.UserGuidInfosDic);
                return !string.IsNullOrWhiteSpace(reader.GetValue(guid.ToString(), "Text"));
            }
            catch
            {
                return false;
            }
        }

        public static void Save(Guid guid, string text, string iconLocation)
        {
            IniWriter writer = new IniWriter
            {
                FilePath = AppConfig.UserGuidInfosDic,
                DeleteFileWhenEmpty = true
            };
            string section = guid.ToString();
            GuidInfo.RemoveDic(guid);
            writer.SetValue(section, "Text", text);
            if(!string.IsNullOrWhiteSpace(iconLocation)) writer.SetValue(section, "Icon", iconLocation);
        }

        public static void Delete(Guid guid)
        {
            IniWriter writer = new IniWriter
            {
                FilePath = AppConfig.UserGuidInfosDic,
                DeleteFileWhenEmpty = true
            };
            writer.DeleteSection(guid.ToString());
            GuidInfo.RemoveDic(guid);
        }
    }
}
