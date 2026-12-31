using ContextMenuManager.Methods;
using System;
using System.IO;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class AppConfigTests : IDisposable
    {
        private readonly string legacyRoot = Path.Combine(
            Path.GetTempPath(), "cmm-tests-legacy", Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            try { Directory.Delete(legacyRoot, true); } catch { }
        }

        private string BuildLegacyDir(bool withConfigIni)
        {
            string legacyDir = Path.Combine(legacyRoot, "Config");
            Directory.CreateDirectory(Path.Combine(legacyDir, "Backup"));
            Directory.CreateDirectory(Path.Combine(legacyDir, "Programs"));
            Directory.CreateDirectory(Path.Combine(legacyDir, "Dictionaries", "User"));
            Directory.CreateDirectory(Path.Combine(legacyDir, "Dictionaries", "Web"));
            Directory.CreateDirectory(Path.Combine(legacyDir, "Languages"));
            File.WriteAllText(Path.Combine(legacyDir, "Backup", "a.reg"), "backup");
            File.WriteAllText(Path.Combine(legacyDir, "Programs", "p.txt"), "program");
            File.WriteAllText(Path.Combine(legacyDir, "Dictionaries", "User", "u.xml"), "userdic");
            File.WriteAllText(Path.Combine(legacyDir, "Dictionaries", "Web", "seed.xml"), "seed");
            File.WriteAllText(Path.Combine(legacyDir, "Languages", "zh-CN.json"), "{}");
            if(withConfigIni) File.WriteAllText(Path.Combine(legacyDir, "Config.ini"), "[General]\r\nLanguage=zh-CN\r\n");
            return legacyDir;
        }

        [Fact]
        public void Paths_Are_Under_Redirected_AppData()
        {
            string configDir = Path.Combine(
                TestEnvironment.TempAppData, "ContextMenuManager", "Config");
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
        public void EmbeddedLanguages_Contains_ZhCn()
        {
            Assert.True(AppConfig.EmbeddedLanguages.TryGetValue("zh-CN", out string json));
            Assert.Contains("Windows右键管理", json);
        }

        /// <summary>迁移的两个场景写共享目录，合并为一个顺序测试避免类内并行竞态</summary>
        [Fact]
        public void Migration_Behavior()
        {
            //无Config.ini时不迁移
            string legacyDir = BuildLegacyDir(withConfigIni: false);
            AppConfig.MigrateLegacyPortableConfig(legacyDir);
            Assert.True(Directory.Exists(legacyDir));
            Assert.True(File.Exists(Path.Combine(legacyDir, "Backup", "a.reg")));
            Assert.False(File.Exists(Path.Combine(AppConfig.BackupDir, "a.reg")));

            //有Config.ini时迁移用户数据并删除旧目录
            File.WriteAllText(Path.Combine(legacyDir, "Config.ini"), "[General]\r\nLanguage=zh-CN\r\n");
            AppConfig.MigrateLegacyPortableConfig(legacyDir);
            Assert.False(Directory.Exists(legacyDir));
            Assert.True(File.Exists(Path.Combine(AppConfig.BackupDir, "a.reg")));
            Assert.True(File.Exists(Path.Combine(AppConfig.ProgramsDir, "p.txt")));
            Assert.True(File.Exists(Path.Combine(AppConfig.UserDicsDir, "u.xml")));
            Assert.True(File.Exists(Path.Combine(AppConfig.LangsDir, "zh-CN.json")));
            Assert.Equal("[General]\r\nLanguage=zh-CN\r\n", File.ReadAllText(AppConfig.ConfigIni));
            //随包种子不迁移，缺失时由启动自愈逻辑重建
            Assert.False(File.Exists(Path.Combine(AppConfig.WebDicsDir, "seed.xml")));
        }

        /// <summary>四个语言加载场景有共享静态状态，合并为一个顺序测试避免类内并行竞态</summary>
        [Fact]
        public void LoadLanguage_Fallback_Chain()
        {
            string langFile = Path.Combine(AppConfig.LangsDir, "zh-CN.json");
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
            }
        }
    }
}
