using ContextMenuManager.Methods;
using System;
using System.IO;
using System.Text;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class GuidInfoTests
    {
        private static readonly Guid TestGuid = new Guid("B7E3C1A0-1234-4ABC-9DEF-001122334455");

        [Fact]
        public void User_Dictionary_Provides_IconLocation_And_UwpName_And_Cache_Can_Be_Invalidated()
        {
            string userDic = AppConfig.UserGuidInfosDic;
            string original = File.Exists(userDic) ? File.ReadAllText(userDic) : null;
            try
            {
                File.WriteAllText(userDic,
                    $"[{TestGuid}]\r\nIcon=C:\\Windows\\System32\\shell32.dll,3\r\nUwpName=Microsoft.TestApp\r\n",
                    Encoding.Unicode);
                GuidInfo.RemoveDic(TestGuid);

                Assert.Equal("Microsoft.TestApp", GuidInfo.GetUwpName(TestGuid));
                GuidInfo.IconLocation location = GuidInfo.GetIconLocation(TestGuid);
                Assert.Equal(@"C:\Windows\System32\shell32.dll", location.IconPath);
                Assert.Equal(3, location.IconIndex);
                Assert.Equal(@"C:\Windows\System32\shell32.dll,3", location.Tostring());

                //修改用户字典后可通过 RemoveDic / ReloadDics 清除缓存重新读取
                File.WriteAllText(userDic, $"[{TestGuid}]\r\nUwpName=Microsoft.UpdatedApp\r\n", Encoding.Unicode);
                GuidInfo.RemoveDic(TestGuid);
                Assert.Equal("Microsoft.UpdatedApp", GuidInfo.GetUwpName(TestGuid));
                Assert.Null(GuidInfo.GetIconLocation(TestGuid).IconPath);

                GuidInfo.ReloadDics();
                Assert.Equal("Microsoft.UpdatedApp", GuidInfo.GetUwpName(TestGuid));
            }
            finally
            {
                if(original == null) File.Delete(userDic);
                else File.WriteAllText(userDic, original);
                GuidInfo.RemoveDic(TestGuid);
                GuidInfo.ReloadDics();
            }
        }

        [Fact]
        public void Empty_Guid_Returns_Defaults()
        {
            Assert.Null(GuidInfo.GetUwpName(Guid.Empty));
            Assert.Null(GuidInfo.GetFilePath(Guid.Empty));
            Assert.Null(GuidInfo.GetText(Guid.Empty));
            GuidInfo.IconLocation location = GuidInfo.GetIconLocation(Guid.Empty);
            Assert.Null(location.IconPath);
            Assert.Equal(0, location.IconIndex);
        }
    }
}
