using ContextMenuManager.Methods;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace ContextMenuManager.UI.Views
{
    public partial class AboutPage : UserControl, INavPage
    {
        public AboutPage()
        {
            InitializeComponent();
            TitleText.Text = AppString.SideBar.AboutApp;
            BodyText.Text = AppString.Other.AboutApp;
        }

        public Task LoadAsync(CancellationToken token)
        {
            return Task.CompletedTask;
        }
    }
}
