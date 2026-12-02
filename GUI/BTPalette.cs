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

        public static readonly Color Canvas = Color.FromArgb(8, 9, 12);
        public static readonly Color Rail = Color.FromArgb(13, 14, 19);
        public static readonly Color RailBottom = Color.FromArgb(9, 10, 14);
        public static readonly Color Surface = Color.FromArgb(20, 22, 29);
        public static readonly Color SurfaceTop = Color.FromArgb(29, 31, 41);
        public static readonly Color SurfaceElevated = Color.FromArgb(37, 40, 52);
        public static readonly Color SurfaceHover = Color.FromArgb(48, 51, 66);
        public static readonly Color InputBg = Color.FromArgb(11, 12, 16);
        public static readonly Color RowAlt = Color.FromArgb(15, 16, 22);
        public static readonly Color RowHover = Color.FromArgb(36, 25, 31);

        public static readonly Color Line = Color.FromArgb(44, 47, 60);
        public static readonly Color LineStrong = Color.FromArgb(72, 76, 94);
        public static readonly Color Specular = Color.FromArgb(34, 255, 255, 255);
        public static readonly Color Shadow = Color.FromArgb(145, 0, 0, 0);

        public static readonly Color ScarletRed = Color.FromArgb(228, 56, 72);
        public static readonly Color ScarletRedDim = Color.FromArgb(164, 28, 44);
        public static readonly Color ScarletRedTint = Color.FromArgb(52, 19, 26);
        public static readonly Color ScarletRedGlow = Color.FromArgb(44, 228, 56, 72);

        public static readonly Color Magenta = Color.FromArgb(236, 118, 52);

        public static readonly Color Emerald = Color.FromArgb(52, 204, 126);
        public static readonly Color EmeraldTint = Color.FromArgb(16, 44, 31);
        public static readonly Color Amber = Color.FromArgb(240, 174, 48);
        public static readonly Color AmberTint = Color.FromArgb(48, 36, 15);
        public static readonly Color Danger = Color.FromArgb(238, 70, 84);
        public static readonly Color DangerTint = Color.FromArgb(54, 19, 25);

        public static readonly Color Text = Color.FromArgb(240, 241, 246);
        public static readonly Color TextSub = Color.FromArgb(168, 172, 186);
        public static readonly Color TextDim = Color.FromArgb(108, 112, 128);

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