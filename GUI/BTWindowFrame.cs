#pragma warning disable WFO1000
#nullable enable

using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ByteTools_Modding_Engine.UI
{
    public class BTWindowFrame : ContainerControl
    {
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;
        private const int TitleBarHeight = 44;
        private const int ResizeBorder = 6;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS
        {
            public int cxLeftWidth;
            public int cxRightWidth;
            public int cyTopHeight;
            public int cyBottomHeight;
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern nint SendMessage(nint hWnd, int msg, nint wParam, nint lParam);

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(nint hWnd, ref MARGINS pMarInset);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);

        private Rectangle _minRect;
        private Rectangle _maxRect;
        private Rectangle _closeRect;
        private int _hoverBtn;

        private string _appTitle = "ByteTools";
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string AppTitle
        {
            get => _appTitle;
            set { _appTitle = value; Invalidate(); }
        }

        private string _statusBadge = "DETACHED";
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string StatusBadge
        {
            get => _statusBadge;
            set { _statusBadge = value; Invalidate(); }
        }

        private Color _statusColor = BTPalette.TextDim;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color StatusColor
        {
            get => _statusColor;
            set { _statusColor = value; Invalidate(); }
        }

        private bool _allowMaximize = true;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool AllowMaximize
        {
            get => _allowMaximize;
            set { _allowMaximize = value; UpdateButtonBounds(); Invalidate(); }
        }

        private bool _allowResize;
        [Category("ByteTools")]
        [DefaultValue(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool AllowResize
        {
            get => _allowResize;
            set => _allowResize = value;
        }

        private Image? _appIcon;
        [Category("ByteTools")]
        [DefaultValue(null)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Image? AppIcon
        {
            get => _appIcon;
            set { _appIcon = value; Invalidate(new Rectangle(0, 0, Width, TitleBarHeight)); }
        }

        private int _appIconSize = 22;
        [Category("ByteTools")]
        [DefaultValue(22)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int AppIconSize
        {
            get => _appIconSize;
            set { _appIconSize = Math.Clamp(value, 14, 36); Invalidate(new Rectangle(0, 0, Width, TitleBarHeight)); }
        }

        public BTWindowFrame()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = BTPalette.Canvas;
            ForeColor = BTPalette.Text;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            Dock = DockStyle.Fill;
            Padding = new Padding(1, TitleBarHeight + 1, 1, 1);
            UpdateButtonBounds();
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (Parent is Form form && !DesignMode)
            {
                form.FormBorderStyle = FormBorderStyle.None;
                form.BackColor = BTPalette.Canvas;
                if (form.IsHandleCreated) ApplyDwmChrome(form);
                else form.HandleCreated += (_, _) => ApplyDwmChrome(form);
            }
        }

        private static void ApplyDwmChrome(Form form)
        {
            try
            {
                var margins = new MARGINS { cxLeftWidth = 1, cxRightWidth = 1, cyTopHeight = 1, cyBottomHeight = 1 };
                DwmExtendFrameIntoClientArea(form.Handle, ref margins);

                int round = DWMWCP_ROUND;
                DwmSetWindowAttribute(form.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
            }
            catch
            {
            }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateButtonBounds();
        }

        private void UpdateButtonBounds()
        {
            int btnW = 44;
            int btnH = TitleBarHeight - 2;
            _closeRect = new Rectangle(Width - btnW - 1, 1, btnW, btnH);
            if (_allowMaximize)
            {
                _maxRect = new Rectangle(_closeRect.Left - btnW, 1, btnW, btnH);
                _minRect = new Rectangle(_maxRect.Left - btnW, 1, btnW, btnH);
            }
            else
            {
                _maxRect = Rectangle.Empty;
                _minRect = new Rectangle(_closeRect.Left - btnW, 1, btnW, btnH);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hovered = 0;
            if (_closeRect.Contains(e.Location)) hovered = 3;
            else if (_allowMaximize && _maxRect.Contains(e.Location)) hovered = 2;
            else if (_minRect.Contains(e.Location)) hovered = 1;

            if (hovered != _hoverBtn)
            {
                _hoverBtn = hovered;
                Invalidate(new Rectangle(0, 0, Width, TitleBarHeight));
            }

            if (hovered > 0)
            {
                Cursor = Cursors.Hand;
                return;
            }

            if (_allowResize && Parent is Form f && f.WindowState == FormWindowState.Normal && !DesignMode)
            {
                int edge = GetResizeHitTest(e.Location);
                Cursor = edge switch
                {
                    10 or 11 => Cursors.SizeWE,
                    12 or 15 => Cursors.SizeNS,
                    13 or 17 => Cursors.SizeNWSE,
                    14 or 16 => Cursors.SizeNESW,
                    _ => Cursors.Default
                };
            }
            else
            {
                Cursor = Cursors.Default;
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverBtn != 0)
            {
                _hoverBtn = 0;
                Invalidate(new Rectangle(0, 0, Width, TitleBarHeight));
            }
            Cursor = Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || Parent is not Form form || DesignMode) return;

            if (_closeRect.Contains(e.Location))
            {
                form.Close();
                return;
            }

            if (_allowMaximize && _maxRect.Contains(e.Location))
            {
                ToggleMaximize(form);
                return;
            }

            if (_minRect.Contains(e.Location))
            {
                form.WindowState = FormWindowState.Minimized;
                return;
            }

            if (_allowResize && form.WindowState == FormWindowState.Normal)
            {
                int resizeHit = GetResizeHitTest(e.Location);
                if (resizeHit != 0)
                {
                    ReleaseCapture();
                    SendMessage(form.Handle, WM_NCLBUTTONDOWN, resizeHit, nint.Zero);
                    return;
                }
            }

            if (e.Y <= TitleBarHeight)
            {
                ReleaseCapture();
                SendMessage(form.Handle, WM_NCLBUTTONDOWN, HT_CAPTION, nint.Zero);
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (_allowMaximize && e.Button == MouseButtons.Left && e.Y <= TitleBarHeight && Parent is Form form && !DesignMode)
            {
                if (!_closeRect.Contains(e.Location) && !_maxRect.Contains(e.Location) && !_minRect.Contains(e.Location))
                {
                    ToggleMaximize(form);
                }
            }
        }

        private static void ToggleMaximize(Form form)
        {
            if (form.WindowState == FormWindowState.Maximized)
            {
                form.WindowState = FormWindowState.Normal;
            }
            else
            {
                Rectangle workArea = Screen.FromControl(form).WorkingArea;
                form.MaximumSize = workArea.Size;
                form.WindowState = FormWindowState.Maximized;
            }
        }

        private int GetResizeHitTest(Point pt)
        {
            bool left = pt.X <= ResizeBorder;
            bool right = pt.X >= Width - ResizeBorder;
            bool top = pt.Y <= ResizeBorder;
            bool bottom = pt.Y >= Height - ResizeBorder;

            if (left && top) return 13;
            if (right && top) return 14;
            if (left && bottom) return 16;
            if (right && bottom) return 17;
            if (left) return 10;
            if (right) return 11;
            if (top) return 12;
            if (bottom) return 15;
            return 0;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 4 || Height <= 4) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BTPalette.Canvas);

            using (SolidBrush barBg = new(BTPalette.Rail))
                g.FillRectangle(barBg, 0, 0, Width, TitleBarHeight);

            int titleX = 14;
            if (_appIcon is not null && _appIcon.Width > 0 && _appIcon.Height > 0)
            {
                int boxSize = _appIconSize;
                int boxY = (TitleBarHeight - boxSize) / 2;
                Rectangle logoBox = new(14, boxY, boxSize, boxSize);

                float scale = Math.Min((float)logoBox.Width / _appIcon.Width, (float)logoBox.Height / _appIcon.Height);
                int drawW = Math.Max(1, (int)Math.Round(_appIcon.Width * scale));
                int drawH = Math.Max(1, (int)Math.Round(_appIcon.Height * scale));
                Rectangle drawRect = new(
                    logoBox.X + (logoBox.Width - drawW) / 2,
                    logoBox.Y + (logoBox.Height - drawH) / 2,
                    drawW,
                    drawH);

                GraphicsState state = g.Save();
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using var attrs = new System.Drawing.Imaging.ImageAttributes();
                attrs.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(_appIcon, drawRect, 0, 0, _appIcon.Width, _appIcon.Height, GraphicsUnit.Pixel, attrs);
                g.Restore(state);

                titleX = logoBox.Right + 10;
            }

            using Font titleFont = new("Segoe UI", 9.5f, FontStyle.Bold);
            Size titleSz = TextRenderer.MeasureText(g, _appTitle, titleFont, new Size(int.MaxValue, TitleBarHeight), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            BTGeometry.DrawText(g, _appTitle, titleFont,
                new Rectangle(titleX, 0, titleSz.Width + 6, TitleBarHeight),
                BTPalette.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            if (!string.IsNullOrWhiteSpace(_statusBadge))
            {
                using Font badgeFont = new("Segoe UI", 7.75f, FontStyle.Bold);
                string txt = _statusBadge.Trim();
                Size bSz = TextRenderer.MeasureText(g, txt, badgeFont, new Size(int.MaxValue, 22), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                int bx = titleX + titleSz.Width + 14;
                int maxW = Math.Max(48, _minRect.Left - bx - 120);
                int bw = Math.Min(bSz.Width + 24, maxW);
                Rectangle badgeRect = new(bx, (TitleBarHeight - 22) / 2, bw, 22);

                using GraphicsPath bp = BTGeometry.CreateRoundedRectPath(badgeRect, 11);
                using SolidBrush bBg = new(Color.FromArgb(20, _statusColor));
                using Pen bPen = new(Color.FromArgb(55, _statusColor), 1f);
                g.FillPath(bBg, bp);
                g.DrawPath(bPen, bp);

                using (SolidBrush dotBrush = new(_statusColor))
                    g.FillEllipse(dotBrush, badgeRect.X + 8, badgeRect.Y + 8, 6, 6);

                BTGeometry.DrawText(g, txt, badgeFont,
                    new Rectangle(badgeRect.X + 18, badgeRect.Y, badgeRect.Width - 22, badgeRect.Height),
                    _statusColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }

            DrawChromeButton(g, _minRect, _hoverBtn == 1, false, () =>
            {
                using Pen p = new(_hoverBtn == 1 ? BTPalette.Text : BTPalette.TextSub, 1.3f);
                int y = _minRect.Y + _minRect.Height / 2 + 1;
                g.DrawLine(p, _minRect.X + 17, y, _minRect.Right - 17, y);
            });

            if (_allowMaximize)
            {
                DrawChromeButton(g, _maxRect, _hoverBtn == 2, false, () =>
                {
                    using Pen p = new(_hoverBtn == 2 ? BTPalette.Text : BTPalette.TextSub, 1.2f);
                    Rectangle sq = new(_maxRect.X + 17, _maxRect.Y + 16, 10, 9);
                    g.DrawRectangle(p, sq);
                });
            }

            DrawChromeButton(g, _closeRect, _hoverBtn == 3, true, () =>
            {
                using Pen p = new(_hoverBtn == 3 ? Color.White : BTPalette.TextSub, 1.4f);
                int cx = _closeRect.X + _closeRect.Width / 2;
                int cy = _closeRect.Y + _closeRect.Height / 2;
                g.DrawLine(p, cx - 5, cy - 5, cx + 5, cy + 5);
                g.DrawLine(p, cx + 5, cy - 5, cx - 5, cy + 5);
            });

            using Pen linePen = new(BTPalette.Line, 1f);
            g.DrawLine(linePen, 0, TitleBarHeight, Width, TitleBarHeight);
            g.DrawRectangle(linePen, 0, 0, Width - 1, Height - 1);
        }

        private static void DrawChromeButton(Graphics g, Rectangle rect, bool hover, bool isDanger, Action drawGlyph)
        {
            if (hover)
            {
                using SolidBrush b = new(isDanger ? BTPalette.ScarletRed : Color.FromArgb(20, 255, 255, 255));
                g.FillRectangle(b, rect);
            }
            drawGlyph();
        }
    }
}
