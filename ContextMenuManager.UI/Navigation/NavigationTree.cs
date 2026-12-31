using ContextMenuManager.Methods;
using System.Collections.Generic;
using System.ComponentModel;

namespace ContextMenuManager.UI.Navigation
{
    /// <summary>侧栏中的一个页面入口</summary>
    public sealed class NavItem : INotifyPropertyChanged
    {
        private bool isSelected;

        public string Key { get; init; }
        public string Title { get; init; }
        /// <summary>同组内的视觉间隔，不对应页面</summary>
        public bool IsSpacer { get; init; }

        public bool IsSelected
        {
            get => isSelected;
            set
            {
                if(isSelected == value) return;
                isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    /// <summary>侧栏中的可折叠分组</summary>
    public sealed class NavGroup : INotifyPropertyChanged
    {
        private bool isExpanded;
        private bool hasSelection;

        public string Title { get; init; }
        public IReadOnlyList<NavItem> Items { get; init; }

        public bool IsExpanded
        {
            get => isExpanded;
            set
            {
                if(isExpanded == value) return;
                isExpanded = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
            }
        }

        /// <summary>当前页是否位于该分组内（折叠时用于在分组标题上标记）</summary>
        public bool HasSelection
        {
            get => hasSelection;
            set
            {
                if(hasSelection == value) return;
                hasSelection = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasSelection)));
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    /// <summary>按现有 MainForm 的工具栏/侧栏结构生成两级导航</summary>
    public static class NavigationTree
    {
        public static IReadOnlyList<NavGroup> Build()
        {
            List<NavGroup> groups = new List<NavGroup>();

            groups.Add(new NavGroup
            {
                Title = AppString.ToolBar.Home,
                Items = BuildItems(new (string, string)[]
                {
                    ("Classic.File", AppString.SideBar.File),
                    ("Classic.Folder", AppString.SideBar.Folder),
                    ("Classic.Directory", AppString.SideBar.Directory),
                    ("Classic.Background", AppString.SideBar.Background),
                    ("Classic.Desktop", AppString.SideBar.Desktop),
                    ("Classic.Drive", AppString.SideBar.Drive),
                    ("Classic.AllObjects", AppString.SideBar.AllObjects),
                    ("Classic.Computer", AppString.SideBar.Computer),
                    ("Classic.RecycleBin", AppString.SideBar.RecycleBin),
                    ("Classic.Library", AppString.SideBar.Library),
                    (null, null),
                    ("Classic.New", AppString.SideBar.New),
                    ("Classic.SendTo", AppString.SideBar.SendTo),
                })
            });

            if(Win11Menu.IsSupported)
            {
                groups.Add(new NavGroup
                {
                    Title = AppString.ToolBar.Win11Menu,
                    Items = BuildItems(new (string, string)[]
                    {
                        ("Win11.NewItems", AppString.SideBar.Win11NewItems),
                        ("Win11.Style", AppString.SideBar.Win11Menu),
                    })
                });
            }

            groups.Add(new NavGroup
            {
                Title = AppString.ToolBar.Type,
                Items = BuildItems(new (string, string)[]
                {
                    ("Type.LnkFile", AppString.SideBar.LnkFile),
                    ("Type.UwpLnk", AppString.SideBar.UwpLnk),
                    ("Type.ExeFile", AppString.SideBar.ExeFile),
                    (null, null),
                    ("Type.CustomExtension", AppString.SideBar.CustomExtension),
                    ("Type.PerceivedType", AppString.SideBar.PerceivedType),
                    ("Type.DirectoryType", AppString.SideBar.DirectoryType),
                    (null, null),
                    ("Type.UnknownType", AppString.SideBar.UnknownType),
                    ("Type.MenuAnalysis", AppString.SideBar.MenuAnalysis),
                })
            });

            groups.Add(new NavGroup
            {
                Title = AppString.ToolBar.Rule,
                Items = BuildItems(new (string, string)[]
                {
                    ("Rule.EnhanceMenu", AppString.SideBar.EnhanceMenu),
                    ("Rule.DetailedEdit", AppString.SideBar.DetailedEdit),
                    (null, null),
                    ("Rule.DragDrop", AppString.SideBar.DragDrop),
                    ("Rule.PublicReferences", AppString.SideBar.PublicReferences),
                    ("Rule.CustomRegPath", AppString.SideBar.CustomRegPath),
                    (null, null),
                    ("Rule.GuidBlocked", AppString.SideBar.GuidBlocked),
                    ("Rule.IEMenu", AppString.SideBar.IEMenu),
                    (null, null),
                    ("Rule.OpenWith", AppString.SideBar.OpenWith),
                    ("Rule.WinX", AppString.SideBar.WinX),
                })
            });

            groups.Add(new NavGroup
            {
                Title = AppString.ToolBar.About,
                Items = BuildItems(new (string, string)[]
                {
                    ("About.Settings", AppString.SideBar.AppSetting),
                    ("About.Language", AppString.SideBar.AppLanguage),
                    ("About.Dictionaries", AppString.SideBar.Dictionaries),
                    ("About.App", AppString.SideBar.AboutApp),
                })
            });

            return groups;
        }

        private static IReadOnlyList<NavItem> BuildItems((string key, string title)[] entries)
        {
            List<NavItem> items = new List<NavItem>();
            foreach((string key, string title) in entries)
            {
                if(key == null) items.Add(new NavItem { IsSpacer = true });
                else items.Add(new NavItem { Key = key, Title = title });
            }
            return items;
        }
    }
}
