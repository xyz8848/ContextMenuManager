using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace ContextMenuManager.Tests
{
    /// <summary>测试进程启动时把%AppData%重定向到临时目录，隔离真实用户配置</summary>
    internal static class TestEnvironment
    {
        public static string TempAppData { get; } = Path.Combine(Path.GetTempPath(), "cmm-tests-appdata");

        [ModuleInitializer]
        internal static void Initialize()
        {
            if(Directory.Exists(TempAppData)) Directory.Delete(TempAppData, true);
            Directory.CreateDirectory(TempAppData);
            //AppConfig的路径常量由%AppData%环境变量展开，必须在首次触碰AppConfig之前设置
            Environment.SetEnvironmentVariable("AppData", TempAppData);
        }
    }
}
