namespace ContextMenuManager.UI.Services
{
    /// <summary>悬停列表项时在底部状态栏显示路径等信息的视图模型</summary>
    public interface IHoverStatusProvider
    {
        string HoverStatus { get; }
    }
}
