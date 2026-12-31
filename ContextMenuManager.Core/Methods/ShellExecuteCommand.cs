using BluePointLilac.Methods;
using System.IO;

namespace ContextMenuManager.Methods
{
    /// <summary>生成 ShellExecute 命令行（用于增强菜单中的 ShellExecute 项）</summary>
    static class ShellExecuteCommand
    {
        public static string GetCommand(string fileName, string arguments, string verb, int windowStyle, string directory = null)
        {
            arguments = arguments.Replace("\"", "\"\"");
            if(directory == null)
            {
                ObjectPath.GetFullFilePath(fileName, out string filePath);
                directory = Path.GetDirectoryName(filePath);
            }
            return "mshta vbscript:createobject(\"shell.application\").shellexecute" +
                $"(\"{fileName}\",\"{arguments}\",\"{directory}\",\"{verb}\",{windowStyle})(close)";
        }
    }
}
