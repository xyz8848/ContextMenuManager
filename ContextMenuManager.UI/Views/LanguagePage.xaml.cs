using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using ContextMenuManager.UI.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace ContextMenuManager.UI.Views
{
    public partial class LanguagePage : UserControl, INavPage
    {
        private sealed class LanguageOption
        {
            public string Code { get; init; }
            public string Display { get; init; }
            public LanguageFile File { get; init; }
            public override string ToString() => Display;
        }

        private readonly List<LanguageOption> languages = new List<LanguageOption>();
        private bool loading = true;

        public LanguagePage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.AppLanguage;
            btnOpenDir.Content = AppString.Menu.FileLocation;
            cmbLanguages.DisplayMemberPath = "Display";
        }

        public async Task LoadAsync(CancellationToken token)
        {
            loading = true;
            cmbLanguages.ItemsSource = null;
            languages.Clear();

            List<string> errors = new List<string>();
            List<LanguageOption> options = await Task.Run(() =>
            {
                List<LanguageOption> list = new List<LanguageOption>
                {
                    new LanguageOption
                    {
                        Code = "default",
                        Display = $"{AppString.BaseLanguage.Language} {AppString.BaseLanguage.Name}",
                        File = AppString.BaseLanguage
                    }
                };
                if(Directory.Exists(AppConfig.LangsDir))
                {
                    foreach(string fileName in Directory.GetFiles(AppConfig.LangsDir, "*.json"))
                    {
                        token.ThrowIfCancellationRequested();
                        try
                        {
                            LanguageFile file = LanguageFile.LoadFile(fileName);
                            list.Add(new LanguageOption
                            {
                                Code = Path.GetFileNameWithoutExtension(fileName),
                                Display = $"{file.Language} {file.Name}",
                                File = file
                            });
                        }
                        catch(Exception ex)
                        {
                            errors.Add($"{Path.GetFileName(fileName)}: {ex.Message}");
                        }
                    }
                }
                //内嵌语言兜底：配置目录无同名文件时也可选用，全新安装即有完整翻译
                foreach(KeyValuePair<string, string> kv in AppConfig.EmbeddedLanguages)
                {
                    if(list.Any(l => l.Code.Equals(kv.Key, StringComparison.OrdinalIgnoreCase))) continue;
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        LanguageFile file = LanguageFile.Parse(kv.Value, $"{kv.Key}.json");
                        list.Add(new LanguageOption
                        {
                            Code = kv.Key,
                            Display = $"{file.Language} {file.Name}",
                            File = file
                        });
                    }
                    catch(Exception ex)
                    {
                        errors.Add($"{kv.Key}.json: {ex.Message}");
                    }
                }
                return list;
            }, token);
            token.ThrowIfCancellationRequested();

            languages.AddRange(options);
            cmbLanguages.ItemsSource = languages;
            cmbLanguages.SelectedIndex = GetSelectIndex();
            loading = false;
            if(errors.Count > 0) await AppDialog.AlertAsync(string.Join("\n", errors));
        }

        private int GetSelectIndex()
        {
            int index = languages.FindIndex(l => l.Code.Equals(AppConfig.Language, StringComparison.OrdinalIgnoreCase));
            return index == -1 ? 0 : index;
        }

        private async void cmbLanguages_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if(loading || cmbLanguages.SelectedItem is not LanguageOption option) return;
            int current = GetSelectIndex();
            if(cmbLanguages.SelectedIndex == current) return;
            string msg = option.File?.GetString("Message", "RestartApp");
            if(string.IsNullOrWhiteSpace(msg)) msg = AppString.Message.RestartApp;
            if(!await AppDialog.ConfirmAsync(msg))
            {
                loading = true;
                cmbLanguages.SelectedIndex = current;
                loading = false;
                return;
            }
            string language = option.Code;
            if(language == CultureInfo.CurrentUICulture.Name) language = "";
            AppConfig.Language = language;
            SingleInstance.Restart();
        }

        private void btnOpenDir_Click(object sender, RoutedEventArgs e)
        {
            ExternalProgram.OpenDirectory(AppConfig.LangsDir);
        }
    }
}
