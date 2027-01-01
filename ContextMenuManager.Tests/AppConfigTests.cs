using ContextMenuManager.Methods;
using System;
using System.Drawing;
using System.IO;
using System.Text;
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
        public void CleanupEmptyDirectories_Removes_Nested_Empty_Directories()
        {
            string root = Path.Combine(Path.GetTempPath(), "cmm-tests-cleanup", Guid.NewGuid().ToString("N"));
            string child = Path.Combine(root, "child");
            Directory.CreateDirectory(child);
            try
            {
                AppConfig.CleanupEmptyDirectories(new[] { root, child });
                Assert.False(Directory.Exists(root));
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public void EmbeddedLanguages_Contains_ZhCn()
        {
            Assert.True(AppConfig.EmbeddedLanguages.TryGetValue("zh-CN", out string json));
            Assert.Contains("Windows右键管理", json);
        }

        [Fact]
        public void EngineUrlsDic_Provides_Search_Placeholder()
        {
            Assert.Equal(7, AppConfig.EngineUrlsDic.Count);
            foreach(string url in AppConfig.EngineUrlsDic.Values)
            {
                Assert.Contains("%s", url);
            }
            Assert.Equal("https://www.bing.com/search?q=%s", AppConfig.EngineUrlsDic["Bing"]);
        }

        [Fact]
        public void General_And_Window_Settings_RoundTrip()
        {
            string original = File.Exists(AppConfig.ConfigIni) ? File.ReadAllText(AppConfig.ConfigIni) : null;
            try
            {
                File.WriteAllText(AppConfig.ConfigIni, "[General]\r\n", Encoding.Unicode);
                AppConfig.ReloadConfig();
                Assert.True(AppConfig.AutoBackup);
                Assert.True(AppConfig.ProtectOpenItem);
                Assert.True(AppConfig.HideSysStoreItems);
                Assert.False(AppConfig.ShowFilePath);
                Assert.False(AppConfig.WinXSortable);
                Assert.False(AppConfig.OpenMoreRegedit);
                Assert.False(AppConfig.OpenMoreExplorer);
                Assert.False(AppConfig.HideDisabledItems);
                Assert.False(AppConfig.TopMost);
                Assert.Equal(AppConfig.EngineUrlsDic["Bing"], AppConfig.EngineUrl);
                Assert.Equal(DateTime.MinValue, AppConfig.LastCheckUpdateTime);
                Assert.Equal(Size.Empty, AppConfig.MainFormSize);
                Assert.Equal(1, AppConfig.UpdateFrequency);

                AppConfig.AutoBackup = false;
                AppConfig.ProtectOpenItem = false;
                AppConfig.HideSysStoreItems = false;
                AppConfig.ShowFilePath = true;
                AppConfig.WinXSortable = true;
                AppConfig.OpenMoreRegedit = true;
                AppConfig.OpenMoreExplorer = true;
                AppConfig.HideDisabledItems = true;
                AppConfig.TopMost = true;
                AppConfig.EngineUrl = "https://example.com/?q=%s";
                DateTime time = new DateTime(2026, 5, 1, 12, 30, 0, DateTimeKind.Utc);
                AppConfig.LastCheckUpdateTime = time;
                AppConfig.MainFormSize = new Size(1234, 678);
                AppConfig.UpdateFrequency = 30;

                Assert.False(AppConfig.AutoBackup);
                Assert.False(AppConfig.ProtectOpenItem);
                Assert.False(AppConfig.HideSysStoreItems);
                Assert.True(AppConfig.ShowFilePath);
                Assert.True(AppConfig.WinXSortable);
                Assert.True(AppConfig.OpenMoreRegedit);
                Assert.True(AppConfig.OpenMoreExplorer);
                Assert.True(AppConfig.HideDisabledItems);
                Assert.True(AppConfig.TopMost);
                Assert.Equal("https://example.com/?q=%s", AppConfig.EngineUrl);
                Assert.Equal(time, AppConfig.LastCheckUpdateTime);
                Assert.Equal(new Size(1234, 678), AppConfig.MainFormSize);
                Assert.Equal(30, AppConfig.UpdateFrequency);

                //非法更新频率回退默认值
                File.WriteAllText(AppConfig.ConfigIni, "[General]\r\nUpdateFrequency=999\r\n", Encoding.Unicode);
                AppConfig.ReloadConfig();
                Assert.Equal(1, AppConfig.UpdateFrequency);
            }
            finally
            {
                if(original == null) File.Delete(AppConfig.ConfigIni);
                else File.WriteAllText(AppConfig.ConfigIni, original);
                AppConfig.ReloadConfig();
            }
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
