using System.IO;

namespace ContextMenuManager.Methods
{
    /// <summary>被 Shell Extensions\Blocked 屏蔽的 GUID 注册表位置</summary>
    static class GuidBlockedPaths
    {
        public const string HKLMBLOCKED = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";
        public const string HKCUBLOCKED = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";
        public static readonly string[] BlockedPaths = { HKLMBLOCKED, HKCUBLOCKED };
    }
}
