#nullable enable

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ByteTools_Modding_Engine.UI
{
    public static class BTPalette
    {
        [DllImport("uxtheme.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(nint hWnd, string? pszSubAppName, string? pszSubIdList);

        [DllImport("uxtheme.dll", EntryPoint = "#135", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern int SetPreferredAppMode(int preferredAppMode);

        [DllImport("uxtheme.dll", EntryPoint = "#136", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern void FlushMenuThemes();
        public static readonly Color Canvas = Color.FromArgb(11, 12, 16);
        public static readonly Color Rail = Color.FromArgb(15, 16, 21);
        public static readonly Color RailBottom = Color.FromArgb(15, 16, 21);
        public static readonly Color Surface = Color.FromArgb(19, 21, 27);
        public static readonly Color SurfaceTop = Color.FromArgb(24, 26, 33);
        public static readonly Color SurfaceElevated = Color.FromArgb(30, 33, 42);
        public static readonly Color SurfaceHover = Color.FromArgb(40, 44, 56);
        public static readonly Color InputBg = Color.FromArgb(13, 14, 19);
        public static readonly Color RowAlt = Color.FromArgb(16, 18, 24);
        public static readonly Color RowHover = Color.FromArgb(26, 28, 36);
        public static readonly Color Line = Color.FromArgb(34, 37, 46);
        public static readonly Color LineStrong = Color.FromArgb(52, 56, 68);
        public static readonly Color Specular = Color.FromArgb(18, 255, 255, 255);
        public static readonly Color Shadow = Color.FromArgb(90, 0, 0, 0);
        public static readonly Color ScarletRed = Color.FromArgb(224, 54, 70);
        public static readonly Color ScarletRedHover = Color.FromArgb(238, 72, 87);
        public static readonly Color ScarletRedDim = Color.FromArgb(172, 34, 48);
        public static readonly Color ScarletRedTint = Color.FromArgb(46, 20, 25);
        public static readonly Color ScarletRedGlow = Color.FromArgb(32, 224, 54, 70);
        public static readonly Color Magenta = Color.FromArgb(232, 78, 92);
        public static readonly Color Emerald = Color.FromArgb(48, 186, 118);
        public static readonly Color EmeraldTint = Color.FromArgb(18, 42, 31);
        public static readonly Color Amber = Color.FromArgb(234, 174, 58);
        public static readonly Color AmberTint = Color.FromArgb(46, 36, 18);
        public static readonly Color Danger = Color.FromArgb(228, 66, 80);
        public static readonly Color DangerTint = Color.FromArgb(46, 20, 25);
        public static readonly Color Text = Color.FromArgb(238, 240, 244);
        public static readonly Color TextSub = Color.FromArgb(164, 169, 182);
        public static readonly Color TextDim = Color.FromArgb(108, 113, 128);

        public static void EnableDarkModeApp()
        {
            try
            {
                SetPreferredAppMode(2);
                FlushMenuThemes();
            }
            catch
            {
            }
        }

        public static void ApplyDarkScrollbars(Control control, bool recursive = false)
        {
            if (control is null || control.IsDisposed) return;

            static void ApplyOne(Control c)
            {
                if (c.IsDisposed) return;
                if (c.IsHandleCreated)
                {
                    try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { }
                }
                else
                {
                    c.HandleCreated += (_, _) =>
                    {
                        if (!c.IsDisposed && c.IsHandleCreated)
                        {
                            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { }
                        }
                    };
                }
            }

            ApplyOne(control);

            if (control is DataGridView dgv)
            {
                foreach (Control child in dgv.Controls)
                {
                    if (child is ScrollBar) ApplyOne(child);
                }
            }

            if (!recursive) return;

            foreach (Control child in control.Controls)
            {
                ApplyDarkScrollbars(child, recursive: true);
            }
        }
    }

    public static class BTGeometry
    {
        public static GraphicsPath CreateRoundedRectPath(Rectangle rect, int radius)
        {
            GraphicsPath path = new();
            if (rect.Width <= 0 || rect.Height <= 0) return path;

            int r = Math.Max(0, Math.Min(radius, Math.Min(rect.Width / 2, rect.Height / 2)));
            if (r == 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            int d = r * 2;
            path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static GraphicsPath CreateChamferPath(Rectangle rect, int cut)
        {
            GraphicsPath path = new();
            if (rect.Width <= 0 || rect.Height <= 0) return path;

            int c = Math.Max(0, Math.Min(cut, Math.Min(rect.Width / 3, rect.Height / 3)));
            if (c == 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            Point[] pts =
            {
                new(rect.Left + c, rect.Top),
                new(rect.Right, rect.Top),
                new(rect.Right, rect.Bottom - c),
                new(rect.Right - c, rect.Bottom),
                new(rect.Left, rect.Bottom),
                new(rect.Left, rect.Top + c)
            };
            path.AddPolygon(pts);
            return path;
        }

        public static GraphicsPath CreateFullChamferPath(Rectangle rect, int cut)
        {
            GraphicsPath path = new();
            if (rect.Width <= 0 || rect.Height <= 0) return path;

            int c = Math.Max(0, Math.Min(cut, Math.Min(rect.Width / 3, rect.Height / 3)));
            if (c == 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            Point[] pts =
            {
                new(rect.Left + c, rect.Top),
                new(rect.Right - c, rect.Top),
                new(rect.Right, rect.Top + c),
                new(rect.Right, rect.Bottom - c),
                new(rect.Right - c, rect.Bottom),
                new(rect.Left + c, rect.Bottom),
                new(rect.Left, rect.Bottom - c),
                new(rect.Left, rect.Top + c)
            };
            path.AddPolygon(pts);
            return path;
        }

        public static void DrawText(IDeviceContext dc, string? text, Font font, Rectangle bounds, Color color, TextFormatFlags flags)
        {
            TextRenderer.DrawText(dc, text ?? string.Empty, font, bounds, color, flags | TextFormatFlags.NoPrefix);
        }
    }
}
