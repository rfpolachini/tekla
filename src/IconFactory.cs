using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Tekla
{
    public static class IconFactory
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static Icon CreateTrayIcon(bool hasUpdateBadge)
        {
            int size = 32;
            using (Bitmap bmp = new Bitmap(size, size))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                // Matte graphite rounded tile
                using (GraphicsPath tile = CreateRoundedRect(1, 1, size - 2, size - 2, 7))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(255, 28, 27, 24)))
                {
                    g.FillPath(bg, tile);
                }

                // Warm ivory paper emerging
                using (GraphicsPath paper = CreateRoundedRect(8, 5, 16, 11, 2))
                using (SolidBrush paperBrush = new SolidBrush(Color.FromArgb(255, 246, 243, 236)))
                {
                    g.FillPath(paperBrush, paper);
                }

                // Modern typewriter chassis
                using (GraphicsPath body = CreateRoundedRect(5, 15, 22, 11, 3))
                using (SolidBrush bodyBrush = new SolidBrush(Color.FromArgb(255, 62, 59, 53)))
                {
                    g.FillPath(bodyBrush, body);
                }

                // Keycap bar
                using (SolidBrush keyBrush = new SolidBrush(Color.FromArgb(230, 232, 226, 215)))
                {
                    g.FillRectangle(keyBrush, 8, 21, 16, 2.5f);
                }

                // Ribbon terracotta dot (larger when update is available)
                float dotSize = hasUpdateBadge ? 8f : 4f;
                float dotX = hasUpdateBadge ? 22f : 24f;
                float dotY = hasUpdateBadge ? 2f : 4f;
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(255, 200, 85, 61)))
                {
                    g.FillEllipse(dot, dotX, dotY, dotSize, dotSize);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        private static GraphicsPath CreateRoundedRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath path = new GraphicsPath();
            float d = r * 2;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
