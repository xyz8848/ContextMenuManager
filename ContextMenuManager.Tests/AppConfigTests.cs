using ContextMenuManager.Methods;
using System.IO;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class AppConfigTests
    {
        [Fact]
        public void Paths_Are_Under_Redirected_AppData()
        {
            string configDir = Path.Combine(
                TestEnvironment.TempAppData, "github.xyz8848.context-menu-manager", "Config");
            Assert.Equal(configDir, AppConfig.ConfigDir);
            Assert.Equal(Path.Combine(configDir, "Config.ini"), AppConfig.ConfigIni);
            Assert.Equal(Path.Combine(configDir, "Dictionaries", "Web"), AppConfig.WebDicsDir);
            Assert.Equal(Path.Combine(configDir, "Dictionaries", "User"), AppConfig.UserDicsDir);
        }

        [Fact]
        public void Directories_Are_Created_On_Static_Init()
        {
            Assert.True(Directory.Exists(AppConfig.ConfigDir));
            Assert.True(Directory.Exists(AppConfig.BackupDir));
            Assert.True(Directory.Exists(AppConfig.ProgramsDir));
            Assert.True(Directory.Exists(AppConfig.LangsDir));
            Assert.True(Directory.Exists(AppConfig.WebDicsDir));
            Assert.True(Directory.Exists(AppConfig.UserDicsDir));
        }

        [Fact]
        public void UpdateFrequency_Defaults_To_Daily()
        {
            string original = File.Exists(AppConfig.ConfigIni) ? File.ReadAllText(AppConfig.ConfigIni) : null;
            try
            {
                File.WriteAllText(AppConfig.ConfigIni, "[General]\r\n");
                AppConfig.ReloadConfig();
                Assert.Equal(1, AppConfig.UpdateFrequency);
                foreach(int day in new[] { 1, 7, 30, 90, -1 })
                {
                    AppConfig.UpdateFrequency = day;
                    Assert.Equal(day, AppConfig.UpdateFrequency);
                }
            }
            finally
            {
                if(original == null) File.Delete(AppConfig.ConfigIni);
                else File.WriteAllText(AppConfig.ConfigIni, original);
                AppConfig.ReloadConfig();
            }
        }

        [Fact]
        public void EmbeddedLanguages_Contains_ZhCn()
        {
            Assert.True(AppConfig.EmbeddedLanguages.TryGetValue("zh-CN", out string json));
            Assert.Contains("Windows右键管理", json);
        }

        /// <summary>四个语言加载场景有共享静态状态，合并为一个顺序测试避免类内并行竞态</summary>
        [Fact]
        public void LoadLanguage_Fallback_Chain()
        {
            string langFile = Path.Combine(AppConfig.LangsDir, "zh-CN.json");
            string original = File.Exists(AppConfig.ConfigIni) ? File.ReadAllText(AppConfig.ConfigIni) : null;
            //显式建立前置条件，不依赖上次运行的清理
            File.Delete(langFile);
            try
            {
                //无磁盘语言文件时回退内嵌资源
                File.WriteAllText(AppConfig.ConfigIni, "[General]\r\nLanguage=zh-CN\r\n");
                AppConfig.ReloadConfig();
                AppConfig.LoadLanguage();
                Assert.Equal("", AppConfig.LanguagePath);
                Assert.NotNull(AppConfig.LanguageJson);
                Assert.Contains("Windows右键管理", AppConfig.LanguageJson);

                //磁盘文件存在时优先于内嵌资源
                File.WriteAllText(langFile, AppConfig.EmbeddedLanguages["zh-CN"]);
                AppConfig.LoadLanguage();
                Assert.Equal(langFile, AppConfig.LanguagePath);
                Assert.Null(AppConfig.LanguageJson);
                File.Delete(langFile);

                //未知语言清空选择
                File.WriteAllText(AppConfig.ConfigIni, "[General]\r\nLanguage=xx-YY\r\n");
                AppConfig.ReloadConfig();
                AppConfig.LoadLanguage();
                Assert.Equal("", AppConfig.LanguagePath);
                Assert.Null(AppConfig.LanguageJson);
                Assert.Equal("", AppConfig.Language);

                //default不加载任何语言
                File.WriteAllText(AppConfig.ConfigIni, "[General]\r\nLanguage=default\r\n");
                AppConfig.ReloadConfig();
                AppConfig.LoadLanguage();
                Assert.Equal("", AppConfig.LanguagePath);
                Assert.Null(AppConfig.LanguageJson);
            }
            finally
            {
                File.Delete(langFile);
                if(original == null) File.Delete(AppConfig.ConfigIni);
                else File.WriteAllText(AppConfig.ConfigIni, original);
                AppConfig.ReloadConfig();
            }
        }
    }
}
