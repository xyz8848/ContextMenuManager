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
    }
}
