#pragma warning disable WFO1000
#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ByteTools_Modding_Engine.UI
{
    public enum BTButtonTone
    {
        Primary,
        Secondary,
        Success,
        Danger,
        Ghost
    }

    public enum BTBadgeTone
    {
        Neutral,
        ScarletRed,
        Emerald,
        Amber,
        Danger
    }

    public class BTPanel : ContainerControl
    {
        private string _headerTitle = "Module";
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string HeaderTitle
        {
            get => _headerTitle;
            set { _headerTitle = value; Invalidate(); }
        }

        private string _headerMeta = string.Empty;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string HeaderMeta
        {
            get => _headerMeta;
            set { _headerMeta = value; Invalidate(); }
        }

        private bool _showHeader = true;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool ShowHeader
        {
            get => _showHeader;
            set
            {
                _showHeader = value;
                Padding = _showHeader ? new Padding(12, 38, 12, 12) : new Padding(12);
                Invalidate();
            }
        }

        private int _chamferSize = 6;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int ChamferSize
        {
            get => _chamferSize;
            set { _chamferSize = Math.Clamp(value, 0, 18); Invalidate(); }
        }

        protected override Size DefaultSize => new(320, 160);

        public BTPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = BTPalette.Text;
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            Padding = new Padding(12, 38, 12, 12);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 10 || Height <= 12) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle card = new(0, 0, Width - 1, Height - 4);
            int radius = Math.Clamp(_chamferSize, 4, 8);

            using GraphicsPath path = BTGeometry.CreateRoundedRectPath(card, radius);
            using (SolidBrush bodyBg = new(BTPalette.Surface))
                g.FillPath(bodyBg, path);

            if (_showHeader)
            {
                const int headerH = 32;
                GraphicsState st = g.Save();
                g.SetClip(path);

                using (Pen div = new(BTPalette.Line, 1f))
                    g.DrawLine(div, card.X + 1, card.Y + headerH, card.Right - 1, card.Y + headerH);

                using Font hdrFont = new("Segoe UI", 8.75f, FontStyle.Bold);
                int metaReserve = 0;

                if (!string.IsNullOrWhiteSpace(_headerMeta))
                {
                    using Font metaFont = new("Segoe UI", 8f, FontStyle.Regular);
                    Size mSz = TextRenderer.MeasureText(g, _headerMeta, metaFont, new Size(card.Width / 2, headerH), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    metaReserve = Math.Min(card.Width / 2, mSz.Width + 12);
                    BTGeometry.DrawText(g, _headerMeta, metaFont,
                        new Rectangle(card.Right - metaReserve - 12, card.Y, metaReserve, headerH), BTPalette.TextDim,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }

                BTGeometry.DrawText(g, _headerTitle, hdrFont,
                    new Rectangle(card.X + 12, card.Y, Math.Max(20, card.Width - 24 - metaReserve), headerH), BTPalette.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

                g.Restore(st);
            }

            using Pen border = new(BTPalette.Line, 1f);
            g.DrawPath(border, path);
        }
    }

    [DefaultEvent("Click")]
    public class BTNavTab : Control
    {
        private bool _hovered;
        private bool _selected;

        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Control? LinkedPanel { get; set; }

        private string _code = "01";
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string Code
        {
            get => _code;
            set { _code = value; Invalidate(); }
        }

        private string _subLabel = string.Empty;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string SubLabel
        {
            get => _subLabel;
            set { _subLabel = value; Invalidate(); }
        }

        private bool _showSubLabel;
        [Category("ByteTools")]
        [DefaultValue(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool ShowSubLabel
        {
            get => _showSubLabel;
            set { _showSubLabel = value; Invalidate(); }
        }

        private BTIcon _icon = BTIcon.None;
        [Category("ByteTools")]
        [DefaultValue(BTIcon.None)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public BTIcon Icon
        {
            get => _icon;
            set { _icon = value; Invalidate(); }
        }

        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool Selected
        {
            get => _selected;
            set
            {
                if (_selected == value) return;
                _selected = value;
                if (_selected) ActivateLinked();
                Invalidate();
            }
        }

        public BTNavTab()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            Size = new Size(192, 46);
            Cursor = Cursors.Hand;
        }

        private void ActivateLinked()
        {
            if (Parent is not null)
            {
                foreach (Control c in Parent.Controls)
                {
                    if (c is BTNavTab other && other != this)
                    {
                        if (other._selected)
                        {
                            other._selected = false;
                            other.Invalidate();
                        }
                        if (other.LinkedPanel is not null && other.LinkedPanel != LinkedPanel)
                        {
                            other.LinkedPanel.Visible = false;
                        }
                    }
                }
            }

            if (LinkedPanel is not null)
            {
                LinkedPanel.Visible = true;
                LinkedPanel.BringToFront();
            }
        }

        private string ResolveGlyph()
        {
            if (_icon != BTIcon.None)
                return BTButton.GetGlyphForIcon(_icon);

            return _code switch
            {
                "01" => "\uE721", // Search & Easy Finder
                "02" => "\uE8FD", // Cheat Table
                "03" => "\uE890", // Dissector
                "04" => "\uE943", // Code Lab
                "05" => "\uE71B", // Pointers & AOB
                "06" => "\uE896", // Dumper
                "07" => "\uE713", // Settings
                _ => string.Empty
            };
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { Selected = true; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 8 || Height <= 8) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int vPad = _showSubLabel ? 2 : 3;
            Rectangle rect = new(0, vPad, Width - 1, Height - (vPad * 2));
            using GraphicsPath p = BTGeometry.CreateRoundedRectPath(rect, 6);

            if (_selected)
            {
                using SolidBrush bg = new(BTPalette.SurfaceElevated);
                g.FillPath(bg, p);

                Rectangle barRect = new(0, rect.Y + 9, 3, Math.Max(8, rect.Height - 18));
                using GraphicsPath bar = BTGeometry.CreateRoundedRectPath(barRect, 2);
                using SolidBrush barFill = new(BTPalette.ScarletRed);
                g.FillPath(barFill, bar);
            }
            else if (_hovered)
            {
                using SolidBrush hBg = new(BTPalette.Surface);
                g.FillPath(hBg, p);
            }

            string glyph = ResolveGlyph();
            int textX = 14;
            if (!string.IsNullOrEmpty(glyph))
            {
                using Font iconFont = new(BTButton.IconFontFamily, 10.5f, FontStyle.Regular);
                Color iconCol = _selected ? BTPalette.ScarletRed : (_hovered ? BTPalette.Text : BTPalette.TextDim);
                BTGeometry.DrawText(g, glyph, iconFont,
                    new Rectangle(12, rect.Y, 20, rect.Height), iconCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                textX = 39;
            }

            Color txtCol = _selected ? BTPalette.Text : (_hovered ? BTPalette.Text : BTPalette.TextSub);
            if (!_showSubLabel || string.IsNullOrWhiteSpace(_subLabel))
            {
                using Font lblFont = new("Segoe UI", 9.25f, _selected ? FontStyle.Bold : FontStyle.Regular);
                BTGeometry.DrawText(g, Text, lblFont, new Rectangle(textX, rect.Y, Width - textX - 10, rect.Height), txtCol,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else
            {
                using Font lblFont = new("Segoe UI", 8.75f, _selected ? FontStyle.Bold : FontStyle.Regular);
                BTGeometry.DrawText(g, Text, lblFont, new Rectangle(textX, rect.Y + 4, Width - textX - 10, 17), txtCol,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                using Font subFont = new("Segoe UI", 7.25f, FontStyle.Regular);
                BTGeometry.DrawText(g, _subLabel, subFont, new Rectangle(textX, rect.Y + 21, Width - textX - 10, 15),
                    BTPalette.TextDim,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }

    public enum BTIcon
    {
        None,
        Refresh,
        Save,
        Cancel,
        Lock,
        Undo,
        Sync,
        Delete,
        Import,
        Share,
        Back,
        Next,
        Copy,
        Search,
        Download,
        Play,
        Stop,
        Folder,
        Add,
        Link,
        Compare,
        Bug,
        Check,
        Edit,
        View,
        Code,
        Pin,
        Zap,
        Tree,
        Filter,
        Heart,
        Star,
        Info,
        Globe,
        Settings
    }

    [DefaultEvent("Click")]
    public class BTButton : Control
    {
        private bool _hovered;
        private bool _pressed;

        private BTButtonTone _tone = BTButtonTone.Secondary;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public BTButtonTone Tone
        {
            get => _tone;
            set { _tone = value; Invalidate(); }
        }

        private int _chamferSize = 5;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int ChamferSize
        {
            get => _chamferSize;
            set { _chamferSize = Math.Clamp(value, 0, 14); Invalidate(); }
        }

        private Control? _linkedPanel;
        [Category("ByteTools")]
        [DefaultValue(null)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Control? LinkedPanel
        {
            get => _linkedPanel;
            set
            {
                if (_linkedPanel == value) return;
                _linkedPanel = value;
                if (_selected && _linkedPanel is not null)
                    ActivateLinkedPanel();
                Invalidate();
            }
        }

        private bool _selected;
        [Category("ByteTools")]
        [DefaultValue(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool Selected
        {
            get => _selected;
            set
            {
                if (_selected == value) return;
                _selected = value;
                if (_selected && _linkedPanel is not null)
                    ActivateLinkedPanel();
                Invalidate();
            }
        }

        private void ActivateLinkedPanel()
        {
            if (Parent is not null)
            {
                foreach (Control c in Parent.Controls)
                {
                    if (c is BTButton other && other != this && other.LinkedPanel is not null)
                    {
                        other._selected = false;
                        other.Tone = BTButtonTone.Secondary;
                        if (other.LinkedPanel != _linkedPanel)
                            other.LinkedPanel.Visible = false;
                    }
                }
            }

            Tone = BTButtonTone.Primary;
            if (_linkedPanel is not null)
            {
                _linkedPanel.Visible = true;
                _linkedPanel.BringToFront();
            }
        }

        protected override void OnClick(EventArgs e)
        {
            if (_linkedPanel is not null)
                Selected = true;
            base.OnClick(e);
        }

        internal static readonly string IconFontFamily = ResolveIconFontFamily();

        private BTIcon _icon = BTIcon.None;
        [Category("ByteTools")]
        [DefaultValue(BTIcon.None)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public BTIcon Icon
        {
            get => _icon;
            set
            {
                if (_icon == value) return;
                _icon = value;
                Invalidate();
            }
        }

        internal static string GetGlyphForIcon(BTIcon icon) => icon switch
        {
            BTIcon.Refresh => "\uE72C",
            BTIcon.Save => "\uE74E",
            BTIcon.Cancel => "\uE711",
            BTIcon.Lock => "\uE72E",
            BTIcon.Undo => "\uE7A7",
            BTIcon.Sync => "\uE895",
            BTIcon.Delete => "\uE74D",
            BTIcon.Import => "\uE8E5",
            BTIcon.Share => "\uE72D",
            BTIcon.Back => "\uE72B",
            BTIcon.Next => "\uE72A",
            BTIcon.Copy => "\uE8C8",
            BTIcon.Search => "\uE721",
            BTIcon.Download => "\uE896",
            BTIcon.Play => "\uE768",
            BTIcon.Stop => "\uE71A",
            BTIcon.Folder => "\uE838",
            BTIcon.Add => "\uE710",
            BTIcon.Link => "\uE71B",
            BTIcon.Compare => "\uE8AB",
            BTIcon.Bug => "\uEBE8",
            BTIcon.Check => "\uE73E",
            BTIcon.Edit => "\uE70F",
            BTIcon.View => "\uE890",
            BTIcon.Code => "\uE943",
            BTIcon.Pin => "\uE718",
            BTIcon.Zap => "\uE945",
            BTIcon.Tree => "\uE8FD",
            BTIcon.Filter => "\uE71C",
            BTIcon.Heart => "\uEB51",
            BTIcon.Star => "\uE734",
            BTIcon.Info => "\uE946",
            BTIcon.Globe => "\uE774",
            BTIcon.Settings => "\uE713",
            _ => string.Empty
        };

        private static string ResolveIconFontFamily()
        {
            try
            {
                using var test = new Font("Segoe Fluent Icons", 9f);
                if (test.Name.Equals("Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase))
                    return "Segoe Fluent Icons";
            }
            catch { }
            return "Segoe MDL2 Assets";
        }

        public BTButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            Size = new Size(128, 34);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 6 || Height <= 6) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            if (_linkedPanel is not null)
            {
                PaintTabButton(g);
                return;
            }

            int yShift = (_pressed && Enabled && _tone != BTButtonTone.Ghost) ? 1 : 0;
            Rectangle rect = new(0, yShift, Width - 1, Height - 2);
            int radius = Math.Clamp(_chamferSize, 4, 14);
            using GraphicsPath path = BTGeometry.CreateRoundedRectPath(rect, radius);

            Color fill;
            Color border;
            Color fg;

            if (!Enabled)
            {
                fill = BTPalette.SurfaceTop;
                border = BTPalette.Line;
                fg = BTPalette.TextDim;
            }
            else
            {
                switch (_tone)
                {
                    case BTButtonTone.Primary:
                        fill = _pressed ? BTPalette.ScarletRedDim : (_hovered ? BTPalette.ScarletRedHover : BTPalette.ScarletRed);
                        border = fill;
                        fg = Color.White;
                        break;
                    case BTButtonTone.Success:
                        fill = _pressed ? Color.FromArgb(24, 96, 62) : (_hovered ? Color.FromArgb(30, 122, 78) : BTPalette.EmeraldTint);
                        border = _hovered ? BTPalette.Emerald : Color.FromArgb(95, BTPalette.Emerald);
                        fg = _hovered ? Color.White : BTPalette.Emerald;
                        break;
                    case BTButtonTone.Danger:
                        fill = _pressed ? BTPalette.ScarletRedDim : (_hovered ? BTPalette.ScarletRed : BTPalette.DangerTint);
                        border = _hovered ? BTPalette.ScarletRed : Color.FromArgb(100, BTPalette.Danger);
                        fg = _hovered ? Color.White : Color.FromArgb(244, 134, 144);
                        break;
                    case BTButtonTone.Ghost:
                        fill = _pressed ? BTPalette.SurfaceTop : (_hovered ? BTPalette.SurfaceElevated : Color.Transparent);
                        border = _hovered ? BTPalette.LineStrong : Color.Transparent;
                        fg = _hovered ? BTPalette.Text : BTPalette.TextSub;
                        break;
                    default:
                        fill = _pressed ? BTPalette.SurfaceTop : (_hovered ? BTPalette.SurfaceHover : BTPalette.SurfaceElevated);
                        border = _hovered ? Color.FromArgb(70, 75, 92) : BTPalette.LineStrong;
                        fg = BTPalette.Text;
                        break;
                }
            }

            if (fill != Color.Transparent)
            {
                using SolidBrush b = new(fill);
                g.FillPath(b, path);
            }

            if (border != Color.Transparent)
            {
                using Pen p = new(border, 1f);
                g.DrawPath(p, path);
            }

            DrawContent(g, new Rectangle(8, yShift, Width - 16, Height - 2), fg, fg);
        }

        private void PaintTabButton(Graphics g)
        {
            bool active = _selected || _tone == BTButtonTone.Primary;
            Rectangle rect = new(0, 1, Width - 1, Height - 3);
            using GraphicsPath path = BTGeometry.CreateRoundedRectPath(rect, 5);

            if (active)
            {
                using SolidBrush bg = new(BTPalette.SurfaceElevated);
                g.FillPath(bg, path);

                int barInset = Math.Min(10, Width / 6);
                Rectangle bar = new(barInset, rect.Bottom - 2, Math.Max(8, Width - (barInset * 2) - 1), 2);
                using SolidBrush accent = new(BTPalette.ScarletRed);
                g.FillRectangle(accent, bar);
            }
            else if (_hovered)
            {
                using SolidBrush bg = new(BTPalette.Surface);
                g.FillPath(bg, path);
            }

            Color fg = active ? BTPalette.Text : (_hovered ? BTPalette.Text : BTPalette.TextSub);
            Color iconCol = active ? BTPalette.ScarletRed : (_hovered ? BTPalette.TextSub : BTPalette.TextDim);
            DrawContent(g, new Rectangle(8, 0, Width - 16, Height - 2), fg, iconCol);
        }

        private void DrawContent(Graphics g, Rectangle contentRect, Color fg, Color iconCol)
        {
            string glyph = GetGlyphForIcon(_icon);
            if (string.IsNullOrEmpty(glyph))
            {
                BTGeometry.DrawText(g, Text, Font, contentRect, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                return;
            }

            using var iconFont = new Font(IconFontFamily, Font.Size + 1f, FontStyle.Regular);
            TextFormatFlags measureFlags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            Size iconSize = TextRenderer.MeasureText(g, glyph, iconFont, new Size(int.MaxValue, int.MaxValue), measureFlags);

            if (string.IsNullOrEmpty(Text))
            {
                BTGeometry.DrawText(g, glyph, iconFont, contentRect, iconCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                return;
            }

            const int gap = 6;
            Size textSize = TextRenderer.MeasureText(g, Text, Font, new Size(Math.Max(1, contentRect.Width - iconSize.Width - gap), contentRect.Height), measureFlags);
            int totalW = Math.Min(contentRect.Width, iconSize.Width + gap + textSize.Width);
            int startX = contentRect.X + Math.Max(0, (contentRect.Width - totalW) / 2);

            Rectangle iconRect = new(startX, contentRect.Y, iconSize.Width, contentRect.Height);
            Rectangle textRect = new(startX + iconSize.Width + gap, contentRect.Y, Math.Max(1, contentRect.Right - (startX + iconSize.Width + gap)), contentRect.Height);

            BTGeometry.DrawText(g, glyph, iconFont, iconRect, iconCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            BTGeometry.DrawText(g, Text, Font, textRect, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        public void PerformClick()
        {
            if (Enabled && Visible)
            {
                OnClick(EventArgs.Empty);
            }
        }
    }

    [DefaultEvent("CheckedChanged")]
    public class BTToggle : Control
    {
        public event EventHandler? CheckedChanged;

        private bool _checked;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                CheckedChanged?.Invoke(this, EventArgs.Empty);
                Invalidate();
            }
        }

        private string _label = string.Empty;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string Label
        {
            get => _label;
            set { _label = value; Invalidate(); }
        }

        public BTToggle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI", 8.75f, FontStyle.Regular);
            Size = new Size(46, 22);
            Cursor = Cursors.Hand;
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            const int switchW = 36;
            const int switchH = 19;
            int sy = Math.Max(0, (Height - switchH) / 2);
            Rectangle track = new(0, sy, switchW, switchH);

            using (GraphicsPath tp = BTGeometry.CreateRoundedRectPath(track, switchH / 2))
            {
                if (_checked)
                {
                    using SolidBrush bg = new(Color.FromArgb(204, 48, 64));
                    g.FillPath(bg, tp);
                }
                else
                {
                    using SolidBrush bg = new(BTPalette.SurfaceElevated);
                    g.FillPath(bg, tp);
                    using Pen border = new(BTPalette.LineStrong, 1f);
                    g.DrawPath(border, tp);
                }
            }

            int knobSize = switchH - 6;
            int kx = _checked ? (switchW - knobSize - 3) : 3;
            int ky = sy + 3;

            using (SolidBrush knob = new(_checked ? Color.White : BTPalette.TextSub))
                g.FillEllipse(knob, kx, ky, knobSize, knobSize);

            if (!string.IsNullOrWhiteSpace(_label))
            {
                BTGeometry.DrawText(g, _label, Font, new Rectangle(switchW + 10, 0, Width - switchW - 12, Height),
                    _checked ? BTPalette.Text : BTPalette.TextSub,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }

    [DefaultEvent("TextChanged")]
    public class BTTextBox : Control
    {
        public readonly TextBox Inner;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern nint SendMessage(nint hWnd, int msg, nint wParam, string lParam);
        private const int EM_SETCUEBANNER = 0x1501;

        private string _placeholder = string.Empty;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string PlaceholderText
        {
            get => _placeholder;
            set
            {
                _placeholder = value;
                ApplyPlaceholder();
            }
        }

        private bool _useMonospace;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool UseMonospace
        {
            get => _useMonospace;
            set
            {
                _useMonospace = value;
                Inner.Font = _useMonospace
                    ? new Font("Consolas", 9.25f, FontStyle.Regular)
                    : new Font("Segoe UI", 9f, FontStyle.Regular);
                LayoutInner();
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool ReadOnly { get => Inner.ReadOnly; set => Inner.ReadOnly = value; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public override string Text
        {
            get => Inner.Text;
            set { Inner.Text = value; base.Text = value; }
        }

        protected override Size DefaultSize => new(220, 32);

        public BTTextBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;

            Inner = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = BTPalette.InputBg,
                ForeColor = BTPalette.Text,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                Location = new Point(10, 8)
            };

            Controls.Add(Inner);
            Inner.TextChanged += (_, e) => { base.Text = Inner.Text; OnTextChanged(e); };
            Inner.KeyDown += (_, e) => OnKeyDown(e);
            Inner.Enter += (_, _) => Invalidate();
            Inner.Leave += (_, _) => Invalidate();
            Inner.HandleCreated += (_, _) => ApplyPlaceholder();
            LayoutInner();
        }

        private void ApplyPlaceholder()
        {
            if (Inner.IsHandleCreated)
                SendMessage(Inner.Handle, EM_SETCUEBANNER, 1, _placeholder);
        }

        private void LayoutInner()
        {
            if (Inner is null) return;
            Inner.Width = Math.Max(12, Width - 20);
            Height = Math.Max(32, Inner.Height + 14);
            Inner.Top = Math.Max(4, (Height - Inner.Height) / 2);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Inner.BackColor = Enabled ? BTPalette.InputBg : BTPalette.SurfaceTop;
            Inner.ForeColor = Enabled ? BTPalette.Text : BTPalette.TextDim;
            Invalidate();
        }

        protected override void OnResize(EventArgs e) { LayoutInner(); Invalidate(); base.OnResize(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Inner.Focus(); base.OnMouseDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 6 || Height <= 6) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = BTGeometry.CreateRoundedRectPath(rect, 5);

            using (SolidBrush bg = new(Enabled ? BTPalette.InputBg : BTPalette.SurfaceTop))
                g.FillPath(bg, path);

            Color borderCol = !Enabled ? BTPalette.Line : (Inner.Focused ? BTPalette.ScarletRed : BTPalette.LineStrong);
            using Pen border = new(borderCol, 1f);
            g.DrawPath(border, path);
        }
    }

    public class BTComboBox : ComboBox
    {
        private bool _hovered;

        public BTComboBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            BackColor = BTPalette.InputBg;
            ForeColor = BTPalette.Text;
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            ItemHeight = 28;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 6 || Height <= 6) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor == Color.Transparent ? BTPalette.Surface : (Parent?.BackColor ?? BTPalette.Surface));

            Rectangle rect = new(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = BTGeometry.CreateRoundedRectPath(rect, 5);

            using (SolidBrush bg = new(Enabled ? BTPalette.InputBg : BTPalette.SurfaceTop))
                g.FillPath(bg, path);

            Color borderCol = !Enabled ? BTPalette.Line : (Focused ? BTPalette.ScarletRed : (_hovered ? BTPalette.TextDim : BTPalette.LineStrong));
            using (Pen border = new(borderCol, 1f))
                g.DrawPath(border, path);

            string display = SelectedIndex >= 0 ? (GetItemText(SelectedItem) ?? string.Empty) : string.Empty;
            BTGeometry.DrawText(g, display, Font, new Rectangle(10, 0, Math.Max(10, Width - 32), Height),
                Enabled ? BTPalette.Text : BTPalette.TextDim,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            Color chevCol = !Enabled ? BTPalette.TextDim : (Focused || _hovered ? BTPalette.Text : BTPalette.TextSub);
            using Pen chevron = new(chevCol, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            int x = Width - 18;
            int y = Height / 2 - 2;
            g.DrawLine(chevron, x, y, x + 4, y + 4);
            g.DrawLine(chevron, x + 4, y + 4, x + 8, y);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            using (SolidBrush bg = new(sel ? BTPalette.SurfaceElevated : BTPalette.Surface))
                e.Graphics.FillRectangle(bg, e.Bounds);

            if (sel)
            {
                using SolidBrush marker = new(BTPalette.ScarletRed);
                e.Graphics.FillRectangle(marker, e.Bounds.X, e.Bounds.Y + 4, 2, e.Bounds.Height - 8);
            }

            string text = GetItemText(Items[e.Index]) ?? string.Empty;
            BTGeometry.DrawText(e.Graphics, text, Font,
                new Rectangle(e.Bounds.X + 10, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 16), e.Bounds.Height),
                sel ? Color.White : BTPalette.TextSub,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    public class BTBadge : Control
    {
        private BTBadgeTone _tone = BTBadgeTone.Neutral;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public BTBadgeTone Tone
        {
            get => _tone;
            set { _tone = value; Invalidate(); }
        }

        public BTBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            Size = new Size(110, 26);
            Text = "Ready";
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 6 || Height <= 6) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            (Color fill, Color border, Color fg) = _tone switch
            {
                BTBadgeTone.ScarletRed => (BTPalette.ScarletRedTint, Color.FromArgb(75, BTPalette.ScarletRed), Color.FromArgb(244, 134, 144)),
                BTBadgeTone.Emerald => (BTPalette.EmeraldTint, Color.FromArgb(75, BTPalette.Emerald), BTPalette.Emerald),
                BTBadgeTone.Amber => (BTPalette.AmberTint, Color.FromArgb(75, BTPalette.Amber), BTPalette.Amber),
                BTBadgeTone.Danger => (BTPalette.DangerTint, Color.FromArgb(75, BTPalette.Danger), BTPalette.Danger),
                _ => (BTPalette.SurfaceTop, BTPalette.Line, BTPalette.TextDim)
            };

            Rectangle rect = new(0, 0, Width - 1, Height - 1);
            using GraphicsPath p = BTGeometry.CreateRoundedRectPath(rect, 5);
            using SolidBrush b = new(fill);
            using Pen pen = new(border, 1f);
            g.FillPath(b, p);
            g.DrawPath(pen, p);

            if (_tone != BTBadgeTone.Neutral)
            {
                int dy = (Height - 6) / 2;
                using SolidBrush dot = new(fg);
                g.FillEllipse(dot, 10, dy, 6, 6);

                BTGeometry.DrawText(g, Text, Font,
                    new Rectangle(20, 0, Width - 26, Height), fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else
            {
                BTGeometry.DrawText(g, Text, Font, rect, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }

    public class BTProgressBar : Control
    {
        private readonly Stopwatch _opWatch = new();
        private double _smoothedEtaSeconds = -1;
        private bool _trackingEta;

        private int _value;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Clamp(value, 0, 100);
                if (_value == clamped) return;
                _value = clamped;
                UpdateEta();
                Invalidate();
            }
        }

        private string _statusText = "Ready";
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string StatusText
        {
            get => _statusText;
            set { _statusText = value; Invalidate(); }
        }

        private string _etaText = string.Empty;
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string EtaText => _etaText;

        public BTProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI", 8.25f, FontStyle.Regular);
            Size = new Size(300, 26);
        }

        public void BeginOperationTracking()
        {
            _trackingEta = true;
            _smoothedEtaSeconds = -1;
            _etaText = string.Empty;
            _opWatch.Restart();
            Invalidate();
        }

        public void EndOperationTracking()
        {
            _trackingEta = false;
            _smoothedEtaSeconds = -1;
            _etaText = string.Empty;
            _opWatch.Stop();
            Invalidate();
        }

        private void UpdateEta()
        {
            if (!_trackingEta || _value <= 0 || _value >= 100)
            {
                if (_value >= 100 || !_trackingEta) _etaText = string.Empty;
                return;
            }

            double elapsed = _opWatch.Elapsed.TotalSeconds;
            if (elapsed < 0.4) return;

            double rawRemaining = elapsed * (100.0 - _value) / _value;
            _smoothedEtaSeconds = _smoothedEtaSeconds < 0
                ? rawRemaining
                : (_smoothedEtaSeconds * 0.7) + (rawRemaining * 0.3);

            int secs = Math.Max(1, (int)Math.Round(_smoothedEtaSeconds));
            if (secs >= 3600)
                _etaText = $"ETA {secs / 3600}:{(secs % 3600) / 60:00}:{secs % 60:00}";
            else if (secs >= 60)
                _etaText = $"ETA {secs / 60:00}:{secs % 60:00}";
            else
                _etaText = $"ETA {secs}s";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 6 || Height <= 6) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = BTGeometry.CreateRoundedRectPath(rect, 5);

            using (SolidBrush bg = new(BTPalette.Surface))
                g.FillPath(bg, path);

            if (_value > 0)
            {
                int fillW = Math.Max(4, (int)Math.Round((Width - 2) * (_value / 100.0)));
                GraphicsState st = g.Save();
                g.SetClip(path);

                using (SolidBrush bar = new(BTPalette.ScarletRedTint))
                    g.FillRectangle(bar, 1, 1, fillW, Height - 2);

                using (SolidBrush edge = new(BTPalette.ScarletRed))
                    g.FillRectangle(edge, 1, Height - 3, fillW, 2);

                g.Restore(st);
            }

            using (Pen border = new(_value > 0 && _value < 100 ? Color.FromArgb(95, BTPalette.ScarletRed) : BTPalette.Line, 1f))
                g.DrawPath(border, path);

            string rightTxt = string.Empty;
            if (_value > 0 && _value < 100)
                rightTxt = string.IsNullOrEmpty(_etaText) ? $"{_value}%" : $"{_etaText} · {_value}%";

            int rightReserve = 0;
            if (!string.IsNullOrEmpty(rightTxt))
            {
                using Font rFont = new("Segoe UI", 8f, FontStyle.Bold);
                Size rSz = TextRenderer.MeasureText(rightTxt, rFont);
                rightReserve = rSz.Width + 14;
                BTGeometry.DrawText(g, rightTxt, rFont, new Rectangle(Width - rightReserve - 8, 0, rightReserve, Height),
                    BTPalette.TextSub,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }

            BTGeometry.DrawText(g, _statusText, Font, new Rectangle(10, 0, Math.Max(20, Width - 20 - rightReserve), Height),
                _value > 0 ? BTPalette.Text : BTPalette.TextSub,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    [DefaultEvent("ValueChanged")]
    public class BTNumericStepper : Control
    {
        public event EventHandler? ValueChanged;

        private int _minimum = 1;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Minimum { get => _minimum; set { _minimum = value; if (_value < _minimum) Value = _minimum; } }

        private int _maximum = 1000;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Maximum { get => _maximum; set { _maximum = value; if (_value > _maximum) Value = _maximum; } }

        private int _step = 1;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Step { get => _step; set => _step = Math.Max(1, value); }

        private string _suffix = string.Empty;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string Suffix { get => _suffix; set { _suffix = value; Invalidate(); } }

        private int _value = 50;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Clamp(value, _minimum, _maximum);
                if (_value == clamped) return;
                _value = clamped;
                ValueChanged?.Invoke(this, EventArgs.Empty);
                Invalidate();
            }
        }

        private Rectangle _decRect;
        private Rectangle _incRect;
        private int _hover;

        public BTNumericStepper()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Consolas", 9f, FontStyle.Regular);
            Size = new Size(124, 32);
            Cursor = Cursors.Hand;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            const int bw = 28;
            _decRect = new Rectangle(1, 1, bw, Height - 2);
            _incRect = new Rectangle(Width - bw - 1, 1, bw, Height - 2);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = _decRect.Contains(e.Location) ? -1 : (_incRect.Contains(e.Location) ? 1 : 0);
            if (h != _hover) { _hover = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = 0; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_decRect.Contains(e.Location)) Value -= _step;
                else if (_incRect.Contains(e.Location)) Value += _step;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Value += e.Delta > 0 ? _step : -_step;
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 8 || Height <= 6) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = BTGeometry.CreateRoundedRectPath(rect, 5);

            using (SolidBrush bg = new(BTPalette.InputBg))
                g.FillPath(bg, path);

            GraphicsState st = g.Save();
            g.SetClip(path);

            DrawBtn(g, _decRect, "−", _hover == -1);
            DrawBtn(g, _incRect, "+", _hover == 1);
            using (Pen sep = new(BTPalette.Line, 1f))
            {
                g.DrawLine(sep, _decRect.Right, 1, _decRect.Right, Height - 2);
                g.DrawLine(sep, _incRect.Left, 1, _incRect.Left, Height - 2);
            }
            g.Restore(st);

            using (Pen border = new(_hover != 0 ? BTPalette.TextDim : BTPalette.LineStrong, 1f))
                g.DrawPath(border, path);

            Rectangle mid = new(_decRect.Right, 0, _incRect.Left - _decRect.Right, Height);
            string display = string.IsNullOrEmpty(_suffix) ? _value.ToString() : $"{_value}{_suffix}";
            BTGeometry.DrawText(g, display, Font, mid, BTPalette.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private static void DrawBtn(Graphics g, Rectangle r, string sym, bool hot)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using SolidBrush b = new(hot ? BTPalette.SurfaceElevated : BTPalette.SurfaceTop);
            g.FillRectangle(b, r);
            using Font f = new("Segoe UI", 10f, FontStyle.Bold);
            BTGeometry.DrawText(g, sym, f, r, hot ? BTPalette.Text : BTPalette.TextSub,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    public class BTWizardBanner : Control
    {
        private int _currentStep = 1;
        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int CurrentStep
        {
            get => _currentStep;
            set { _currentStep = Math.Clamp(value, 1, 4); Invalidate(); }
        }

        private static readonly string[] StepLabels =
        {
            "Attach Game",
            "Enter Value",
            "Change In-Game",
            "Verify & Lock"
        };

        public BTWizardBanner()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI", 8.25f, FontStyle.Bold);
            Size = new Size(760, 34);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 60 || Height < 14) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle outer = new(0, 0, Width - 1, Height - 6);
            using GraphicsPath outerPath = BTGeometry.CreateRoundedRectPath(outer, 5);
            using (SolidBrush bg = new(BTPalette.Surface))
                g.FillPath(bg, outerPath);
            using (Pen border = new(BTPalette.Line, 1f))
                g.DrawPath(border, outerPath);

            int stepW = outer.Width / 4;
            for (int i = 0; i < 4; i++)
            {
                int stepNum = i + 1;
                Rectangle r = new(outer.X + (i * stepW), outer.Y, (i == 3) ? (outer.Width - i * stepW) : stepW, outer.Height);
                bool done = stepNum < _currentStep;
                bool active = stepNum == _currentStep;

                if (active)
                {
                    using SolidBrush ab = new(BTPalette.ScarletRed);
                    g.FillRectangle(ab, r.X + 10, r.Bottom - 2, Math.Max(12, r.Width - 20), 2);
                }

                if (i > 0)
                {
                    using Pen sep = new(BTPalette.Line, 1f);
                    g.DrawLine(sep, r.X, r.Y + 6, r.X, r.Bottom - 6);
                }

                Color badgeBg = done ? BTPalette.Emerald : (active ? BTPalette.ScarletRed : BTPalette.SurfaceElevated);
                Color badgeFg = (done || active) ? Color.White : BTPalette.TextDim;
                Color textCol = active ? BTPalette.Text : (done ? BTPalette.TextSub : BTPalette.TextDim);

                Rectangle numBadge = new(r.X + 12, r.Y + (r.Height - 16) / 2, 16, 16);
                using (SolidBrush nb = new(badgeBg))
                    g.FillEllipse(nb, numBadge);

                using Font numFont = new("Segoe UI", 7.25f, FontStyle.Bold);
                string badgeChar = done ? "✓" : stepNum.ToString();
                BTGeometry.DrawText(g, badgeChar, numFont, numBadge, badgeFg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                using Font lblFont = new("Segoe UI", 8.25f, active ? FontStyle.Bold : FontStyle.Regular);
                BTGeometry.DrawText(g, StepLabels[i], lblFont,
                    new Rectangle(numBadge.Right + 8, r.Y, Math.Max(10, r.Width - 40), r.Height), textCol,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }

    public class BTDataGrid : DataGridView
    {
        private int _hoverRow = -1;

        public BTDataGrid()
        {
            DoubleBuffered = true;
            BorderStyle = BorderStyle.None;
            EnableHeadersVisualStyles = false;
            RowHeadersVisible = false;
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            AllowUserToResizeRows = false;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            MultiSelect = true;
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            ApplyTheme();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            BTPalette.ApplyDarkScrollbars(this);
        }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            if (e.Control is ScrollBar sb)
                BTPalette.ApplyDarkScrollbars(sb);
        }

        public void ApplyTheme()
        {
            BackgroundColor = BTPalette.InputBg;
            GridColor = BTPalette.Line;
            ColumnHeadersHeight = 32;
            RowTemplate.Height = 31;

            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BTPalette.SurfaceTop,
                ForeColor = BTPalette.TextSub,
                SelectionBackColor = BTPalette.SurfaceTop,
                SelectionForeColor = BTPalette.TextSub,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 8, 0)
            };

            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BTPalette.InputBg,
                ForeColor = BTPalette.Text,
                SelectionBackColor = BTPalette.ScarletRedTint,
                SelectionForeColor = Color.White,
                Font = new Font("Consolas", 8.75f, FontStyle.Regular),
                Padding = new Padding(8, 0, 8, 0),
                WrapMode = DataGridViewTriState.False
            };

            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BTPalette.RowAlt,
                ForeColor = BTPalette.Text,
                SelectionBackColor = BTPalette.ScarletRedTint,
                SelectionForeColor = Color.White
            };
        }

        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex == -1 && e.ColumnIndex >= 0 && e.Graphics is not null)
            {
                Graphics g = e.Graphics;
                Rectangle b = e.CellBounds;

                using (SolidBrush bg = new(BTPalette.SurfaceTop))
                    g.FillRectangle(bg, b);

                using (Pen bottomLine = new(BTPalette.Line, 1f))
                    g.DrawLine(bottomLine, b.Left, b.Bottom - 1, b.Right, b.Bottom - 1);

                string headerText = Columns[e.ColumnIndex].HeaderText ?? string.Empty;
                using Font hdrFont = new("Segoe UI", 8f, FontStyle.Bold);
                Rectangle textRect = new(b.Left + 8, b.Top, Math.Max(4, b.Width - 14), b.Height);
                BTGeometry.DrawText(g, headerText, hdrFont, textRect, BTPalette.TextSub,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                e.Handled = true;
                return;
            }

            base.OnCellPainting(e);
        }

        protected override void OnCellMouseEnter(DataGridViewCellEventArgs e)
        {
            base.OnCellMouseEnter(e);
            if (e.RowIndex != _hoverRow)
            {
                int prev = _hoverRow;
                _hoverRow = e.RowIndex;
                if (prev >= 0 && prev < RowCount) InvalidateRow(prev);
                if (_hoverRow >= 0 && _hoverRow < RowCount) InvalidateRow(_hoverRow);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverRow >= 0)
            {
                int prev = _hoverRow;
                _hoverRow = -1;
                if (prev < RowCount) InvalidateRow(prev);
            }
        }

        protected override void OnRowPrePaint(DataGridViewRowPrePaintEventArgs e)
        {
            if (e.RowIndex == _hoverRow && !Rows[e.RowIndex].Selected)
                Rows[e.RowIndex].DefaultCellStyle.BackColor = BTPalette.RowHover;
            else if (e.RowIndex >= 0 && !Rows[e.RowIndex].Selected)
                Rows[e.RowIndex].DefaultCellStyle.BackColor = (e.RowIndex % 2 == 1) ? BTPalette.RowAlt : BTPalette.InputBg;
            base.OnRowPrePaint(e);
        }

        protected override void OnRowPostPaint(DataGridViewRowPostPaintEventArgs e)
        {
            base.OnRowPostPaint(e);
            if (e.RowIndex >= 0 && e.RowIndex < RowCount && Rows[e.RowIndex].Selected)
            {
                using SolidBrush accent = new(BTPalette.ScarletRed);
                e.Graphics.FillRectangle(accent, e.RowBounds.Left + 1, e.RowBounds.Top + 2, 2, e.RowBounds.Height - 4);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using Pen frame = new(BTPalette.Line, 1f);
            e.Graphics.DrawRectangle(frame, 0, 0, Width - 1, Height - 1);
        }
    }

    public class BTDivider : Control
    {
        public BTDivider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 2;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 4) return;
            using Pen p = new(BTPalette.Line, 1f);
            e.Graphics.DrawLine(p, 0, Height / 2, Width, Height / 2);
        }
    }

    public class BTNotesView : Control
    {
        private string _notesText = string.Empty;
        private int _scrollOffset;
        private int _maxScroll;
        private bool _draggingThumb;
        private int _dragStartY;
        private int _dragStartScroll;
        private Rectangle _thumbRect;
        private Rectangle _trackRect;
        private bool _hoverThumb;

        [Category("ByteTools")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public override string Text
        {
            get => _notesText;
            set
            {
                _notesText = value ?? string.Empty;
                base.Text = _notesText;
                _scrollOffset = 0;
                Invalidate();
            }
        }

        public BTNotesView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            ForeColor = BTPalette.TextSub;
            Font = new Font("Segoe UI", 8.75f, FontStyle.Regular);
            Size = new Size(438, 151);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Control && e.KeyCode == Keys.C && !string.IsNullOrEmpty(_notesText))
            {
                try { Clipboard.SetText(_notesText); } catch { }
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Focus(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_maxScroll <= 0) return;
            _scrollOffset = Math.Clamp(_scrollOffset + (e.Delta > 0 ? -26 : 26), 0, _maxScroll);
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button == MouseButtons.Left && _maxScroll > 0)
            {
                if (_thumbRect.Contains(e.Location))
                {
                    _draggingThumb = true;
                    _dragStartY = e.Y;
                    _dragStartScroll = _scrollOffset;
                    Invalidate();
                }
                else if (_trackRect.Contains(e.Location))
                {
                    float ratio = Math.Clamp((e.Y - _trackRect.Y) / (float)Math.Max(1, _trackRect.Height), 0f, 1f);
                    _scrollOffset = Math.Clamp((int)(ratio * _maxScroll), 0, _maxScroll);
                    Invalidate();
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingThumb && _maxScroll > 0)
            {
                int travel = Math.Max(1, _trackRect.Height - _thumbRect.Height);
                _scrollOffset = Math.Clamp(_dragStartScroll + (int)Math.Round(((e.Y - _dragStartY) / (double)travel) * _maxScroll), 0, _maxScroll);
                Invalidate();
                return;
            }

            bool over = _maxScroll > 0 && _thumbRect.Contains(e.Location);
            if (over != _hoverThumb)
            {
                _hoverThumb = over;
                Cursor = over ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingThumb) { _draggingThumb = false; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 10 || Height <= 10) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle card = new(0, 0, Width - 1, Height - 1);
            using GraphicsPath cardPath = BTGeometry.CreateRoundedRectPath(card, 5);

            using (SolidBrush bg = new(BTPalette.InputBg))
                g.FillPath(bg, cardPath);

            Rectangle viewport = new(14, 10, Width - 30, Height - 20);
            if (viewport.Width > 10 && viewport.Height > 10)
            {
                string normalized = _notesText.Replace("\r\n", "\n").Replace('\r', '\n');
                string[] rawLines = normalized.Split('\n');

                using Font titleFont = new(Font.FontFamily, Font.Size + 1f, FontStyle.Bold);
                using Font headingFont = new(Font.FontFamily, Font.Size, FontStyle.Bold);
                const TextFormatFlags wrapFlags = TextFormatFlags.Left | TextFormatFlags.Top |
                                                  TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl |
                                                  TextFormatFlags.NoPrefix;

                var blocks = new List<(string Text, int HeadingLevel, bool IsBullet, bool IsSpacer, int Height)>(rawLines.Length);
                int totalH = 0;

                foreach (string line in rawLines)
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length == 0)
                    {
                        blocks.Add((string.Empty, 0, false, true, 7));
                        totalH += 7;
                        continue;
                    }

                    int headingLevel = 0;
                    if (trimmed.StartsWith("##")) headingLevel = 2;
                    else if (trimmed.StartsWith('#')) headingLevel = 1;

                    bool isBullet = headingLevel == 0 && (trimmed.StartsWith("- ") || trimmed.StartsWith("* ") || trimmed.StartsWith("• "));

                    string clean = trimmed;
                    if (headingLevel > 0) clean = clean.TrimStart('#').Trim();
                    else if (isBullet) clean = clean[2..].Trim();

                    clean = clean.Replace("**", string.Empty).Replace("__", string.Empty);

                    int availW = isBullet ? Math.Max(20, viewport.Width - 14) : (headingLevel == 2 ? Math.Max(20, viewport.Width - 10) : viewport.Width);
                    Font useFont = headingLevel == 1 ? titleFont : (headingLevel == 2 ? headingFont : Font);
                    Size measured = TextRenderer.MeasureText(g, clean, useFont, new Size(availW, 100000), wrapFlags);
                    int rowH = Math.Max(16, measured.Height) + (headingLevel > 0 ? 6 : 4);

                    blocks.Add((clean, headingLevel, isBullet, false, rowH));
                    totalH += rowH;
                }

                _maxScroll = Math.Max(0, totalH - viewport.Height);
                _scrollOffset = Math.Clamp(_scrollOffset, 0, _maxScroll);

                GraphicsState st = g.Save();
                g.SetClip(viewport);

                int curY = viewport.Y - _scrollOffset;
                using SolidBrush bulletBrush = new(BTPalette.ScarletRed);

                foreach (var b in blocks)
                {
                    if (!b.IsSpacer && curY + b.Height >= viewport.Top && curY <= viewport.Bottom)
                    {
                        if (b.IsBullet)
                        {
                            g.FillEllipse(bulletBrush, viewport.X + 2, curY + 6, 4, 4);
                            Rectangle r = new(viewport.X + 14, curY, Math.Max(20, viewport.Width - 14), b.Height);
                            TextRenderer.DrawText(g, b.Text, Font, r, BTPalette.TextSub, wrapFlags);
                        }
                        else if (b.HeadingLevel == 1)
                        {
                            Rectangle r = new(viewport.X, curY, viewport.Width, b.Height);
                            TextRenderer.DrawText(g, b.Text, titleFont, r, BTPalette.Text, wrapFlags);
                        }
                        else if (b.HeadingLevel == 2)
                        {
                            using SolidBrush tab = new(BTPalette.ScarletRed);
                            g.FillRectangle(tab, viewport.X, curY + 2, 2, Math.Max(10, b.Height - 9));

                            Rectangle r = new(viewport.X + 8, curY, Math.Max(20, viewport.Width - 8), b.Height);
                            TextRenderer.DrawText(g, b.Text, headingFont, r, BTPalette.Text, wrapFlags);
                        }
                        else
                        {
                            Rectangle r = new(viewport.X, curY, viewport.Width, b.Height);
                            TextRenderer.DrawText(g, b.Text, Font, r, BTPalette.TextSub, wrapFlags);
                        }
                    }
                    curY += b.Height;
                }

                g.Restore(st);

                if (_maxScroll > 0)
                {
                    _trackRect = new Rectangle(Width - 9, 8, 4, Height - 16);
                    using (GraphicsPath trackPath = BTGeometry.CreateRoundedRectPath(_trackRect, 2))
                    using (SolidBrush trackBrush = new(BTPalette.Line))
                        g.FillPath(trackBrush, trackPath);

                    float ratio = (float)viewport.Height / Math.Max(1, totalH);
                    int thumbH = Math.Max(22, (int)(_trackRect.Height * ratio));
                    int thumbY = _trackRect.Y + (int)((_scrollOffset / (float)_maxScroll) * Math.Max(1, _trackRect.Height - thumbH));
                    _thumbRect = new Rectangle(_trackRect.X, thumbY, _trackRect.Width, thumbH);

                    using GraphicsPath tp = BTGeometry.CreateRoundedRectPath(_thumbRect, 2);
                    using SolidBrush tb = new((_draggingThumb || _hoverThumb) ? BTPalette.ScarletRed : BTPalette.LineStrong);
                    g.FillPath(tb, tp);
                }
                else
                {
                    _trackRect = Rectangle.Empty;
                    _thumbRect = Rectangle.Empty;
                }
            }

            using Pen border = new(BTPalette.Line, 1f);
            g.DrawPath(border, cardPath);
        }
    }

    public sealed class BTContextMenu : ContextMenuStrip
    {
        private sealed class BTMenuColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => BTPalette.SurfaceElevated;
            public override Color MenuBorder => BTPalette.LineStrong;
            public override Color MenuItemBorder => Color.Transparent;
            public override Color MenuItemSelected => BTPalette.ScarletRedTint;
            public override Color MenuItemSelectedGradientBegin => BTPalette.ScarletRedTint;
            public override Color MenuItemSelectedGradientEnd => BTPalette.ScarletRedTint;
            public override Color ImageMarginGradientBegin => BTPalette.SurfaceElevated;
            public override Color ImageMarginGradientMiddle => BTPalette.SurfaceElevated;
            public override Color ImageMarginGradientEnd => BTPalette.SurfaceElevated;
            public override Color SeparatorDark => BTPalette.Line;
            public override Color SeparatorLight => BTPalette.Line;
        }

        private sealed class BTMenuRenderer : ToolStripProfessionalRenderer
        {
            public BTMenuRenderer() : base(new BTMenuColorTable()) { RoundedEdges = false; }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = !e.Item.Enabled
                    ? BTPalette.TextDim
                    : (e.Item.Selected ? Color.White : BTPalette.Text);
                base.OnRenderItemText(e);
            }
        }

        public BTContextMenu()
        {
            ShowImageMargin = false;
            BackColor = BTPalette.SurfaceElevated;
            ForeColor = BTPalette.Text;
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            Renderer = new BTMenuRenderer();
        }
    }
}
