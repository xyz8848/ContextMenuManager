using System;
using System.Globalization;
using System.IO;
using Microsoft.Win32;
using System.Xml;
using ContextMenuManager.Methods;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class XmlDicHelperTests
    {
        private static XmlElement Parse(string xml)
        {
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(xml);
            //FileExists/JudgeCulture等方法的参数是条目节点，在其内部查找子节点
            return doc.DocumentElement;
        }

        [Fact]
        public void ConvertToBinary_Parses_Hex_List()
        {
            Assert.Equal(new byte[] { 0x0A, 0xFF, 0x03 }, XmlDicHelper.ConvertToBinary("0A FF 03"));
            Assert.Equal(new byte[] { 0xFF }, XmlDicHelper.ConvertToBinary("FF"));
            Assert.Null(XmlDicHelper.ConvertToBinary("GG"));
            Assert.Null(XmlDicHelper.ConvertToBinary(""));
        }

        [Fact]
        public void GetValueKind_Maps_Registry_Types()
        {
            Assert.Equal(RegistryValueKind.String, XmlDicHelper.GetValueKind("REG_SZ", RegistryValueKind.String));
            Assert.Equal(RegistryValueKind.Binary, XmlDicHelper.GetValueKind("REG_BINARY", RegistryValueKind.String));
            Assert.Equal(RegistryValueKind.DWord, XmlDicHelper.GetValueKind("REG_DWORD", RegistryValueKind.String));
            Assert.Equal(RegistryValueKind.QWord, XmlDicHelper.GetValueKind("REG_QWORD", RegistryValueKind.String));
            Assert.Equal(RegistryValueKind.MultiString, XmlDicHelper.GetValueKind("REG_MULTI_SZ", RegistryValueKind.String));
            Assert.Equal(RegistryValueKind.ExpandString, XmlDicHelper.GetValueKind("REG_EXPAND_SZ", RegistryValueKind.String));
            //类型名大小写不敏感；未知类型返回默认值
            Assert.Equal(RegistryValueKind.String, XmlDicHelper.GetValueKind("reg_sz", RegistryValueKind.String));
            Assert.Equal(RegistryValueKind.Binary, XmlDicHelper.GetValueKind("REG_FOO", RegistryValueKind.Binary));
        }

        [Fact]
        public void JudgeOSVersion_Honors_Compare_Symbols()
        {
            Version os = Environment.OSVersion.Version;
            string osStr = os.ToString();

            Assert.True(XmlDicHelper.JudgeOSVersion(Parse($"<Item><OSVersion Compare='>='>{osStr}</OSVersion></Item>")));
            Assert.True(XmlDicHelper.JudgeOSVersion(Parse($"<Item><OSVersion Compare='&lt;='>{osStr}</OSVersion></Item>")));
            Assert.True(XmlDicHelper.JudgeOSVersion(Parse($"<Item><OSVersion Compare='='>{osStr}</OSVersion></Item>")));
            Assert.True(XmlDicHelper.JudgeOSVersion(Parse($"<Item><OSVersion>{osStr}</OSVersion></Item>")));
            Assert.False(XmlDicHelper.JudgeOSVersion(Parse($"<Item><OSVersion Compare='>'>{osStr}</OSVersion></Item>")));
            Assert.False(XmlDicHelper.JudgeOSVersion(Parse($"<Item><OSVersion Compare='&lt;'>{osStr}</OSVersion></Item>")));
            Assert.False(XmlDicHelper.JudgeOSVersion(Parse($"<Item><OSVersion Compare='='>{os.Major + 1}.0</OSVersion></Item>")));
            //多个OSVersion节点须全部满足
            Assert.False(XmlDicHelper.JudgeOSVersion(Parse(
                $"<Item><OSVersion Compare='>='>{osStr}</OSVersion><OSVersion Compare='='>{os.Major + 1}.0</OSVersion></Item>")));
        }

        [Fact]
        public void FileExists_Expands_Environment_Variables()
        {
            string file = Path.Combine(Path.GetTempPath(), "cmm-tests-fileexists.txt");
            File.WriteAllText(file, "x");
            Environment.SetEnvironmentVariable("CMM_TEST_FILE", file);
            try
            {
                Assert.True(XmlDicHelper.FileExists(Parse("<Item><FileExists>%CMM_TEST_FILE%</FileExists></Item>")));
                Assert.False(XmlDicHelper.FileExists(Parse("<Item><FileExists>%CMM_TEST_MISSING_VAR%</FileExists></Item>")));
                Assert.False(XmlDicHelper.FileExists(Parse(
                    $"<Item><FileExists>%CMM_TEST_FILE%</FileExists><FileExists>%CMM_TEST_MISSING_VAR%</FileExists></Item>")));
            }
            finally
            {
                Environment.SetEnvironmentVariable("CMM_TEST_FILE", null);
                File.Delete(file);
            }
        }

        [Fact]
        public void JudgeCulture_Matches_Current_UICulture()
        {
            string culture = CultureInfo.CurrentUICulture.Name;
            Assert.True(XmlDicHelper.JudgeCulture(Parse($"<Item><Culture>{culture}</Culture></Item>")));
            Assert.True(XmlDicHelper.JudgeCulture(Parse("<Item><AnyOther/></Item>")));
            Assert.False(XmlDicHelper.JudgeCulture(Parse("<Item><Culture>zz-ZZ</Culture></Item>")));
        }
    }
}
