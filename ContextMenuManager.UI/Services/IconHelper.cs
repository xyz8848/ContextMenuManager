using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ContextMenuManager.UI.Services
{
    /// <summary>把 WinForms/GDI 图标与位图转换为 WPF ImageSource</summary>
    public static class IconHelper
    {
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        public static ImageSource FromIcon(Icon icon)
        {
            if(icon == null) return null;
            try
            {
                BitmapSource source = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            catch
            {
                return null;
            }
        }

        public static ImageSource FromImage(System.Drawing.Image image)
        {
            if(image == null) return null;
            try
            {
                using(Bitmap bmp = new Bitmap(image))
                {
                    IntPtr hBitmap = bmp.GetHbitmap();
                    try
                    {
                        BitmapSource source = Imaging.CreateBitmapSourceFromHBitmap(hBitmap, IntPtr.Zero, Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                        source.Freeze();
                        return source;
                    }
                    finally
                    {
                        DeleteObject(hBitmap);
                    }
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
