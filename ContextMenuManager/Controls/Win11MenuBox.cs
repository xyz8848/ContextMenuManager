using BluePointLilac.Controls;
using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System.Collections.Generic;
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
            ToolTipBox.SetToolTip(mliNewMenuHeader, AppString.Tip.Win11NewMenuItems);
            this.ResumeLayout();
        }

        readonly MyListItem mliClassicMenu = new MyListItem
        {
            Text = AppString.Other.Win11ClassicMenu
        };
        readonly MyCheckBox chkClassicMenu = new MyCheckBox();
        readonly MyListItem mliStatus = new MyListItem();
        readonly MyListItem mliNewMenuHeader = new MyListItem
        {
            Text = AppString.Other.Win11NewMenuItems
        };
        readonly MyListItem mliNoNewMenuItems = new MyListItem
        {
            Text = AppString.Other.Win11NoNewMenuItems
        };
        readonly List<MyListItem> newMenuItemControls = new List<MyListItem>();

        private bool loading;

        public override void ClearItems()
        {
            this.SuspendLayout();
            foreach(MyListItem item in newMenuItemControls)
            {
                this.Controls.Remove(item);
                item.Dispose();
            }
            newMenuItemControls.Clear();
            this.Controls.Clear();
            this.ResumeLayout();
        }

        public void LoadItems()
        {
            loading = true;
            this.SuspendLayout();
            ClearItems();
            this.AddItem(mliClassicMenu);
            this.AddItem(mliStatus);
            chkClassicMenu.Checked = Win11Menu.IsClassicMenuEnabled;
            UpdateStatusText();
            this.AddItem(mliNewMenuHeader);
            List<Win11NewMenuItem> items = Win11Menu.GetNewMenuItems();
            if(items.Count == 0) this.AddItem(mliNoNewMenuItems);
            foreach(Win11NewMenuItem item in items) AddNewMenuItem(item);
            foreach(MyListItem item in this.Controls) item.HasImage = false;
            this.ResumeLayout();
            loading = false;
        }

        private void AddNewMenuItem(Win11NewMenuItem item)
        {
            MyListItem listItem = new MyListItem { Text = item.Label };
            MyCheckBox checkBox = new MyCheckBox
            {
                Checked = !Win11Menu.IsNewMenuItemBlocked(item.Clsid)
            };
            listItem.AddCtr(checkBox);
            string tip = $"{item.Clsid}\n{item.DllPath}\n{AppString.Tip.Win11NewMenuItem}";
            ToolTipBox.SetToolTip(checkBox, tip);
            ToolTipBox.SetToolTip(listItem, tip);
            checkBox.CheckChanged += () =>
            {
                if(loading) return;
                Win11Menu.SetNewMenuItemBlocked(item.Clsid, !checkBox.Checked, item.Label);
                ExplorerRestarter.Show();
            };
            this.AddItem(listItem);
            newMenuItemControls.Add(listItem);
        }

        private void UpdateStatusText()
        {
            mliStatus.Text = Win11Menu.IsClassicMenuEnabled
                ? AppString.Other.Win11CurrentClassic
                : AppString.Other.Win11CurrentNew;
        }
    }
}
