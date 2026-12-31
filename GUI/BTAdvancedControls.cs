#pragma warning disable WFO1000
#nullable enable

using ByteTools_Modding_Engine.Core;
using ByteTools_Modding_Engine.Engine;
using System;
using System.Buffers.Binary;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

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
            (GuidedScanPreset.ExactSmart, "Exact Number"),
            (GuidedScanPreset.Unknown, "Unknown Value"),
            (GuidedScanPreset.CurrencyAmmoInt, "Currency / Ammo (Int32)"),
            (GuidedScanPreset.DecimalFloat, "Float / Timer (Float)"),
            (GuidedScanPreset.FuzzyDecreased, "Quick Decreased")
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
                Color fill = active ? BTPalette.ScarletRedTint : (hot ? BTPalette.SurfaceElevated : BTPalette.SurfaceTop);
                Color border = active ? Color.FromArgb(135, BTPalette.ScarletRed) : (hot ? BTPalette.LineStrong : BTPalette.Line);
                Color fg = active ? BTPalette.Text : (hot ? BTPalette.Text : BTPalette.TextSub);

                using (SolidBrush b = new(fill))
                    g.FillPath(b, path);
                using (Pen p = new(border, 1f))
                    g.DrawPath(p, path);

                using Font chipFont = new("Segoe UI", 8f, active ? FontStyle.Bold : FontStyle.Regular);
                BTGeometry.DrawText(g, Chips[i].Label, chipFont, r, fg,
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
            using GraphicsPath path = BTGeometry.CreateRoundedRectPath(rect, 5);

            Color fill = _capturing ? BTPalette.ScarletRedTint : BTPalette.InputBg;
            Color border = _capturing ? BTPalette.ScarletRed : (_hovered ? BTPalette.TextDim : BTPalette.LineStrong);

            using (SolidBrush b = new(fill))
                g.FillPath(b, path);

            using (Pen p = new(border, 1f))
                g.DrawPath(p, path);

            string text = _capturing
                ? "Press key..."
                : (string.IsNullOrWhiteSpace(_hotkey) ? "None" : _hotkey);

            Color fg = _capturing
                ? BTPalette.Text
                : (string.IsNullOrWhiteSpace(_hotkey) ? BTPalette.TextDim : BTPalette.Text);

            using Font hkFont = string.IsNullOrWhiteSpace(_hotkey) || _capturing
                ? new Font("Segoe UI", 8.25f, FontStyle.Regular)
                : new Font("Consolas", 8.5f, FontStyle.Bold);

            BTGeometry.DrawText(g, text, hkFont, rect, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    public class BTMemoryViewerPanel : UserControl
    {
        private readonly ByteToolsSession _session;
        private readonly LiveMemoryPatcher _patcher;
        private readonly Stack<ulong> _navHistory = new();

        private readonly TextBox _txtAddr;
        private readonly TextBox _txtInlinePatch;
        private readonly DataGridView _gridDisasm;
        private readonly BTHexViewerControl _hexViewer;
        private readonly Label _lblInfo;
        private readonly System.Windows.Forms.Timer _liveTimer;

        private ulong _currentDisasmTop;
        private List<DisasmLine> _lines = new();

        public event Action<string, int>? StatusReported;

        public BTMemoryViewerPanel(ByteToolsSession session)
        {
            _session = session;
            _patcher = new LiveMemoryPatcher(session.Process, session.CaveManager);

            Dock = DockStyle.Fill;
            BackColor = BTPalette.Canvas;
            ForeColor = BTPalette.Text;

            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = BTPalette.Rail,
                Padding = new Padding(8, 6, 8, 6)
            };

            _txtAddr = MakeInput(8, 6, 220, "Hex, module+offset, or [UE:Pawn]");
            _txtAddr.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; GoToExpression(_txtAddr.Text); } };

            var btnGo = MakeBtn("GO", 234, 5, 58, BTPalette.ScarletRed);
            btnGo.Click += (_, _) => GoToExpression(_txtAddr.Text);

            var btnBack = MakeBtn("BACK", 298, 5, 64, BTPalette.SurfaceElevated);
            btnBack.Click += (_, _) => NavigateBack();

            var btnFollow = MakeBtn("FOLLOW JMP/CALL", 368, 5, 132, BTPalette.SurfaceElevated);
            btnFollow.Click += (_, _) => FollowSelectedBranch();

            var btnStepUp = MakeBtn("UP", 506, 5, 48, BTPalette.SurfaceTop);
            btnStepUp.Click += (_, _) => ScrollDisasm(-8);

            var btnStepDn = MakeBtn("DOWN", 560, 5, 58, BTPalette.SurfaceTop);
            btnStepDn.Click += (_, _) => ScrollDisasm(8);

            var btnSyncHex = MakeBtn("VIEW IN HEX", 624, 5, 108, BTPalette.SurfaceElevated);
            btnSyncHex.Click += (_, _) => SyncHexToSelection();

            _lblInfo = new Label
            {
                Location = new Point(740, 10),
                Size = new Size(340, 20),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = new Font("Consolas", 8.25F, FontStyle.Bold),
                ForeColor = BTPalette.TextSub,
                Text = "READY",
                TextAlign = ContentAlignment.MiddleRight
            };

            _txtInlinePatch = MakeInput(8, 40, 320, "Inline patch: 90 90 | mov eax, 1 | ret | jmp 0x...");
            _txtInlinePatch.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; PatchSelectedInstruction(); } };

            var btnPatch = MakeBtn("PATCH / ASSEMBLE", 334, 39, 140, BTPalette.ScarletRed);
            btnPatch.Click += (_, _) => PatchSelectedInstruction();

            var btnNop = MakeBtn("NOP", 480, 39, 64, BTPalette.DangerTint);
            btnNop.Click += (_, _) => NopSelectedInstruction();

            var btnRevert = MakeBtn("REVERT LINE", 550, 39, 104, BTPalette.SurfaceElevated);
            btnRevert.Click += (_, _) => RevertSelectedInstruction();

            var btnRevertAll = MakeBtn("REVERT ALL", 660, 39, 104, BTPalette.SurfaceTop);
            btnRevertAll.Click += (_, _) =>
            {
                int n = _patcher.RevertAllPatches();
                RefreshDisasm();
                Report($"REVERTED {n} INLINE PATCH(ES)", n > 0 ? 100 : 0);
            };

            topBar.Controls.AddRange(new Control[]
            {
                _txtAddr, btnGo, btnBack, btnFollow, btnStepUp, btnStepDn, btnSyncHex, _lblInfo,
                _txtInlinePatch, btnPatch, btnNop, btnRevert, btnRevertAll
            });

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                BackColor = BTPalette.Line,
                SplitterWidth = 5,
                SplitterDistance = 260
            };

            _gridDisasm = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = BTPalette.InputBg,
                GridColor = BTPalette.Line,
                BorderStyle = BorderStyle.None,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeight = 28
            };
            _gridDisasm.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BTPalette.SurfaceTop,
                ForeColor = BTPalette.TextSub,
                Font = new Font("Consolas", 8.25F, FontStyle.Bold)
            };
            _gridDisasm.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BTPalette.InputBg,
                ForeColor = BTPalette.Text,
                SelectionBackColor = BTPalette.ScarletRedTint,
                SelectionForeColor = Color.White,
                Font = new Font("Consolas", 8.75F)
            };
            _gridDisasm.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BTPalette.RowAlt,
                ForeColor = BTPalette.Text,
                SelectionBackColor = BTPalette.ScarletRedTint,
                SelectionForeColor = Color.White
            };

            _gridDisasm.Columns.Add("Addr", "ADDRESS");
            _gridDisasm.Columns.Add("Bytes", "BYTES");
            _gridDisasm.Columns.Add("Instr", "INSTRUCTION");
            _gridDisasm.Columns.Add("Comment", "TARGET / COMMENT");
            _gridDisasm.Columns[0].FillWeight = 22;
            _gridDisasm.Columns[1].FillWeight = 20;
            _gridDisasm.Columns[2].FillWeight = 34;
            _gridDisasm.Columns[3].FillWeight = 24;

            _gridDisasm.SelectionChanged += (_, _) =>
            {
                if (GetSelectedLine() is DisasmLine line)
                {
                    _txtInlinePatch.Text = line.BytesHex;
                    _lblInfo.Text = string.IsNullOrEmpty(line.ModuleLabel) ? $"0x{line.Address:X}" : line.ModuleLabel;
                }
            };
            _gridDisasm.CellDoubleClick += (_, _) => FollowSelectedBranch();
            _gridDisasm.MouseWheel += (_, e) => ScrollDisasm(e.Delta > 0 ? -4 : 4);
            _gridDisasm.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; FollowSelectedBranch(); }
                else if (e.KeyCode == Keys.Back) { e.SuppressKeyPress = true; NavigateBack(); }
                else if (e.KeyCode == Keys.Delete) { e.SuppressKeyPress = true; NopSelectedInstruction(); }
            };

            _hexViewer = new BTHexViewerControl { Dock = DockStyle.Fill };
            _hexViewer.BindProcess(_session.Process);
            _hexViewer.StatusMessage += msg => Report(msg, 100);

            split.Panel1.Controls.Add(_gridDisasm);
            split.Panel2.Controls.Add(_hexViewer);

            Controls.Add(split);
            Controls.Add(topBar);

            _liveTimer = new System.Windows.Forms.Timer { Interval = 250 };
            _liveTimer.Tick += (_, _) =>
            {
                if (Visible && _session.Process.IsAttached && _hexViewer.BaseAddress >= 0x10000UL)
                    _hexViewer.RefreshLive(isInitialLoad: false);
            };
            _liveTimer.Start();
        }

        public void InspectAddress(ulong address, bool pushHistory = true)
        {
            if (!_session.Process.IsAttached || address < 0x10000UL) return;
            if (pushHistory && _currentDisasmTop >= 0x10000UL && _currentDisasmTop != address)
                _navHistory.Push(_currentDisasmTop);

            _currentDisasmTop = address;
            _txtAddr.Text = $"0x{address:X}";
            RefreshDisasm();
            _hexViewer.GoToAddress(address);
        }

        public void ResetView()
        {
            _patcher.RevertAllPatches();
            _navHistory.Clear();
            _currentDisasmTop = 0;
            _lines.Clear();
            _gridDisasm.Rows.Clear();
            _lblInfo.Text = "DETACHED";
        }

        private void GoToExpression(string expr)
        {
            if (!_session.Process.IsAttached)
            {
                Report("ATTACH TO A PROCESS FIRST", 0);
                return;
            }

            if (!_session.ResolveAddressExpression(expr, out ulong addr, out _, out _, out _, out _))
            {
                Report($"COULD NOT RESOLVE '{expr}'", 0);
                return;
            }

            InspectAddress(addr, pushHistory: true);
            Report($"MEMORY VIEWER -> 0x{addr:X}", 100);
        }

        private void NavigateBack()
        {
            if (_navHistory.Count == 0) return;
            InspectAddress(_navHistory.Pop(), pushHistory: false);
        }

        private void ScrollDisasm(int deltaLines)
        {
            if (!_session.Process.IsAttached || _currentDisasmTop < 0x10000UL) return;

            if (deltaLines < 0)
            {
                _currentDisasmTop = _patcher.StepAddressBack(_currentDisasmTop, Math.Abs(deltaLines));
            }
            else if (_lines.Count > 0)
            {
                int idx = Math.Min(deltaLines, _lines.Count - 1);
                _currentDisasmTop = _lines[idx].Address;
            }

            RefreshDisasm();
        }

        private void RefreshDisasm()
        {
            if (_currentDisasmTop < 0x10000UL) return;

            ulong? selAddr = GetSelectedLine()?.Address;
            _lines = _patcher.DisassembleAt(_currentDisasmTop, 36);

            _gridDisasm.SuspendLayout();
            _gridDisasm.Rows.Clear();

            for (int i = 0; i < _lines.Count; i++)
            {
                DisasmLine l = _lines[i];
                int r = _gridDisasm.Rows.Add($"0x{l.Address:X}", l.BytesHex, l.InstructionText, l.Comment);
                DataGridViewRow row = _gridDisasm.Rows[r];
                row.Tag = l;

                if (l.IsPatched)
                    row.DefaultCellStyle.ForeColor = BTPalette.Amber;
                else if (l.IsBranchOrCall)
                    row.Cells[2].Style.ForeColor = BTPalette.ScarletRed;

                if (selAddr.HasValue && l.Address == selAddr.Value)
                    row.Selected = true;
            }

            _gridDisasm.ResumeLayout();
            if (_gridDisasm.Rows.Count > 0 && _gridDisasm.SelectedRows.Count == 0)
                _gridDisasm.Rows[0].Selected = true;
        }

        private DisasmLine? GetSelectedLine() =>
            _gridDisasm.SelectedRows.Count > 0 ? _gridDisasm.SelectedRows[0].Tag as DisasmLine : null;

        private void FollowSelectedBranch()
        {
            if (GetSelectedLine() is not DisasmLine line || line.BranchOrRipTarget < 0x10000UL)
                return;

            if (line.IsBranchOrCall)
                InspectAddress(line.BranchOrRipTarget, pushHistory: true);
            else
                _hexViewer.GoToAddress(line.BranchOrRipTarget);
        }

        private void SyncHexToSelection()
        {
            if (GetSelectedLine() is not DisasmLine line) return;
            ulong target = !line.IsBranchOrCall && line.BranchOrRipTarget >= 0x10000UL
                ? line.BranchOrRipTarget
                : line.Address;
            _hexViewer.GoToAddress(target);
        }

        private void PatchSelectedInstruction()
        {
            if (GetSelectedLine() is not DisasmLine line) return;
            bool ok = _patcher.AssembleAndPatch(line.Address, line.Bytes.Length, _txtInlinePatch.Text, autoPadNops: true, out string msg);
            RefreshDisasm();
            _hexViewer.RefreshLive(isInitialLoad: false);
            Report(msg, ok ? 100 : 0);
        }

        private void NopSelectedInstruction()
        {
            if (GetSelectedLine() is not DisasmLine line) return;
            bool ok = _patcher.NopInstruction(line.Address, line.Bytes.Length, out string msg);
            RefreshDisasm();
            _hexViewer.RefreshLive(isInitialLoad: false);
            Report(msg, ok ? 100 : 0);
        }

        private void RevertSelectedInstruction()
        {
            if (GetSelectedLine() is not DisasmLine line) return;
            bool ok = _patcher.RevertPatchAt(line.Address, out string msg);
            RefreshDisasm();
            _hexViewer.RefreshLive(isInitialLoad: false);
            Report(msg, ok ? 100 : 0);
        }

        private void Report(string msg, int pct) => StatusReported?.Invoke(msg, pct);

        private static TextBox MakeInput(int x, int y, int w, string placeholder) => new()
        {
            Location = new Point(x, y),
            Size = new Size(w, 26),
            BackColor = BTPalette.InputBg,
            ForeColor = BTPalette.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9F),
            PlaceholderText = placeholder
        };

        private static Button MakeBtn(string text, int x, int y, int w, Color back)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = back,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = BTPalette.LineStrong;
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _liveTimer.Stop();
                _liveTimer.Dispose();
                _patcher.RevertAllPatches();
            }
            base.Dispose(disposing);
        }
    }

    public class BTHexViewerControl : Control
    {
        private const int BytesPerRow = 16;
        private const int HeaderHeight = 24;
        private const int RowHeight = 20;
        private const int InspectorHeight = 26;
        private readonly Font _monoFont = new("Consolas", 9F, FontStyle.Regular);
        private readonly Font _monoBold = new("Consolas", 8.5F, FontStyle.Bold);
        private readonly Stack<(ulong Address, byte OldValue)> _undoStack = new();
        private MemoryProcess? _process;
        private ulong _baseAddress;
        private int _cursorOffset;
        private int _pendingHighNibble = -1;
        private byte[] _currentBytes = Array.Empty<byte>();
        private byte[] _previousBytes = Array.Empty<byte>();
        private bool[] _readableMask = Array.Empty<bool>();
        private long[] _changeTicks = Array.Empty<long>();
        private int _visibleRows = 16;
        private int _addrColX = 10;
        private int _hexColX = 158;
        private int _asciiColX = 576;
        private int _hexBytePitch = 25;
        private int _asciiCharPitch = 9;

        public ulong BaseAddress => _baseAddress;
        public ulong CursorAddress => _baseAddress >= 0x10000UL ? _baseAddress + (ulong)_cursorOffset : 0UL;

        public event Action<string>? StatusMessage;
        public event Action<ulong>? CursorAddressChanged;

        public BTHexViewerControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);

            BackColor = BTPalette.InputBg;
            ForeColor = BTPalette.Text;
            TabStop = true;
        }

        public void BindProcess(MemoryProcess process)
        {
            _process = process;
        }

        public void GoToAddress(ulong address)
        {
            if (address < 0x10000UL) return;

            ulong aligned = address & ~0xFUL;
            _cursorOffset = (int)(address - aligned);
            _baseAddress = aligned;
            _pendingHighNibble = -1;
            if (_changeTicks.Length > 0) Array.Clear(_changeTicks);
            RefreshLive(isInitialLoad: true);
            CursorAddressChanged?.Invoke(CursorAddress);
        }

        public void RefreshLive(bool isInitialLoad = false)
        {
            RecalcVisibleRows();
            int byteCount = _visibleRows * BytesPerRow;

            if (_currentBytes.Length != byteCount ||
                _previousBytes.Length != byteCount ||
                _readableMask.Length != byteCount ||
                _changeTicks.Length != byteCount)
            {
                _currentBytes = new byte[byteCount];
                _previousBytes = new byte[byteCount];
                _readableMask = new bool[byteCount];
                _changeTicks = new long[byteCount];
                isInitialLoad = true;
            }
            else if (isInitialLoad)
            {
                Array.Clear(_changeTicks);
            }

            if (_process is null || !_process.IsAttached || _baseAddress < 0x10000UL)
            {
                Array.Clear(_readableMask);
                Invalidate();
                return;
            }

            byte[] fresh = new byte[byteCount];
            bool[] freshMask = new bool[byteCount];

            if (_process.ReadBytes(_baseAddress, fresh, byteCount, out int fullRead) && fullRead == byteCount)
            {
                Array.Fill(freshMask, true);
            }
            else
            {
                byte[] rowBuf = new byte[BytesPerRow];
                for (int r = 0; r < _visibleRows; r++)
                {
                    ulong rowAddr = _baseAddress + (ulong)(r * BytesPerRow);
                    if (_process.ReadBytes(rowAddr, rowBuf, BytesPerRow, out int rRead) && rRead > 0)
                    {
                        int safeRead = Math.Min(rRead, BytesPerRow);
                        Buffer.BlockCopy(rowBuf, 0, fresh, r * BytesPerRow, safeRead);
                        for (int b = 0; b < safeRead; b++) freshMask[r * BytesPerRow + b] = true;
                    }
                }
            }

            long now = Environment.TickCount64;
            for (int i = 0; i < byteCount; i++)
            {
                if (!isInitialLoad && freshMask[i] && _readableMask[i] && fresh[i] != _currentBytes[i])
                    _changeTicks[i] = now;
            }

            _previousBytes = _currentBytes;
            _currentBytes = fresh;
            _readableMask = freshMask;
            Invalidate();
        }

        private void RecalcVisibleRows()
        {
            int usableH = Math.Max(RowHeight, Height - HeaderHeight - InspectorHeight);
            _visibleRows = Math.Clamp(usableH / RowHeight, 4, 64);
            if (_cursorOffset >= _visibleRows * BytesPerRow)
                _cursorOffset = (_visibleRows * BytesPerRow) - 1;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RefreshLive(isInitialLoad: true);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_baseAddress < 0x10000UL) return;

            int deltaRows = e.Delta > 0 ? -3 : 3;
            ScrollRows(deltaRows);
        }

        private void ScrollRows(int deltaRows)
        {
            long next = unchecked((long)_baseAddress + (deltaRows * BytesPerRow));
            if (next < 0x10000L) next = 0x10000L;
            _baseAddress = (ulong)next;
            _pendingHighNibble = -1;
            RefreshLive(isInitialLoad: true);
            CursorAddressChanged?.Invoke(CursorAddress);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (_baseAddress < 0x10000UL) return;

            int row = (e.Y - HeaderHeight) / RowHeight;
            if (row < 0 || row >= _visibleRows) return;

            int col = -1;
            if (e.X >= _hexColX && e.X < _asciiColX - 8)
            {
                int relX = e.X - _hexColX;
                if (relX >= (8 * _hexBytePitch) + 10) relX -= 10;
                col = Math.Clamp(relX / _hexBytePitch, 0, 15);
            }
            else if (e.X >= _asciiColX)
            {
                col = Math.Clamp((e.X - _asciiColX) / _asciiCharPitch, 0, 15);
            }

            if (col >= 0)
            {
                _cursorOffset = (row * BytesPerRow) + col;
                _pendingHighNibble = -1;
                Invalidate();
                CursorAddressChanged?.Invoke(CursorAddress);
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down
                or Keys.PageUp or Keys.PageDown || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_baseAddress < 0x10000UL) return;

            if (e.Control && e.KeyCode == Keys.Z)
            {
                UndoLastByteEdit();
                e.Handled = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.C)
            {
                CopySelectedLineOrAddress();
                e.Handled = true;
                return;
            }

            if (e.KeyCode == Keys.Escape)
            {
                _pendingHighNibble = -1;
                Invalidate();
                return;
            }

            int maxOff = (_visibleRows * BytesPerRow) - 1;
            switch (e.KeyCode)
            {
                case Keys.Left:
                    if (_cursorOffset > 0) _cursorOffset--;
                    else ScrollRows(-1);
                    break;
                case Keys.Right:
                    if (_cursorOffset < maxOff) _cursorOffset++;
                    else ScrollRows(1);
                    break;
                case Keys.Up:
                    if (_cursorOffset >= BytesPerRow) _cursorOffset -= BytesPerRow;
                    else ScrollRows(-1);
                    break;
                case Keys.Down:
                    if (_cursorOffset + BytesPerRow <= maxOff) _cursorOffset += BytesPerRow;
                    else ScrollRows(1);
                    break;
                case Keys.PageUp:
                    ScrollRows(-Math.Max(1, _visibleRows - 1));
                    return;
                case Keys.PageDown:
                    ScrollRows(Math.Max(1, _visibleRows - 1));
                    return;
                default:
                    return;
            }

            _pendingHighNibble = -1;
            Invalidate();
            CursorAddressChanged?.Invoke(CursorAddress);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (_process is null || !_process.IsAttached || _baseAddress < 0x10000UL) return;

            int nibble = HexCharToVal(e.KeyChar);
            if (nibble < 0) return;
            e.Handled = true;

            if (_pendingHighNibble < 0)
            {
                _pendingHighNibble = nibble;
                Invalidate();
                return;
            }

            byte newVal = (byte)((_pendingHighNibble << 4) | nibble);
            _pendingHighNibble = -1;

            ulong targetAddr = CursorAddress;
            if (_process.IsExecutableAddress(targetAddr))
            {
                StatusMessage?.Invoke("Executable page - use the disassembler inline patcher to avoid half-written instructions.");
                return;
            }
            byte oldVal = _cursorOffset < _currentBytes.Length ? _currentBytes[_cursorOffset] : (byte)0;

            if (_process.WriteProtectedBytes(targetAddr, new[] { newVal }))
            {
                _undoStack.Push((targetAddr, oldVal));
                if (_cursorOffset < _currentBytes.Length)
                {
                    _currentBytes[_cursorOffset] = newVal;
                    _changeTicks[_cursorOffset] = Environment.TickCount64;
                }
                StatusMessage?.Invoke($"WROTE 0x{newVal:X2} AT 0x{targetAddr:X} (CTRL+Z TO UNDO)");

                if (_cursorOffset + 1 < _visibleRows * BytesPerRow) _cursorOffset++;
                else ScrollRows(1);

                Invalidate();
                CursorAddressChanged?.Invoke(CursorAddress);
            }
            else
            {
                StatusMessage?.Invoke($"WRITE FAILED AT 0x{targetAddr:X}");
            }
        }

        private void UndoLastByteEdit()
        {
            if (_process is null || !_process.IsAttached || _undoStack.Count == 0) return;

            var (addr, oldVal) = _undoStack.Pop();
            if (_process.WriteProtectedBytes(addr, new[] { oldVal }))
            {
                RefreshLive(isInitialLoad: false);
                StatusMessage?.Invoke($"UNDID BYTE AT 0x{addr:X} -> 0x{oldVal:X2}");
            }
        }

        private void CopySelectedLineOrAddress()
        {
            ulong addr = CursorAddress;
            if (addr < 0x10000UL) return;
            Clipboard.SetText($"0x{addr:X}");
            StatusMessage?.Invoke($"COPIED 0x{addr:X} TO CLIPBOARD");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BTPalette.InputBg);

            using (var hdrBrush = new SolidBrush(BTPalette.SurfaceTop))
                g.FillRectangle(hdrBrush, 0, 0, Width, HeaderHeight);

            TextRenderer.DrawText(g, "ADDRESS", _monoBold, new Point(_addrColX, 5), BTPalette.TextSub);
            for (int c = 0; c < BytesPerRow; c++)
            {
                int x = _hexColX + (c * _hexBytePitch) + (c >= 8 ? 10 : 0);
                TextRenderer.DrawText(g, c.ToString("X2"), _monoBold, new Point(x, 5), BTPalette.TextSub);
            }
            TextRenderer.DrawText(g, "ASCII", _monoBold, new Point(_asciiColX, 5), BTPalette.TextSub);

            if (_baseAddress < 0x10000UL)
            {
                TextRenderer.DrawText(
                    g,
                    "Enter an address above or select an instruction to inspect live memory.",
                    _monoFont,
                    new Point(14, HeaderHeight + 16),
                    Color.FromArgb(106, 108, 120));
            }
            else
            {
                long now = Environment.TickCount64;
                using var altBrush = new SolidBrush(BTPalette.RowAlt);
                using var selBrush = new SolidBrush(BTPalette.ScarletRedTint);
                using var penSep = new Pen(BTPalette.Line, 1f);

                for (int r = 0; r < _visibleRows; r++)
                {
                    int y = HeaderHeight + (r * RowHeight);
                    if ((r & 1) == 1) g.FillRectangle(altBrush, 0, y, Width, RowHeight);

                    ulong rowAddr = _baseAddress + (ulong)(r * BytesPerRow);
                    TextRenderer.DrawText(g, $"0x{rowAddr:X12}", _monoFont, new Point(_addrColX, y + 2), Color.FromArgb(136, 140, 156));

                    for (int c = 0; c < BytesPerRow; c++)
                    {
                        int idx = (r * BytesPerRow) + c;
                        if (idx >= _currentBytes.Length) break;

                        int hx = _hexColX + (c * _hexBytePitch) + (c >= 8 ? 10 : 0);
                        int ax = _asciiColX + (c * _asciiCharPitch);
                        bool isCursor = idx == _cursorOffset;

                        if (isCursor)
                        {
                            g.FillRectangle(selBrush, hx - 2, y + 1, _hexBytePitch - 2, RowHeight - 2);
                            g.FillRectangle(selBrush, ax - 1, y + 1, _asciiCharPitch + 1, RowHeight - 2);
                        }

                        if (!_readableMask[idx])
                        {
                            TextRenderer.DrawText(g, "??", _monoFont, new Point(hx, y + 2), Color.FromArgb(80, 82, 94));
                            TextRenderer.DrawText(g, ".", _monoFont, new Point(ax, y + 2), Color.FromArgb(80, 82, 94));
                            continue;
                        }

                        byte b = _currentBytes[idx];
                        bool recentlyChanged = _changeTicks[idx] != 0 && (now - _changeTicks[idx]) < 1200;

                        Color byteColor = isCursor
                            ? Color.White
                            : (recentlyChanged
                                ? BTPalette.Amber
                                : (b == 0 ? Color.FromArgb(92, 95, 110) : BTPalette.Text));

                        string hexTxt = isCursor && _pendingHighNibble >= 0
                            ? $"{_pendingHighNibble:X}_"
                            : b.ToString("X2");

                        TextRenderer.DrawText(g, hexTxt, _monoFont, new Point(hx, y + 2), byteColor);

                        char ch = b >= 0x20 && b <= 0x7E ? (char)b : '.';
                        Color asciiColor = isCursor
                            ? Color.White
                            : (b >= 0x20 && b <= 0x7E ? Color.FromArgb(180, 224, 188) : Color.FromArgb(72, 74, 86));
                        TextRenderer.DrawText(g, ch.ToString(), _monoFont, new Point(ax, y + 2), asciiColor);
                    }
                }

                g.DrawLine(penSep, _hexColX - 8, HeaderHeight, _hexColX - 8, Height - InspectorHeight);
                g.DrawLine(penSep, _asciiColX - 8, HeaderHeight, _asciiColX - 8, Height - InspectorHeight);
            }

            int barY = Height - InspectorHeight;
            using (var barBrush = new SolidBrush(BTPalette.SurfaceTop))
                g.FillRectangle(barBrush, 0, barY, Width, InspectorHeight);

            TextRenderer.DrawText(g, BuildDataInspectorLine(), _monoBold, new Point(10, barY + 5), Color.FromArgb(215, 218, 230));
        }

        private string BuildDataInspectorLine()
        {
            if (_baseAddress < 0x10000UL || _cursorOffset >= _currentBytes.Length || !_readableMask[_cursorOffset])
                return "DATA INSPECTOR  |  CLICK ANY BYTE TO INSPECT & TYPE HEX (CTRL+Z UNDO)";

            int rem = _currentBytes.Length - _cursorOffset;
            ReadOnlySpan<byte> span = _currentBytes.AsSpan(_cursorOffset, Math.Min(8, rem));
            var sb = new StringBuilder(160);
            sb.Append($"0x{CursorAddress:X}  |  U8: {span[0]}");

            if (rem >= 2 && _readableMask[_cursorOffset + 1])
                sb.Append($"  |  I16: {BinaryPrimitives.ReadInt16LittleEndian(span)}");

            if (rem >= 4 && _readableMask[_cursorOffset + 3])
            {
                int i32 = BinaryPrimitives.ReadInt32LittleEndian(span);
                float f32 = BinaryPrimitives.ReadSingleLittleEndian(span);
                string fStr = float.IsFinite(f32) ? f32.ToString("0.###", CultureInfo.InvariantCulture) : "NaN";
                sb.Append($"  |  I32: {i32}  |  F32: {fStr}");
            }

            if (rem >= 8 && _readableMask[_cursorOffset + 7])
            {
                ulong ptr = BinaryPrimitives.ReadUInt64LittleEndian(span);
                double f64 = BinaryPrimitives.ReadDoubleLittleEndian(span);
                string dStr = double.IsFinite(f64) ? f64.ToString("0.###", CultureInfo.InvariantCulture) : "NaN";
                sb.Append($"  |  F64: {dStr}  |  PTR: 0x{ptr:X}");
            }

            return sb.ToString();
        }

        private static int HexCharToVal(char c) => c switch
        {
            >= '0' and <= '9' => c - '0',
            >= 'a' and <= 'f' => c - 'a' + 10,
            >= 'A' and <= 'F' => c - 'A' + 10,
            _ => -1
        };

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _monoFont.Dispose();
                _monoBold.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
