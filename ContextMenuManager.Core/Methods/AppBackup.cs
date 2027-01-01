using System;
using System.IO;

namespace ContextMenuManager.Methods
{
    /// <summary>将用户数据备份到配置目录的Backup文件夹</summary>
    public static class AppBackup
    {
        /// <summary>备份整个目录（含隐藏/系统/只读文件），返回备份路径；源目录不存在时返回null</summary>
        /// <param name="sourceDir">要备份的目录</param>
        /// <param name="title">备份名称前缀</param>
        public static string BackUpDirectory(string sourceDir, string title)
        {
            if(string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir)) return null;
            string safeTitle = ObjectPath.RemoveIllegalChars((title ?? string.Empty).Replace('\\', '_'));
            if(string.IsNullOrWhiteSpace(safeTitle)) safeTitle = "backup";
            string date = DateTime.Today.ToString("yyyy-MM-dd");
            string dirPath = ObjectPath.GetNewPathWithIndex(
                $@"{AppConfig.BackupDir}\{date}\{safeTitle} - {DateTime.Now:HH.mm.ss}",
                ObjectPath.PathType.Directory);
            CopyDirectory(sourceDir, dirPath);
            return dirPath;
        }

        private static void CopyDirectory(string srcDirPath, string dstDirPath)
        {
            Directory.CreateDirectory(dstDirPath);
            foreach(string srcSubDir in Directory.GetDirectories(srcDirPath))
            {
                string dstSubDir = Path.Combine(dstDirPath, Path.GetFileName(srcSubDir));
                CopyDirectory(srcSubDir, dstSubDir);
            }
            foreach(string srcFile in Directory.GetFiles(srcDirPath))
            {
                string dstFile = Path.Combine(dstDirPath, Path.GetFileName(srcFile));
                File.Copy(srcFile, dstFile, true);
                try { File.SetAttributes(dstFile, File.GetAttributes(srcFile)); } catch { }
            }
            try { File.SetAttributes(dstDirPath, File.GetAttributes(srcDirPath)); } catch { }
        }
    }
}
