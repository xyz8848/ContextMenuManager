using ContextMenuManager.Methods;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Media;

namespace ContextMenuManager.UI.Services
{
    /// <summary>全局搜索索引中的一条右键菜单项</summary>
    public sealed class GlobalSearchEntry
    {
        public string NavKey { get; init; }
        /// <summary>目标页面内用于定位该行的键</summary>
        public string FocusKey { get; init; }
        public string Title { get; init; }
        public string Detail { get; init; }
        /// <summary>所属位置，如“经典菜单 › 文件”</summary>
        public string Source { get; init; }
        public ImageSource Icon { get; init; }

        internal string SearchText { get; init; }

        internal int MatchScore(string query, string[] tokens)
        {
            if(tokens.Length == 0) return -1;
            int score = 0;
            foreach(string token in tokens)
            {
                int titleIndex = (Title ?? string.Empty).IndexOf(token, StringComparison.OrdinalIgnoreCase);
                if(titleIndex == 0) score += 100;
                else if(titleIndex > 0) score += 50;
                else
                {
                    bool inDetail = !string.IsNullOrEmpty(Detail)
                        && Detail.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool inSource = !string.IsNullOrEmpty(Source)
                        && Source.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
                    if(inDetail) score += 20;
                    else if(inSource) score += 10;
                    else if(SearchText == null || SearchText.IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0) return -1;
                }
            }
            if(!string.IsNullOrEmpty(Title))
            {
                if(Title.Equals(query, StringComparison.OrdinalIgnoreCase)) score += 200;
                else if(Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) score += 30;
            }
            return score;
        }
    }

    /// <summary>汇总程序内所有右键菜单项，供顶部全局搜索使用</summary>
    public static class GlobalSearchService
    {
        private static readonly (string NavKey, ShellScene Scene, string Group, string Title)[] ShellScenes =
        {
            ("Classic.File", ShellScene.File, "Home", "File"),
            ("Classic.Folder", ShellScene.Folder, "Home", "Folder"),
            ("Classic.Directory", ShellScene.Directory, "Home", "Directory"),
            ("Classic.Background", ShellScene.Background, "Home", "Background"),
            ("Classic.Desktop", ShellScene.Desktop, "Home", "Desktop"),
            ("Classic.Drive", ShellScene.Drive, "Home", "Drive"),
            ("Classic.AllObjects", ShellScene.AllObjects, "Home", "AllObjects"),
            ("Classic.Computer", ShellScene.Computer, "Home", "Computer"),
            ("Classic.RecycleBin", ShellScene.RecycleBin, "Home", "RecycleBin"),
            ("Classic.Library", ShellScene.Library, "Home", "Library"),
            ("Type.LnkFile", ShellScene.LnkFile, "Type", "LnkFile"),
            ("Type.UwpLnk", ShellScene.UwpLnk, "Type", "UwpLnk"),
            ("Type.ExeFile", ShellScene.ExeFile, "Type", "ExeFile"),
            ("Type.UnknownType", ShellScene.UnknownType, "Type", "UnknownType"),
            ("Rule.DragDrop", ShellScene.DragDrop, "Rule", "DragDrop"),
            ("Rule.PublicReferences", ShellScene.CommandStore, "Rule", "PublicReferences")
        };

