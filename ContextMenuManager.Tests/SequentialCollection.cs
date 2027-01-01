using Xunit;

namespace ContextMenuManager.Tests
{
    /// <summary>所有测试类共用一个collection禁用并行，避免静态状态互踩</summary>
    [CollectionDefinition("Sequential", DisableParallelization = true)]
    public sealed class SequentialCollection { }
}
