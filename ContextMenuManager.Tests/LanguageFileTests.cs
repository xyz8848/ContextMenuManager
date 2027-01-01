using ContextMenuManager.Methods;
using System;
using System.IO;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class LanguageFileTests : IDisposable
    {
        private readonly string tempDir = Path.Combine(
            Path.GetTempPath(), "cmm-tests-language", Guid.NewGuid().ToString("N"));

        public LanguageFileTests()
        {
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }

        /// <summary>语言模板内容为内置英文，按内容language字段命名保存后应能正常加载</summary>
        [Fact]
        public void Template_FileName_Follows_Content_Language()
        {
            string template = ContextMenuManager.Properties.Resources.AppLanguageDic;
            LanguageFile parsed = LanguageFile.Parse(template, "AppLanguageDic.json");
            Assert.Equal("en-US", parsed.Language);

            string matched = Path.Combine(tempDir, $"{parsed.Language}.json");
            File.WriteAllText(matched, template);
            LanguageFile loaded = LanguageFile.LoadFile(matched);
            Assert.Equal("en-US", loaded.Language);

            //按当前区域语言命名(如 zh-CN.json)导致文件名与language字段不一致，加载须报错而不是静默接受
            string mismatched = Path.Combine(tempDir, "zh-CN.json");
            File.WriteAllText(mismatched, template);
            Assert.Throws<InvalidDataException>(() => LanguageFile.LoadFile(mismatched));
        }

        [Fact]
        public void LoadFile_FileName_Match_Is_CaseInsensitive()
        {
            string template = ContextMenuManager.Properties.Resources.AppLanguageDic;
            string path = Path.Combine(tempDir, "en-us.json");
            File.WriteAllText(path, template);
            Assert.Equal("en-US", LanguageFile.LoadFile(path).Language);
        }

        [Theory]
        [InlineData("{")]
        [InlineData("null")]
        [InlineData("{}")]
        [InlineData("{\"language\":\"xx-XX\"}")]
        [InlineData("{\"language\":\"xx-XX\",\"name\":\"Test\"}")]
        public void Parse_Rejects_Invalid_Json_Or_Missing_Required_Fields(string json)
        {
            Assert.Throws<InvalidDataException>(() => LanguageFile.Parse(json, "invalid.json"));
        }

        [Fact]
        public void Parse_Allows_Comments_Trailing_Commas_And_CaseInsensitive_Lookup()
        {
            const string json =
                "{\r\n" +
                "  // 语言元数据\r\n" +
                "  \"language\": \"xx-XX\",\r\n" +
                "  \"name\": \"Test\",\r\n" +
                "  \"strings\": { \"General\": { \"AppName\": \"Custom\", }, },\r\n" +
                "}";
            LanguageFile file = LanguageFile.Parse(json, "xx-XX.json");
            Assert.Equal("xx-XX", file.Language);
            Assert.Equal("Custom", file.GetString("general", "appname"));
            Assert.Null(file.GetString("Missing", "AppName"));
            Assert.Null(file.GetString("General", "Missing"));
        }

        [Fact]
        public void LoadFile_Throws_FileNotFound_When_Missing()
        {
            Assert.Throws<FileNotFoundException>(
                () => LanguageFile.LoadFile(Path.Combine(tempDir, "missing.json")));
        }
    }
}
