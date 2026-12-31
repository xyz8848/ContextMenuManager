using BluePointLilac.Controls;
using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System;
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
                bool enabled = chkClassicMenu.Checked;
                try
                {
                    if(enabled) Win11Menu.EnableClassicMenu();
                    else Win11Menu.RestoreDefaultMenu();
                }
                catch(Exception ex)
                {
                    loading = true;
                    chkClassicMenu.Checked = !enabled;
                    loading = false;
                    UpdateStatusText();
                    ShowOperationFailed(ex);
                    return;
                }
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

        public const int NewItemsPage = 0;
        public const int StylePage = 1;

        public void LoadItems(int page)
        {
            loading = true;
            this.SuspendLayout();
            ClearItems();
            if(page == StylePage)
            {
                this.AddItem(mliClassicMenu);
                this.AddItem(mliStatus);
                chkClassicMenu.Checked = Win11Menu.IsClassicMenuEnabled;
                UpdateStatusText();
            }
            else
            {
                Exception loadError = null;
                List<Win11NewMenuItem> items = new List<Win11NewMenuItem>();
                try
                {
                    items = Win11Menu.GetNewMenuItems();
                    foreach(Win11NewMenuItem item in items) AddNewMenuItem(item);
                }
                catch(Exception ex) { loadError = ex; }
                if(loadError == null && items.Count == 0) this.AddItem(mliNoNewMenuItems);
                this.ResumeLayout();
                loading = false;
                if(loadError != null) ShowOperationFailed(loadError);
                return;
            }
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
                bool blocked = !checkBox.Checked;
                try
                {
                    Win11Menu.SetNewMenuItemBlocked(item.Clsid, blocked, item.Label);
                }
                catch(Exception ex)
                {
                    loading = true;
                    checkBox.Checked = !checkBox.Checked;
                    loading = false;
                    ShowOperationFailed(ex);
                    return;
                }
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

        private void ShowOperationFailed(Exception ex)
        {
            AppMessageBox.Show(AppString.Message.OperationFailed.Replace("%v1", ex.Message),
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
