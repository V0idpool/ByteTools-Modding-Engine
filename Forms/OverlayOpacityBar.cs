#nullable enable

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using ByteTools_Modding_Engine.UI;
using System.ComponentModel;

namespace ByteTools_Modding_Engine
{
    public sealed class OverlayOpacityBar : Form
    {
        private const int CollapsedHeight = 28;
        private const int ExpandedHeight = 64;
        private const int BarWidth = 340;
        private const int MinOpacity = 30;
        private const int MaxOpacity = 100;

        private bool _expanded = true;
        private int _opacityPercent = 90;
        private bool _draggingSlider;
        private bool _hoverToggle;
        private Rectangle _toggleRect;
        private Rectangle _trackRect;

        public event Action<int>? OpacityPercentChanged;
        public event Action<bool>? ExpandedStateChanged;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int OpacityPercent
        {
            get => _opacityPercent;
            set
            {
                int clamped = Math.Clamp(value, MinOpacity, MaxOpacity);
                if (_opacityPercent == clamped) return;
                _opacityPercent = clamped;
                Invalidate();
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsExpanded
        {
            get => _expanded;
            set
            {
                if (_expanded == value) return;
                _expanded = value;
                Height = _expanded ? ExpandedHeight : CollapsedHeight;
                UpdateLayoutRects();
                Invalidate();
            }
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080;
                return cp;
            }
        }

        public OverlayOpacityBar(int initialOpacityPercent, bool initialExpanded)
        {
            _opacityPercent = Math.Clamp(initialOpacityPercent, MinOpacity, MaxOpacity);
            _expanded = initialExpanded;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = BTPalette.Surface;
            Size = new Size(BarWidth, _expanded ? ExpandedHeight : CollapsedHeight);
            UpdateLayoutRects();
        }

        public void AnchorToOwner(Form owner)
        {
            if (owner.IsDisposed || !owner.Visible || owner.WindowState == FormWindowState.Minimized)
                return;

            Rectangle work = Screen.FromControl(owner).WorkingArea;
            int targetX = owner.Left + (owner.Width - Width) / 2;
            targetX = Math.Clamp(targetX, work.Left + 6, Math.Max(work.Left + 6, work.Right - Width - 6));

            int belowY = owner.Bottom + 6;
            int aboveY = owner.Top - Height - 6;
            int targetY;

            if (belowY + Height <= work.Bottom - 4)
                targetY = belowY;
            else if (aboveY >= work.Top + 4)
                targetY = aboveY;
            else
                targetY = Math.Max(work.Top + 4, work.Bottom - Height - 6);

            Location = new Point(targetX, targetY);
        }

        private void UpdateLayoutRects()
        {
            _toggleRect = new Rectangle(8, 3, Width - 16, 22);
            _trackRect = new Rectangle(16, 36, Width - 74, 16);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateLayoutRects();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (_draggingSlider)
            {
                UpdateSliderFromX(e.X);
                return;
            }

            bool overToggle = _toggleRect.Contains(e.Location);
            bool overSlider = _expanded && _trackRect.Contains(e.Location);
            Cursor = (overToggle || overSlider) ? Cursors.Hand : Cursors.Default;

            if (overToggle != _hoverToggle)
            {
                _hoverToggle = overToggle;
                Invalidate(_toggleRect);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverToggle)
            {
                _hoverToggle = false;
                Invalidate(_toggleRect);
            }
            if (!_draggingSlider) Cursor = Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            if (_toggleRect.Contains(e.Location))
            {
                IsExpanded = !_expanded;
                ExpandedStateChanged?.Invoke(_expanded);
                if (Owner is not null) AnchorToOwner(Owner);
                return;
            }

            if (_expanded && _trackRect.Contains(e.Location))
            {
                _draggingSlider = true;
                Capture = true;
                UpdateSliderFromX(e.X);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingSlider)
            {
                _draggingSlider = false;
                Capture = false;
            }
        }

        private void UpdateSliderFromX(int mouseX)
        {
            float ratio = Math.Clamp((mouseX - _trackRect.Left) / (float)Math.Max(1, _trackRect.Width), 0f, 1f);
            int next = (int)Math.Round(MinOpacity + ratio * (MaxOpacity - MinOpacity));
            if (next != _opacityPercent)
            {
                _opacityPercent = next;
                Invalidate();
                OpacityPercentChanged?.Invoke(_opacityPercent);
            }
        }

        private void InitializeComponent()
        {

        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle outer = new(0, 0, Width - 1, Height - 1);
            using GraphicsPath frame = BTGeometry.CreateRoundedRectPath(outer, 7);
            using (LinearGradientBrush bg = new(outer, BTPalette.SurfaceTop, BTPalette.Surface, LinearGradientMode.Vertical))
                g.FillPath(bg, frame);
            using (Pen border = new(BTPalette.ScarletRed, 1f))
                g.DrawPath(border, frame);

            using (GraphicsPath tp = BTGeometry.CreateRoundedRectPath(_toggleRect, 4))
            using (SolidBrush tb = new(_hoverToggle ? BTPalette.SurfaceElevated : Color.Transparent))
                g.FillPath(tb, tp);

            using Font toggleFont = new("Consolas", 8f, FontStyle.Bold);
            string toggleLabel = _expanded ? "▼  HIDE OPACITY SETTINGS" : "▲  SHOW OPACITY SETTINGS";
            BTGeometry.DrawText(g, toggleLabel, toggleFont, _toggleRect,
                _hoverToggle ? BTPalette.Text : BTPalette.TextSub,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            if (!_expanded) return;

            int midY = _trackRect.Y + _trackRect.Height / 2;
            Rectangle rail = new(_trackRect.Left, midY - 3, _trackRect.Width, 6);
            using (GraphicsPath rp = BTGeometry.CreateRoundedRectPath(rail, 3))
            using (SolidBrush rb = new(BTPalette.InputBg))
                g.FillPath(rb, rp);

            float pct = (_opacityPercent - MinOpacity) / (float)(MaxOpacity - MinOpacity);
            int fillW = Math.Max(6, (int)Math.Round(rail.Width * pct));
            Rectangle fill = new(rail.X, rail.Y, fillW, rail.Height);
            using (GraphicsPath fp = BTGeometry.CreateRoundedRectPath(fill, 3))
            using (LinearGradientBrush fb = new(fill, BTPalette.ScarletRed, BTPalette.Magenta, LinearGradientMode.Horizontal))
                g.FillPath(fb, fp);

            int knobX = rail.X + (int)Math.Round(rail.Width * pct) - 7;
            Rectangle knob = new(knobX, midY - 7, 14, 14);
            using (SolidBrush kb = new(Color.White))
            using (Pen kp = new(BTPalette.ScarletRed, 1.5f))
            {
                g.FillEllipse(kb, knob);
                g.DrawEllipse(kp, knob);
            }

            Rectangle valRect = new(_trackRect.Right + 6, _trackRect.Y - 2, Width - _trackRect.Right - 14, 20);
            using Font valFont = new("Consolas", 8.5f, FontStyle.Bold);
            BTGeometry.DrawText(g, $"{_opacityPercent}%", valFont, valRect, BTPalette.Amber,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
    }
}