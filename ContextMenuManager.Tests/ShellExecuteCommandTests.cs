using ContextMenuManager.Methods;
using System;
using System.IO;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class ShellExecuteCommandTests : IDisposable
    {
        private readonly string tempDir = Path.Combine(
            Path.GetTempPath(), "cmm-tests-shellexecute", Guid.NewGuid().ToString("N"));

        public ShellExecuteCommandTests()
        {
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }

        [Fact]
        public void GetCommand_Uses_Explicit_Directory_And_Escapes_Quotes()
        {
            string command = ShellExecuteCommand.GetCommand("notepad.exe", "a\"b", "open", 1, @"C:\Temp");
            Assert.Equal(
                "mshta vbscript:createobject(\"shell.application\").shellexecute" +
                "(\"notepad.exe\",\"a\"\"b\",\"C:\\Temp\",\"open\",1)(close)",
                command);
        }

        [Fact]
        public void GetCommand_Infers_Directory_From_Existing_File()
        {
            string exe = Path.Combine(tempDir, "tool.exe");
            File.WriteAllText(exe, "x");
            string command = ShellExecuteCommand.GetCommand(exe, "", "runas", 0);
            string expectedDir = Path.GetDirectoryName(exe);
            Assert.Equal(
                "mshta vbscript:createobject(\"shell.application\").shellexecute" +
                $"(\"{exe}\",\"\",\"{expectedDir}\",\"runas\",0)(close)",
                command);
        }
    }
}
