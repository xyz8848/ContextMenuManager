using BluePointLilac.Controls;
using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System.Drawing;
using System.Windows.Forms;

namespace ContextMenuManager.Controls
{
    sealed class Win11MenuBox : MyList
    {
        public Win11MenuBox()
        {
            this.SuspendLayout();
            this.Font = SystemFonts.MenuFont;
            this.Font = new Font(this.Font.FontFamily, this.Font.Size + 1F);
            mliClassicMenu.AddCtr(chkClassicMenu);
            ToolTipBox.SetToolTip(chkClassicMenu, AppString.Tip.Win11ClassicMenu);
            chkClassicMenu.CheckChanged += () =>
            {
                if(loading) return;
                if(chkClassicMenu.Checked) Win11Menu.EnableClassicMenu();
                else Win11Menu.RestoreDefaultMenu();
                UpdateStatusText();
                ExplorerRestarter.Show();
            };
            this.ResumeLayout();
        }

        readonly MyListItem mliClassicMenu = new MyListItem
        {
            Text = AppString.Other.Win11ClassicMenu
        };
        readonly MyCheckBox chkClassicMenu = new MyCheckBox();
        readonly MyListItem mliStatus = new MyListItem();

        private bool loading;

        public override void ClearItems()
        {
            this.Controls.Clear();
        }

        public void LoadItems()
        {
            loading = true;
            this.AddItems(new[] { mliClassicMenu, mliStatus });
            foreach(MyListItem item in this.Controls) item.HasImage = false;
            chkClassicMenu.Checked = Win11Menu.IsClassicMenuEnabled;
            UpdateStatusText();
            loading = false;
        }

        private void UpdateStatusText()
        {
            mliStatus.Text = Win11Menu.IsClassicMenuEnabled
                ? AppString.Other.Win11CurrentClassic
                : AppString.Other.Win11CurrentNew;
        }
    }
}
