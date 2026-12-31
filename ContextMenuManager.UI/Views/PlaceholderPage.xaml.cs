using ContextMenuManager.Methods;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace ContextMenuManager.UI.Views
{
    public partial class PlaceholderPage : UserControl, INavPage
    {
        public PlaceholderPage(string title, string message = null)
        {
            InitializeComponent();
            TitleText.Text = title;
            MessageText.Text = message ?? AppString.Other.NotMigrated;
        }

        public Task LoadAsync(CancellationToken token)
        {
            return Task.CompletedTask;
        }
    }
}
