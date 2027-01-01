using ContextMenuManager.Methods;
using Microsoft.Win32;
using System;
using System.IO;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class ObjectPathTests : IDisposable
    {
        private readonly string tempDir = Path.Combine(
            Path.GetTempPath(), "cmm-tests-objectpath", Guid.NewGuid().ToString("N"));
        private const string TestRegRoot = @"HKEY_CURRENT_USER\Software\CMMTests\ObjectPath";

        public ObjectPathTests()
        {
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            ObjectPath.FilePathDic.Clear();
            Environment.SetEnvironmentVariable("CMM_TEST_EXE_DIR", null);
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\CMMTests\ObjectPath", false); } catch { }
            try { Directory.Delete(tempDir, true); } catch { }
        }

        [Fact]
        public void RemoveIllegalChars_Strips_Reserved_Characters()
        {
            Assert.Equal("abcdefghij", ObjectPath.RemoveIllegalChars("a/b*c?d\"e<f>g|h\\i:j"));
            Assert.Equal("name with space", ObjectPath.RemoveIllegalChars("name with space"));
        }

        [Fact]
        public void GetFullFilePath_Resolves_Existing_File()
        {
            string exe = Path.Combine(tempDir, "app.exe");
            File.WriteAllText(exe, "x");

            Assert.True(ObjectPath.GetFullFilePath(exe, out string full));
            Assert.Equal(exe, full);
            Assert.False(ObjectPath.GetFullFilePath(null, out full));
            Assert.Null(full);
            Assert.False(ObjectPath.GetFullFilePath("   ", out full));
            Assert.Null(full);
            Assert.False(ObjectPath.GetFullFilePath("cmm-nonexistent-file-12345.exe", out full));
            Assert.Null(full);
        }

        [Fact]
        public void ExtractFilePath_Parses_Commands_With_Env_Var_Quotes_And_Caches()
        {
            string exe = Path.Combine(tempDir, "app.exe");
            File.WriteAllText(exe, "x");
            Environment.SetEnvironmentVariable("CMM_TEST_EXE_DIR", tempDir);
            try
            {
                string quoted = $"\"{exe}\" /open %1";
                Assert.Equal(exe, ObjectPath.ExtractFilePath(quoted));
                Assert.Equal(exe, ObjectPath.FilePathDic[quoted]);

                string envCommand = "%CMM_TEST_EXE_DIR%\\app.exe --flag %1";
                Assert.Equal(exe, ObjectPath.ExtractFilePath(envCommand));

                const string prefix = "mshta vbscript:createobject(\"shell.application\").shellexecute(\"";
                string shellExecute = prefix + exe + "\",\"open\",\"\",\"\",1)(close)";
                Assert.Equal(exe, ObjectPath.ExtractFilePath(shellExecute));

                Assert.Null(ObjectPath.ExtractFilePath("cmm_absent_command_12345 %1"));
                Assert.Null(ObjectPath.ExtractFilePath("   "));
                Assert.Null(ObjectPath.ExtractFilePath(null));
            }
            finally
            {
                Environment.SetEnvironmentVariable("CMM_TEST_EXE_DIR", null);
            }
        }

        [Fact]
        public void ObjectPathExist_And_GetNewPathWithIndex_For_File_And_Directory()
        {
            string file = Path.Combine(tempDir, "item.txt");
            File.WriteAllText(file, "x");
            string dir = Path.Combine(tempDir, "folder");
            Directory.CreateDirectory(dir);

            Assert.True(ObjectPath.ObjectPathExist(file, ObjectPath.PathType.File));
            Assert.False(ObjectPath.ObjectPathExist(file, ObjectPath.PathType.Directory));
            Assert.Equal(Path.Combine(tempDir, "item0.txt"), ObjectPath.GetNewPathWithIndex(file, ObjectPath.PathType.File));
            Assert.Equal(Path.Combine(tempDir, "item5.txt"), ObjectPath.GetNewPathWithIndex(file, ObjectPath.PathType.File, 5));

            Assert.True(ObjectPath.ObjectPathExist(dir, ObjectPath.PathType.Directory));
            Assert.Equal(Path.Combine(tempDir, "folder0"), ObjectPath.GetNewPathWithIndex(dir, ObjectPath.PathType.Directory));
            Assert.Equal(Path.Combine(tempDir, "folder3"), ObjectPath.GetNewPathWithIndex(dir, ObjectPath.PathType.Directory, 3));
            Assert.Equal(Path.Combine(tempDir, "free.txt"),
                ObjectPath.GetNewPathWithIndex(Path.Combine(tempDir, "free.txt"), ObjectPath.PathType.File));
        }

        [Fact]
        public void ObjectPathExist_And_GetNewPathWithIndex_For_Registry()
        {
            string existing = TestRegRoot + @"\Item";
            using(RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\CMMTests\ObjectPath\Item"))
            {
                Assert.NotNull(key);
            }

            Assert.True(ObjectPath.ObjectPathExist(existing, ObjectPath.PathType.Registry));
            Assert.False(ObjectPath.ObjectPathExist(TestRegRoot + @"\Missing", ObjectPath.PathType.Registry));
            Assert.Equal(TestRegRoot + @"\Item1",
                ObjectPath.GetNewPathWithIndex(existing, ObjectPath.PathType.Registry, 1));
            Assert.Equal(TestRegRoot + @"\Item0",
                ObjectPath.GetNewPathWithIndex(existing, ObjectPath.PathType.Registry));
            Assert.Equal(TestRegRoot + @"\NewItem",
                ObjectPath.GetNewPathWithIndex(TestRegRoot + @"\NewItem", ObjectPath.PathType.Registry));
        }
    }
}
