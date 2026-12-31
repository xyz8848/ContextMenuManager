using BluePointLilac.Methods;
using ContextMenuManager.Methods;
using System;
using System.Windows.Forms;

namespace ContextMenuManager
{
    //适用于 .NET 10 (Windows Forms)，兼容 Windows 10/11
    static class Program
    {
        [STAThread]
        static void Main()
        {
            //由 SDK 生成：启用视觉样式、设置文本渲染模式、DPI 感知模式与默认字体
            ApplicationConfiguration.Initialize();
            if(SingleInstance.IsRunning()) return;
            try
            {
                AppString.Load(AppConfig.LanguageIniPath);
            }
            catch(Exception ex)
            {
                MessageBox.Show(ex.Message, "ContextMenuManager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            XmlDicHelper.ReloadDics();
            Application.Run(new MainForm());
        }
    }
}
