using BluePointLilac.Methods;
using System;
using System.Globalization;
using System.IO;
using System.Text;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class CoreHelpersTests : IDisposable
    {
        private readonly string tempDir = Path.Combine(
            Path.GetTempPath(), "cmm-tests-helpers", Guid.NewGuid().ToString("N"));

        public CoreHelpersTests()
        {
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }

        [Fact]
        public void EncodingType_Detects_Boms_And_Utf8_Without_Bom()
        {
            var cases = new (byte[] Bytes, Encoding Expected)[]
            {
                (new byte[] { 0xEF, 0xBB, 0xBF, 0x61 }, Encoding.UTF8),
                (new byte[] { 0xFF, 0xFE, 0x61, 0x00 }, Encoding.Unicode),
                (new byte[] { 0xFE, 0xFF, 0x00, 0x61 }, Encoding.BigEndianUnicode),
                (new byte[] { 0xFF, 0xFE, 0x00, 0x00, 0x61, 0x00, 0x00, 0x00 }, Encoding.UTF32),
                (new byte[] { 0x00, 0x00, 0xFE, 0xFF, 0x00, 0x00, 0x00, 0x61 }, new UTF32Encoding(true, true)),
                (Encoding.UTF8.GetBytes("中文内容"), Encoding.UTF8),
            };
            for(int i = 0; i < cases.Length; i++)
            {
                string path = Path.Combine(tempDir, $"encoding-{i}.txt");
                File.WriteAllBytes(path, cases[i].Bytes);
                Encoding actual = EncodingType.GetType(path);
                Assert.Equal(cases[i].Expected.CodePage, actual.CodePage);
            }
        }

        [Fact]
        public void EncodingType_Falls_Back_To_System_Ansi()
        {
            //不依赖其它测试先触发 EncodingType 静态构造注册代码页提供程序
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            string path = Path.Combine(tempDir, "ansi.txt");
            File.WriteAllBytes(path, new byte[] { 0xD6, 0xD0, 0xCE, 0xC4 });
            Encoding expected = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
            Assert.Equal(expected.CodePage, EncodingType.GetType(path).CodePage);
        }

        [Fact]
        public void GuidEx_IsGuid_And_TryParse_Accept_Only_Standard_Formats()
        {
            const string expected = "B7E3C1A0-1234-4ABC-9DEF-001122334455";
            Assert.True(GuidEx.IsGuid(expected));
            Assert.True(GuidEx.IsGuid("{" + expected.ToLowerInvariant() + "}"));
            Assert.True(GuidEx.TryParse("{" + expected + "}", out Guid braced));
            Assert.Equal(new Guid(expected), braced);
            Assert.True(GuidEx.TryParse(expected.ToLowerInvariant(), out Guid plain));
            Assert.Equal(braced, plain);

            foreach(string invalid in new[] { null, "", expected.Replace("-", ""), "{" + expected + " ",
                expected + "}", "G7E3C1A0-1234-4ABC-9DEF-001122334455" })
            {
                Assert.False(GuidEx.IsGuid(invalid));
                Assert.False(GuidEx.TryParse(invalid, out Guid guid));
                Assert.Equal(Guid.Empty, guid);
            }
        }

        [Fact]
        public void StringExtension_IsNullOrWhiteSpace()
        {
            Assert.True(((string)null).IsNullOrWhiteSpace());
            Assert.True("".IsNullOrWhiteSpace());
            Assert.True(" \t\r\n ".IsNullOrWhiteSpace());
            Assert.False(" x ".IsNullOrWhiteSpace());
        }

        [Fact]
        public void DirectoryEx_CopyTo_Copies_Tree_Recursively_And_Overwrites()
        {
            string src = Path.Combine(tempDir, "src");
            string dst = Path.Combine(tempDir, "dst");
            Directory.CreateDirectory(Path.Combine(src, "nested", "deep"));
            Directory.CreateDirectory(dst);
            File.WriteAllText(Path.Combine(src, "root.txt"), "root");
            File.WriteAllText(Path.Combine(src, "nested", "child.txt"), "child");
            File.WriteAllText(Path.Combine(src, "nested", "deep", "leaf.txt"), "leaf");
            File.WriteAllText(Path.Combine(dst, "root.txt"), "old");

            DirectoryEx.CopyTo(src, dst);

            Assert.Equal("root", File.ReadAllText(Path.Combine(dst, "root.txt")));
            Assert.Equal("child", File.ReadAllText(Path.Combine(dst, "nested", "child.txt")));
            Assert.Equal("leaf", File.ReadAllText(Path.Combine(dst, "nested", "deep", "leaf.txt")));
        }

        [Fact]
        public void BuildSearchUrl_Escapes_Only_The_Search_Text()
        {
            string url = ExternalProgram.BuildSearchUrl(
                "https://www.bing.com/search?q=%s&form=QBLH", "a&b #c+d 中文");
            Assert.Equal("https://www.bing.com/search?q=a%26b%20%23c%2Bd%20%E4%B8%AD%E6%96%87&form=QBLH", url);
            Assert.Null(ExternalProgram.BuildSearchUrl(null, "x"));
            Assert.Equal("https://example.com/?q=", ExternalProgram.BuildSearchUrl("https://example.com/?q=%s", null));
        }

        [Fact]
        public void WinOsVersion_Constants_Are_Ordered_And_IsWindows11_Matches_Current()
        {
            Assert.Equal(Environment.OSVersion.Version, WinOsVersion.Current);
            Assert.True(WinOsVersion.XP < WinOsVersion.Vista);
            Assert.True(WinOsVersion.Vista < WinOsVersion.Win7);
            Assert.True(WinOsVersion.Win7 < WinOsVersion.Win8);
            Assert.True(WinOsVersion.Win8 < WinOsVersion.Win8_1);
            Assert.True(WinOsVersion.Win8_1 < WinOsVersion.Win10);
            Assert.True(WinOsVersion.Win10_1507 < WinOsVersion.Win10_1903);
            Assert.True(WinOsVersion.Win10_2004 < WinOsVersion.Win11);
            Assert.True(WinOsVersion.Win11 < WinOsVersion.Win11_22H2);
            Assert.True(WinOsVersion.Win11_22H2 < WinOsVersion.Win11_23H2);
            Assert.True(WinOsVersion.Win11_23H2 < WinOsVersion.Win11_24H2);
            Assert.Equal(WinOsVersion.Current >= WinOsVersion.Win11, WinOsVersion.IsWindows11);
        }
    }
}