        /// <summary>在后台线程构建全量搜索索引（注册表/文件读取与图标提取均不占用 UI 线程）</summary>
        public static IReadOnlyList<GlobalSearchEntry> BuildIndex(CancellationToken token = default)
        {
            List<GlobalSearchEntry> list = new List<GlobalSearchEntry>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Add(GlobalSearchEntry entry)
            {
                if(entry == null) return;
                if(string.IsNullOrWhiteSpace(entry.Title) && string.IsNullOrWhiteSpace(entry.Detail)) return;
                if(!string.IsNullOrEmpty(entry.FocusKey))
                {
                    string identity = $"{entry.NavKey}\u0001{entry.FocusKey}";
                    if(!seen.Add(identity)) return;
                }
                list.Add(entry);
            }

            string SourceOf(string group, string title)
            {
                string groupTitle;
                switch(group)
                {
                    case "Home": groupTitle = AppString.ToolBar.Home; break;
                    case "Win11": groupTitle = AppString.ToolBar.Win11Menu; break;
                    case "Type": groupTitle = AppString.ToolBar.Type; break;
                    case "Rule": groupTitle = AppString.ToolBar.Rule; break;
                    default: groupTitle = group; break;
                }
                return string.IsNullOrEmpty(groupTitle) ? title : $"{groupTitle} › {title}";
            }

            void AddShellScene(string navKey, ShellScene scene, string group, string title)
            {
                token.ThrowIfCancellationRequested();
                string source = SourceOf(group, title);
                try
                {
                    List<ShellMenuEntry> entries = ShellMenuService.Load(scene);
                    foreach(ShellMenuEntry entry in entries)
                    {
                        token.ThrowIfCancellationRequested();
                        if(entry.Kind == ShellEntryKind.GroupHeader || entry.Kind == ShellEntryKind.Jump) continue;
                        string focusKey = GetShellFocusKey(entry);
                        string detail = !string.IsNullOrWhiteSpace(entry.Detail) ? entry.Detail
                            : (!string.IsNullOrWhiteSpace(entry.RegPath) ? entry.RegPath : entry.ToolTip);
                        Add(CreateEntry(navKey, focusKey, entry.Title, detail, source, entry.Icon, entry.RegPath, entry.KeyName));
                    }
                }
                catch(OperationCanceledException) { throw; }
                catch { }
            }

            foreach(var scene in ShellScenes)
            {
                AddShellScene(scene.NavKey, scene.Scene, scene.Group, GetSideBarTitle(scene.Title));
            }
            //按当前选择动态生成的场景：仅有选择时才存在菜单
            if(!string.IsNullOrEmpty(ShellMenuService.CurrentExtension))
                AddShellScene("Type.CustomExtension", ShellScene.CustomExtension, "Type", AppString.SideBar.CustomExtension);
            if(!string.IsNullOrEmpty(ShellMenuService.CurrentPerceivedType))
                AddShellScene("Type.PerceivedType", ShellScene.PerceivedType, "Type", AppString.SideBar.PerceivedType);
            if(!string.IsNullOrEmpty(ShellMenuService.CurrentDirectoryType))
                AddShellScene("Type.DirectoryType", ShellScene.DirectoryType, "Type", AppString.SideBar.DirectoryType);
            if(!string.IsNullOrEmpty(ShellMenuService.CurrentCustomRegPath))
                AddShellScene("Rule.CustomRegPath", ShellScene.CustomRegPath, "Rule", AppString.SideBar.CustomRegPath);

            token.ThrowIfCancellationRequested();
            try
            {
                string source = SourceOf("Home", AppString.SideBar.SendTo);
                foreach(SendToEntry entry in SendToService.Load())
                {
                    token.ThrowIfCancellationRequested();
                    Add(CreateEntry("Classic.SendTo", entry.FilePath, entry.Title, entry.Detail, source, entry.Icon, entry.FilePath));
                }
            }
            catch(OperationCanceledException) { throw; }
            catch { }

            token.ThrowIfCancellationRequested();
            try
            {
                string source = SourceOf("Home", AppString.SideBar.New);
                ShellNewLoadResult result = ShellNewService.Load();
                foreach(ShellNewItemData item in result.Items)
                {
                    token.ThrowIfCancellationRequested();
                    string detail = string.IsNullOrWhiteSpace(item.Extension) ? item.Command : item.Extension;
                    Add(CreateEntry("Classic.New", item.Extension, item.Title, detail, source, item.Icon, item.RegPath));
                }
            }
            catch(OperationCanceledException) { throw; }
            catch { }

            token.ThrowIfCancellationRequested();
            try
            {
                string baseTitle = AppString.SideBar.WinX;
                WinXLoadResult result = WinXService.Load();
                foreach(WinXGroupData group in result.Groups)
                {
                    token.ThrowIfCancellationRequested();
                    string source = SourceOf("Rule", $"{baseTitle} › {group.Title}");
                    foreach(WinXItemData item in group.Items)
                    {
                        token.ThrowIfCancellationRequested();
                        Add(CreateEntry("Rule.WinX", item.FilePath, item.Title, item.Detail, source, item.Icon, item.FilePath));
                    }
                }
            }
            catch(OperationCanceledException) { throw; }
            catch { }

            token.ThrowIfCancellationRequested();
            try
            {
                string source = SourceOf("Rule", AppString.SideBar.IEMenu);
                foreach(IeMenuItemData item in IeMenuService.Load())
                {
                    token.ThrowIfCancellationRequested();
                    Add(CreateEntry("Rule.IEMenu", item.RegPath, item.Title, item.Command, source, item.Icon, item.RegPath));
                }
            }
            catch(OperationCanceledException) { throw; }
            catch { }

            token.ThrowIfCancellationRequested();
            try
            {
                string source = SourceOf("Rule", AppString.SideBar.OpenWith);
                foreach(OpenWithItemData item in OpenWithService.Load(token))
                {
                    token.ThrowIfCancellationRequested();
                    string detail = string.IsNullOrWhiteSpace(item.FilePath) ? item.RegPath : item.FilePath;
                    Add(CreateEntry("Rule.OpenWith", item.RegPath, item.Title, detail, source, item.Icon, item.RegPath));
                }
            }
            catch(OperationCanceledException) { throw; }
            catch { }

            if(Win11Menu.IsSupported)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    string source = SourceOf("Win11", AppString.SideBar.Win11NewItems);
                    foreach(Win11NewMenuItem item in Win11Menu.GetNewMenuItems())
                    {
                        token.ThrowIfCancellationRequested();
                        Add(CreateEntry("Win11.NewItems", item.Clsid, item.Label, item.DllPath, source, null, item.Clsid));
                    }
                }
                catch(OperationCanceledException) { throw; }
                catch { }
            }

