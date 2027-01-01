using System.Threading;
using System.Threading.Tasks;

namespace ContextMenuManager.UI.Views
{
    /// <summary>可异步加载的页面：耗时操作（注册表、文件、网络）在后台执行，不阻塞 UI 线程</summary>
    public interface INavPage
    {
        Task LoadAsync(CancellationToken token);
    }

    /// <summary>支持从全局搜索跳转后定位并高亮指定菜单项的页面</summary>
    public interface ISearchFocusTarget
    {
        void FocusItem(string key);
    }
}
