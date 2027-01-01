using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace ContextMenuManager.UI.Views
{
    public partial class DictionariesPage : UserControl, INavPage
    {
        private readonly string[] cache = new string[6];

        public DictionariesPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.Dictionaries;
            btnOpenDicDir.Content = AppString.Menu.FileLocation;
            btnEdit.Content = AppString.Menu.Edit;
            btnSave.Content = AppString.Menu.Save;
            string[] tabs =
            {
                AppString.Other.DictionaryDescription,
                AppString.SideBar.AppLanguage,
                AppString.Other.GuidInfosDictionary,
                AppString.SideBar.DetailedEdit,
                AppString.SideBar.EnhanceMenu,
                AppString.Other.UwpMode
            };
            TabList.ItemsSource = tabs;
            TabList.SelectedIndex = 0;
        }

        public Task LoadAsync(CancellationToken token)
        {
            return Task.CompletedTask;
        }

        private void TabList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int index = TabList.SelectedIndex;
            if(index < 0) return;
            if(cache[index] == null) cache[index] = GetInitialText(index);
            ContentBox.Text = cache[index];
            ContentBox.ScrollToHome();
        }

        private static string GetInitialText(int index)
        {
            switch(index)
            {
                case 0: return AppString.Other.Dictionaries;
                case 1: return ContextMenuManager.Properties.Resources.AppLanguageDic;
                case 2: return ContextMenuManager.Properties.Resources.GuidInfosDic;
                case 3: return ContextMenuManager.Properties.Resources.DetailedEditDic;
                case 4: return ContextMenuManager.Properties.Resources.EnhanceMenusDic;
                case 5: return ContextMenuManager.Properties.Resources.UwpModeItemsDic;
                default: return string.Empty;
            }
        }

        private static string GetLanguageTemplateFileName()
        {
            LanguageFile template = LanguageFile.Parse(GetInitialText(1), "AppLanguageDic.json");
            return $"{template.Language}.json";
        }

        private void btnOpenDicDir_Click(object sender, RoutedEventArgs e)
        {
            ExternalProgram.OpenDirectory(AppConfig.DicsDir);
        }

        private void btnEdit_Click(object sender, RoutedEventArgs e)
        {
            int index = TabList.SelectedIndex;
            if(index >= 0) ExternalProgram.OpenNotepadWithText(GetInitialText(index));
        }

        private void btnSave_Click(object sender, RoutedEventArgs e)
        {
            int index = TabList.SelectedIndex;
            if(index < 0) return;
            string dirPath = AppConfig.UserDicsDir;
            SaveFileDialog dlg = new SaveFileDialog();
            switch(index)
            {
                case 1:
                    dirPath = AppConfig.LangsDir;
                    //模板内容是内置英文语言文件，默认文件名须与其language字段一致，否则启动时按文件名加载会被校验拒绝
                    dlg.FileName = GetLanguageTemplateFileName();
                    break;
                case 2:
                    dlg.FileName = AppConfig.GUIDINFOSDICINI;
                    break;
                case 3:
                    dlg.FileName = AppConfig.DETAILEDEDITDICXML;
                    break;
                case 4:
                    dlg.FileName = AppConfig.ENHANCEMENUSICXML;
                    break;
                case 5:
                    dlg.FileName = AppConfig.UWPMODEITEMSDICXML;
                    break;
            }
            dlg.Filter = $"{dlg.FileName}|*{Path.GetExtension(dlg.FileName)}";
            Directory.CreateDirectory(dirPath);
            dlg.InitialDirectory = dirPath;
            if(dlg.ShowDialog() != true) return;
            Encoding encoding = index == 1 ? new UTF8Encoding(false) : Encoding.Unicode;
            File.WriteAllText(dlg.FileName, GetInitialText(index), encoding);
        }
    }
}
