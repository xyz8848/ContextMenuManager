using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ContextMenuManager.Methods
{
    /// <summary>语言文件（JSON）数据结构</summary>
    sealed class LanguageFile
    {
        /// <summary>语言代码，如 en-US、zh-CN</summary>
        public string Language { get; set; }

        /// <summary>语言显示名称，如 English、简体中文</summary>
        public string Name { get; set; }

        /// <summary>按分组和键名组织的文本</summary>
        public Dictionary<string, Dictionary<string, string>> Strings { get; set; }

        private static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public string GetString(string section, string key)
        {
            if(Strings.TryGetValue(section, out Dictionary<string, string> keys))
            {
                if(keys.TryGetValue(key, out string value)) return value;
            }
            return null;
        }

        public static LanguageFile LoadFile(string filePath)
        {
            if(!File.Exists(filePath))
            {
                throw new FileNotFoundException($"Language file not found: {filePath}", filePath);
            }
            LanguageFile file = Parse(File.ReadAllText(filePath), Path.GetFileName(filePath));
            //文件名即语言代码，须与JSON内的language字段一致，否则配置按文件名加载时无法对应到正确的语言
            string code = Path.GetFileNameWithoutExtension(filePath);
            if(!string.Equals(code, file.Language, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"Invalid language file \"{Path.GetFileName(filePath)}\": " +
                    $"file name \"{code}\" does not match the \"language\" field \"{file.Language}\".");
            }
            return file;
        }

        public static LanguageFile Parse(string json, string source)
        {
            LanguageFile file;
            try
            {
                file = JsonSerializer.Deserialize<LanguageFile>(json, ReadOptions);
            }
            catch(JsonException ex)
            {
                throw new InvalidDataException($"Invalid language file \"{source}\": {ex.Message}", ex);
            }
            if(file == null)
            {
                throw new InvalidDataException($"Invalid language file \"{source}\": empty content.");
            }
            if(string.IsNullOrWhiteSpace(file.Language))
            {
                throw new InvalidDataException($"Invalid language file \"{source}\": missing \"language\".");
            }
            if(string.IsNullOrWhiteSpace(file.Name))
            {
                throw new InvalidDataException($"Invalid language file \"{source}\": missing \"name\".");
            }
            if(file.Strings == null)
            {
                throw new InvalidDataException($"Invalid language file \"{source}\": missing \"strings\".");
            }
            file.Strings = ToCaseInsensitive(file.Strings);
            return file;
        }

        private static Dictionary<string, Dictionary<string, string>> ToCaseInsensitive(
            Dictionary<string, Dictionary<string, string>> source)
        {
            Dictionary<string, Dictionary<string, string>> result
                = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach(KeyValuePair<string, Dictionary<string, string>> section in source)
            {
                if(result.ContainsKey(section.Key)) continue;
                Dictionary<string, string> keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if(section.Value != null)
                {
                    foreach(KeyValuePair<string, string> pair in section.Value)
                    {
                        if(!keys.ContainsKey(pair.Key)) keys.Add(pair.Key, pair.Value);
                    }
                }
                result.Add(section.Key, keys);
            }
            return result;
        }
    }
}
