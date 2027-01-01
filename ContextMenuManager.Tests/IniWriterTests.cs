using BluePointLilac.Methods;
using System;
using System.IO;
using System.Text;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class IniWriterTests : IDisposable
    {
        private readonly string tempDir = Path.Combine(
            Path.GetTempPath(), "cmm-tests-iniwriter", Guid.NewGuid().ToString("N"));

        public IniWriterTests()
        {
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            foreach(string file in Directory.GetFiles(tempDir))
            {
                try { File.SetAttributes(file, FileAttributes.Normal); } catch { }
            }
            try { Directory.Delete(tempDir, true); } catch { }
        }

        [Fact]
        public void SetValue_GetValue_DeleteKey_And_DeleteSection()
        {
            string path = Path.Combine(tempDir, "test.ini");
            File.WriteAllText(path, "[General]\r\nLanguage = zh-CN\r\n\r\n[Window]\r\nTopMost = 0\r\n\r\n[Extra]\r\nA = 1\r\n", Encoding.Unicode);
            IniWriter writer = new IniWriter(path) { DeleteFileWhenEmpty = true };

            Assert.Equal("zh-CN", writer.GetValue("general", "language"));
            Assert.Equal("0", writer.GetValue("Window", "TopMost"));
            Assert.Equal(string.Empty, writer.GetValue("General", "Missing"));
            Assert.Equal(string.Empty, writer.GetValue("Missing", "Key"));

            writer.SetValue("General", "LANGUAGE", "en-US");
            Assert.Equal("en-US", writer.GetValue("General", "Language"));
            //新增键须插入到下一个 section 之前
            writer.SetValue("General", "AutoBackup", 0);
            Assert.Equal("0", writer.GetValue("General", "AutoBackup"));

            IniReader reader = new IniReader(path);
            Assert.Equal("en-US", reader.GetValue("General", "Language"));
            Assert.Equal("0", reader.GetValue("General", "AutoBackup"));
            Assert.Equal("0", reader.GetValue("Window", "TopMost"));
            Assert.Equal("1", reader.GetValue("Extra", "A"));

            writer.DeleteKey("General", "language");
            Assert.Equal(string.Empty, writer.GetValue("General", "Language"));
            writer.DeleteSection("Window");
            Assert.Equal(string.Empty, writer.GetValue("Window", "TopMost"));
            Assert.Equal("1", writer.GetValue("Extra", "A"));
        }

        [Fact]
        public void DeleteFileWhenEmpty_Removes_File_When_Last_Section_Deleted()
        {
            string path = Path.Combine(tempDir, "empty.ini");
            File.WriteAllText(path, "[General]\r\nKey = Value\r\n", Encoding.Unicode);
            IniWriter writer = new IniWriter(path) { DeleteFileWhenEmpty = true };

            writer.DeleteSection("General");
            Assert.False(File.Exists(path));
        }

        [Fact]
        public void SetValue_Preserves_Encoding_And_ReadOnly_Attribute()
        {
            string path = Path.Combine(tempDir, "readonly.ini");
            byte[] bom = { 0xEF, 0xBB, 0xBF };
            File.WriteAllBytes(path, Concat(bom, Encoding.UTF8.GetBytes("[General]\r\nKey=Old\r\n")));
            File.SetAttributes(path, FileAttributes.ReadOnly);

            IniWriter writer = new IniWriter(path);
            writer.SetValue("General", "Key", "New");
            Assert.Equal("New", writer.GetValue("General", "Key"));
            Assert.True((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0);
            Assert.Equal(bom, ReadFirstBytes(path, 3));
        }

        [Fact]
        public void Section_Match_Is_Exact_And_Writes_Leave_No_Temp_Files()
        {
            string path = Path.Combine(tempDir, "sections.ini");
            File.WriteAllText(path, "[GeneralSettings]\r\nKey=Old\r\n", Encoding.Unicode);
            IniWriter writer = new IniWriter(path);

            Assert.Equal(string.Empty, writer.GetValue("General", "Key"));
            writer.SetValue("General", "Key", "New");

            IniReader reader = new IniReader(path);
            Assert.Equal("Old", reader.GetValue("GeneralSettings", "Key"));
            Assert.Equal("New", reader.GetValue("General", "Key"));
            Assert.Empty(Directory.GetFiles(tempDir, "*.tmp"));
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
