using BluePointLilac.Methods;
using Microsoft.Win32;
using System;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class RegistryExTests : IDisposable
    {
        private const string TestRoot = @"HKEY_CURRENT_USER\Software\CMMTests\RegistryEx";

        public void Dispose()
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\CMMTests\RegistryEx", false); } catch { }
        }

        [Fact]
        public void Path_Helpers_Parse_Registry_Path()
        {
            const string path = @"HKEY_CURRENT_USER\Software\CMMTests\Item";
            Assert.Equal(@"HKEY_CURRENT_USER\Software\CMMTests", RegistryEx.GetParentPath(path));
            Assert.Equal("Item", RegistryEx.GetKeyName(path));
            Assert.Equal("HKEY_CURRENT_USER", RegistryEx.GetRootName(path));
            Assert.Equal(@"Software\CMMTests\Item", RegistryEx.GetPathWithoutRoot(path));
        }

        [Theory]
        [InlineData("HKCR", "HKEY_CLASSES_ROOT")]
        [InlineData("HKEY_CLASSES_ROOT", "HKEY_CLASSES_ROOT")]
        [InlineData("HKCU", "HKEY_CURRENT_USER")]
        [InlineData("HKEY_CURRENT_USER", "HKEY_CURRENT_USER")]
        [InlineData("HKLM", "HKEY_LOCAL_MACHINE")]
        [InlineData("HKEY_LOCAL_MACHINE", "HKEY_LOCAL_MACHINE")]
        [InlineData("HKU", "HKEY_USERS")]
        [InlineData("HKEY_USERS", "HKEY_USERS")]
        [InlineData("HKCC", "HKEY_CURRENT_CONFIG")]
        [InlineData("HKEY_CURRENT_CONFIG", "HKEY_CURRENT_CONFIG")]
        public void GetRootAndSubRegPath_Maps_All_Roots(string prefix, string expectedRootName)
        {
            RegistryEx.GetRootAndSubRegPath(prefix + @"\Software\CMMTests", out RegistryKey root, out string subPath);
            Assert.Equal(expectedRootName, root.Name);
            Assert.Equal(@"Software\CMMTests", subPath);
        }

        [Fact]
        public void GetRootAndSubRegPath_Handles_Root_Only_And_Rejects_Unknown_Root()
        {
            RegistryEx.GetRootAndSubRegPath("HKCU", out RegistryKey root, out string subPath);
            Assert.Same(Registry.CurrentUser, root);
            Assert.Equal(string.Empty, subPath);
            Assert.Throws<ArgumentNullException>(() =>
                RegistryEx.GetRootAndSubRegPath(@"INVALID\Software", out _, out _));
        }

        [Fact]
        public void CopyTo_MoveTo_DeleteValue_And_DeleteKeyTree()
        {
            using(RegistryKey src = RegistryEx.GetRegistryKey(TestRoot + @"\Src", true, true))
            {
                Assert.NotNull(src);
                src.SetValue("Text", "hello", RegistryValueKind.String);
                src.SetValue("Num", 42, RegistryValueKind.DWord);
                using(RegistryKey child = src.CreateSubKey("Child", true))
                {
                    child.SetValue("Leaf", "x", RegistryValueKind.String);
                }
            }

            RegistryEx.CopyTo(TestRoot + @"\Src", TestRoot + @"\Dst");
            Assert.Equal("hello", Registry.GetValue(TestRoot + @"\Dst", "Text", null));
            Assert.Equal(42, Registry.GetValue(TestRoot + @"\Dst", "Num", null));
            using(RegistryKey dstKey = Registry.CurrentUser.OpenSubKey(@"Software\CMMTests\RegistryEx\Dst"))
            {
                Assert.Equal(RegistryValueKind.DWord, dstKey?.GetValueKind("Num"));
            }
            Assert.Equal("x", Registry.GetValue(TestRoot + @"\Dst\Child", "Leaf", null));

            RegistryEx.DeleteValue(TestRoot + @"\Dst", "Num");
            Assert.Null(Registry.GetValue(TestRoot + @"\Dst", "Num", null));

            RegistryEx.MoveTo(TestRoot + @"\Dst", TestRoot + @"\Moved");
            Assert.Null(RegistryEx.GetRegistryKey(TestRoot + @"\Dst"));
            Assert.Equal("hello", Registry.GetValue(TestRoot + @"\Moved", "Text", null));
            Assert.Equal("x", Registry.GetValue(TestRoot + @"\Moved\Child", "Leaf", null));

            RegistryEx.DeleteKeyTree(TestRoot + @"\Moved");
            Assert.Null(RegistryEx.GetRegistryKey(TestRoot + @"\Moved"));
        }
    }
}
