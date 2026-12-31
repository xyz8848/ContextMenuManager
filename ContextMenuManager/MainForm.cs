using BluePointLilac.Controls;
using BluePointLilac.Methods;
using ContextMenuManager.Controls;
using ContextMenuManager.Methods;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace ContextMenuManager
{
    sealed class MainForm : MyMainForm
    {
        public enum Tabs { Classic, Win11, Type, Rule, About }

        public MainForm()
        {
            this.TopMost = AppConfig.TopMost;
            this.Size = AppConfig.MainFormSize;
            this.Text = AppString.General.AppName;
            this.Controls.Add(explorerRestarter);
            InitToolBar();
            MainBody.Controls.AddRange(MainControls);
            ToolBar.SelectedButtonChanged += (sender, e) => SwitchTab();
            SideBar.HoverIndexChanged += (sender, e) => ShowItemInfo();
            SideBar.SelectIndexChanged += (sender, e) => SwitchItem();
            this.Shown += (sender, e) => FirstRunDownloadLanguage();
            this.FormClosing += (sender, e) => CloseMainForm();
            HoveredToShowItemPath();
            DragDropToAnalysis();
            AddContextMenus();
            ResizeSideBar();
            JumpItem(Tabs.Classic, 0);
        }

        readonly Dictionary<Tabs, MyToolBarButton> tabButtons = new Dictionary<Tabs, MyToolBarButton>();
        readonly Dictionary<Tabs, int> lastItemIndex = new Dictionary<Tabs, int>();

        private void InitToolBar()
        {
            MyToolBarButton homeButton = new MyToolBarButton(AppImage.Home, AppString.ToolBar.Home);
            MyToolBarButton win11Button = new MyToolBarButton(AppImage.Win11Menu, AppString.ToolBar.Win11Menu);
            MyToolBarButton typeButton = new MyToolBarButton(AppImage.Type, AppString.ToolBar.Type);
            MyToolBarButton ruleButton = new MyToolBarButton(AppImage.Star, AppString.ToolBar.Rule);
            MyToolBarButton refreshButton = new MyToolBarButton(AppImage.Refresh, AppString.ToolBar.Refresh);
            MyToolBarButton aboutButton = new MyToolBarButton(AppImage.About, AppString.ToolBar.About);
            List<MyToolBarButton> buttons = new List<MyToolBarButton> { homeButton };
            tabButtons[Tabs.Classic] = homeButton;
            if(Win11Menu.IsSupported)
            {
                buttons.Add(win11Button);
                tabButtons[Tabs.Win11] = win11Button;
            }
            buttons.Add(typeButton); tabButtons[Tabs.Type] = typeButton;
            buttons.Add(ruleButton); tabButtons[Tabs.Rule] = ruleButton;
            buttons.Add(refreshButton);
            buttons.Add(aboutButton); tabButtons[Tabs.About] = aboutButton;
            ToolBar.AddButtons(buttons.ToArray());
            refreshButton.CanBeSelected = false;
            refreshButton.MouseDown += (sender, e) => RefreshApp();
        }

        private Control[] MainControls => new Control[]
        {
            shellList, shellNewList, sendToList, openWithList, winXList, win11MenuBox,
            enhanceMenusList, detailedEditList, guidBlockedList, iEList,
            appSettingBox, languagesBox, dictionariesBox, aboutMeBox, donateBox
        };

        readonly ShellList shellList = new ShellList();
        readonly ShellNewList shellNewList = new ShellNewList();
        readonly SendToList sendToList = new SendToList();
        readonly OpenWithList openWithList = new OpenWithList();
        readonly WinXList winXList = new WinXList();
        readonly Win11MenuBox win11MenuBox = new Win11MenuBox();

        readonly EnhanceMenusList enhanceMenusList = new EnhanceMenusList();
        readonly DetailedEditList detailedEditList = new DetailedEditList();
        readonly GuidBlockedList guidBlockedList = new GuidBlockedList();
        readonly IEList iEList = new IEList();

        readonly AppSettingBox appSettingBox = new AppSettingBox();
        readonly LanguagesBox languagesBox = new LanguagesBox();
        readonly DictionariesBox dictionariesBox = new DictionariesBox();
        readonly ReadOnlyRichTextBox aboutMeBox = new ReadOnlyRichTextBox();
        readonly DonateBox donateBox = new DonateBox();
        readonly ExplorerRestarter explorerRestarter = new ExplorerRestarter();

        static readonly string[] ClassicItems =
        {
            AppString.SideBar.File,
            AppString.SideBar.Folder,
            AppString.SideBar.Directory,
            AppString.SideBar.Background,
            AppString.SideBar.Desktop,
            AppString.SideBar.Drive,
            AppString.SideBar.AllObjects,
            AppString.SideBar.Computer,
            AppString.SideBar.RecycleBin,
            AppString.SideBar.Library,
            null,
            AppString.SideBar.New,
            AppString.SideBar.SendTo
        };
        static readonly string[] ClassicItemInfos =
        {
            AppString.StatusBar.File,
            AppString.StatusBar.Folder,
            AppString.StatusBar.Directory,
            AppString.StatusBar.Background,
            AppString.StatusBar.Desktop,
            AppString.StatusBar.Drive,
            AppString.StatusBar.AllObjects,
            AppString.StatusBar.Computer,
            AppString.StatusBar.RecycleBin,
            AppString.StatusBar.Library,
            null,
            AppString.StatusBar.New,
            AppString.StatusBar.SendTo
        };

        static readonly string[] Win11Items =
        {
            AppString.SideBar.Win11NewItems,
            AppString.SideBar.Win11Menu
        };

        static readonly string[] Win11ItemInfos =
        {
            AppString.StatusBar.Win11NewItems,
            AppString.StatusBar.Win11Menu
        };

        static readonly string[] TypeItems =
        {
            AppString.SideBar.LnkFile,
            AppString.SideBar.UwpLnk,
            AppString.SideBar.ExeFile,
            null,
            AppString.SideBar.CustomExtension,
            AppString.SideBar.PerceivedType,
            AppString.SideBar.DirectoryType,
            null,
            AppString.SideBar.UnknownType,
            AppString.SideBar.MenuAnalysis
        };
        static readonly string[] TypeItemInfos =
        {
            AppString.StatusBar.LnkFile,
            AppString.StatusBar.UwpLnk,
            AppString.StatusBar.ExeFile,
            null,
            AppString.StatusBar.CustomExtension,
            AppString.StatusBar.PerceivedType,
            AppString.StatusBar.DirectoryType,
            null,
            AppString.StatusBar.UnknownType,
            AppString.StatusBar.MenuAnalysis
        };

        static readonly string[] RuleItems =
        {
            AppString.SideBar.EnhanceMenu,
            AppString.SideBar.DetailedEdit,
            null,
            AppString.SideBar.DragDrop,
            AppString.SideBar.PublicReferences,
            AppString.SideBar.CustomRegPath,
            null,
            AppString.SideBar.GuidBlocked,
            AppString.SideBar.IEMenu,
            null,
            AppString.SideBar.OpenWith,
            AppString.SideBar.WinX
        };
        static readonly string[] RuleItemInfos =
        {
            AppString.StatusBar.EnhanceMenu,
            AppString.StatusBar.DetailedEdit,
            null,
            AppString.StatusBar.DragDrop,
            AppString.StatusBar.PublicReferences,
            AppString.StatusBar.CustomRegPath,
            null,
            AppString.StatusBar.GuidBlocked,
            AppString.StatusBar.IEMenu,
            null,
            AppString.StatusBar.OpenWith,
            AppString.StatusBar.WinX
        };

        static readonly string[] AboutItems =
        {
            AppString.SideBar.AppSetting,
            AppString.SideBar.AppLanguage,
            AppString.SideBar.Dictionaries,
            AppString.SideBar.AboutApp,
            AppString.SideBar.Donate
        };

        static readonly string[] SettingItems =
        {
            AppString.Other.TopMost,
            null,
            AppString.Other.ShowFilePath,
            AppString.Other.HideDisabledItems,
            null,
            AppString.Other.OpenMoreRegedit,
            AppString.Other.OpenMoreExplorer,
        };

        static readonly ShellList.Scenes[] GeneralShellScenes =
        {
            ShellList.Scenes.File,
            ShellList.Scenes.Folder,
            ShellList.Scenes.Directory,
            ShellList.Scenes.Background,
            ShellList.Scenes.Desktop,
            ShellList.Scenes.Drive,
            ShellList.Scenes.AllObjects,
            ShellList.Scenes.Computer,
            ShellList.Scenes.RecycleBin,
            ShellList.Scenes.Library
        };

        static readonly ShellList.Scenes?[] TypeShellScenes =
        {
            ShellList.Scenes.LnkFile,
            ShellList.Scenes.UwpLnk,
            ShellList.Scenes.ExeFile,
            null,
            ShellList.Scenes.CustomExtension,
            ShellList.Scenes.PerceivedType,
            ShellList.Scenes.DirectoryType,
            null,
            ShellList.Scenes.UnknownType,
            ShellList.Scenes.MenuAnalysis
        };

        private Tabs? CurrentTab
        {
            get
            {
                if(ToolBar.SelectedButton == null) return null;
                foreach(KeyValuePair<Tabs, MyToolBarButton> item in tabButtons)
                {
                    if(item.Value == ToolBar.SelectedButton) return item.Key;
                }
                return null;
            }
        }

        private static string[] GetSideBarItems(Tabs tab)
        {
            switch(tab)
            {
                case Tabs.Classic: return ClassicItems;
                case Tabs.Win11: return Win11Items;
                case Tabs.Type: return TypeItems;
                case Tabs.Rule: return RuleItems;
                case Tabs.About: return AboutItems;
                default: return null;
            }
        }

        private int GetLastItemIndex(Tabs tab)
        {
            return lastItemIndex.TryGetValue(tab, out int index) ? index : 0;
        }

        public void JumpItem(Tabs tab, int sideBarIndex)
        {
            if(!tabButtons.TryGetValue(tab, out MyToolBarButton button)) return;
            lastItemIndex[tab] = sideBarIndex;
            if(ToolBar.SelectedButton != button)
            {
                ToolBar.SelectedButton = button;
                return;
            }
            if(SideBar.SelectedIndex != sideBarIndex) SideBar.SelectedIndex = sideBarIndex;
            else SwitchItem();
        }

        public void ReloadCurrentItem()
        {
            SwitchItem();
        }

        private void RefreshApp()
        {
            this.Cursor = Cursors.WaitCursor;
            ObjectPath.FilePathDic.Clear();
            AppConfig.ReloadConfig();
            GuidInfo.ReloadDics();
            XmlDicHelper.ReloadDics();
            this.SwitchItem();
            this.Cursor = Cursors.Default;
        }

        private void SwitchTab()
        {
            Tabs? tab = CurrentTab;
            if(tab == null) return;
            SideBar.ItemNames = GetSideBarItems(tab.Value);
            SideBar.SelectedIndex = GetLastItemIndex(tab.Value);
            this.OnResize(EventArgs.Empty);
        }

        private void SwitchItem()
        {
            foreach(Control ctr in MainControls)
            {
                ctr.Visible = false;
                if(ctr is MyList list) list.ClearItems();
            }
            Tabs? tab = CurrentTab;
            if(tab == null || SideBar.SelectedIndex == -1) return;
            switch(tab.Value)
            {
                case Tabs.Classic:
                    SwitchClassicItem(); break;
                case Tabs.Win11:
                    win11MenuBox.LoadItems(SideBar.SelectedIndex); win11MenuBox.Visible = true; break;
                case Tabs.Type:
                    SwitchTypeItem(); break;
                case Tabs.Rule:
                    SwitchRuleItem(); break;
                case Tabs.About:
                    SwitchAboutItem(); break;
            }
            lastItemIndex[tab.Value] = SideBar.SelectedIndex;
            this.SuspendMainBodyWhenMove = MainControls.ToList().Any(ctr => ctr.Controls.Count > 50);
        }

        private void ShowItemInfo()
        {
            if(SideBar.HoveredIndex >= 0)
            {
                string[] infos = null;
                Tabs? tab = CurrentTab;
                if(tab != null)
                {
                    switch(tab.Value)
                    {
                        case Tabs.Classic: infos = ClassicItemInfos; break;
                        case Tabs.Win11: infos = Win11ItemInfos; break;
                        case Tabs.Type: infos = TypeItemInfos; break;
                        case Tabs.Rule: infos = RuleItemInfos; break;
                    }
                }
                if(infos != null && SideBar.HoveredIndex < infos.Length)
                {
                    StatusBar.Text = infos[SideBar.HoveredIndex]; return;
                }
            }
            StatusBar.Text = MyStatusBar.DefaultText;
        }

        private void HoveredToShowItemPath()
        {
            foreach(Control ctr in MainBody.Controls)
            {
                if(ctr is MyList list && list != appSettingBox)
                {
                    list.HoveredItemChanged += (sender, e) =>
                    {
                        if(!AppConfig.ShowFilePath) return;
                        MyListItem item = list.HoveredItem;
                        foreach(string prop in new[] { "ItemFilePath", "RegPath", "GroupPath", "SelectedPath" })
                        {
                            string path = item.GetType().GetProperty(prop)?.GetValue(item, null)?.ToString();
                            if(!path.IsNullOrWhiteSpace()) { StatusBar.Text = path; return; }
                        }
                        StatusBar.Text = item.Text;
                    };
                }
            }
        }

        private void DragDropToAnalysis()
        {
            var droper = new ElevatedFileDroper(this);
            droper.DragDrop += (sender, e) =>
            {
                ShellList.CurrentFileObjectPath = droper.DropFilePaths[0];
                JumpItem(Tabs.Type, 9);
            };
        }

        private void SwitchClassicItem()
        {
            switch(SideBar.SelectedIndex)
            {
                case 11:
                    shellNewList.LoadItems(); shellNewList.Visible = true; break;
                case 12:
                    sendToList.LoadItems(); sendToList.Visible = true; break;
                default:
                    shellList.Scene = GeneralShellScenes[SideBar.SelectedIndex];
                    shellList.LoadItems(); shellList.Visible = true; break;
            }
        }

        private void SwitchTypeItem()
        {
            shellList.Scene = (ShellList.Scenes)TypeShellScenes[SideBar.SelectedIndex];
            shellList.LoadItems();
            shellList.Visible = true;
        }

        private void SwitchRuleItem()
        {
            switch(SideBar.SelectedIndex)
            {
                case 0:
                    enhanceMenusList.ScenePath = null; enhanceMenusList.LoadItems(); enhanceMenusList.Visible = true; break;
                case 1:
                    detailedEditList.GroupGuid = Guid.Empty; detailedEditList.LoadItems(); detailedEditList.Visible = true; break;
                case 3:
                    shellList.Scene = ShellList.Scenes.DragDrop; shellList.LoadItems(); shellList.Visible = true; break;
                case 4:
                    shellList.Scene = ShellList.Scenes.CommandStore; shellList.LoadItems(); shellList.Visible = true; break;
                case 5:
                    shellList.Scene = ShellList.Scenes.CustomRegPath; shellList.LoadItems(); shellList.Visible = true; break;
                case 7:
                    guidBlockedList.LoadItems(); guidBlockedList.Visible = true; break;
                case 8:
                    iEList.LoadItems(); iEList.Visible = true; break;
                case 10:
                    openWithList.LoadItems(); openWithList.Visible = true; break;
                case 11:
                    winXList.LoadItems(); winXList.Visible = true; break;
            }
        }

        private void SwitchAboutItem()
        {
            switch(SideBar.SelectedIndex)
            {
                case 0:
                    appSettingBox.LoadItems(); appSettingBox.Visible = true;
                    break;
                case 1:
                    languagesBox.LoadLanguages(); languagesBox.Visible = true;
                    break;
                case 2:
                    dictionariesBox.LoadText(); dictionariesBox.Visible = true;
                    break;
                case 3:
                    if(aboutMeBox.TextLength == 0) aboutMeBox.LoadIni(AppString.Other.AboutApp);
                    aboutMeBox.Visible = true; break;
                case 4:
                    donateBox.Visible = true; break;
            }
        }

        private void ResizeSideBar()
        {
            SideBar.Width = 0;
            string[] strs = ClassicItems.Concat(Win11Items).Concat(TypeItems).Concat(RuleItems).Concat(AboutItems).ToArray();
            Array.ForEach(strs, str => SideBar.Width = Math.Max(SideBar.Width, SideBar.GetItemWidth(str)));
        }

        private void AddContextMenus()
        {
            var dic = new Dictionary<Tabs, string[]>
            {
                { Tabs.Classic, ClassicItems },
                { Tabs.Win11, Win11Items },
                { Tabs.Type, TypeItems },
                { Tabs.Rule, RuleItems },
                { Tabs.About, SettingItems }
            };

            foreach(var item in dic)
            {
                if(!tabButtons.TryGetValue(item.Key, out MyToolBarButton button)) continue;
                ContextMenuStrip cms = new ContextMenuStrip();
                cms.MouseEnter += (sender, e) =>
                {
                    if(button != ToolBar.SelectedButton) button.Opacity = 0.2F;
                };
                cms.Closed += (sender, e) =>
                {
                    if(button != ToolBar.SelectedButton) button.Opacity = 0;
                };
                button.MouseDown += (sender, e) =>
                {
                    if(e.Button != MouseButtons.Right) return;
                    if(button == ToolBar.SelectedButton) return;
                    cms.Show(button, e.Location);
                };
                for(int i = 0; i < item.Value.Length; i++)
                {
                    if(item.Value[i] == null) cms.Items.Add(new ToolStripSeparator());
                    else
                    {
                        ToolStripMenuItem tsi = new ToolStripMenuItem(item.Value[i]);
                        cms.Items.Add(tsi);
                        int index = i;
                        if(item.Key != Tabs.About)
                        {
                            Tabs tab = item.Key;
                            tsi.Click += (sender, e) => JumpItem(tab, index);
                            cms.Opening += (sender, e) => tsi.Checked = GetLastItemIndex(tab) == index;
                        }
                        else
                        {
                            tsi.Click += (sender, e) =>
                            {
                                switch(index)
                                {
                                    case 0:
                                        AppConfig.TopMost = this.TopMost = !tsi.Checked; break;
                                    case 2:
                                        AppConfig.ShowFilePath = !tsi.Checked; break;
                                    case 3:
                                        AppConfig.HideDisabledItems = !tsi.Checked; SwitchItem(); break;
                                    case 5:
                                        AppConfig.OpenMoreRegedit = !tsi.Checked; break;
                                    case 6:
                                        AppConfig.OpenMoreExplorer = !tsi.Checked; break;
                                }
                            };
                            cms.Opening += (sender, e) =>
                            {
                                switch(index)
                                {
                                    case 0:
                                        tsi.Checked = this.TopMost; break;
                                    case 2:
                                        tsi.Checked = AppConfig.ShowFilePath; break;
                                    case 3:
                                        tsi.Checked = AppConfig.HideDisabledItems; break;
                                    case 5:
                                        tsi.Checked = AppConfig.OpenMoreRegedit; break;
                                    case 6:
                                        tsi.Checked = AppConfig.OpenMoreExplorer; break;
                                }
                            };
                        }
                    }
                }
            }
        }

        private void FirstRunDownloadLanguage()
        {
            if(AppConfig.IsFirstRun && CultureInfo.CurrentUICulture.Name != "zh-CN")
            {
                if(AppMessageBox.Show("It is detected that you may be running this program for the first time,\n" +
                    "and your system display language is not simplified Chinese (zh-CN),\n" +
                    "do you need to download another language?",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    JumpItem(Tabs.About, 1);
                    languagesBox.ShowLanguageDialog();
                }
            }
        }

        private void CloseMainForm()
        {
            if(explorerRestarter.Visible && AppMessageBox.Show(explorerRestarter.Text,
                MessageBoxButtons.OKCancel) == DialogResult.OK) ExternalProgram.RestartExplorer();
            this.Opacity = 0;
            this.WindowState = FormWindowState.Normal;
            explorerRestarter.Visible = false;
            AppConfig.MainFormSize = this.Size;
        }
    }
}
