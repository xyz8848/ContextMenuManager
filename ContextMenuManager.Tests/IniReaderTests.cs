using BluePointLilac.Methods;
using System;
using System.IO;
using System.Text;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class IniReaderTests : IDisposable
    {
        private readonly string tempDir = Path.Combine(
            Path.GetTempPath(), "cmm-tests-inireader", Guid.NewGuid().ToString("N"));

        public IniReaderTests()
        {
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }

        [Fact]
        public void LoadStringBuilder_Ignores_Comments_And_Keeps_First_Duplicate()
        {
            const string content =
                "; 注释行\r\n" +
                "# 另一个注释\r\n" +
                "[General]\r\n" +
                "Key = first\r\n" +
                "Key = second\r\n" +
                "Url = https://example.com/?a=1\r\n" +
                "NoEqualSignLine\r\n" +
                "[Other]\r\n" +
                "Foo=bar\r\n" +
                "[General]\r\n" +
                "Key = third\r\n";
            IniReader reader = new IniReader(new StringBuilder(content));

            Assert.Equal(new[] { "General", "Other" }, reader.Sections);
            Assert.Equal("first", reader.GetValue("General", "Key"));
            Assert.Equal("https://example.com/?a=1", reader.GetValue("GENERAL", "url"));
            Assert.Equal("bar", reader.GetValue("other", "FOO"));
            Assert.Equal(string.Empty, reader.GetValue("General", "Missing"));
            Assert.Equal(string.Empty, reader.GetValue("Missing", "Key"));
            Assert.False(reader.TryGetValue("General", "Missing", out string missing));
            Assert.Equal(string.Empty, missing);
            Assert.True(reader.TryGetValue("General", "key", out string found));
            Assert.Equal("first", found);
            Assert.Equal(new[] { "Key", "Url" }, reader.GetSectionKeys("General"));
            Assert.Null(reader.GetSectionKeys("Missing"));
        }

        [Fact]
        public void LoadStringBuilder_Empty_Content_Has_No_Sections()
        {
            Assert.Empty(new IniReader(new StringBuilder()).Sections);
            Assert.Empty(new IniReader(new StringBuilder("   \r\n  ")).Sections);
        }

        [Fact]
        public void LoadFile_SaveFile_Preserves_Encoding_And_Applies_Edits()
        {
            string path = Path.Combine(tempDir, "sub", "config.ini");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            byte[] bom = { 0xEF, 0xBB, 0xBF };
            byte[] body = Encoding.UTF8.GetBytes("[General]\r\nLanguage = zh-CN\r\n\r\n");
            File.WriteAllBytes(path, Concat(bom, body));

            IniReader reader = new IniReader(path);
            Assert.Equal("zh-CN", reader.GetValue("general", "language"));

            reader.AddValue("General", "Language", "en-US");
            reader.AddValue("Window", "TopMost", "1");
            reader.SaveFile(path);

            Assert.Equal(bom, ReadFirstBytes(path, 3));
            IniReader reloaded = new IniReader(path);
            Assert.Equal("en-US", reloaded.GetValue("General", "Language"));
            Assert.Equal("1", reloaded.GetValue("Window", "TopMost"));

            Assert.True(reloaded.RemoveKey("GENERAL", "language"));
            Assert.False(reloaded.RemoveKey("GENERAL", "language"));
            Assert.True(reloaded.RemoveSection("window"));
            Assert.False(reloaded.RemoveSection("window"));
            reloaded.SaveFile(path);

            IniReader afterDelete = new IniReader(path);
            //RemoveKey/RemoveSection只改内存，空section在SaveFile后仍会保留
            Assert.Equal(new[] { "General" }, afterDelete.Sections);
            Assert.Empty(afterDelete.GetSectionKeys("General"));
            Assert.Equal(string.Empty, afterDelete.GetValue("General", "Language"));
        }

        private static byte[] Concat(byte[] a, byte[] b)
        {
            byte[] result = new byte[a.Length + b.Length];
            Buffer.BlockCopy(a, 0, result, 0, a.Length);
            Buffer.BlockCopy(b, 0, result, a.Length, b.Length);
            return result;
        }

        private static byte[] ReadFirstBytes(string path, int count)
        {
            byte[] all = File.ReadAllBytes(path);
            byte[] head = new byte[count];
            Buffer.BlockCopy(all, 0, head, 0, count);
            return head;
        }
    }
}
