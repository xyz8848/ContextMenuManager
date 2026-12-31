using BluePointLilac.Controls;
using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace ContextMenuManager.Controls
{
    sealed class LanguagesBox : FlowLayoutPanel
    {
        public LanguagesBox()
        {
            this.SuspendLayout();
            this.Dock = DockStyle.Fill;
            this.Font = SystemFonts.MenuFont;
            this.Font = new Font(this.Font.FontFamily, this.Font.Size + 1F);
            this.Controls.AddRange(new Control[] { cmbLanguages, btnOpenDir });
            this.VisibleChanged += (sender, e) => this.SetEnabled(this.Visible);
            cmbLanguages.SelectionChangeCommitted += (sender, e) => ChangeLanguage();
            btnOpenDir.MouseDown += (sender, e) => ExternalProgram.OpenDirectory(AppConfig.LangsDir);
            ToolTipBox.SetToolTip(btnOpenDir, AppString.Menu.FileLocation);
            cmbLanguages.AutosizeDropDownWidth();
            this.OnResize(null);
            this.ResumeLayout();
        }

        readonly ComboBox cmbLanguages = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 170.DpiZoom(),
        };
        readonly PictureButton btnOpenDir = new PictureButton(AppImage.Open);
        readonly List<string> languages = new List<string>();
        readonly Dictionary<string, LanguageFile> languageFiles
            = new Dictionary<string, LanguageFile>(StringComparer.OrdinalIgnoreCase);

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int a = 20.DpiZoom();
            cmbLanguages.Margin = btnOpenDir.Margin = new Padding(a, a, 0, 0);
        }

        public void LoadLanguages()
        {
            cmbLanguages.Items.Clear();
            languages.Clear();
            languageFiles.Clear();

            cmbLanguages.Items.Add($"{AppString.BaseLanguage.Language} {AppString.BaseLanguage.Name}");
            languages.Add("default");
            languageFiles.Add("default", AppString.BaseLanguage);

            if(Directory.Exists(AppConfig.LangsDir))
            {
                foreach(string fileName in Directory.GetFiles(AppConfig.LangsDir, "*.json"))
                {
                    string langCode = Path.GetFileNameWithoutExtension(fileName);
                    LanguageFile language;
                    try
                    {
                        language = LanguageFile.LoadFile(fileName);
                    }
                    catch(Exception ex)
                    {
                        AppMessageBox.Show(ex.Message, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        continue;
                    }
                    cmbLanguages.Items.Add($"{language.Language} {language.Name}");
                    languages.Add(langCode);
                    languageFiles[langCode] = language;
                }
            }

            cmbLanguages.SelectedIndex = GetSelectIndex();
        }

        private void ChangeLanguage()
        {
            int index = GetSelectIndex();
            if(cmbLanguages.SelectedIndex == index) return;
            string language = languages[cmbLanguages.SelectedIndex];
            string msg = "";
            if(cmbLanguages.SelectedIndex != 0)
            {
                if(languageFiles.TryGetValue(language, out LanguageFile file))
                {
                    msg = file.GetString("Message", "RestartApp");
                }
            }
            if(string.IsNullOrWhiteSpace(msg)) msg = AppString.Message.RestartApp;
            if(AppMessageBox.Show(msg, MessageBoxButtons.OKCancel) != DialogResult.OK)
            {
                cmbLanguages.SelectedIndex = index;
            }
            else
            {
                if(language == CultureInfo.CurrentUICulture.Name) language = "";
                AppConfig.Language = language;
                SingleInstance.Restart();
            }
        }

        private int GetSelectIndex()
        {
            int index = languages.FindIndex(language => language.Equals(AppConfig.Language, StringComparison.OrdinalIgnoreCase));
            if(index == -1) index = 0;
            return index;
        }
    }
}
