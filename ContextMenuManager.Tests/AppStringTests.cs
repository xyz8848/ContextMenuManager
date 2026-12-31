using ContextMenuManager.Methods;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class AppStringTests
    {
        /// <summary>三个加载场景写共享静态属性，合并为一个顺序测试避免类内并行竞态</summary>
        [Fact]
        public void Load_Fallback_Behavior()
        {
            //内嵌zh-CN键不完整时Load会抛InvalidOperationException，这里同时是语言完整性回归测试
            AppString.Load(null, AppConfig.EmbeddedLanguages["zh-CN"]);
            Assert.Equal("Windows右键管理", AppString.General.AppName);

            //用户语言缺失的键回退到内置英文基准
            const string json =
                "{\"language\":\"xx-XX\",\"name\":\"Test\"," +
                "\"strings\":{\"General\":{\"AppName\":\"\\u81ea\\u5b9a\\u4e49\\u540d\"}}}";
            AppString.Load(null, json);
            Assert.Equal("自定义名", AppString.General.AppName);
            Assert.Equal("Classic Menu", AppString.ToolBar.Home);

            //空加载时完全回退英文基准
            AppString.Load(null, null);
            Assert.Equal("Windows Context Menu Manager", AppString.General.AppName);
        }
    }
}