            return list;
        }

        /// <summary>按关键词过滤索引，空格分隔多个关键词需同时命中；按相关度排序</summary>
        public static List<GlobalSearchEntry> Search(IReadOnlyList<GlobalSearchEntry> index, string query,
            int maxResults, out int total)
        {
            total = 0;
            List<GlobalSearchEntry> results = new List<GlobalSearchEntry>();
            if(index == null || index.Count == 0 || string.IsNullOrWhiteSpace(query)) return results;
            query = query.Trim();
            string[] tokens = query.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if(tokens.Length == 0) return results;
            List<(GlobalSearchEntry Entry, int Score)> matches = new List<(GlobalSearchEntry, int)>();
            foreach(GlobalSearchEntry entry in index)
            {
                int score = entry.MatchScore(query, tokens);
                if(score >= 0) matches.Add((entry, score));
            }
            total = matches.Count;
            return matches
                .OrderByDescending(m => m.Score)
                .ThenBy(m => m.Entry.Title, StringComparer.CurrentCultureIgnoreCase)
                .Take(maxResults)
                .Select(m => m.Entry)
                .ToList();
        }

        /// <summary>该菜单行在所属页面中用于定位的唯一键</summary>
        public static string GetShellFocusKey(ShellMenuEntry entry)
        {
            if(entry == null) return null;
            switch(entry.Kind)
            {
                case ShellEntryKind.Shell: return "shell:" + entry.RegPath;
                case ShellEntryKind.ShellEx: return "shellext:" + entry.Guid.ToString("B");
                case ShellEntryKind.Uwp: return "uwp:" + entry.Guid.ToString("B");
                case ShellEntryKind.Rule: return "rule:" + entry.Title;
                default: return null;
            }
        }

        private static GlobalSearchEntry CreateEntry(string navKey, string focusKey, string title, string detail,
            string source, ImageSource icon, params string[] extraTokens)
        {
            List<string> tokens = new List<string> { title, detail, source };
            if(extraTokens != null) tokens.AddRange(extraTokens);
            string searchText = string.Join("\n", tokens.Where(t => !string.IsNullOrWhiteSpace(t)));
            return new GlobalSearchEntry
            {
                NavKey = navKey,
                FocusKey = focusKey,
                Title = title ?? string.Empty,
                Detail = detail ?? string.Empty,
                Source = source ?? string.Empty,
                Icon = icon,
                SearchText = searchText
            };
        }

        private static string GetSideBarTitle(string key)
        {
            switch(key)
            {
                case "File": return AppString.SideBar.File;
                case "Folder": return AppString.SideBar.Folder;
                case "Directory": return AppString.SideBar.Directory;
                case "Background": return AppString.SideBar.Background;
                case "Desktop": return AppString.SideBar.Desktop;
                case "Drive": return AppString.SideBar.Drive;
                case "AllObjects": return AppString.SideBar.AllObjects;
                case "Computer": return AppString.SideBar.Computer;
                case "RecycleBin": return AppString.SideBar.RecycleBin;
                case "Library": return AppString.SideBar.Library;
                case "LnkFile": return AppString.SideBar.LnkFile;
                case "UwpLnk": return AppString.SideBar.UwpLnk;
                case "ExeFile": return AppString.SideBar.ExeFile;
                case "UnknownType": return AppString.SideBar.UnknownType;
                case "DragDrop": return AppString.SideBar.DragDrop;
                case "PublicReferences": return AppString.SideBar.PublicReferences;
                default: return key;
            }
        }
    }
}
