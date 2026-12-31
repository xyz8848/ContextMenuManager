using BluePointLilac.Methods;
using ContextMenuManager.Properties;
using System.Drawing;

namespace ContextMenuManager.Methods
{
    static class AppImage
    {
        private static readonly double Scale = HighDpi.DpiScale / 1.5;
        ///<summary>自定义</summary>
        public static readonly Image Custom = Resources.Custom.ResizeImage(Scale);
        ///<summary>选择</summary>
        public static readonly Image Select = Resources.Select.ResizeImage(Scale);
        ///<summary>系统文件</summary>
        public static readonly Image SystemFile = GetIconImage("imageres.dll", -67);
        ///<summary>资源不存在</summary>
        public static readonly Image NotFound = GetIconImage("imageres.dll", -2);
        ///<summary>管理员小盾牌</summary>
        public static readonly Image Shield = GetIconImage("imageres.dll", -78);
        ///<summary>网络驱动器</summary>
        public static readonly Image NetworkDrive = GetIconImage("imageres.dll", -33);
        ///<summary>发送到</summary>
        public static readonly Image SendTo = GetIconImage("imageres.dll", -185);
        ///<summary>回收站</summary>
        public static readonly Image RecycleBin = GetIconImage("imageres.dll", -55);
        ///<summary>磁盘</summary>
        public static readonly Image Drive = GetIconImage("imageres.dll", -30);
        ///<summary>文件</summary>
        public static readonly Image File = GetIconImage("imageres.dll", -19);
        ///<summary>文件夹</summary>
        public static readonly Image Folder = GetIconImage("imageres.dll", -3);
        ///<summary>目录</summary>
        public static readonly Image Directory = GetIconImage("imageres.dll", -162);
        ///<summary>所有对象</summary>
        public static readonly Image AllObjects = GetIconImage("imageres.dll", -117);
        ///<summary>锁定</summary>
        public static readonly Image Lock = GetIconImage("imageres.dll", -59);
        ///<summary>快捷方式图标</summary>
        public static readonly Image LnkFile = GetIconImage("shell32.dll", -16769);

        private static Image GetIconImage(string dllName, int iconIndex)
        {
            using(Icon icon = ResourceIcon.GetIcon(dllName, iconIndex)) return icon?.ToBitmap();
        }
    }
}
