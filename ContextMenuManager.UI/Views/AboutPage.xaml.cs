using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace ContextMenuManager.UI.Views
{
    public partial class AboutPage : UserControl, INavPage
    {
        private static readonly Regex NumberPrefixRegex = new Regex(@"^\d+\s*=\s*(.*)$", RegexOptions.Compiled);
        private static readonly Regex UrlRegex = new Regex(@"https?://[^\s]+", RegexOptions.Compiled);

        public AboutPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.AboutApp;
            RenderAboutText(AppString.Other.AboutApp);
        }

        public Task LoadAsync(CancellationToken token)
        {
            return Task.CompletedTask;
        }

        /// <summary>把 [分组] / “1 = 内容” 形式的关于文本渲染为分组标题与普通段落，链接可点击</summary>
        private void RenderAboutText(string text)
        {
            ContentPanel.Children.Clear();
            if(string.IsNullOrEmpty(text)) return;
            StringBuilder current = null;
            void Flush()
            {
                if(current == null || current.Length == 0) return;
                ContentPanel.Children.Add(CreateParagraph(current.ToString()));
                current = null;
            }
            foreach(string rawLine in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string line = rawLine.Trim();
                if(line.Length == 0)
                {
                    Flush();
                    continue;
                }
                if(line.StartsWith("[") && line.EndsWith("]"))
                {
                    Flush();
                    TextBlock header = new TextBlock
                    {
                        Text = line.Substring(1, line.Length - 2),
                        FontSize = 14,
                        FontWeight = FontWeights.SemiBold,
                        Margin = new Thickness(0, ContentPanel.Children.Count == 0 ? 0 : 16, 0, 6)
                    };
                    header.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
                    ContentPanel.Children.Add(header);
                    continue;
                }
                Match match = NumberPrefixRegex.Match(line);
                if(match.Success)
                {
                    Flush();
                    current = new StringBuilder(match.Groups[1].Value.Trim());
                }
                else
                {
                    if(current == null) current = new StringBuilder();
                    else current.Append('\n');
                    current.Append(line);
                }
            }
            Flush();
        }

        private static TextBlock CreateParagraph(string text)
        {
            TextBlock block = new TextBlock
            {
                FontSize = 13,
                LineHeight = 21,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            };
            block.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            int index = 0;
            foreach(Match match in UrlRegex.Matches(text))
            {
                if(match.Index > index)
                {
                    block.Inlines.Add(new Run(text.Substring(index, match.Index - index)));
                }
                string url = match.Value;
                Hyperlink link = new Hyperlink(new Run(url))
                {
                    NavigateUri = new System.Uri(url)
                };
                link.SetResourceReference(TextElement.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
                link.RequestNavigate += (s, e) =>
                {
                    e.Handled = true;
                    ExternalProgram.OpenWebUrl(e.Uri.AbsoluteUri);
                };
                block.Inlines.Add(link);
                index = match.Index + match.Length;
            }
            if(index < text.Length)
            {
                block.Inlines.Add(new Run(text.Substring(index)));
            }
            return block;
        }
    }
}
