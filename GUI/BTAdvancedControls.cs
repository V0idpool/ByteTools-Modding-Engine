#pragma warning disable WFO1000
#nullable enable

using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using ByteTools_Modding_Engine.Core;

namespace ByteTools_Modding_Engine.UI
{
    public enum GuidedScanPreset
    {
        ExactSmart,
        Unknown,
        CurrencyAmmoInt,
        DecimalFloat,
        FuzzyDecreased
    }

    [DefaultEvent("PresetSelected")]
    public class BTPresetChipBar : Control
    {
        public event EventHandler<GuidedScanPreset>? PresetSelected;

        private static readonly (GuidedScanPreset Preset, string Label)[] Chips =
        {
            (GuidedScanPreset.ExactSmart, "EXACT NUMBER"),
            (GuidedScanPreset.Unknown, "GAME VALUE (UNKNOWN)"),
            (GuidedScanPreset.CurrencyAmmoInt, "CURRENCY / AMMO (I32)"),
            (GuidedScanPreset.DecimalFloat, "FLOAT / TIMER (F32)"),
            (GuidedScanPreset.FuzzyDecreased, "QUICK DECREASED")
        };

        private readonly Rectangle[] _chipRects = new Rectangle[Chips.Length];
        private int _hoverIdx = -1;

        private GuidedScanPreset _activePreset = GuidedScanPreset.ExactSmart;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public GuidedScanPreset ActivePreset
        {
            get => _activePreset;
            set { _activePreset = value; Invalidate(); }
        }

        public BTPresetChipBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Consolas", 7.75f, FontStyle.Bold);
            Size = new Size(760, 28);
            Cursor = Cursors.Hand;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            LayoutChips();
        }

        private void LayoutChips()
        {
            int count = Chips.Length;
            int gap = 6;
            int chipW = Math.Max(48, (Width - gap * (count - 1)) / count);
            int x = 0;
            for (int i = 0; i < count; i++)
            {
                int w = (i == count - 1) ? Math.Max(48, Width - x) : chipW;
                _chipRects[i] = new Rectangle(x, 1, w - 1, Math.Max(18, Height - 3));
                x += chipW + gap;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int found = -1;
            for (int i = 0; i < _chipRects.Length; i++)
            {
                if (_chipRects[i].Contains(e.Location))
                {
                    found = i;
                    break;
                }
            }

            if (found != _hoverIdx)
            {
                _hoverIdx = found;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverIdx != -1)
            {
                _hoverIdx = -1;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                for (int i = 0; i < _chipRects.Length; i++)
                {
                    if (_chipRects[i].Contains(e.Location))
                    {
                        _activePreset = Chips[i].Preset;
                        Invalidate();
                        PresetSelected?.Invoke(this, _activePreset);
                        break;
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 60 || Height < 14) return;
            LayoutChips();

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            for (int i = 0; i < Chips.Length; i++)
            {
                Rectangle r = _chipRects[i];
                bool active = Chips[i].Preset == _activePreset;
                bool hot = i == _hoverIdx;

                using GraphicsPath path = BTGeometry.CreateRoundedRectPath(r, 5);
                Color fill = active ? BTPalette.ScarletRedTint : (hot ? BTPalette.SurfaceElevated : BTPalette.InputBg);
                Color border = active ? BTPalette.ScarletRed : (hot ? BTPalette.LineStrong : BTPalette.Line);
                Color fg = active ? BTPalette.Text : (hot ? BTPalette.Text : BTPalette.TextSub);

                using (SolidBrush b = new(fill))
                    g.FillPath(b, path);
                using (Pen p = new(border, 1f))
                    g.DrawPath(p, path);

                BTGeometry.DrawText(g, Chips[i].Label, Font, r, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }

    [DefaultEvent("HotkeyChanged")]
    public class BTHotkeyBox : Control
    {
        public event EventHandler? HotkeyChanged;
        public event EventHandler<bool>? CaptureStateChanged;

        private bool _capturing;
        private bool _hovered;

        private string _hotkey = string.Empty;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string Hotkey
        {
            get => _hotkey;
            set
            {
                string clean = (value ?? string.Empty).Trim();
                if (_hotkey == clean) return;
                _hotkey = clean;
                HotkeyChanged?.Invoke(this, EventArgs.Empty);
                Invalidate();
            }
        }

        public bool IsCapturing => _capturing;

        public BTHotkeyBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Font = new Font("Consolas", 8.5f, FontStyle.Bold);
            Size = new Size(124, 32);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        private void SetCapturing(bool active)
        {
            if (_capturing == active) return;
            _capturing = active;
            CaptureStateChanged?.Invoke(this, _capturing);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                SetCapturing(false);
                Hotkey = string.Empty;
            }
            else if (e.Button == MouseButtons.Left)
            {
                Focus();
                SetCapturing(!_capturing);
            }
            base.OnMouseDown(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            SetCapturing(false);
            base.OnLostFocus(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!_capturing) return base.ProcessCmdKey(ref msg, keyData);

            Keys code = keyData & Keys.KeyCode;
            if (code == Keys.Escape)
            {
                SetCapturing(false);
                return true;
            }

            if (code == Keys.Back || code == Keys.Delete)
            {
                Hotkey = string.Empty;
                SetCapturing(false);
                return true;
            }

            string formatted = HotkeyManager.FormatKeyData(keyData);
            if (!string.IsNullOrEmpty(formatted))
            {
                Hotkey = formatted;
                SetCapturing(false);
            }

            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 6 || Height <= 6) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = BTGeometry.CreateRoundedRectPath(rect, 6);

            Color fill = _capturing ? BTPalette.ScarletRedTint : BTPalette.InputBg;
            Color border = _capturing ? BTPalette.ScarletRed : (_hovered ? BTPalette.ScarletRedDim : BTPalette.LineStrong);

            using (SolidBrush b = new(fill))
                g.FillPath(b, path);

            if (_capturing)
            {
                using Pen glow = new(Color.FromArgb(55, BTPalette.ScarletRed), 2f);
                g.DrawPath(glow, path);
            }

            using (Pen p = new(border, 1f))
                g.DrawPath(p, path);

            string text = _capturing
                ? "PRESS KEY..."
                : (string.IsNullOrWhiteSpace(_hotkey) ? "NONE (CLICK)" : _hotkey.ToUpperInvariant());

            Color fg = _capturing
                ? BTPalette.Text
                : (string.IsNullOrWhiteSpace(_hotkey) ? BTPalette.TextDim : BTPalette.Amber);

            BTGeometry.DrawText(g, text, Font, rect, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}