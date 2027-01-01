using Microsoft.Win32;
using System;
using System.Linq;
using ContextMenuManager.Methods;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class Win11MenuTests : IDisposable
    {
        //专用临时子键，绝不触碰真实的经典菜单/屏蔽配置
        private const string TestClsidPath
            = @"Software\Classes\CLSID\{B7E3C1A0-1234-4ABC-9DEF-001122334455}";
        private const string TestBlockedPath = @"Software\CMMTests\Blocked";

        public void Dispose()
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\CMMTests", false); } catch { }
            Win11Menu.ClsidPathOverride = null;
            Win11Menu.BlockedPathOverride = null;
        }

        [Fact]
        public void ClassicMenu_Enable_Restore_RoundTrip()
        {
            Win11Menu.ClsidPathOverride = TestClsidPath;
            Registry.CurrentUser.DeleteSubKeyTree(TestClsidPath, false);

            Assert.False(Win11Menu.IsClassicMenuEnabled);

            Win11Menu.EnableClassicMenu();
            Assert.True(Win11Menu.IsClassicMenuEnabled);

            //默认值必须是空REG_SZ，这是Explorer回退经典菜单的关键
            using(RegistryKey key = Registry.CurrentUser.OpenSubKey(TestClsidPath + @"\InprocServer32"))
            {
                Assert.NotNull(key);
                Assert.Equal(RegistryValueKind.String, key.GetValueKind(null));
                Assert.Equal(string.Empty, key.GetValue(null) as string);
            }

            Win11Menu.RestoreDefaultMenu();
            Assert.False(Win11Menu.IsClassicMenuEnabled);
        }

        [Fact]
        public void NewMenuItem_Block_Unblock_RoundTrip()
        {
            Win11Menu.BlockedPathOverride = TestBlockedPath;
            string clsid = Guid.NewGuid().ToString("B").ToUpperInvariant();

            Assert.False(Win11Menu.IsNewMenuItemBlocked(clsid));

            Win11Menu.SetNewMenuItemBlocked(clsid, true, "test description");
            Assert.True(Win11Menu.IsNewMenuItemBlocked(clsid));
            using(RegistryKey key = Registry.CurrentUser.OpenSubKey(TestBlockedPath))
            {
                Assert.Equal("test description", key?.GetValue(clsid) as string);
            }

            Win11Menu.SetNewMenuItemBlocked(clsid, false, null);
            Assert.False(Win11Menu.IsNewMenuItemBlocked(clsid));
        }

        [Fact]
        public void ResolveName_Falls_Back_To_Package_Name()
        {
            //间接资源字符串回退到包名下划线前缀
            Assert.Equal("Microsoft.WindowsNotepad",
                Win11NewMenuItem_Resolve("@{Microsoft.WindowsNotepad_8wekyb3d8bbwe!App}",
                    "Microsoft.WindowsNotepad_8wekyb3d8bbwe"));
            Assert.Null(Win11NewMenuItem_Resolve("@{Package_1}", null));
            Assert.Equal("pkg", Win11NewMenuItem_Resolve("", "pkg_name"));
            Assert.Equal("pkg", Win11NewMenuItem_Resolve(null, "pkg_name"));
            Assert.Equal("Display", Win11NewMenuItem_Resolve("  Display  ", null));
            Assert.Null(Win11NewMenuItem_Resolve(null, null));
        }

        private static string Win11NewMenuItem_Resolve(string value, string fallback)
        {
            return Win11NewMenuItem.ResolveName(value, fallback);
        }

        [Fact]
        public void IsSupported_Matches_OsVersion()
        {
            Assert.Equal(BluePointLilac.Methods.WinOsVersion.IsWindows11, Win11Menu.IsSupported);
        }

        [Fact]
        public void SetNewMenuItemBlocked_Null_Description_And_CaseInsensitive_Query()
        {
            Win11Menu.BlockedPathOverride = TestBlockedPath;
            string clsid = Guid.NewGuid().ToString("B").ToUpperInvariant();
            try
            {
                Win11Menu.SetNewMenuItemBlocked(clsid, true, null);
                using(RegistryKey key = Registry.CurrentUser.OpenSubKey(TestBlockedPath))
                {
                    Assert.Equal(string.Empty, key?.GetValue(clsid) as string);
                }
                Assert.True(Win11Menu.IsNewMenuItemBlocked(clsid.ToLowerInvariant()));

                Win11Menu.SetNewMenuItemBlocked(clsid.ToLowerInvariant(), false, null);
                Assert.False(Win11Menu.IsNewMenuItemBlocked(clsid));
            }
            finally
            {
                Registry.CurrentUser.DeleteSubKeyTree(TestBlockedPath, false);
            }
        }

        [Fact]
        public void GetNewMenuItems_Returns_Sorted_Items_And_Marks_Duplicate_Labels()
        {
            var items = Win11Menu.GetNewMenuItems();
            //重名项会在 Label 末尾追加 [CLSID前8位]，还原排序/分组使用的原始名称
            string BaseLabel(Win11NewMenuItem item)
            {
                string suffix = $" [{item.Clsid.Substring(1, 8)}]";
                return item.ShowClsid && item.Label.EndsWith(suffix, StringComparison.Ordinal)
                    ? item.Label.Substring(0, item.Label.Length - suffix.Length)
                    : item.Label;
            }

            string previous = null;
            foreach(Win11NewMenuItem item in items)
            {
                string label = BaseLabel(item);
                if(previous != null)
                {
                    Assert.True(string.Compare(previous, label, StringComparison.CurrentCultureIgnoreCase) <= 0);
                }
                previous = label;
            }
            foreach(var group in items.GroupBy(BaseLabel, StringComparer.CurrentCultureIgnoreCase))
            {
                foreach(Win11NewMenuItem item in group)
                {
                    Assert.Equal(group.Count() > 1, item.ShowClsid);
                }
            }
        }

        [Fact]
        public void Label_Combines_DisplayName_And_AppName()
        {
            Assert.Equal("A (B)", NewItem(display: "A", app: "B").Label);
            Assert.Equal("A", NewItem(display: "A", app: "A").Label);
            //DisplayName包含AppName时不再追加括号
            Assert.Equal("Notepad (Store)", NewItem(display: "Notepad (Store)", app: "Notepad").Label);
            Assert.Equal("OnlyDisplay", NewItem(display: "OnlyDisplay", app: null).Label);
            Assert.Equal("OnlyApp", NewItem(display: null, app: "OnlyApp").Label);
            Assert.EndsWith("[B7E3C1A0]", NewItem(display: "A", app: "B", showClsid: true).Label);
        }

        private static Win11NewMenuItem NewItem(string display, string app, bool showClsid = false)
        {
            return new Win11NewMenuItem
            {
                Clsid = "{B7E3C1A0-1234-4ABC-9DEF-001122334455}",
                DisplayName = display,
                AppName = app,
                ShowClsid = showClsid
            };
        }
    }
}
