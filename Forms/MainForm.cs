#nullable enable

using ByteTools_Modding_Engine.Core;
using ByteTools_Modding_Engine.Engine;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;
using ByteTools_Modding_Engine.UI;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ByteTools_Modding_Engine
{
    public partial class MainForm : Form
    {
        [DllImport("user32.dll")]
        private static extern nint GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);
        private sealed class UeObjectComboItem
        {
            public UnrealObjectHit Hit { get; }
            public UeObjectComboItem(UnrealObjectHit hit) => Hit = hit;
            public override string ToString()
            {
                return Hit.DisplayText;
            }
        }

        public static Form? Instance;

        private readonly ByteToolsSession _session = new();
        private bool _uiReady;
        private List<PointerChain> _lastPointerResults = new();
        private List<ulong> _lastAobResults = new();
        private List<ReflectedFieldHit> _lastSymbolResults = new();
        private List<CodeInspectorHit> _lastCodeHits = new();
        private List<GameCheatProfile> _savedProfiles = new();

        private string _lastUePropQuery = string.Empty;
        private int _lastUePropMatchIdx = -1;
        private bool _showingSymbolsInHitGrid;
        private bool _syncingGroupFilter;
        private CancellationTokenSource? _opCts;
        private CancellationTokenSource _sessionCts = new();
        private bool _opRunning;
        private bool _overlayMode;
        private OverlayOpacityBar? _overlayBar;
        private Form? _memoryViewerForm;
        private BTMemoryViewerPanel? _memoryViewerPanel;

        public MainForm()
        {
            InitializeComponent();
            Instance = this;
            frameRoot.AppTitle = Updates.CurrentVersion is not null ? $"ByteTools | Modding Engine v{Updates.CurrentVersion.Major}.{Updates.CurrentVersion.Minor}" : "ByteTools | Modding Engine";
            AppSettings.Load();
            BTPalette.ApplyDarkScrollbars(this, recursive: true);
            ConfigureGrids();
            InitializeDropdownDefaults();
            LoadSettingsIntoUi();

            _session.Watchdog.EntriesUpdated += OnWatchdogEntriesUpdated;
            _session.Watchdog.TargetProcessExited += OnTargetProcessExited;
            _session.HotkeyTriggered += OnSessionHotkeyTriggered;
            _session.Hotkeys.GlobalActionHotkeyPressed += OnGlobalActionHotkeyPressed;
            SyncGlobalActionHotkeys();
            _session.StartBackgroundServices();

            tmrLiveHitRefresh.Start();
            tmrDissectRefresh.Start();

            ApplyProModeVisibility(AppSettings.Current.ProModeEnabled);
            SwitchDissectorMode(showUeTree: false);
            btnSetTabGeneral.Selected = true;
            navEasy.Selected = true;

            RefreshProcessList();
            RefreshProfilesGrid();
            UpdateUndoButtons();
            UpdatePatchCounterButton();
            UpdateCodeEngineStatusLabels();
            UpdateUeReflectionStatusBadge();
            UpdateTransformInputsState();

            _uiReady = true;
        }

        private void ConfigureGrids()
        {
            gridHits.ApplyTheme();
            gridWatch.ApplyTheme();
            gridDissect.ApplyTheme();
            gridCodeHits.ApplyTheme();
            gridPointers.ApplyTheme();
            gridAob.ApplyTheme();
            gridDumpModules.ApplyTheme();
            gridProfiles.ApplyTheme();
        }

        private void InitializeDropdownDefaults()
        {
            if (cmbCompareMode.Items.Count > 0) cmbCompareMode.SelectedIndex = 0;

            cmbValueType.Items.Clear();
            cmbValueType.Items.AddRange(new object[]
            {
                ScanValueType.Int32,
                ScanValueType.Float,
                ScanValueType.Double,
                ScanValueType.Int16,
                ScanValueType.Int64,
                ScanValueType.Byte,
                ScanValueType.ScaledInt32x100,
                ScanValueType.ScaledInt32x1000
            });
            cmbValueType.SelectedIndex = 0;

            if (cmbTransformMode.Items.Count > 0) cmbTransformMode.SelectedIndex = 0;
            if (cmbHotkeyAction.Items.Count > 0) cmbHotkeyAction.SelectedIndex = 0;
            if (cmbWatchGroupFilter.Items.Count > 0) cmbWatchGroupFilter.SelectedIndex = 0;
            if (cmbDissectSize.Items.Count > 1) cmbDissectSize.SelectedIndex = 1;
            if (cmbCodeWatchMode.Items.Count > 0) cmbCodeWatchMode.SelectedIndex = 0;
            if (cmbAnchorReg.Items.Count > 0) cmbAnchorReg.SelectedIndex = 0;
            if (cmbUnitySearchScope.Items.Count > 0) cmbUnitySearchScope.SelectedIndex = 0;
        }

        private async void MainForm_Load(object? sender, EventArgs e)
        {
            if (AppSettings.Current.CheckForUpdates)
            {
                await Updates.CheckForUpdates();
            }
        }

        private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            tmrLiveHitRefresh.Stop();
            tmrDissectRefresh.Stop();
            CancelActiveOperation();
            try { _sessionCts.Cancel(); } catch { }
            _session.Hotkeys.GlobalActionHotkeyPressed -= OnGlobalActionHotkeyPressed;
            if (_overlayBar is not null && !_overlayBar.IsDisposed)
            {
                _overlayBar.Close();
                _overlayBar.Dispose();
                _overlayBar = null;
            }
            if (_memoryViewerForm is not null && !_memoryViewerForm.IsDisposed)
            {
                _memoryViewerForm.Close();
                _memoryViewerForm.Dispose();
                _memoryViewerForm = null;
                _memoryViewerPanel = null;
            }
            _session.Dispose();
            try { _sessionCts.Dispose(); } catch { }
        }

        private void MainForm_LocationChanged(object? sender, EventArgs e)
        {
            RepositionOverlayBar();
        }

        private void MainForm_SizeChanged(object? sender, EventArgs e)
        {
            RepositionOverlayBar();
        }

        private void tmrLiveHitRefresh_Tick(object? sender, EventArgs e)
        {
            RefreshVisibleHitValues();
        }

        private void tmrDissectRefresh_Tick(object? sender, EventArgs e)
        {
            OnDissectLiveTick();
            CheckOverlayForeground();
        }

        private void pnlRail_Paint(object? sender, PaintEventArgs e)
        {
            if (pnlRail.Width <= 2 || pnlRail.Height <= 2) return;
            using var grad = new LinearGradientBrush(
                pnlRail.ClientRectangle,
                BTPalette.Rail,
                BTPalette.RailBottom,
                LinearGradientMode.Vertical);
            e.Graphics.FillRectangle(grad, pnlRail.ClientRectangle);
            using var sep = new Pen(BTPalette.Line, 1f);
            e.Graphics.DrawLine(sep, pnlRail.Width - 1, 0, pnlRail.Width - 1, pnlRail.Height);
        }

        private void tglProMode_CheckedChanged(object? sender, EventArgs e)
        {
            if (!_uiReady) return;
            ApplyProModeVisibility(tglProMode.Checked);
            AppSettings.Current.ProModeEnabled = tglProMode.Checked;
            AppSettings.Save();
        }

        private void btnRefreshProcs_Click(object? sender, EventArgs e)
        {
            RefreshProcessList();
        }

        private async void btnAttach_Click(object? sender, EventArgs e)
        {
            await ToggleAttachAsync();
        }

        private void btnQuickSave_Click(object? sender, EventArgs e)
        {
            SaveActiveProfile(showStatus: true);
        }

        private void btnCancelOp_Click(object? sender, EventArgs e)
        {
            CancelActiveOperation();
        }

        private void Grid_CellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (sender is not BTDataGrid grid) return;
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count)
                return;

            if (!grid.Rows[e.RowIndex].Selected)
            {
                grid.ClearSelection();
                grid.Rows[e.RowIndex].Selected = true;
                int col = Math.Clamp(e.ColumnIndex, 0, Math.Max(0, grid.ColumnCount - 1));
                grid.CurrentCell = grid.Rows[e.RowIndex].Cells[col];
            }
        }

        private void ctxGridHits_Opening(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            int count = gridHits.SelectedRows.Count;
            bool hasSel = count > 0;
            mHitAdd.Enabled = hasSel;
            mHitAddEdit.Enabled = hasSel;
            mHitNudge.Enabled = hasSel;
            mHitTrace.Enabled = hasSel;
            mHitDissect.Enabled = hasSel;
            mHitBrowseMem.Enabled = hasSel;
            mHitCopy.Enabled = hasSel;
            mHitSelectAll.Enabled = gridHits.Rows.Count > 0;
            bool isUnityAttached = _session.UnityReflection.IsReady || _session.CurrentEngine.EngineType is GameEngineType.UnityMono or GameEngineType.UnityIL2CPP;
            bool isUeAttached = _session.Reflection.IsReady || _session.CurrentEngine.EngineType is GameEngineType.UnrealEngine4 or GameEngineType.UnrealEngine5;
            mHitFindUnityObj.Enabled = hasSel && (isUnityAttached || isUeAttached);
            mHitFindUnityObj.Text = isUeAttached ? "Find Owning UObject (UE Tree)" : (isUnityAttached ? "Find Owning Unity Object" : "Find Owning Object (UE / Unity)");
            mHitAdd.Text = count > 1 ? $"Add {count} Selected to Cheat Table" : "Add to Cheat Table (+ Auto Ptr)";
            mHitAddEdit.Text = count > 1 ? $"Add {count} && Change Value..." : "Add && Change Value...";
        }

        private void mHitAdd_Click(object? sender, EventArgs e)
        {
            AddSelectedHitToWatch();
        }

        private void mHitAddEdit_Click(object? sender, EventArgs e)
        {
            AddSelectedHitToWatch(jumpToChangeValue: true);
        }

        private async void mHitNudge_Click(object? sender, EventArgs e)
        {
            await TestSelectedNudgeAsync();
        }

        private async void mHitTrace_Click(object? sender, EventArgs e)
        {
            await TraceSelectedHitWriterAsync();
        }

        private void mHitDissect_Click(object? sender, EventArgs e)
        {
            OpenSelectedHitInDissector();
        }

        private void mHitBrowseMem_Click(object? sender, EventArgs e)
        {
            if (!EnsureAttached() || gridHits.SelectedRows.Count == 0) return;

            ulong addr = 0;
            if (gridHits.SelectedRows[0].Tag is ScanHit hit) addr = hit.Address;
            else if (gridHits.SelectedRows[0].Tag is ReflectedFieldHit sym) addr = sym.Address;

            if (addr >= 0x10000UL)
                OpenInLiveMemoryViewer(addr);
        }

        private async void mHitFindUnityObj_Click(object? sender, EventArgs e)
        {
            if (!EnsureAttached() || gridHits.SelectedRows.Count == 0) return;

            ulong addr = 0;
            if (gridHits.SelectedRows[0].Tag is ScanHit hit) addr = hit.Address;
            else if (gridHits.SelectedRows[0].Tag is ReflectedFieldHit sym) addr = sym.Address;

            if (addr < 0x10000UL) return;

            bool isUe = _session.Reflection.IsReady ||
                _session.CurrentEngine.EngineType is GameEngineType.UnrealEngine4 or GameEngineType.UnrealEngine5;

            if (isUe) await OpenUeObjectFromAddressAsync(addr);
            else await OpenUnityObjectFromAddressAsync(addr);
        }

        private void mHitCopy_Click(object? sender, EventArgs e)
        {
            CopySelectedGridColumn(gridHits, 0);
        }

        private void mHitSelectAll_Click(object? sender, EventArgs e)
        {
            gridHits.SelectAll();
        }

        private void mHitPurge_Click(object? sender, EventArgs e)
        {
            PurgeDisplayMirrors();
        }

        private void ctxGridWatch_Opening(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            int count = gridWatch.SelectedRows.Count;
            bool hasSel = count > 0;
            mWatchChange.Enabled = hasSel;
            mWatchRename.Enabled = hasSel;
            mWatchFreeze.Enabled = hasSel;
            mWatchPersist.Enabled = hasSel;
            mWatchTrace.Enabled = hasSel;
            mWatchDissect.Enabled = hasSel;
            mWatchBrowseMem.Enabled = hasSel;
            mWatchCopy.Enabled = hasSel;
            mWatchSelectAll.Enabled = gridWatch.Rows.Count > 0;
            mWatchDelete.Enabled = hasSel;
            bool isUnityAttached = _session.UnityReflection.IsReady || _session.CurrentEngine.EngineType is GameEngineType.UnityMono or GameEngineType.UnityIL2CPP;
            bool isUeAttached = _session.Reflection.IsReady || _session.CurrentEngine.EngineType is GameEngineType.UnrealEngine4 or GameEngineType.UnrealEngine5;
            mWatchFindUnityObj.Enabled = hasSel && (isUnityAttached || isUeAttached);
            mWatchFindUnityObj.Text = isUeAttached ? "Find Owning UObject (UE Tree)" : (isUnityAttached ? "Find Owning Unity Object" : "Find Owning Object (UE / Unity)");
            mWatchChange.Text = count > 1 ? $"Change / Set Value ({count} selected)..." : "Change / Set Value...";
            mWatchDelete.Text = count > 1 ? $"Delete {count} Selected Stats" : "Delete Selected";
        }

        private void mWatchBrowseMem_Click(object? sender, EventArgs e)
        {
            if (!EnsureAttached()) return;
            WatchEntry? entry = GetSelectedWatchEntry();
            if (entry is null || entry.CurrentAddress < 0x10000UL)
            {
                SetStatus("SELECT A LIVE STAT WITH A VALID ADDRESS FIRST", 0);
                return;
            }

            OpenInLiveMemoryViewer(entry.CurrentAddress);
        }

        private async void mWatchFindUnityObj_Click(object? sender, EventArgs e)
        {
            if (!EnsureAttached()) return;
            WatchEntry? entry = GetSelectedWatchEntry();
            if (entry is null || entry.CurrentAddress < 0x10000UL)
            {
                SetStatus("SELECT A LIVE STAT WITH A VALID ADDRESS FIRST", 0);
                return;
            }

            bool isUe = _session.Reflection.IsReady ||
                _session.CurrentEngine.EngineType is GameEngineType.UnrealEngine4 or GameEngineType.UnrealEngine5;

            if (isUe) await OpenUeObjectFromAddressAsync(entry.CurrentAddress);
            else await OpenUnityObjectFromAddressAsync(entry.CurrentAddress);
        }

        private void mWatchChange_Click(object? sender, EventArgs e)
        {
            FocusWatchEditor(focusLabel: false);
        }

        private void mWatchRename_Click(object? sender, EventArgs e)
        {
            FocusWatchEditor(focusLabel: true);
        }

        private void mWatchFreeze_Click(object? sender, EventArgs e)
        {
            ToggleSelectedWatchFreezeOrScript();
        }

        private async void mWatchPersist_Click(object? sender, EventArgs e)
        {
            await AutoPersistSelectedWatchAsync();
        }

        private async void mWatchTrace_Click(object? sender, EventArgs e)
        {
            await TraceSelectedWatchWriterAsync();
        }

        private void mWatchDissect_Click(object? sender, EventArgs e)
        {
            OpenSelectedWatchInDissector();
        }

        private void mWatchCopy_Click(object? sender, EventArgs e)
        {
            CopySelectedGridColumn(gridWatch, 6);
        }

        private void mWatchSelectAll_Click(object? sender, EventArgs e)
        {
            gridWatch.SelectAll();
        }

        private void mWatchDelete_Click(object? sender, EventArgs e)
        {
            RemoveSelectedWatchEntry();
        }

        private void FocusWatchEditor(bool focusLabel)
        {
            if (gridWatch.SelectedRows.Count == 0) return;

            SyncWatchEditorFromSelection();
            BTTextBox target = focusLabel ? txtWatchLabel : txtWatchValue;
            target.Inner.Focus();
            target.Inner.SelectAll();
        }

        private void CopySelectedGridColumn(BTDataGrid grid, int columnIndex)
        {
            if (grid.SelectedRows.Count == 0) return;

            var lines = grid.SelectedRows
                .Cast<DataGridViewRow>()
                .OrderBy(r => r.Index)
                .Select(r => r.Cells[columnIndex].Value?.ToString() ?? string.Empty)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();

            if (lines.Count == 0) return;

            Clipboard.SetText(string.Join(Environment.NewLine, lines));
            SetStatus(lines.Count == 1 ? $"COPIED {lines[0]}" : $"COPIED {lines.Count} ADDRESSES TO CLIPBOARD", 100);
        }

        private void presetBar_PresetSelected(object? sender, GuidedScanPreset preset)
        {
            ApplyGuidedPreset(preset);
        }

        private void tglSmartMode_CheckedChanged(object? sender, EventArgs e)
        {
            if (!_uiReady) return;
            cmbValueType.Enabled = !tglSmartMode.Checked;
            pnlEasyControls.HeaderMeta = tglSmartMode.Checked
                ? "MULTI-TYPE + SCALED + FORMULA + CAUSAL MIRROR FILTER"
                : $"MANUAL TYPE MODE ({cmbValueType.SelectedItem})";
        }

        private void cmbCompareMode_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (!_uiReady) return;
            ScanCompareMode mode = GetSelectedCompareMode();
            txtScanValueMax.Enabled = mode == ScanCompareMode.Between;
        }

        private void cmbTransformMode_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (!_uiReady) return;
            UpdateTransformInputsState();
        }

        private void txtScanValue_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                if (_session.Scanner.HasResults) btnNextScan.PerformClick();
                else btnFirstScan.PerformClick();
            }
        }

        private async void btnFirstScan_Click(object? sender, EventArgs e)
        {
            await RunFirstScanAsync();
        }

        private async void btnNextScan_Click(object? sender, EventArgs e)
        {
            await RunNextScanAsync();
        }

        private async void btnVerifyTop_Click(object? sender, EventArgs e)
        {
            await RunSmartVerifyAsync();
        }

        private void btnStartBisect_Click(object? sender, EventArgs e)
        {
            StartSmartBisect();
        }

        private async void btnSymbolFind_Click(object? sender, EventArgs e)
        {
            await RunSymbolFindAsync();
        }

        private void btnResetScan_Click(object? sender, EventArgs e)
        {
            ResetScannerUi();
        }

        private void btnBisectYes_Click(object? sender, EventArgs e)
        {
            StepSmartBisect(changedInGame: true);
        }

        private void btnBisectNo_Click(object? sender, EventArgs e)
        {
            StepSmartBisect(changedInGame: false);
        }

        private void btnBisectUndo_Click(object? sender, EventArgs e)
        {
            UndoSmartBisectStep();
        }

        private void btnBisectCancel_Click(object? sender, EventArgs e)
        {
            CancelSmartBisect();
        }

        private void btnAddSelected_Click(object? sender, EventArgs e)
        {
            AddSelectedHitToWatch();
        }

        private async void btnTestNudge_Click(object? sender, EventArgs e)
        {
            await TestSelectedNudgeAsync();
        }

        private async void btnTraceHitWriter_Click(object? sender, EventArgs e)
        {
            await TraceSelectedHitWriterAsync();
        }

        private void btnDissectHit_Click(object? sender, EventArgs e)
        {
            OpenSelectedHitInDissector();
        }

        private void btnPurgeMirrors_Click(object? sender, EventArgs e)
        {
            PurgeDisplayMirrors();
        }

        private void gridHits_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            AddSelectedHitToWatch();
        }

        private void HotkeyBox_CaptureStateChanged(object? sender, bool capturing)
        {
            _session.Hotkeys.SuspendForCapture = capturing;
        }

        private void gridWatch_SelectionChanged(object? sender, EventArgs e)
        {
            if (!_uiReady) return;
            SyncWatchEditorFromSelection();
        }

        private void gridWatch_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            ToggleSelectedWatchFreezeOrScript();
        }

        private void btnApplyHotkey_Click(object? sender, EventArgs e)
        {
            ApplyWatchMetadataAndHotkey();
        }

        private void btnSetWatchValue_Click(object? sender, EventArgs e)
        {
            ApplyWatchEditorValue();
        }

        private void btnToggleFreeze_Click(object? sender, EventArgs e)
        {
            ToggleSelectedWatchFreezeOrScript();
        }

        private void btnUndoWrite_Click(object? sender, EventArgs e)
        {
            UndoLastMemoryWrite();
        }

        private void btnRestoreAllWrites_Click(object? sender, EventArgs e)
        {
            RestoreAllMemoryWrites();
        }

        private async void btnClimbPointer_Click(object? sender, EventArgs e)
        {
            await AutoPersistSelectedWatchAsync();
        }

        private async void btnReResolveAll_Click(object? sender, EventArgs e)
        {
            await HealAllWatchPointersAsync();
        }

        private async void btnTraceWatchWriter_Click(object? sender, EventArgs e)
        {
            await TraceSelectedWatchWriterAsync();
        }

        private void btnDissectWatch_Click(object? sender, EventArgs e)
        {
            OpenSelectedWatchInDissector();
        }

        private void btnRunCtScript_Click(object? sender, EventArgs e)
        {
            ToggleSelectedCtScript();
        }

        private void btnRemoveWatch_Click(object? sender, EventArgs e)
        {
            RemoveSelectedWatchEntry();
        }

        private void cmbWatchGroupFilter_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (!_uiReady || _syncingGroupFilter) return;
            RefreshWatchGrid();
        }

        private void btnImportTable_Click(object? sender, EventArgs e)
        {
            ImportTableDialog();
        }

        private void btnExportBvt_Click(object? sender, EventArgs e)
        {
            ExportShareableTableDialog(asCheatEngineCt: false);
        }

        private void btnExportCt_Click(object? sender, EventArgs e)
        {
            ExportShareableTableDialog(asCheatEngineCt: true);
        }

        private async void btnMakePortable_Click(object? sender, EventArgs e)
        {
            await MakeTablePortableAsync();
        }

        private void txtWatchValue_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ApplyWatchEditorValue();
            }
        }

        private void btnModeRawStruct_Click(object? sender, EventArgs e)
        {
            SwitchDissectorMode(showUeTree: false);
        }

        private void btnModeUeTree_Click(object? sender, EventArgs e)
        {
            SwitchDissectorMode(showUeTree: true);
        }

        private async void btnUeInitReflect_Click(object? sender, EventArgs e)
        {
            await InitializeUeReflectionManualAsync();
        }

        private void btnDissectGo_Click(object? sender, EventArgs e)
        {
            InspectDissectorAddressFromInput();
        }

        private void btnDissectBack_Click(object? sender, EventArgs e)
        {
            DissectorGoBack();
        }

        private void btnDissectShiftDown_Click(object? sender, EventArgs e)
        {
            ShiftDissectorBase(-0x40);
        }

        private void btnDissectShiftUp_Click(object? sender, EventArgs e)
        {
            ShiftDissectorBase(0x40);
        }

        private void btnDissectFollowPtr_Click(object? sender, EventArgs e)
        {
            FollowSelectedDissectorPointer();
        }

        private void btnDissectCompare_Click(object? sender, EventArgs e)
        {
            ApplyDissectorCompareAddress();
        }

        private void btnDissectClearCompare_Click(object? sender, EventArgs e)
        {
            ClearDissectorCompareAddress();
        }

        private void tglDissectDiffOnly_CheckedChanged(object? sender, EventArgs e)
        {
            if (!_uiReady) return;
            RenderDissectorGridFull();
        }

        private void btnDissectAddFloat_Click(object? sender, EventArgs e)
        {
            AddSelectedDissectorRowToTable(ScanValueType.Float);
        }

        private void btnDissectAddInt_Click(object? sender, EventArgs e)
        {
            AddSelectedDissectorRowToTable(ScanValueType.Int32);
        }

        private void btnDissectAddDouble_Click(object? sender, EventArgs e)
        {
            AddSelectedDissectorRowToTable(ScanValueType.Double);
        }

        private void btnDissectCopyCpp_Click(object? sender, EventArgs e)
        {
            CopyDissectorStructCode(asCSharp: false);
        }

        private void btnDissectCopyCs_Click(object? sender, EventArgs e)
        {
            CopyDissectorStructCode(asCSharp: true);
        }

        private void gridDissect_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            FollowSelectedDissectorPointer();
        }

        private void txtDissectAddr_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                InspectDissectorAddressFromInput();
            }
        }

        private void txtDissectCompareAddr_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ApplyDissectorCompareAddress();
            }
        }

        private async void btnUeInspectRoot_Click(object? sender, EventArgs e)
        {
            await OpenUeTreeFromExpressionAsync(txtUeRootExpr.Text);
        }

        private async void btnUeQuickEngine_Click(object? sender, EventArgs e)
        {
            txtUeRootExpr.Text = "[GEngine]";
            await OpenUeTreeFromExpressionAsync("[GEngine]");
        }

        private async void btnUeQuickWorld_Click(object? sender, EventArgs e)
        {
            txtUeRootExpr.Text = "[GWorld]";
            await OpenUeTreeFromExpressionAsync("[GWorld]");
        }

        private async void btnUeQuickPawn_Click(object? sender, EventArgs e)
        {
            txtUeRootExpr.Text = "[UE:Pawn]";
            await OpenUeTreeFromExpressionAsync("[UE:Pawn]");
        }

        private void btnUeRefreshTree_Click(object? sender, EventArgs e)
        {
            RefreshUeTreeVisibleNodes(forceAllLoaded: true);
        }

        private void btnUeOpenRaw_Click(object? sender, EventArgs e)
        {
            OpenSelectedUeNodeInRawDissector();
        }

        private void btnUeFindProp_Click(object? sender, EventArgs e)
        {
            FindNextUeProperty();
        }

        private void btnUeWriteVal_Click(object? sender, EventArgs e)
        {
            WriteSelectedUeNodeValue();
        }

        private void btnUeAddChain_Click(object? sender, EventArgs e)
        {
            AddSelectedUeNodeToWatchTable();
        }

        private void btnUeDumpClassH_Click(object? sender, EventArgs e)
        {
            DumpSelectedUeClassHeader();
        }

        private async void btnUeObjSearch_Click(object? sender, EventArgs e)
        {
            await SearchUeObjectsAsync();
        }

        private async void btnUeOpenSelectedObj_Click(object? sender, EventArgs e)
        {
            await OpenSelectedComboUeObjectAsync();
        }

        private async void txtUeRootExpr_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await OpenUeTreeFromExpressionAsync(txtUeRootExpr.Text);
            }
        }

        private void txtUePropFilter_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                FindNextUeProperty();
            }
        }

        private void txtUeEditVal_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                WriteSelectedUeNodeValue();
            }
        }

        private async void txtUeObjSearch_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SearchUeObjectsAsync();
            }
        }

        private void treeUeObjects_AfterSelect(object? sender, TreeViewEventArgs e)
        {
            if (!_uiReady) return;
            SyncUeNodeEditor();
        }

        private async void btnStartCodeWatch_Click(object? sender, EventArgs e)
        {
            await StartCodeWatchAsync();
        }

        private void btnStopCodeWatch_Click(object? sender, EventArgs e)
        {
            CancelActiveOperation();
        }

        private void gridCodeHits_SelectionChanged(object? sender, EventArgs e)
        {
            if (!_uiReady) return;
            RenderSelectedCodeHitDetails();
        }

        private void ctxGridCodeHits_Opening(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            CodeInspectorHit? hit = GetSelectedCodeHit();
            bool hasSel = hit is not null;
            mCodeBrowseMem.Enabled = hasSel && hit!.Address >= 0x10000UL;
            mCodeInspectBase.Enabled = hasSel && hit!.LastBaseAddress >= 0x10000UL;
            mCodeNop.Enabled = hasSel;
            mCodeCopyAddr.Enabled = hasSel;
        }

        private void mCodeBrowseMem_Click(object? sender, EventArgs e)
        {
            OpenSelectedCodeHitInMemoryViewer();
        }

        private void mCodeInspectBase_Click(object? sender, EventArgs e)
        {
            InspectSelectedCodeHitBaseStruct();
        }

        private void mCodeNop_Click(object? sender, EventArgs e)
        {
            ApplyNopToSelectedCodeHit();
        }

        private void mCodeCopyAddr_Click(object? sender, EventArgs e)
        {
            CodeInspectorHit? hit = GetSelectedCodeHit();
            if (hit is null) return;
            Clipboard.SetText($"0x{hit.Address:X}");
            SetStatus($"COPIED 0x{hit.Address:X} TO CLIPBOARD", 100);
        }

        private void gridCodeHits_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0) OpenSelectedCodeHitInMemoryViewer();
        }

        private void OpenSelectedCodeHitInMemoryViewer()
        {
            if (!EnsureAttached()) return;
            CodeInspectorHit? hit = GetSelectedCodeHit();
            if (hit is null || hit.Address < 0x10000UL)
            {
                SetStatus("SELECT A CAPTURED INSTRUCTION FIRST", 0);
                return;
            }

            OpenInLiveMemoryViewer(hit.Address);
        }

        private void btnCodeNop_Click(object? sender, EventArgs e)
        {
            ApplyNopToSelectedCodeHit();
        }

        private void btnCodeOverride_Click(object? sender, EventArgs e)
        {
            ApplyOverrideCaveToSelectedCodeHit();
        }

        private void btnCodeInspectBase_Click(object? sender, EventArgs e)
        {
            InspectSelectedCodeHitBaseStruct();
        }

        private void btnCodeMakeRoot_Click(object? sender, EventArgs e)
        {
            SendSelectedCodeHitToRootAnchor();
        }

        private void btnCodeRestorePatches_Click(object? sender, EventArgs e)
        {
            RestoreAllCodePatches();
        }

        private void btnRunAaScript_Click(object? sender, EventArgs e)
        {
            EnableStudioAaScript();
        }

        private void btnStopAaScript_Click(object? sender, EventArgs e)
        {
            DisableStudioAaScript();
        }

        private void btnLoadCtScript_Click(object? sender, EventArgs e)
        {
            LoadScriptIntoStudio();
        }

        private void btnAaTemplate_Click(object? sender, EventArgs e)
        {
            PopulateAaTemplateFromSelection();
        }

        private async void btnRunPtrClimb_Click(object? sender, EventArgs e)
        {
            await RunManualPointerClimbAsync();
        }

        private void btnAttachChainToWatch_Click(object? sender, EventArgs e)
        {
            BindSelectedPointerChainToWatch();
        }

        private void btnSavePointermap_Click(object? sender, EventArgs e)
        {
            SavePointermapDialog();
        }

        private void btnComparePointermap_Click(object? sender, EventArgs e)
        {
            ComparePointermapDialog();
        }

        private void btnInstallAnchor_Click(object? sender, EventArgs e)
        {
            InstallCustomRootAnchorFromUi();
        }

        private void btnClearAnchors_Click(object? sender, EventArgs e)
        {
            ClearCustomRootAnchors();
        }

        private async void btnRunAobScan_Click(object? sender, EventArgs e)
        {
            await RunAobScanAsync();
        }

        private void btnMakeSig_Click(object? sender, EventArgs e)
        {
            CaptureSignatureFromSelectedWatch();
        }

        private void btnAobAddWatch_Click(object? sender, EventArgs e)
        {
            AddSelectedAobHitToWatch();
        }

        private void btnDumpRefreshMods_Click(object? sender, EventArgs e)
        {
            RefreshDumperModules();
        }

        private async void btnDumpPe_Click(object? sender, EventArgs e)
        {
            await DumpSelectedPeModuleAsync();
        }

        private async void btnDumpEngineReport_Click(object? sender, EventArgs e)
        {
            await DumpEngineReportAsync();
        }

        private async void btnDumpUeSdk_Click(object? sender, EventArgs e)
        {
            await DumpUeSdkHeadersAsync();
        }

        private async void btnDumpUsmap_Click(object? sender, EventArgs e)
        {
            await DumpUeUsmapAsync();
        }

        private async void btnDumpStrings_Click(object? sender, EventArgs e)
        {
            await DumpStringsAsync();
        }

        private async void btnDumpRegion_Click(object? sender, EventArgs e)
        {
            await DumpRawRegionAsync();
        }

        private void btnOpenDumpsFolder_Click(object? sender, EventArgs e)
        {
            OpenDumpsFolder();
        }

        private void gridDumpModules_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            SelectDumperModuleFromGrid();
        }

        private void tglEnableVehDebugger_CheckedChanged(object? sender, EventArgs e)
        {
            if (!_uiReady) return;
            UpdateCodeEngineStatusLabels();
        }

        private void btnSaveSettings_Click(object? sender, EventArgs e)
        {
            SaveSettingsFromUi();
        }

        private async void btnCheckUpdates_Click(object? sender, EventArgs e)
        {
            await Updates.CheckForUpdates();
        }

        private void btnRefreshProfiles_Click(object? sender, EventArgs e)
        {
            RefreshProfilesGrid();
        }

        private void btnImportProfile_Click(object? sender, EventArgs e)
        {
            ImportTableDialog();
        }

        private void btnExportProfile_Click(object? sender, EventArgs e)
        {
            ExportActiveOrSelectedProfileDialog();
        }

        private void btnDeleteProfile_Click(object? sender, EventArgs e)
        {
            DeleteSelectedProfile();
        }

        private void gridProfiles_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (!EnsureAttached()) return;
            if (gridProfiles.SelectedRows.Count == 0 || gridProfiles.SelectedRows[0].Tag is not GameCheatProfile p) return;
            ApplyLoadedProfile(p, mergeIntoActive: false);
        }



        private void LoadSettingsIntoUi()
        {
            ByteToolsSettings s = AppSettings.Current;
            tglSmartMode.Checked = s.EasyModeDefault;
            cmbValueType.Enabled = !s.EasyModeDefault;
            tglProMode.Checked = s.ProModeEnabled;
            tglSafeFreeze.Checked = s.SafeFreezeBounds;
            tglAutoVerify.Checked = s.AutoVerifyCandidates;
            tglAutoClimb.Checked = s.AutoClimbPointers;
            tglAutoLoadProfiles.Checked = s.AutoLoadProfiles;
            tglAutoUnrealAnchor.Checked = s.AutoAnchorUnrealEngine;
            tglGlobalHotkeys.Checked = s.EnableGlobalHotkeys;
            tglHotkeyBeep.Checked = s.HotkeyAudioFeedback;
            tglSkipUnpagedMemory.Checked = s.SkipUnpagedMemory;
            tglScanMappedMemory.Checked = s.ScanMappedMemory;
            tglEnableVehDebugger.Checked = s.EnableVehDebugger;
            numFreezeMs.Value = s.FreezeIntervalMs;
            numScanChunkMb.Value = s.ScanChunkSizeMB;
            numPtrDepth.Value = s.MaxPointerDepth;
            numPtrOffset.Value = s.MaxPointerOffset;
            txtDefaultAuthor.Text = s.DefaultAuthorName;
            hkOverlayToggle.Hotkey = s.OverlayToggleHotkey;
            hkScanUnknown.Hotkey = s.ScanHotkeyUnknownInitial;
            hkScanIncreased.Hotkey = s.ScanHotkeyIncreased;
            hkScanDecreased.Hotkey = s.ScanHotkeyDecreased;
            hkScanChanged.Hotkey = s.ScanHotkeyChanged;
            hkScanUnchanged.Hotkey = s.ScanHotkeyUnchanged;
            hkScanReset.Hotkey = s.ScanHotkeyReset;
            tglAutoUnityAnchor.Checked = s.AutoAnchorUnityEngine;
        }



        private void ApplyProModeVisibility(bool proMode)
        {
            navDissect.Visible = proMode;
            navCodeLab.Visible = proMode;
            navTools.Visible = proMode;
            navDumper.Visible = proMode;

            if (proMode)
            {
                navSettings.Top = 324;
            }
            else
            {
                navSettings.Top = 116;
                if (navDissect.Selected || navCodeLab.Selected || navTools.Selected || navDumper.Selected)
                {
                    navEasy.Selected = true;
                }
            }
        }

        private void ApplyGuidedPreset(GuidedScanPreset preset)
        {
            cmbTransformMode.SelectedIndex = 0;

            switch (preset)
            {
                case GuidedScanPreset.ExactSmart:
                    tglSmartMode.Checked = true;
                    cmbCompareMode.SelectedIndex = 0;
                    lblEasyHint.Text = "Preset: Exact Number (I32 + I32x100 + I32x1K + F32 + F64). Enter the stat on screen and click 1. FIND VALUE.";
                    break;

                case GuidedScanPreset.Unknown:
                    tglSmartMode.Checked = true;
                    cmbCompareMode.SelectedIndex = 6;
                    txtScanValue.Text = string.Empty;
                    lblEasyHint.Text = "Preset: Uncapped Unknown Initial Snapshot (All Types). Click 1. FIND VALUE, change stat in-game, then filter Changed / Decreased.";
                    break;

                case GuidedScanPreset.CurrencyAmmoInt:
                    tglSmartMode.Checked = false;
                    cmbValueType.SelectedItem = ScanValueType.Int32;
                    cmbCompareMode.SelectedIndex = 0;
                    lblEasyHint.Text = "Preset: Currency / Ammo (I32). Enter the exact count, spend/earn a few, and click 2. NEXT FILTER.";
                    break;

                case GuidedScanPreset.DecimalFloat:
                    tglSmartMode.Checked = false;
                    cmbValueType.SelectedItem = ScanValueType.Float;
                    cmbCompareMode.SelectedIndex = 0;
                    lblEasyHint.Text = "Preset: Float / UE5 Attribute (F32). Ideal for Unreal Engine health, resolve, timers, and stats.";
                    break;

                case GuidedScanPreset.FuzzyDecreased:
                    cmbCompareMode.SelectedIndex = 1;
                    lblEasyHint.Text = _session.Scanner.HasResults
                        ? "Filter switched to Decreased. Take damage or spend the stat in-game and hit 2. NEXT FILTER."
                        : "Run a first scan first (or use Health / Bar Unknown), then filter with Decreased.";
                    break;
            }
        }

        private void UpdateTransformInputsState()
        {
            CustomTransformMode mode = GetSelectedTransformMode();
            bool needA = mode == CustomTransformMode.LinearAxPlusB || mode == CustomTransformMode.XorConstant;
            bool needB = mode == CustomTransformMode.LinearAxPlusB;

            txtTransformParamA.Enabled = needA;
            txtTransformParamB.Enabled = needB;

            lblTransformA.Text = mode == CustomTransformMode.XorConstant ? "XOR KEY HEX:" : "FACTOR A:";
            txtTransformParamA.PlaceholderText = mode == CustomTransformMode.XorConstant ? "0x5A3F1200" : "2";

            lblTransformHint.Text = mode switch
            {
                CustomTransformMode.ScaledX10 => "Matches Int32 stored as Value * 10 (common in RTS/RPG engines).",
                CustomTransformMode.ScaledX100 => "Matches Int32 stored as Value * 100.",
                CustomTransformMode.ScaledX1000 => "Matches Int32 stored as Value * 1000.",
                CustomTransformMode.BigEndianInt32 => "Matches byte-swapped 4-byte integers (emulators / console ports).",
                CustomTransformMode.BigEndianFloat => "Matches byte-swapped 4-byte IEEE floats (emulators / console ports).",
                CustomTransformMode.LinearAxPlusB => "Matches Int32 stored as (Value * A) + B (e.g. 2*v + 1).",
                CustomTransformMode.XorConstant => "Matches Int32 stored as Value ^ Key (enter hex key in XOR KEY HEX).",
                _ => "Optional formula for x10/x100, Big-Endian, A*v+B, or constant XOR keys."
            };
        }

        private CustomTransformMode GetSelectedTransformMode()
        {
            return cmbTransformMode.SelectedIndex switch
            {
                1 => CustomTransformMode.ScaledX10,
                2 => CustomTransformMode.ScaledX100,
                3 => CustomTransformMode.ScaledX1000,
                4 => CustomTransformMode.BigEndianInt32,
                5 => CustomTransformMode.BigEndianFloat,
                6 => CustomTransformMode.LinearAxPlusB,
                7 => CustomTransformMode.XorConstant,
                _ => CustomTransformMode.None
            };
        }

        private CustomTransformConfig BuildCustomTransformFromUi()
        {
            CustomTransformMode mode = GetSelectedTransformMode();
            var cfg = new CustomTransformConfig { Mode = mode };

            if (mode == CustomTransformMode.LinearAxPlusB)
            {
                cfg.FactorA = ValueCodec.TryParseDouble(txtTransformParamA.Text, out double a) && Math.Abs(a) > 1e-9 ? a : 2.0;
                cfg.OffsetB = ValueCodec.TryParseDouble(txtTransformParamB.Text, out double b) ? b : 0.0;
            }
            else if (mode == CustomTransformMode.XorConstant)
            {
                string raw = txtTransformParamA.Text.Trim();
                if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) raw = raw[2..];
                if (uint.TryParse(raw, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint hexKey))
                    cfg.XorKey = hexKey;
                else if (uint.TryParse(txtTransformParamA.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint decKey))
                    cfg.XorKey = decKey;
            }

            return cfg;
        }

        private void RefreshProcessList()
        {
            List<ProcessEntry> list = MemoryProcess.EnumerateProcesses();
            int? selectedPid = (cmbProcess.SelectedItem as ProcessEntry)?.Pid;
            string lastProc = AppSettings.Current.LastAttachedProcess;

            cmbProcess.Items.Clear();
            int pickIndex = -1;

            for (int i = 0; i < list.Count; i++)
            {
                cmbProcess.Items.Add(list[i]);
                if (selectedPid.HasValue && list[i].Pid == selectedPid.Value)
                {
                    pickIndex = i;
                }
                else if (pickIndex < 0 && !string.IsNullOrWhiteSpace(lastProc) &&
                         list[i].ProcessName.Equals(lastProc, StringComparison.OrdinalIgnoreCase))
                {
                    pickIndex = i;
                }
            }

            if (pickIndex >= 0) cmbProcess.SelectedIndex = pickIndex;
            else if (cmbProcess.Items.Count > 0) cmbProcess.SelectedIndex = 0;
        }

        private async Task ToggleAttachAsync()
        {
            if (_session.Process.IsAttached)
            {
                DetachFromGame();
                return;
            }

            if (cmbProcess.SelectedItem is not ProcessEntry proc)
            {
                SetStatus("SELECT A RUNNING GAME PROCESS FIRST", 0);
                return;
            }

            bool allowShippingRedirect = false;
            int? shippingPid = MemoryProcess.FindShippingSiblingPid(proc.Pid);
            if (shippingPid.HasValue)
            {
                string siblingName = $"PID {shippingPid.Value}";
                try { using var sp = Process.GetProcessById(shippingPid.Value); siblingName = $"{sp.ProcessName} [{sp.Id}]"; } catch { }
                DialogResult redirectAsk = MessageBox.Show(
                    $"'{proc.ProcessName}' looks like an Unreal launcher stub. A sibling Shipping process was found: {siblingName}.\n\n" +
                    "Attach to the Shipping process instead?",
                    "ByteTools",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);
                if (redirectAsk == DialogResult.Cancel) return;
                allowShippingRedirect = redirectAsk == DialogResult.Yes;
            }

            CancellationTokenSource prevSessionCts = _sessionCts;
            _sessionCts = new CancellationTokenSource();
            try { prevSessionCts.Cancel(); prevSessionCts.Dispose(); } catch { }

            btnAttach.Enabled = false;
            frameRoot.StatusBadge = $"ATTACHING: {proc.ProcessName}...";
            frameRoot.StatusColor = BTPalette.Amber;
            frameRoot.Refresh();

            try
            {
                var (ok, error, healed, rootCaves, leafCaves) = await _session.AttachAsync(
                    proc.Pid,
                    (msg, pct) =>
                    {
                        if (!IsDisposed && IsHandleCreated)
                            BeginInvoke((Action)(() => SetStatus(msg, pct)));
                    },
                    onProcessAttached: () =>
                    {
                        if (IsDisposed || !IsHandleCreated) return;
                        BeginInvoke((Action)(() =>
                        {
                            string archNow = _session.Process.Is64Bit ? "x64" : "x86";
                            frameRoot.StatusBadge = $"ATTACHED: {_session.Process.ProcessName} [{_session.Process.Pid}]";
                            frameRoot.StatusColor = BTPalette.Emerald;
                            frameRoot.Invalidate();

                            bdgAttachState.Text = $"LIVE  |  {archNow.ToUpperInvariant()}";
                            bdgAttachState.Tone = BTBadgeTone.Emerald;
                            btnAttach.Text = "DETACH";
                            btnAttach.Tone = BTButtonTone.Danger;

                            bdgEngine.Text = _session.CurrentEngine.EngineLabel.ToUpperInvariant();
                            bdgEngine.Tone = _session.CurrentEngine.SupportsReflection ? BTBadgeTone.ScarletRed : BTBadgeTone.Amber;

                            PopulateModuleCombosAndDumpGrid();
                            UpdateRailInfo();
                        }));
                    },
                    allowShippingRedirect,
                    _sessionCts.Token);

                if (!ok)
                {
                    frameRoot.StatusBadge = "DETACHED";
                    frameRoot.StatusColor = BTPalette.TextDim;
                    MessageBox.Show(error, "ByteTools", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    SetStatus("ATTACH FAILED", 0);
                    return;
                }

                _showingSymbolsInHitGrid = false;
                _lastCodeHits.Clear();
                gridHits.Rows.Clear();
                gridDissect.Rows.Clear();
                gridCodeHits.Rows.Clear();
                treeUeObjects.Nodes.Clear();
                cmbUeObjResults.Items.Clear();
                treeUnityObjects.Nodes.Clear();
                cmbUnityObjResults.Items.Clear();
                HideBisectBar();

                if (_session.UnityReflection.IsReady)
                {
                    PopulateUnitySingletonResults(string.Empty);
                }

                UpdateAnchorStatusMeta();
                UpdateUeReflectionStatusBadge();
                RefreshWatchGroupFilterOptions();
                RefreshWatchGrid();
                UpdateRailInfo();
                RefreshProfilesGrid();
                UpdateUndoButtons();
                UpdatePatchCounterButton();
                UpdateCodeEngineStatusLabels();
                wizBanner.CurrentStep = 2;

                lblEasyHint.Text = _session.Reflection.IsReady
                    ? $"Attached ({_session.CurrentEngine.EngineLabel}  |  UE Reflection Ready). Open 03 DISSECTOR -> UE OBJECT TREE to browse [GEngine] / [UE:Pawn] or scan values below."
                    : (_session.UnrealAnchor.IsReady
                        ? $"Attached ({_session.CurrentEngine.EngineLabel}  |  UE Anchor Active). Find a stat, click 3. SMART VERIFY (or 4. SMART BISECT), then add & AUTO PERSIST."
                        : $"Attached ({_session.CurrentEngine.EngineLabel}). Pick a preset or enter your current value and click 1. FIND VALUE.");

                string anchorNote = _session.Reflection.IsReady
                    ? "  |  UE REFLECTION READY"
                    : (_session.UnrealAnchor.IsReady
                        ? "  |  UE ANCHOR READY"
                        : (rootCaves > 0 ? $"  |  {rootCaves} ROOT CAVE(S)" : string.Empty));

                if (_session.UnityReflection.IsReady)
                {
                    lblEasyHint.Text = $"Attached ({_session.CurrentEngine.EngineLabel}  |  Unity Reflection Ready). Open 03 DISSECTOR -> UNITY OBJECT TREE to browse Singletons / Scene GOM or scan values below.";
                    anchorNote = $"  |  UNITY {_session.UnityReflection.Layout.Backend.ToString().ToUpperInvariant()} READY";
                }

                int entryCount = _session.ActiveProfile?.Entries.Count ?? 0;
                string profileNote = entryCount > 0
                    ? $"  |  TABLE ({healed}/{entryCount} HEALED{(leafCaves > 0 ? $", {leafCaves} CAVE" : string.Empty)})"
                    : string.Empty;

                SetStatus($"ATTACHED TO {_session.Process.ProcessName.ToUpperInvariant()} ({_session.CurrentEngine.EngineLabel.ToUpperInvariant()}){anchorNote}{profileNote}", 100);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                if (!_session.Process.IsAttached)
                {
                    frameRoot.StatusBadge = "DETACHED";
                    frameRoot.StatusColor = BTPalette.TextDim;
                }
                SetStatus($"ATTACH ERROR: {ex.Message}", 0);
            }
            finally
            {
                btnAttach.Enabled = true;
            }
        }

        private void DetachFromGame()
        {
            CancelActiveOperation();
            try { _sessionCts.Cancel(); } catch { }
            ExitOverlayMode(sendToBack: false);
            HideBisectBar();
            _memoryViewerPanel?.ResetView();
            _session.Detach();

            _lastCodeHits.Clear();
            gridHits.Rows.Clear();
            gridWatch.Rows.Clear();
            gridDissect.Rows.Clear();
            gridCodeHits.Rows.Clear();
            gridPointers.Rows.Clear();
            gridAob.Rows.Clear();
            gridDumpModules.Rows.Clear();
            treeUeObjects.Nodes.Clear();
            cmbUeObjResults.Items.Clear();
            treeUnityObjects.Nodes.Clear();
            cmbUnityObjResults.Items.Clear();
            txtUnityEditVal.Enabled = false;
            btnUnityWriteVal.Enabled = false;
            lblUnityNodeInfo.Text = "SELECT A NODE";
            cmbAobModule.Items.Clear();
            cmbDumpModule.Items.Clear();

            frameRoot.StatusBadge = "DETACHED";
            frameRoot.StatusColor = BTPalette.TextDim;
            bdgAttachState.Text = "WAITING FOR PROCESS";
            bdgAttachState.Tone = BTBadgeTone.Neutral;
            btnAttach.Text = "ATTACH GAME";
            btnAttach.Tone = BTButtonTone.Primary;
            bdgEngine.Text = "NO ENGINE";
            bdgEngine.Tone = BTBadgeTone.Neutral;

            btnNextScan.Enabled = false;
            btnVerifyTop.Enabled = false;
            btnStartBisect.Enabled = false;
            btnDissectBack.Enabled = false;
            txtUeEditVal.Enabled = false;
            btnUeWriteVal.Enabled = false;
            lblUeNodeInfo.Text = "SELECT A NODE TO EDIT / SAVE";
            wizBanner.CurrentStep = 1;
            lblEasyHint.Text = "Step 1: Select your running single-player game above and click ATTACH GAME.";
            lblHitCount.Text = "0 CANDIDATES";
            lblTableSummary.Text = "0 STATS  |  0 PORTABLE";
            lblDissectCompareStats.Text = "COMPARE OFF";
            UpdateAnchorStatusMeta();
            UpdateUeReflectionStatusBadge();
            UpdateRailInfo();
            UpdateUndoButtons();
            UpdatePatchCounterButton();
            UpdateCodeEngineStatusLabels();
            SetStatus("DETACHED FROM TARGET PROCESS", 0);
        }

        private void PopulateModuleCombosAndDumpGrid()
        {
            cmbAobModule.Items.Clear();
            cmbAobModule.Items.Add("[ALL MEMORY]");
            cmbDumpModule.Items.Clear();
            cmbDumpModule.Items.Add("[ALL READABLE MEMORY | STRINGS ONLY]");

            gridDumpModules.SuspendLayout();
            gridDumpModules.Rows.Clear();

            foreach (ModuleEntry m in _session.Process.Modules)
            {
                if (cmbAobModule.Items.Count < 80)
                    cmbAobModule.Items.Add(m.Name);

                cmbDumpModule.Items.Add(m);

                string sizeText = m.Size >= 1024 * 1024
                    ? $"{m.Size / (1024.0 * 1024.0):0.00} MB"
                    : $"{m.Size / 1024.0:0.0} KB";

                int r = gridDumpModules.Rows.Add(m.Name, $"0x{m.BaseAddress:X}", sizeText, m.FilePath);
                gridDumpModules.Rows[r].Tag = m;
            }

            gridDumpModules.ResumeLayout();

            if (cmbAobModule.Items.Count > 1) cmbAobModule.SelectedIndex = 1;
            else if (cmbAobModule.Items.Count > 0) cmbAobModule.SelectedIndex = 0;

            if (cmbDumpModule.Items.Count > 1) cmbDumpModule.SelectedIndex = 1;
            else if (cmbDumpModule.Items.Count > 0) cmbDumpModule.SelectedIndex = 0;
        }

        private async Task RunFirstScanAsync()
        {
            if (!EnsureAttached() || _opRunning) return;
            HideBisectBar();

            ScanCompareMode mode = GetSelectedCompareMode();
            string valA = txtScanValue.Text.Trim();
            string valB = txtScanValueMax.Text.Trim();
            CustomTransformConfig transform = BuildCustomTransformFromUi();

            bool needsNumber = mode == ScanCompareMode.Exact || mode == ScanCompareMode.Between;
            if (needsNumber && !ValueCodec.TryParseDouble(valA, out _))
            {
                SetStatus("ENTER THE NUMBER YOU CURRENTLY SEE IN-GAME (E.G. 100)", 0);
                return;
            }

            _showingSymbolsInHitGrid = false;
            bool shouldAutoVerify = false;
            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();

            try
            {
                int found;
                if (transform.IsActive)
                {
                    found = await _session.Scanner.FirstScanCustomTransformAsync(transform, mode, valA, valB, progress, cts.Token);
                }
                else if (tglSmartMode.Checked && mode == ScanCompareMode.UnknownInitial)
                {
                    found = await _session.Scanner.FirstScanSmartUnknownAsync(progress, cts.Token);
                }
                else if (tglSmartMode.Checked)
                {
                    found = await _session.Scanner.FirstScanSmartAsync(valA, progress, cts.Token);
                }
                else
                {
                    found = await _session.Scanner.FirstScanTypedAsync(GetSelectedValueType(), mode, valA, valB, progress, cts.Token);
                }

                if (found < 0 || cts.IsCancellationRequested)
                {
                    SetStatus("SCAN CANCELED", 0);
                    return;
                }

                RenderScanHits();
                UpdateScanActionButtons(found);

                if (_session.Scanner.HasDiskSnapshot)
                {
                    wizBanner.CurrentStep = 3;
                    double mb = _session.Scanner.SnapshotTotalBytes / (1024.0 * 1024.0);
                    lblEasyHint.Text = $"Full uncapped snapshot saved ({mb:0.0} MB). Change the stat in-game, pick Changed/Decreased/Increased, and click 2. NEXT FILTER.";
                }
                else if (found == 0)
                {
                    lblEasyHint.Text = "No matches found. Try a FORMULA above (e.g. Scaled x10), HEALTH / BAR (UNKNOWN), or Scan Mapped Memory in Settings.";
                }
                else if (found <= 15 && AppSettings.Current.AutoVerifyCandidates && !transform.IsActive)
                {
                    wizBanner.CurrentStep = 4;
                    shouldAutoVerify = true;
                }
                else
                {
                    wizBanner.CurrentStep = 3;
                    lblEasyHint.Text = $"Found {found:N0} matches. Change that stat in-game (take damage/spend/shoot), enter the new number, and click 2. NEXT FILTER.";
                }
            }
            catch (OperationCanceledException)
            {
                SetStatus("SCAN CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"SCAN ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }

            if (shouldAutoVerify)
            {
                await RunSmartVerifyAsync();
            }
        }

        private async Task RunNextScanAsync()
        {
            if (!EnsureAttached() || _opRunning || !_session.Scanner.HasResults) return;
            HideBisectBar();

            ScanCompareMode mode = GetSelectedCompareMode();
            string valA = txtScanValue.Text.Trim();
            string valB = txtScanValueMax.Text.Trim();

            if (mode == ScanCompareMode.Exact && !ValueCodec.TryParseDouble(valA, out _))
            {
                SetStatus("ENTER THE UPDATED NUMBER OR SWITCH SCAN FILTER TO CHANGED / DECREASED / INCREASED", 0);
                return;
            }

            _showingSymbolsInHitGrid = false;
            bool shouldAutoVerify = false;
            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();

            try
            {
                int remaining = await _session.Scanner.NextScanAsync(mode, valA, valB, progress, cts.Token);

                if (remaining < 0 || cts.IsCancellationRequested)
                {
                    SetStatus("FILTER CANCELED", 0);
                    return;
                }

                RenderScanHits();
                UpdateScanActionButtons(remaining);

                if (remaining == 0)
                {
                    lblEasyHint.Text = "0 matches left. Click NEW SCAN and retry with the current in-game number or Unknown Initial + Changed.";
                }
                else if (remaining <= 15 && AppSettings.Current.AutoVerifyCandidates && !_session.Scanner.ActiveTransform.IsActive)
                {
                    wizBanner.CurrentStep = 4;
                    shouldAutoVerify = true;
                }
                else if (remaining <= 80)
                {
                    wizBanner.CurrentStep = 4;
                    lblEasyHint.Text = $"Narrowed to {remaining} candidate(s). Click 3. SMART VERIFY, 4. SMART BISECT, or FIND WRITER / TRACE if values snap back.";
                }
                else
                {
                    wizBanner.CurrentStep = 3;
                    lblEasyHint.Text = $"Narrowed to {remaining:N0} matches. Change the stat once more and click 2. NEXT FILTER (or try 4. SMART BISECT under 500 hits).";
                }
            }
            catch (OperationCanceledException)
            {
                SetStatus("FILTER CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"FILTER ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }

            if (shouldAutoVerify)
            {
                await RunSmartVerifyAsync();
            }
        }

        private async Task RunSmartVerifyAsync()
        {
            if (!EnsureAttached() || _opRunning || !_session.Scanner.HasResults || _session.Scanner.HasDiskSnapshot) return;
            HideBisectBar();

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                SmartVerifyReport report = await _session.Verifier.SmartVerifyAndClusterAsync(
                    _session.Scanner.Results,
                    _session.CurrentEngine.EngineType,
                    maxToTest: 40,
                    progress: progress,
                    ct: cts.Token);

                if (cts.IsCancellationRequested)
                {
                    SetStatus("VERIFICATION CANCELED", 0);
                    return;
                }

                _session.Scanner.SortVisibleHitsByScore();
                RenderScanHits();
                wizBanner.CurrentStep = 4;

                if (report.TopRecommendation is not null)
                {
                    SelectHitAddressInGrid(report.TopRecommendation.Address);
                    lblEasyHint.Text = report.SourcesFound > 0
                        ? $"Found {report.SourcesFound} REAL SOURCE(S) driving {report.LinkedMirrorsFound} linked mirror(s)! Top match selected | click ADD TO TABLE + AUTO PTR."
                        : $"Verified {report.VerifiedRealCount} writable candidate(s) and flagged {report.TotalFakes} fake/jitter row(s). Try 4. SMART BISECT if unsure.";
                }
                else
                {
                    lblEasyHint.Text = $"All tested rows snapped back ({report.TotalFakes} HUD fakes). Select one and click FIND WRITER / TRACE to locate the real/obfuscated source!";
                }
            }
            catch (OperationCanceledException)
            {
                SetStatus("VERIFICATION CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"VERIFY ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private void StartSmartBisect()
        {
            if (!EnsureAttached() || _opRunning || !_session.Scanner.HasResults || _session.Scanner.HasDiskSnapshot || _showingSymbolsInHitGrid)
                return;

            if (!_session.Bisect.Start(_session.Scanner.Results, null, out string msg))
            {
                SetStatus(msg, 0);
                return;
            }

            if (!_session.Bisect.IsActive && _session.Bisect.Winner is not null)
            {
                _session.Scanner.SortVisibleHitsByScore();
                RenderScanHits();
                SelectHitAddressInGrid(_session.Bisect.Winner.Address);
                SetStatus(msg, 100);
                return;
            }

            pnlBisectBar.Visible = true;
            lblBisectPrompt.Text = _session.Bisect.StatusSummary;
            btnBisectUndo.Enabled = _session.Bisect.CanUndo;
            wizBanner.CurrentStep = 4;
            SetStatus(msg, 50);
        }

        private void StepSmartBisect(bool changedInGame)
        {
            if (!_session.Bisect.IsActive) return;

            var (finished, winner, msg) = _session.Bisect.ReportInGameResult(changedInGame);
            _session.Scanner.SortVisibleHitsByScore();
            RenderScanHits();

            if (finished)
            {
                pnlBisectBar.Visible = false;
                if (winner is not null)
                {
                    SelectHitAddressInGrid(winner.Address);
                    lblEasyHint.Text = $"Bisect nailed the real address: {winner.AddressHex}! Click ADD TO TABLE + AUTO PTR (or INSPECT STRUCT / FIND WRITER).";
                    SetStatus(msg, 100);
                }
                else
                {
                    SetStatus(msg, 0);
                }
            }
            else
            {
                lblBisectPrompt.Text = msg;
                btnBisectUndo.Enabled = _session.Bisect.CanUndo;
                SetStatus(msg, 65);
            }
        }

        private void UndoSmartBisectStep()
        {
            if (!_session.Bisect.UndoStep(out string msg))
            {
                SetStatus(msg, 0);
                return;
            }

            lblBisectPrompt.Text = _session.Bisect.StatusSummary;
            btnBisectUndo.Enabled = _session.Bisect.CanUndo;
            RenderScanHits();
            SetStatus(msg, 50);
        }

        private void CancelSmartBisect()
        {
            HideBisectBar();
            RenderScanHits();
            SetStatus("SMART BISECT CANCELED  |  ALL TESTED BYTES RESTORED", 0);
        }

        private void HideBisectBar()
        {
            _session.Bisect.CancelAndRestore();
            pnlBisectBar.Visible = false;
        }

        private async Task RunSymbolFindAsync()
        {
            if (!EnsureAttached() || _opRunning) return;
            HideBisectBar();

            string query = txtStatName.Text.Trim();
            if (query.Length < 2)
            {
                SetStatus("TYPE A STAT NAME IN 'STAT LABEL / SYMBOL' (E.G. HEALTH, TAR, AMMO)", 0);
                return;
            }

            double? hint = ValueCodec.TryParseDouble(txtScanValue.Text, out double parsed) ? parsed : null;
            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();

            try
            {
                if (_session.CurrentEngine.EngineType == GameEngineType.UnrealEngine5 ||
                    _session.CurrentEngine.EngineType == GameEngineType.UnrealEngine4)
                {
                    var globals = await _session.EngineDetector.LocateUnrealGlobalsAsync(cts.Token);
                    if (globals.GNamesAddress != 0 || globals.GObjectsAddress != 0)
                    {
                        pnlEasyControls.HeaderMeta = $"UE GLOBALS FOUND  |  GN: 0x{globals.GNamesAddress:X}";
                    }
                }

                _lastSymbolResults = await _session.EngineDetector.SearchReflectedSymbolsAsync(
                    query, _session.CurrentEngine, hint, progress, cts.Token);

                if (cts.IsCancellationRequested)
                {
                    SetStatus("OPERATION CANCELED", 0);
                    return;
                }

                _showingSymbolsInHitGrid = true;
                RenderSymbolHits();

                wizBanner.CurrentStep = _lastSymbolResults.Count > 0 ? 4 : 2;
                lblEasyHint.Text = _lastSymbolResults.Count > 0
                    ? $"Found {_lastSymbolResults.Count} runtime symbol hit(s) matching '{query}'. Tip: fill CURRENT VALUE to auto-pair live memory."
                    : $"No runtime symbols matched '{query}'. Enter the number in CURRENT VALUE and click 1. FIND VALUE.";
            }
            catch (OperationCanceledException)
            {
                SetStatus("SYMBOL SEARCH CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"SYMBOL SEARCH ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private void ResetScannerUi()
        {
            HideBisectBar();
            _session.Scanner.Reset();
            _lastSymbolResults.Clear();
            _showingSymbolsInHitGrid = false;
            gridHits.Rows.Clear();
            UpdateScanActionButtons(0);
            lblHitCount.Text = "0 CANDIDATES";
            wizBanner.CurrentStep = _session.Process.IsAttached ? 2 : 1;
            lblEasyHint.Text = _session.Process.IsAttached
                ? "Scanner reset. Pick a preset or enter the current in-game stat value and click 1. FIND VALUE."
                : "Step 1: Select your running single-player game above and click ATTACH GAME.";
            SetStatus("SCANNER RESET", 0);
        }

        private void UpdateScanActionButtons(int matchCount)
        {
            bool hasSnap = _session.Scanner.HasDiskSnapshot;
            btnNextScan.Enabled = hasSnap || matchCount > 0;
            btnVerifyTop.Enabled = !hasSnap && matchCount > 0 && matchCount <= 80;
            btnStartBisect.Enabled = !hasSnap && matchCount >= 2 && matchCount <= 500;
        }

        private void RenderScanHits()
        {
            gridHits.SuspendLayout();
            gridHits.Rows.Clear();

            if (_session.Scanner.HasDiskSnapshot)
            {
                gridHits.ResumeLayout();
                double mb = _session.Scanner.SnapshotTotalBytes / (1024.0 * 1024.0);
                lblHitCount.Text = $"DISK SNAPSHOT ({mb:0.0} MB) | RUN NEXT FILTER";
                return;
            }

            IReadOnlyList<ScanHit> hits = _session.Scanner.Results;
            int total = _session.Scanner.TotalMatchCount;
            int cap = Math.Min(250, hits.Count);

            for (int i = 0; i < cap; i++)
            {
                ScanHit h = hits[i];
                string statusText = h.VerifyStatus switch
                {
                    VerifyStatus.LinkedSource => "REAL SOURCE",
                    VerifyStatus.VerifiedReal => "VERIFIED",
                    VerifyStatus.LinkedMirror => "MIRROR",
                    VerifyStatus.DisplayMirror => "HUD FAKE",
                    VerifyStatus.HighJitterHud => "JITTER HUD",
                    VerifyStatus.Testing => "TESTING",
                    VerifyStatus.Unreadable => "UNREADABLE",
                    _ => "UNVERIFIED"
                };

                int rowIdx = gridHits.Rows.Add(
                    h.AddressHex,
                    ValueCodec.GetShortTypeName(h.ValueType),
                    h.DisplayValue,
                    h.PreviousValue,
                    statusText,
                    h.LocationDisplay);

                DataGridViewRow row = gridHits.Rows[rowIdx];
                row.Tag = h;

                if (h.VerifyStatus == VerifyStatus.LinkedSource)
                {
                    row.Cells[4].Style.ForeColor = BTPalette.Emerald;
                    row.Cells[5].Style.ForeColor = BTPalette.Emerald;
                }
                else if (h.VerifyStatus == VerifyStatus.VerifiedReal)
                {
                    row.Cells[4].Style.ForeColor = BTPalette.Emerald;
                }
                else if (h.VerifyStatus == VerifyStatus.LinkedMirror || h.VerifyStatus == VerifyStatus.HighJitterHud)
                {
                    row.Cells[4].Style.ForeColor = BTPalette.Amber;
                    row.DefaultCellStyle.ForeColor = BTPalette.TextDim;
                }
                else if (h.VerifyStatus == VerifyStatus.DisplayMirror || h.VerifyStatus == VerifyStatus.Unreadable)
                {
                    row.Cells[4].Style.ForeColor = BTPalette.Danger;
                    row.DefaultCellStyle.ForeColor = BTPalette.TextDim;
                }
                else if (h.IsStatic)
                {
                    row.Cells[5].Style.ForeColor = BTPalette.ScarletRed;
                }
            }

            gridHits.ResumeLayout();
            lblHitCount.Text = total > cap
                ? $"SHOWING {cap} OF {total:N0} CANDIDATES"
                : $"{total:N0} CANDIDATES";
        }

        private void RenderSymbolHits()
        {
            gridHits.SuspendLayout();
            gridHits.Rows.Clear();

            for (int i = 0; i < _lastSymbolResults.Count; i++)
            {
                ReflectedFieldHit s = _lastSymbolResults[i];
                int rowIdx = gridHits.Rows.Add(
                    $"0x{s.Address:X}",
                    ValueCodec.GetShortTypeName(s.ValueType),
                    s.CurrentValue,
                    "-",
                    s.CurrentValue == "SYMBOL ONLY" ? "METADATA" : "PAIRED",
                    $"{s.ObjectName} :: {s.FullPath}");

                DataGridViewRow row = gridHits.Rows[rowIdx];
                row.Tag = s;
                row.Cells[4].Style.ForeColor = s.CurrentValue == "SYMBOL ONLY" ? BTPalette.Amber : BTPalette.Emerald;
            }

            gridHits.ResumeLayout();
            lblHitCount.Text = $"{_lastSymbolResults.Count} RUNTIME SYMBOL(S)";
        }

        private void SelectHitAddressInGrid(ulong address)
        {
            for (int i = 0; i < gridHits.Rows.Count; i++)
            {
                if (gridHits.Rows[i].Tag is ScanHit hit && hit.Address == address)
                {
                    gridHits.ClearSelection();
                    gridHits.Rows[i].Selected = true;
                    gridHits.CurrentCell = gridHits.Rows[i].Cells[0];
                    break;
                }
            }
        }

        private void RefreshVisibleHitValues()
        {
            if (!_session.Process.IsAttached || _opRunning || _showingSymbolsInHitGrid || !pnlPageEasy.Visible) return;
            if (!_session.Scanner.HasResults || _session.Scanner.HasDiskSnapshot || gridHits.Rows.Count == 0) return;

            _session.Scanner.RefreshDisplayedValues(gridHits.Rows.Count);
            for (int i = 0; i < gridHits.Rows.Count; i++)
            {
                if (gridHits.Rows[i].Tag is ScanHit hit)
                {
                    if (!Equals(gridHits.Rows[i].Cells[2].Value, hit.DisplayValue))
                    {
                        gridHits.Rows[i].Cells[2].Value = hit.DisplayValue;
                    }
                }
            }
        }

        private async Task TestSelectedNudgeAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            var hits = gridHits.SelectedRows
                .Cast<DataGridViewRow>()
                .OrderBy(r => r.Index)
                .Select(r => r.Tag as ScanHit)
                .Where(h => h is not null)
                .Cast<ScanHit>()
                .ToList();

            if (hits.Count == 0) return;

            CancellationTokenSource cts = BeginOperation();
            try
            {
                if (hits.Count == 1)
                {
                    VerifyStatus status = await _session.Verifier.VerifyCandidateAsync(hits[0], 180, cts.Token);
                    RenderScanHits();
                    SetStatus($"NUDGE RESULT FOR {hits[0].AddressHex}: {status.ToString().ToUpperInvariant()}", 100);
                    return;
                }

                int verified = 0;
                int mirrors = 0;
                for (int i = 0; i < hits.Count; i++)
                {
                    if (cts.IsCancellationRequested)
                    {
                        SetStatus("NUDGE TEST CANCELED", 0);
                        return;
                    }

                    VerifyStatus status = await _session.Verifier.VerifyCandidateAsync(hits[i], 150, cts.Token);
                    if (status == VerifyStatus.VerifiedReal || status == VerifyStatus.LinkedSource) verified++;
                    else if (status == VerifyStatus.DisplayMirror || status == VerifyStatus.LinkedMirror) mirrors++;

                    int pct = (int)Math.Clamp(((i + 1) * 100L) / hits.Count, 0, 100);
                    SetStatus($"NUDGING {i + 1}/{hits.Count}  |  REAL: {verified}  FAKES: {mirrors}", pct);
                }

                _session.Scanner.SortVisibleHitsByScore();
                RenderScanHits();
                SetStatus($"NUDGE TESTED {hits.Count} ROW(S)  |  REAL: {verified}  FAKES: {mirrors}", 100);
            }
            catch (OperationCanceledException)
            {
                SetStatus("NUDGE TEST CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"NUDGE ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task TraceSelectedHitWriterAsync()
        {
            if (!EnsureAttached() || gridHits.SelectedRows.Count == 0) return;

            ulong addr = 0;
            if (gridHits.SelectedRows[0].Tag is ScanHit hit) addr = hit.Address;
            else if (gridHits.SelectedRows[0].Tag is ReflectedFieldHit sym) addr = sym.Address;

            if (addr < 0x10000UL) return;

            if (!tglProMode.Checked) tglProMode.Checked = true;
            txtCodeWatchAddr.Text = $"0x{addr:X}";
            cmbCodeWatchMode.SelectedIndex = 0;
            navCodeLab.Selected = true;

            await StartCodeWatchAsync();
        }

        private void AddSelectedHitToWatch(bool jumpToChangeValue = false)
        {
            if (!EnsureAttached() || gridHits.SelectedRows.Count == 0) return;

            var selectedRows = gridHits.SelectedRows
                .Cast<DataGridViewRow>()
                .OrderBy(r => r.Index)
                .ToList();

            string customLabel = txtStatName.Text.Trim();
            _session.EnsureProfileCreated();
            GameCheatProfile profile = _session.ActiveProfile!;
            string transformNote = _session.Scanner.ActiveTransform.IsActive
                ? $"Formula: {_session.Scanner.ActiveTransform.Summary}"
                : string.Empty;

            var addedEntries = new List<WatchEntry>();
            int skippedMetadata = 0;

            foreach (DataGridViewRow row in selectedRows)
            {
                object? tag = row.Tag;
                string label = string.IsNullOrWhiteSpace(customLabel)
                    ? $"Stat_{profile.Entries.Count + 1}"
                    : customLabel;

                WatchEntry? newEntry = null;

                if (tag is ScanHit hit)
                {
                    double baseNum = ValueCodec.TryParseDouble(hit.DisplayValue, out double parsed) ? parsed : 100;
                    newEntry = new WatchEntry
                    {
                        Group = "General",
                        Label = label,
                        Notes = transformNote,
                        ValueType = hit.ValueType,
                        CurrentAddress = hit.Address,
                        CurrentValue = hit.DisplayValue,
                        FrozenValue = hit.DisplayValue,
                        Verified = hit.VerifyStatus == VerifyStatus.VerifiedReal || hit.VerifyStatus == VerifyStatus.LinkedSource,
                        MinSanity = Math.Min(-100000, baseNum * -10),
                        MaxSanity = Math.Max(10000000, Math.Abs(baseNum) * 1000 + 10000)
                    };

                    if (hit.IsStatic)
                    {
                        ModuleEntry? mod = _session.Process.FindModuleContaining(hit.Address);
                        if (mod is not null)
                        {
                            newEntry.PointerChains.Add(new PointerChain
                            {
                                ModuleName = mod.Name,
                                BaseOffset = hit.Address - mod.BaseAddress,
                                Offsets = Array.Empty<long>(),
                                Confidence = 10,
                                ResolvedAddress = hit.Address
                            });
                        }
                    }
                }
                else if (tag is ReflectedFieldHit sym)
                {
                    if (sym.CurrentValue == "SYMBOL ONLY")
                    {
                        skippedMetadata++;
                        continue;
                    }

                    newEntry = new WatchEntry
                    {
                        Group = "Symbols",
                        Label = string.IsNullOrWhiteSpace(customLabel) ? sym.FieldName : customLabel,
                        ValueType = sym.ValueType,
                        CurrentAddress = sym.Address,
                        CurrentValue = sym.CurrentValue,
                        FrozenValue = sym.CurrentValue,
                        ReflectionPath = sym.FullPath,
                        Verified = true,
                        MinSanity = -100000,
                        MaxSanity = 100000000
                    };
                }

                if (newEntry is null) continue;

                profile.Entries.Add(newEntry);
                _session.Watchdog.AddOrUpdateEntry(newEntry);
                addedEntries.Add(newEntry);
            }

            if (addedEntries.Count == 0)
            {
                if (skippedMetadata > 0)
                    SetStatus("SYMBOL METADATA ONLY  |  ENTER CURRENT VALUE AND RUN FIND VALUE TO LOCK LIVE INSTANCE", 0);
                return;
            }

            _session.ProfileDirty = true;
            _session.SaveProfile();
            _session.SyncHotkeys();
            RefreshWatchGroupFilterOptions();
            RefreshWatchGrid();
            UpdateRailInfo();

            if (jumpToChangeValue && addedEntries.Count > 0)
            {
                var addedIds = addedEntries.Select(e => e.Id).ToHashSet();
                navWatch.Selected = true;
                gridWatch.ClearSelection();
                for (int i = 0; i < gridWatch.Rows.Count; i++)
                {
                    if (gridWatch.Rows[i].Tag is WatchEntry we && addedIds.Contains(we.Id))
                    {
                        gridWatch.Rows[i].Selected = true;
                        if (gridWatch.CurrentCell is null)
                            gridWatch.CurrentCell = gridWatch.Rows[i].Cells[0];
                    }
                }
                FocusWatchEditor(focusLabel: false);
            }

            SetStatus(
                addedEntries.Count == 1
                    ? $"ADDED '{addedEntries[0].Label}' ({addedEntries[0].AddressHex}) TO CHEAT TABLE"
                    : $"ADDED {addedEntries.Count} ADDRESS(ES) TO CHEAT TABLE",
                100);

            if (AppSettings.Current.AutoClimbPointers)
            {
                foreach (WatchEntry e in addedEntries)
                {
                    if (e.PointerChains.Count == 0)
                        _ = BackgroundClimbForEntryAsync(e);
                }
            }
        }

        private void PurgeDisplayMirrors()
        {
            if (_showingSymbolsInHitGrid) return;
            _session.Scanner.RemoveDisplayMirrors();
            RenderScanHits();
            UpdateScanActionButtons(_session.Scanner.TotalMatchCount);
            SetStatus("REMOVED HUD FAKES, LINKED MIRRORS & JITTER ROWS", 100);
        }

        private void OpenSelectedHitInDissector()
        {
            if (!EnsureAttached() || gridHits.SelectedRows.Count == 0) return;

            ulong addr = 0;
            if (gridHits.SelectedRows[0].Tag is ScanHit hit) addr = hit.Address;
            else if (gridHits.SelectedRows[0].Tag is ReflectedFieldHit sym) addr = sym.Address;

            if (addr < 0x10000UL) return;

            ulong alignedBase = addr > 0x10040UL ? ((addr - 0x40UL) & ~0xFUL) : addr;
            JumpToDissector(alignedBase);
        }

        private async Task BackgroundClimbForEntryAsync(WatchEntry entry)
        {
            if (!_session.Process.IsAttached || entry.CurrentAddress < 0x10000UL) return;

            try
            {
                CancellationToken ct = _sessionCts.Token;
                List<PointerChain> chains = await _session.PointerClimber.ClimbToStaticAsync(
                    entry.CurrentAddress,
                    AppSettings.Current.MaxPointerDepth,
                    AppSettings.Current.MaxPointerOffset,
                    512,
                    null,
                    ct);

                if (ct.IsCancellationRequested) return;

                if (chains.Count > 0 && !IsDisposed && IsHandleCreated)
                {
                    BeginInvoke((Action)(() =>
                    {
                        lock (entry.SyncRoot) entry.PointerChains = chains;
                        _session.ProfileDirty = true;
                        _session.SaveProfile();
                        RefreshWatchGrid();
                        UpdateRailInfo();
                        SetStatus($"AUTO-POINTER COMPLETE FOR '{entry.Label}'  |  {chains.Count} PORTABLE CHAIN(S) SAVED", 100);
                    }));
                }
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
            }
        }

        private void OnWatchdogEntriesUpdated()
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)UpdateWatchGridLiveCells);
        }

        private void OnTargetProcessExited()
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)(() =>
            {
                DetachFromGame();
                SetStatus("TARGET GAME EXITED  |  TABLE SAVED", 0);
            }));
        }

        private void OnSessionHotkeyTriggered(WatchEntry entry, string description)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)(() =>
            {
                UpdateWatchGridLiveCells();
                UpdateUndoButtons();
                SetStatus(description, 100);
            }));
        }

        private void SyncGlobalActionHotkeys()
        {
            ByteToolsSettings s = AppSettings.Current;
            _session.Hotkeys.UpdateGlobalBindings(new (string ActionId, string Hotkey)[]
            {
                ("overlay_toggle", s.OverlayToggleHotkey),
                ("scan_unknown", s.ScanHotkeyUnknownInitial),
                ("scan_increased", s.ScanHotkeyIncreased),
                ("scan_decreased", s.ScanHotkeyDecreased),
                ("scan_changed", s.ScanHotkeyChanged),
                ("scan_unchanged", s.ScanHotkeyUnchanged),
                ("scan_reset", s.ScanHotkeyReset)
            });
        }

        private void OnGlobalActionHotkeyPressed(string actionId)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)(async () => await HandleGlobalActionHotkeyAsync(actionId)));
        }

        private async Task HandleGlobalActionHotkeyAsync(string actionId)
        {
            if (actionId == "overlay_toggle")
            {
                ToggleOverlayMode();
                return;
            }

            if (actionId == "scan_reset")
            {
                if (_opRunning) return;
                ResetScannerUi();
                PlayHotkeyFeedbackBeep(660, 45);
                return;
            }

            if (!_session.Process.IsAttached || _opRunning) return;

            if (actionId == "scan_unknown")
            {
                cmbCompareMode.SelectedIndex = 6;
                PlayHotkeyFeedbackBeep(880, 45);
                await RunFirstScanAsync();
                PlayHotkeyFeedbackBeep(1180, 50);
                return;
            }

            if (!_session.Scanner.HasResults)
            {
                SetStatus("RUN UNKNOWN INITIAL SCAN FIRST", 0);
                PlayHotkeyFeedbackBeep(340, 70);
                return;
            }

            int compareIndex = actionId switch
            {
                "scan_decreased" => 1,
                "scan_increased" => 2,
                "scan_changed" => 3,
                "scan_unchanged" => 4,
                _ => -1
            };

            if (compareIndex < 0) return;

            cmbCompareMode.SelectedIndex = compareIndex;
            PlayHotkeyFeedbackBeep(960, 40);
            await RunNextScanAsync();
            PlayHotkeyFeedbackBeep(1260, 45);
        }

        private static void PlayHotkeyFeedbackBeep(int freq, int durationMs)
        {
            if (!AppSettings.Current.HotkeyAudioFeedback) return;
            _ = Task.Run(() =>
            {
                try { Console.Beep(freq, durationMs); } catch { }
            });
        }

        private void ToggleOverlayMode()
        {
            if (_overlayMode)
            {
                ExitOverlayMode(sendToBack: true);
                return;
            }

            if (!_session.Process.IsAttached)
                return;

            _overlayMode = true;
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;

            TopMost = true;
            Opacity = Math.Clamp(AppSettings.Current.OverlayOpacityPercent, 30, 100) / 100.0;
            EnsureOverlayBar();
            _overlayBar!.OpacityPercent = AppSettings.Current.OverlayOpacityPercent;
            _overlayBar.IsExpanded = AppSettings.Current.OverlayOpacityExpanded;
            _overlayBar.AnchorToOwner(this);
            if (!_overlayBar.Visible)
                _overlayBar.Show(this);

            BringToFront();
            Activate();
            SetStatus($"OVERLAY MODE ON ({AppSettings.Current.OverlayOpacityPercent}%)", 100);
            PlayHotkeyFeedbackBeep(1040, 45);
        }

        private void ExitOverlayMode(bool sendToBack)
        {
            if (!_overlayMode) return;

            _overlayMode = false;
            TopMost = false;
            Opacity = 1.0;
            if (_overlayBar is not null && !_overlayBar.IsDisposed && _overlayBar.Visible)
                _overlayBar.Hide();

            if (sendToBack)
                SendToBack();

            SetStatus("OVERLAY MODE OFF", 0);
            PlayHotkeyFeedbackBeep(620, 45);
        }

        private void CheckOverlayForeground()
        {
            if (!_overlayMode) return;

            if (!_session.Process.IsAttached)
            {
                ExitOverlayMode(sendToBack: false);
                return;
            }

            nint fg = GetForegroundWindow();
            if (fg == nint.Zero) return;

            GetWindowThreadProcessId(fg, out uint fgPid);
            if (fgPid == 0) return;

            if (fgPid != (uint)Environment.ProcessId && fgPid != (uint)_session.Process.Pid)
            {
                ExitOverlayMode(sendToBack: false);
            }
        }

        private void EnsureOverlayBar()
        {
            if (_overlayBar is not null && !_overlayBar.IsDisposed) return;

            _overlayBar = new OverlayOpacityBar(
                AppSettings.Current.OverlayOpacityPercent,
                AppSettings.Current.OverlayOpacityExpanded);

            _overlayBar.OpacityPercentChanged += pct =>
            {
                AppSettings.Current.OverlayOpacityPercent = pct;
                if (_overlayMode) Opacity = pct / 100.0;
                AppSettings.Save();
            };

            _overlayBar.ExpandedStateChanged += expanded =>
            {
                AppSettings.Current.OverlayOpacityExpanded = expanded;
                AppSettings.Save();
            };
        }

        private void RepositionOverlayBar()
        {
            if (!_overlayMode || _overlayBar is null || _overlayBar.IsDisposed) return;

            if (WindowState == FormWindowState.Minimized)
            {
                if (_overlayBar.Visible) _overlayBar.Hide();
                return;
            }

            if (!_overlayBar.Visible)
                _overlayBar.Show(this);

            _overlayBar.AnchorToOwner(this);
        }

        private void RefreshWatchGroupFilterOptions()
        {
            string prev = cmbWatchGroupFilter.SelectedItem?.ToString() ?? "[ALL GROUPS]";
            var groups = _session.Watchdog.GetSnapshot()
                .Select(e => string.IsNullOrWhiteSpace(e.Group) ? "General" : e.Group.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g, StringComparer.OrdinalIgnoreCase)
                .ToList();

            _syncingGroupFilter = true;
            try
            {
                cmbWatchGroupFilter.Items.Clear();
                cmbWatchGroupFilter.Items.Add("[ALL GROUPS]");
                foreach (string g in groups) cmbWatchGroupFilter.Items.Add(g);

                int idx = cmbWatchGroupFilter.Items.IndexOf(prev);
                cmbWatchGroupFilter.SelectedIndex = idx >= 0 ? idx : 0;
            }
            finally
            {
                _syncingGroupFilter = false;
            }
        }

        private void RefreshWatchGrid()
        {
            var selectedIds = GetSelectedWatchEntries().Select(e => e.Id).ToHashSet();
            IReadOnlyList<WatchEntry> all = _session.Watchdog.GetSnapshot();
            string filterGroup = cmbWatchGroupFilter.SelectedItem?.ToString() ?? "[ALL GROUPS]";
            bool filterActive = !string.IsNullOrWhiteSpace(filterGroup) && filterGroup != "[ALL GROUPS]";

            gridWatch.SuspendLayout();
            gridWatch.Rows.Clear();

            int portableCount = 0;
            for (int i = 0; i < all.Count; i++)
            {
                WatchEntry e = all[i];
                if (e.IsPortable) portableCount++;

                string grp = string.IsNullOrWhiteSpace(e.Group) ? "General" : e.Group;
                if (filterActive && !grp.Equals(filterGroup, StringComparison.OrdinalIgnoreCase))
                    continue;

                bool isScript = !string.IsNullOrWhiteSpace(e.CeScript) && e.CurrentAddress < 0x10000UL;
                bool scriptOn = isScript && _session.ScriptRunner.IsScriptActive(e.Id);

                string lockTxt = isScript ? (scriptOn ? "ACTIVE" : "OFF") : (e.Frozen ? "FROZEN" : "OPEN");
                string valTxt = isScript ? (scriptOn ? "SCRIPT ON" : "SCRIPT") : e.CurrentValue;
                string typeTxt = isScript
                    ? "ASM"
                    : (e.IsBitField ? $"BIT{e.BitIndex}" : ValueCodec.GetShortTypeName(e.ValueType));
                string statusTxt = isScript
                    ? (scriptOn ? "INJECTED" : "READY")
                    : (e.FreezePausedByWatchdog
                        ? "PAUSED"
                        : (e.CurrentAddress < 0x10000UL ? "LOST" : (e.Verified ? "OK" : "LIVE")));

                int r = gridWatch.Rows.Add(
                    lockTxt,
                    grp,
                    e.Label,
                    typeTxt,
                    valTxt,
                    string.IsNullOrWhiteSpace(e.Hotkey) ? "-" : e.Hotkey,
                    isScript ? "AUTO ASM" : e.AddressHex,
                    e.PersistenceSummary,
                    statusTxt);

                DataGridViewRow row = gridWatch.Rows[r];
                row.Tag = e;
                row.Cells[0].Style.ForeColor = (e.Frozen || scriptOn) ? BTPalette.Emerald : BTPalette.TextDim;
                row.Cells[3].Style.ForeColor = e.IsBitField ? BTPalette.Amber : BTPalette.TextSub;
                row.Cells[5].Style.ForeColor = string.IsNullOrWhiteSpace(e.Hotkey) ? BTPalette.TextDim : BTPalette.Amber;
                row.Cells[7].Style.ForeColor = (e.IsPortable || isScript) ? BTPalette.Emerald : BTPalette.TextSub;
                row.Cells[8].Style.ForeColor = statusTxt switch
                {
                    "OK" or "INJECTED" => BTPalette.Emerald,
                    "PAUSED" or "READY" => BTPalette.Amber,
                    "LOST" => BTPalette.Danger,
                    _ => BTPalette.ScarletRed
                };

                if (selectedIds.Contains(e.Id))
                    row.Selected = true;
            }

            gridWatch.ResumeLayout();
            lblTableSummary.Text = $"{all.Count} STATS  |  {portableCount} PORTABLE";
            SyncWatchEditorFromSelection();
        }

        private void UpdateWatchGridLiveCells()
        {
            if (!pnlPageWatch.Visible || gridWatch.Rows.Count == 0) return;

            for (int i = 0; i < gridWatch.Rows.Count; i++)
            {
                if (gridWatch.Rows[i].Tag is not WatchEntry e) continue;

                string id, ceScript, curVal, addrHex, persist;
                ulong curAddr;
                bool frozen, paused, verified;

                lock (e.SyncRoot)
                {
                    id = e.Id;
                    ceScript = e.CeScript;
                    curAddr = e.CurrentAddress;
                    frozen = e.Frozen;
                    paused = e.FreezePausedByWatchdog;
                    verified = e.Verified;
                    curVal = e.CurrentValue;
                    addrHex = e.AddressHex;
                    persist = e.PersistenceSummary;
                }

                bool isScript = !string.IsNullOrWhiteSpace(ceScript) && curAddr < 0x10000UL;
                if (isScript)
                {
                    bool scriptOn = _session.ScriptRunner.IsScriptActive(id);
                    gridWatch.Rows[i].Cells[0].Value = scriptOn ? "ACTIVE" : "OFF";
                    gridWatch.Rows[i].Cells[0].Style.ForeColor = scriptOn ? BTPalette.Emerald : BTPalette.TextDim;
                    gridWatch.Rows[i].Cells[4].Value = scriptOn ? "SCRIPT ON" : "SCRIPT";
                    gridWatch.Rows[i].Cells[8].Value = scriptOn ? "INJECTED" : "READY";
                    continue;
                }

                string lockTxt = frozen ? "FROZEN" : "OPEN";
                string statusTxt = paused ? "PAUSED" : (curAddr < 0x10000UL ? "LOST" : (verified ? "OK" : "LIVE"));

                gridWatch.Rows[i].Cells[0].Value = lockTxt;
                gridWatch.Rows[i].Cells[0].Style.ForeColor = frozen ? BTPalette.Emerald : BTPalette.TextDim;
                gridWatch.Rows[i].Cells[4].Value = curVal;
                gridWatch.Rows[i].Cells[6].Value = addrHex;
                gridWatch.Rows[i].Cells[7].Value = persist;
                gridWatch.Rows[i].Cells[8].Value = statusTxt;
            }
        }

        private List<WatchEntry> GetSelectedWatchEntries()
        {
            return gridWatch.SelectedRows
                .Cast<DataGridViewRow>()
                .OrderBy(r => r.Index)
                .Select(r => r.Tag as WatchEntry)
                .Where(e => e is not null)
                .Cast<WatchEntry>()
                .ToList();
        }

        private WatchEntry? GetSelectedWatchEntry()
        {
            if (gridWatch.CurrentRow is not null && gridWatch.CurrentRow.Selected && gridWatch.CurrentRow.Tag is WatchEntry cur)
                return cur;
            return GetSelectedWatchEntries().FirstOrDefault();
        }

        private void SyncWatchEditorFromSelection()
        {
            WatchEntry? entry = GetSelectedWatchEntry();
            if (entry is null) return;

            txtWatchGroup.Text = string.IsNullOrWhiteSpace(entry.Group) ? "General" : entry.Group;
            txtWatchLabel.Text = entry.Label;
            txtWatchValue.Text = entry.Frozen && !string.IsNullOrWhiteSpace(entry.FrozenValue)
                ? entry.FrozenValue
                : entry.CurrentValue;
            hkWatchEntry.Hotkey = entry.Hotkey;
            cmbHotkeyAction.SelectedIndex = entry.HotkeyAction switch
            {
                HotkeyActionType.SetValue => 1,
                HotkeyActionType.AddValue => 2,
                _ => 0
            };
            txtHotkeyStep.Text = entry.HotkeyStep.ToString("0.##", CultureInfo.InvariantCulture);
            txtPtrTargetAddr.Text = entry.CurrentAddress >= 0x10000UL ? entry.AddressHex : string.Empty;

            bool hasScript = !string.IsNullOrWhiteSpace(entry.CeScript);
            btnRunCtScript.Enabled = hasScript;
            btnRunCtScript.Text = hasScript && _session.ScriptRunner.IsScriptActive(entry.Id)
                ? "DISABLE SCRIPT"
                : "TOGGLE SCRIPT";
        }

        private void ApplyWatchMetadataAndHotkey()
        {
            List<WatchEntry> selected = GetSelectedWatchEntries();
            if (selected.Count == 0)
            {
                SetStatus("SELECT A STAT ROW FIRST", 0);
                return;
            }

            string grp = txtWatchGroup.Text.Trim();
            if (string.IsNullOrWhiteSpace(grp)) grp = "General";

            HotkeyActionType action = cmbHotkeyAction.SelectedIndex switch
            {
                1 => HotkeyActionType.SetValue,
                2 => HotkeyActionType.AddValue,
                _ => HotkeyActionType.ToggleFreeze
            };

            double step = ValueCodec.TryParseDouble(txtHotkeyStep.Text, out double parsedStep) ? parsedStep : 100.0;

            foreach (WatchEntry e in selected)
            {
                lock (e.SyncRoot)
                {
                    e.Group = grp;
                    if (selected.Count == 1)
                    {
                        string newLabel = txtWatchLabel.Text.Trim();
                        if (!string.IsNullOrWhiteSpace(newLabel)) e.Label = newLabel;
                        e.Hotkey = hkWatchEntry.Hotkey;
                    }
                    e.HotkeyAction = action;
                    e.HotkeyStep = step;
                }
            }

            _session.ProfileDirty = true;
            _session.SaveProfile();
            _session.SyncHotkeys();
            RefreshWatchGroupFilterOptions();
            RefreshWatchGrid();
            SetStatus($"UPDATED METADATA / HOTKEY FOR {selected.Count} STAT(S)", 100);
        }

        private void ApplyWatchEditorValue()
        {
            if (!EnsureAttached()) return;
            List<WatchEntry> selected = GetSelectedWatchEntries();
            if (selected.Count == 0) return;

            if (selected.Count == 1)
            {
                string newLabel = txtWatchLabel.Text.Trim();
                if (!string.IsNullOrWhiteSpace(newLabel)) selected[0].Label = newLabel;
                string newGroup = txtWatchGroup.Text.Trim();
                if (!string.IsNullOrWhiteSpace(newGroup)) selected[0].Group = newGroup;
            }

            string valText = txtWatchValue.Text.Trim();
            double parsed;
            if (valText.Equals("true", StringComparison.OrdinalIgnoreCase)) parsed = 1;
            else if (valText.Equals("false", StringComparison.OrdinalIgnoreCase)) parsed = 0;
            else if (!ValueCodec.TryParseDouble(valText, out parsed))
            {
                SetStatus("ENTER A VALID NUMBER (OR 0 / 1 FOR BITFIELDS)", 0);
                return;
            }

            var targetIds = selected.Select(e => e.Id).ToHashSet();
            var selectedLabels = selected.Select(e => e.Label).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var targets = _session.Watchdog.GetSnapshot()
                .Where(e => targetIds.Contains(e.Id) || (selected.Count == 1 && selectedLabels.Contains(e.Label)))
                .ToList();

            int writtenCount = _session.WriteEntryValue(targets, parsed);
            UpdateUndoButtons();

            if (writtenCount > 0)
            {
                RefreshWatchGroupFilterOptions();
                RefreshWatchGrid();
                SetStatus($"WROTE {valText} TO {writtenCount} STAT(S) (UNDO SAVED)", 100);
            }
            else
            {
                SetStatus("WRITE FAILED  |  TRY HEAL ALL OR AUTO PERSIST", 0);
            }
        }

        private void UndoLastMemoryWrite()
        {
            if (!EnsureAttached()) return;

            if (_session.EditHistory.UndoLast(out MemoryEditSnapshot? snap) && snap is not null)
            {
                UpdateUndoButtons();
                RefreshWatchGrid();
                if (pnlPageDissect.Visible && pnlDissectUeContainer.Visible)
                    RefreshUeTreeVisibleNodes(forceAllLoaded: true);
                if (pnlPageDissect.Visible && pnlDissectUnityContainer.Visible)
                    RefreshUnityTreeVisibleNodes(forceAllLoaded: true);
                SetStatus($"UNDID '{snap.Label}' (0x{snap.Address:X}): {snap.AfterText} -> {snap.BeforeText}", 100);
            }
            else
            {
                SetStatus("NO MEMORY WRITES TO UNDO", 0);
            }
        }

        private void RestoreAllMemoryWrites()
        {
            if (!EnsureAttached()) return;

            int restored = _session.EditHistory.RestoreAll();
            UpdateUndoButtons();
            RefreshWatchGrid();
            if (pnlPageDissect.Visible && pnlDissectUeContainer.Visible)
                RefreshUeTreeVisibleNodes(forceAllLoaded: true);
            if (pnlPageDissect.Visible && pnlDissectUnityContainer.Visible)
                RefreshUnityTreeVisibleNodes(forceAllLoaded: true);
            SetStatus(
                restored > 0
                    ? $"RESTORED {restored} MEMORY EDIT(S) BACK TO ORIGINAL VALUES"
                    : "NO EDITED VALUES TO RESTORE",
                restored > 0 ? 100 : 0);
        }

        private void UpdateUndoButtons()
        {
            int count = _session.EditHistory.Count;
            btnUndoWrite.Enabled = count > 0;
            btnRestoreAllWrites.Enabled = count > 0;
            btnUndoWrite.Text = count > 0 ? $"UNDO ({count})" : "UNDO WRITE";
        }

        private void ToggleSelectedWatchFreezeOrScript()
        {
            List<WatchEntry> selected = GetSelectedWatchEntries();
            if (selected.Count == 0) return;

            if (selected.Count == 1 && !string.IsNullOrWhiteSpace(selected[0].CeScript) && selected[0].CurrentAddress < 0x10000UL)
            {
                ToggleSelectedCtScript();
                return;
            }

            bool nextFrozen = !selected.All(e => e.Frozen);
            string typedText = txtWatchValue.Text.Trim();
            bool hasTypedVal = ValueCodec.TryParseDouble(typedText, out double parsedTyped);

            var targetIds = selected.Select(e => e.Id).ToHashSet();
            var selectedLabels = selected.Select(e => e.Label).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var targets = _session.Watchdog.GetSnapshot()
                .Where(e => targetIds.Contains(e.Id) || (selected.Count == 1 && selectedLabels.Contains(e.Label)))
                .ToList();

            foreach (WatchEntry t in targets)
            {
                lock (t.SyncRoot)
                {
                    t.Frozen = nextFrozen;
                    if (nextFrozen)
                    {
                        if (t.IsBitField)
                        {
                            t.FrozenValue = hasTypedVal && selected.Count == 1
                                ? (Math.Abs(parsedTyped) > 0.0001 ? "1" : "0")
                                : (t.CurrentValue is "1" or "0" ? t.CurrentValue : "0");
                        }
                        else if (hasTypedVal && selected.Count == 1)
                        {
                            string formatted = ValueCodec.FormatNumber(t.ValueType, parsedTyped);
                            t.FrozenValue = formatted;
                            if (t.MaxSanity.HasValue && parsedTyped > t.MaxSanity.Value) t.MaxSanity = parsedTyped * 10;
                            if (t.MinSanity.HasValue && parsedTyped < t.MinSanity.Value) t.MinSanity = parsedTyped - 10000;
                        }
                        else if (ValueCodec.TryParseDouble(t.CurrentValue, out _))
                        {
                            t.FrozenValue = t.CurrentValue;
                        }
                    }
                }
            }

            _session.ProfileDirty = true;
            _session.SaveProfile();
            RefreshWatchGrid();

            SetStatus(
                nextFrozen ? $"FROZEN {targets.Count} STAT(S)" : $"UNFROZEN {targets.Count} STAT(S)",
                100);
        }

        private void ToggleSelectedCtScript()
        {
            if (!EnsureAttached()) return;
            WatchEntry? entry = GetSelectedWatchEntry();
            if (entry is null || string.IsNullOrWhiteSpace(entry.CeScript))
            {
                SetStatus("SELECT AN AUTO ASSEMBLER (.CT) SCRIPT ROW FIRST", 0);
                return;
            }

            if (entry.RequiresApproval)
            {
                string preview = entry.CeScript.Length > 1200
                    ? entry.CeScript[..1200] + "\r\n... (truncated)"
                    : entry.CeScript;
                DialogResult approve = MessageBox.Show(
                    $"This imported script ('{entry.Label}') will patch executable memory in the target process.\n\n" +
                    $"Preview:\n{preview}\n\nApprove and run it?",
                    "Approve Imported Script",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (approve != DialogResult.Yes) return;
                lock (entry.SyncRoot) entry.RequiresApproval = false;
                _session.ProfileDirty = true;
                _session.SaveProfile(force: true);
            }

            bool ok = _session.ToggleScriptEntry(entry, out _, out string msg);
            RefreshWatchGrid();
            SetStatus(msg, ok ? 100 : 0);

            if (!ok)
            {
                txtAaScript.Text = entry.CeScript;
                if (!tglProMode.Checked) tglProMode.Checked = true;
            }
        }

        private void RemoveSelectedWatchEntry()
        {
            List<WatchEntry> selected = GetSelectedWatchEntries();
            if (selected.Count == 0) return;

            foreach (WatchEntry entry in selected)
            {
                if (_session.ScriptRunner.IsScriptActive(entry.Id))
                    _session.ScriptRunner.DisableScript(entry.Id, out _);

                _session.CaveManager.RemoveForEntry(entry.Id);
                _session.Watchdog.RemoveEntry(entry.Id);
                _session.ActiveProfile?.Entries.RemoveAll(e => e.Id == entry.Id);
            }

            _session.ProfileDirty = true;
            _session.SaveProfile();
            _session.SyncHotkeys();
            RefreshWatchGroupFilterOptions();
            RefreshWatchGrid();
            UpdateRailInfo();
            SetStatus(
                selected.Count == 1 ? $"REMOVED '{selected[0].Label}'" : $"REMOVED {selected.Count} SAVED STATS",
                100);
        }

        private async Task TraceSelectedWatchWriterAsync()
        {
            if (!EnsureAttached()) return;
            WatchEntry? entry = GetSelectedWatchEntry();
            if (entry is null || entry.CurrentAddress < 0x10000UL)
            {
                SetStatus("SELECT A LIVE STAT IN THE CHEAT TABLE FIRST", 0);
                return;
            }

            if (!tglProMode.Checked) tglProMode.Checked = true;
            txtCodeWatchAddr.Text = entry.AddressHex;
            cmbCodeWatchMode.SelectedIndex = 0;
            navCodeLab.Selected = true;

            await StartCodeWatchAsync();
        }

        private void OpenSelectedWatchInDissector()
        {
            if (!EnsureAttached()) return;
            WatchEntry? entry = GetSelectedWatchEntry();
            if (entry is null || entry.CurrentAddress < 0x10000UL)
            {
                SetStatus("SELECT A LIVE STAT IN THE CHEAT TABLE FIRST", 0);
                return;
            }

            ulong alignedBase = entry.CurrentAddress > 0x10040UL
                ? ((entry.CurrentAddress - 0x40UL) & ~0xFUL)
                : entry.CurrentAddress;
            JumpToDissector(alignedBase);
        }

        private async Task AutoPersistSelectedWatchAsync()
        {
            if (!EnsureAttached()) return;
            if (_opRunning)
            {
                SetStatus("WAIT FOR CURRENT OPERATION TO FINISH OR CLICK CANCEL", 0);
                return;
            }

            WatchEntry? entry = GetSelectedWatchEntry();
            if (entry is null && gridWatch.Rows.Count > 0)
            {
                gridWatch.Rows[0].Selected = true;
                entry = gridWatch.Rows[0].Tag as WatchEntry;
            }

            if (entry is null || entry.CurrentAddress < 0x10000UL)
            {
                SetStatus("SELECT A LIVE STAT IN CHEAT TABLE FIRST", 0);
                return;
            }

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();

            try
            {
                var (ok, msg, climbResults) = await _session.AutoPersistEntryAsync(
                    entry, numPtrDepth.Value, numPtrOffset.Value, progress, cts.Token);

                if (climbResults is not null)
                {
                    _lastPointerResults = climbResults;
                    RenderPointerGrid();
                }

                RefreshWatchGrid();
                UpdateRailInfo();
                SetStatus(msg, ok ? 100 : 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"PERSIST ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task MakeTablePortableAsync()
        {
            if (!EnsureAttached() || _opRunning) return;
            if (_session.ActiveProfile is null || _session.Watchdog.GetSnapshot().Count == 0)
            {
                SetStatus("NO STATS IN CHEAT TABLE TO MAKE PORTABLE", 0);
                return;
            }

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                var (upgraded, already, stillDynamic) = await _session.MakeTablePortableAsync(
                    numPtrDepth.Value, numPtrOffset.Value, progress, cts.Token);

                RefreshWatchGrid();
                UpdateRailInfo();
                SetStatus(
                    $"PORTABLE BUILD COMPLETE  |  UPGRADED: {upgraded}, PORTABLE: {already + upgraded}, DYNAMIC: {stillDynamic}",
                    100);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"MAKE PORTABLE ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task HealAllWatchPointersAsync()
        {
            if (!EnsureAttached() || _session.ActiveProfile is null || _opRunning) return;

            if (_session.Reflection.IsReady)
                _session.Reflection.RefreshPlayerAnchorsLive();
            if (_session.UnityReflection.IsReady)
                _session.UnityReflection.DiscoverSingletons(2000, CancellationToken.None);

            WatchEntry? selected = GetSelectedWatchEntry();
            if (selected is null && gridWatch.Rows.Count > 0)
            {
                gridWatch.Rows[0].Selected = true;
                selected = gridWatch.Rows[0].Tag as WatchEntry;
            }

            if (selected is not null && selected.CodeHook is not null && !string.IsNullOrWhiteSpace(selected.CodeHook.Pattern))
            {
                if (_session.CaveManager.HasActiveCave(selected.Id))
                {
                    if (_session.CaveManager.TryReadCapturedAddress(selected.Id, out ulong liveCaveAddr))
                    {
                        selected.CurrentAddress = liveCaveAddr;
                        selected.FreezePausedByWatchdog = false;
                        if (_session.Process.ReadValue(liveCaveAddr, selected.ValueType, out double v, out _))
                        {
                            selected.CurrentValue = ValueCodec.FormatNumber(selected.ValueType, v);
                            if (!selected.Frozen) selected.FrozenValue = selected.CurrentValue;
                        }
                        RefreshWatchGrid();
                        SetStatus($"LIVE CAVE SYNCED '{selected.Label}' AT 0x{liveCaveAddr:X}", 100);
                    }
                    else
                    {
                        SetStatus($"LIVE CAVE ACTIVE FOR '{selected.Label}'  |  CHANGE VALUE ONCE IN-GAME", 100);
                    }
                    return;
                }

                if (_session.CaveManager.InstallForEntry(selected, out string caveMsg))
                {
                    SetStatus($"{caveMsg}  |  CHANGE VALUE ONCE IN-GAME", 100);
                    return;
                }

                string typedText = txtWatchValue.Text.Trim();
                double? hint = ValueCodec.TryParseDouble(typedText, out double parsed) && Math.Abs(parsed) > 0.0001
                    ? parsed
                    : null;

                var progress = CreateProgress();
                CancellationTokenSource cts = BeginOperation();
                try
                {
                    var (addr, msg) = await _session.CodeTracker.ReacquireAddressAsync(
                        selected, hint, 30, progress, cts.Token);

                    if (addr >= 0x10000UL)
                    {
                        selected.CurrentAddress = addr;
                        selected.FreezePausedByWatchdog = false;
                        if (_session.Process.ReadValue(addr, selected.ValueType, out double liveVal, out _))
                        {
                            selected.CurrentValue = ValueCodec.FormatNumber(selected.ValueType, liveVal);
                            selected.FrozenValue = selected.CurrentValue;
                        }
                        _session.ProfileDirty = true;
                        _session.SaveProfile();
                        RefreshWatchGrid();
                    }

                    SetStatus(msg, addr >= 0x10000UL ? 100 : 0);
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                    SetStatus($"RE-LOCK ERROR: {ex.Message}", 0);
                }
                finally
                {
                    EndOperation();
                }
                return;
            }

            string fallbackText = txtWatchValue.Text.Trim();
            bool hasTypedNumber = ValueCodec.TryParseDouble(fallbackText, out double typedVal);

            if (selected is not null && !selected.IsBitField && selected.PointerChains.Count > 1 && hasTypedNumber)
            {
                int totalBefore = selected.PointerChains.Count;
                int matched = _session.PointerClimber.FilterChainsByValue(selected, typedVal, !fallbackText.Contains('.'));
                if (matched > 0)
                {
                    _session.ProfileDirty = true;
                    _session.SaveProfile();
                    RefreshWatchGrid();
                    SetStatus($"SYNCED '{selected.Label}' TO {fallbackText}  |  {matched}/{totalBefore} PERMANENT CHAIN(S) SURVIVED", 100);
                    return;
                }

                SetStatus($"0 OF {totalBefore} CHAINS MATCHED {fallbackText}  |  USE AUTO PERSIST FOR UE5", 0);
                return;
            }

            var (healed, reflHealed, offsetsUpdated) = _session.HealActiveProfile();
            RefreshWatchGrid();
            string reflNote = reflHealed > 0 ? $" ({reflHealed} VIA REFLECTION{(offsetsUpdated ? ", OFFSETS UPDATED" : string.Empty)})" : string.Empty;
            SetStatus($"HEALED {healed}/{_session.ActiveProfile.Entries.Count} SAVED STATS{reflNote}", healed > 0 ? 100 : 0);
        }

        private void ImportTableDialog()
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Import ByteTools Table (.btt) or Cheat Engine Table (.ct)",
                Filter = "All Cheat Tables (*.btt;*.ct;*.json)|*.btt;*.ct;*.json|ByteTools Table (*.btt)|*.btt|Cheat Engine Table (*.ct)|*.ct|Profile JSON (*.json)|*.json",
                InitialDirectory = AppSettings.TablesDirectory
            };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;

            bool isAttached = _session.Process.IsAttached;
            string? attachedName = isAttached ? _session.Process.ProcessName : null;
            TableImportReport report = ProfileManager.ImportTable(ofd.FileName, attachedName, saveToVault: !isAttached);

            if (report.Profile is null)
            {
                SetStatus(report.Summary, 0);
                MessageBox.Show(report.Summary, "ByteTools Table Import", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int hookCount = report.Profile.Entries.Count(x => x.CodeHook is not null && !string.IsNullOrWhiteSpace(x.CodeHook.Pattern));
            int anchorCount = report.Profile.RootAnchors.Count;
            bool allowCaves = false;
            if (isAttached && (hookCount > 0 || anchorCount > 0))
            {
                DialogResult caveAsk = MessageBox.Show(
                    $"This imported table contains {anchorCount} root anchor(s) and {hookCount} code hook(s) that patch executable memory.\n\n" +
                    "Install those hooks automatically now?\n(No = load the table without installing hooks; Yes = approve & install)",
                    "Approve Imported Code Hooks",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Warning);
                if (caveAsk == DialogResult.Cancel) return;
                allowCaves = caveAsk == DialogResult.Yes;
                if (allowCaves)
                {
                    foreach (WatchEntry e in report.Profile.Entries)
                    {
                        if (string.IsNullOrWhiteSpace(e.CeScript))
                            e.RequiresApproval = false;
                    }
                }
            }

            if (isAttached)
            {
                bool merge = false;
                if (_session.ActiveProfile is not null && _session.ActiveProfile.Entries.Count > 0)
                {
                    DialogResult ask = MessageBox.Show(
                        $"Import '{report.Profile.GameName}' ({report.ImportedEntries} stats, {report.PortableEntries} portable).\n\n" +
                        "Yes = Merge into your current table\nNo = Replace current table",
                        "Import Cheat Table",
                        MessageBoxButtons.YesNoCancel,
                        MessageBoxIcon.Question);

                    if (ask == DialogResult.Cancel) return;
                    merge = ask == DialogResult.Yes;
                }

                ApplyLoadedProfile(report.Profile, merge, allowAutoInstallCaves: allowCaves);
                _session.ProfileDirty = true;
                _session.SaveProfile(force: true);
                RefreshProfilesGrid();
            }
            else
            {
                RefreshProfilesGrid();
                SetStatus(report.Summary, 100);
            }
        }

        private void ExportShareableTableDialog(bool asCheatEngineCt)
        {
            GameCheatProfile? target = _session.ActiveProfile;
            if (target is null && gridProfiles.SelectedRows.Count > 0)
                target = gridProfiles.SelectedRows[0].Tag as GameCheatProfile;

            if (target is null || target.Entries.Count == 0)
            {
                SetStatus("ADD STATS TO YOUR CHEAT TABLE BEFORE EXPORTING", 0);
                return;
            }

            _session.SaveProfile();

            int portableCount = target.PortableEntryCount;
            bool portableOnly = false;

            if (!asCheatEngineCt && portableCount > 0 && portableCount < target.Entries.Count)
            {
                DialogResult ask = MessageBox.Show(
                    $"{portableCount} of {target.Entries.Count} stats have portable pointers/anchors/hooks.\n\n" +
                    "Export ONLY portable entries so the table works cleanly on other PCs?\n(No = include all entries)",
                    "Share ByteTools Table (.btt)",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);

                if (ask == DialogResult.Cancel) return;
                portableOnly = ask == DialogResult.Yes;
            }

            using var sfd = new SaveFileDialog
            {
                Title = asCheatEngineCt ? "Export Cheat Engine Table (.CT)" : "Export Shareable ByteTools Table (.btt)",
                Filter = asCheatEngineCt
                    ? "Cheat Engine Table (*.CT)|*.CT"
                    : "ByteTools Table (*.btt)|*.btt|JSON Profile (*.json)|*.json",
                InitialDirectory = AppSettings.TablesDirectory,
                FileName = asCheatEngineCt
                    ? $"{target.ExecutableName}.CT"
                    : $"{target.ExecutableName}.btt"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            string author = !string.IsNullOrWhiteSpace(txtDefaultAuthor.Text)
                ? txtDefaultAuthor.Text.Trim()
                : AppSettings.Current.DefaultAuthorName;

            if (ProfileManager.ExportProfile(target, sfd.FileName, author, portableOnly))
            {
                SetStatus($"EXPORTED TABLE -> {Path.GetFileName(sfd.FileName)}", 100);
            }
        }

        private void ExportActiveOrSelectedProfileDialog()
        {
            GameCheatProfile? target = null;
            if (gridProfiles.SelectedRows.Count > 0)
                target = gridProfiles.SelectedRows[0].Tag as GameCheatProfile;
            target ??= _session.ActiveProfile;

            if (target is null)
            {
                SetStatus("SELECT A PROFILE OR ATTACH A GAME TO EXPORT", 0);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Title = "Export ByteTools Table (.btt) or Cheat Engine Table (.CT)",
                Filter = "ByteTools Table (*.btt)|*.btt|Cheat Engine Table (*.CT)|*.CT|Profile JSON (*.json)|*.json",
                InitialDirectory = AppSettings.TablesDirectory,
                FileName = $"{target.ExecutableName}.btt"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            if (ProfileManager.ExportProfile(target, sfd.FileName, AppSettings.Current.DefaultAuthorName, portableOnly: false))
            {
                SetStatus($"EXPORTED '{target.GameName}' TO {Path.GetFileName(sfd.FileName)}", 100);
            }
        }

        private void ApplyLoadedProfile(GameCheatProfile profile, bool mergeIntoActive, bool allowAutoInstallCaves = true)
        {
            var (rootCaves, healed, leafCaves, hashMismatch) = _session.LoadProfile(profile, mergeIntoActive, allowAutoInstallCaves);
            UpdateAnchorStatusMeta();
            RefreshWatchGroupFilterOptions();
            RefreshWatchGrid();
            UpdateRailInfo();
            RefreshProfilesGrid();
            navWatch.Selected = true;

            string mismatchNote = hashMismatch ? "  |  VERSION HASH DIFFERS (VERIFY VALUES)" : string.Empty;
            int total = _session.ActiveProfile?.Entries.Count ?? 0;
            SetStatus(
                $"LOADED '{profile.GameName}' ({rootCaves} ANCHOR, {healed}/{total} HEALED, {leafCaves} CAVE){mismatchNote}",
                100);
        }

        private void SwitchDissectorMode(bool showUeTree)
        {
            if (showUeTree) btnModeUeTree.Selected = true;
            else btnModeRawStruct.Selected = true;
        }

        private void OnDissectLiveTick()
        {
            if (!_session.Process.IsAttached || !pnlPageDissect.Visible) return;

            if (pnlDissectRawContainer.Visible)
                RefreshDissectorLive();
            else if (pnlDissectUeContainer.Visible && tglUeLiveRefresh.Checked)
                RefreshUeTreeVisibleNodes(forceAllLoaded: false);
            else if (pnlDissectUnityContainer.Visible && tglUnityLiveRefresh.Checked)
                RefreshUnityTreeVisibleNodes(forceAllLoaded: false);
        }

        private void UpdateUeReflectionStatusBadge()
        {
            if (!_session.Process.IsAttached)
            {
                lblUeReflectStatus.Text = "REFLECTION: STANDBY";
                lblUeReflectStatus.ForeColor = BTPalette.TextDim;
                return;
            }

            bool isUnity = _session.CurrentEngine.EngineType == GameEngineType.UnityMono ||
                           _session.CurrentEngine.EngineType == GameEngineType.UnityIL2CPP;

            if (isUnity)
            {
                if (_session.UnityReflection.IsReady)
                {
                    lblUeReflectStatus.Text = _session.UnityReflection.Layout.StatusMessage;
                    lblUeReflectStatus.ForeColor = BTPalette.Emerald;
                }
                else
                {
                    string uMsg = _session.UnityReflection.Layout.StatusMessage;
                    lblUeReflectStatus.Text = string.IsNullOrWhiteSpace(uMsg) || uMsg == "Not initialized"
                        ? "UNITY REFLECTION: NOT INITIALIZED (CLICK INIT / PROBE UNITY)"
                        : $"UNITY REFLECTION: {uMsg}";
                    lblUeReflectStatus.ForeColor = BTPalette.Amber;
                }
                return;
            }

            if (_session.Reflection.IsReady)
            {
                lblUeReflectStatus.Text = _session.Reflection.Layout.StatusMessage;
                lblUeReflectStatus.ForeColor = BTPalette.Emerald;
            }
            else
            {
                string msg = _session.Reflection.Layout.StatusMessage;
                lblUeReflectStatus.Text = string.IsNullOrWhiteSpace(msg) || msg == "Not initialized"
                    ? "UE REFLECTION: NOT INITIALIZED (CLICK INIT / PROBE UE)"
                    : $"UE REFLECTION: {msg}";
                lblUeReflectStatus.ForeColor = BTPalette.Amber;
            }
        }

        private async Task InitializeUeReflectionManualAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            CancellationTokenSource cts = BeginOperation();
            try
            {
                SetStatus("PROBING UNREAL ENGINE FNAMEPOOL / GOBJECTS / USTRUCT LAYOUT...", 25);

                ulong hintGNames = 0;
                ulong hintGObjects = 0;
                ulong hintGWorld = 0;

                try
                {
                    await _session.UnrealAnchor.DiscoverAsync(cts.Token);
                    var globals = await _session.EngineDetector.LocateUnrealGlobalsAsync(cts.Token);
                    hintGNames = globals.GNamesAddress;
                    hintGObjects = globals.GObjectsAddress;
                    _session.UnrealAnchor.TryResolveAnchor("UE:GWorld", out hintGWorld);
                }
                catch { }

                bool ok = await _session.Reflection.InitializeAsync(
                    hintGNames,
                    hintGObjects,
                    hintGWorld,
                    (msg, pct) =>
                    {
                        if (!IsDisposed && IsHandleCreated)
                            BeginInvoke((Action)(() => SetStatus(msg, pct)));
                    },
                    cts.Token);

                UpdateUeReflectionStatusBadge();
                UpdateAnchorStatusMeta();

                if (ok)
                {
                    SetStatus(_session.Reflection.Layout.StatusMessage, 100);
                    SwitchDissectorMode(showUeTree: true);
                    if (treeUeObjects.Nodes.Count == 0)
                    {
                        string startExpr = _session.Reflection.Layout.GEngineAddress >= 0x10000UL ? "[GEngine]" : "[GWorld]";
                        txtUeRootExpr.Text = startExpr;
                        OpenUeTreeResolved(startExpr);
                    }

                    if (_session.ActiveProfile is not null && _session.ActiveProfile.Entries.Count > 0)
                    {
                        _session.HealActiveProfile();
                        RefreshWatchGrid();
                    }
                }
                else
                {
                    SetStatus($"UE REFLECTION FAILED: {_session.Reflection.Layout.StatusMessage}", 0);
                }
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"UE REFLECTION ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task OpenUeTreeFromExpressionAsync(string expr)
        {
            if (!EnsureAttached()) return;

            if (!_session.Reflection.IsReady)
            {
                await InitializeUeReflectionManualAsync();
                if (!_session.Reflection.IsReady) return;
            }

            if (_session.ResolveAddressExpression(expr, out ulong rawAddr, out _, out _, out _, out _) &&
                _session.Reflection.BuildRootNode(rawAddr, expr.Trim()) is null)
            {
                await OpenUeObjectFromAddressAsync(rawAddr);
                return;
            }

            OpenUeTreeResolved(expr);
        }

        private async Task OpenUeObjectFromAddressAsync(ulong targetAddress)
        {
            if (!EnsureAttached() || targetAddress < 0x10000UL) return;

            if (!_session.Reflection.IsReady)
            {
                await InitializeUeReflectionManualAsync();
                if (!_session.Reflection.IsReady) return;
            }

            SetStatus($"IDENTIFYING OWNING UOBJECT FOR 0x{targetAddress:X}...", 35);

            UnrealOwnerHit? owner = await Task.Run(() => _session.Reflection.FindOwningUObject(targetAddress));
            if (owner is null)
            {
                SetStatus($"0x{targetAddress:X} DOES NOT LIE INSIDE A REFLECTED UOBJECT OR CONTAINER (TRY RAW STRUCT SPY / HEX VIEWER)", 0);
                return;
            }

            if (!tglProMode.Checked) tglProMode.Checked = true;
            navDissect.Selected = true;
            SwitchDissectorMode(showUeTree: true);

            string modName = string.Empty;
            ulong modOff = 0;
            bool reqDeref = false;

            if (string.IsNullOrWhiteSpace(owner.AnchorKey) &&
                _session.Reflection.TryFindStaticPointerTo(owner.ObjectAddress, out string foundMod, out ulong foundOff))
            {
                modName = foundMod;
                modOff = foundOff;
                reqDeref = true;
            }

            string label = !string.IsNullOrWhiteSpace(owner.AnchorKey)
                ? $"[{owner.AnchorKey}] {owner.ClassName}"
                : $"{owner.ClassName} ({owner.ObjectName})";

            txtUeRootExpr.Text = !string.IsNullOrWhiteSpace(owner.AnchorKey)
                ? $"[{owner.AnchorKey}]"
                : $"0x{owner.ObjectAddress:X}";

            UnrealTreeNode? rootModel = _session.Reflection.BuildRootNode(
                owner.ObjectAddress,
                label,
                owner.AnchorKey,
                modName,
                modOff,
                reqDeref);

            if (rootModel is null)
            {
                SetStatus($"COULD NOT BUILD UE TREE FOR OWNER 0x{owner.ObjectAddress:X}", 0);
                return;
            }

            treeUeObjects.BeginUpdate();
            try
            {
                treeUeObjects.Nodes.Clear();
                TreeNode rootTv = CreateWinFormsTreeNode(rootModel);
                treeUeObjects.Nodes.Add(rootTv);
                rootTv.Expand();
                treeUeObjects.SelectedNode = rootTv;
            }
            finally
            {
                treeUeObjects.EndUpdate();
            }

            _lastUePropQuery = string.Empty;
            _lastUePropMatchIdx = -1;
            SelectUePropertyByAddress(targetAddress, owner.PropertyName);
            SyncUeNodeEditor();
            SetStatus($"FOUND OWNER: {owner.Summary}", 100);
        }

        private void SelectUePropertyByAddress(ulong targetAddress, string containerHintProp = "")
        {
            if (treeUeObjects.Nodes.Count == 0) return;

            TreeNode? FindNode(TreeNodeCollection nodes, int depth)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    TreeNode tn = nodes[i];
                    if (tn.Tag is not UnrealTreeNode m) continue;

                    if (m.Address == targetAddress)
                        return tn;

                    if (depth < 3 && m.CanExpand)
                    {
                        bool drillStruct = m.Kind == UnrealPropertyKind.Struct &&
                                           targetAddress >= m.Address && targetAddress < m.Address + 0x800UL;
                        bool drillContainer = (m.Kind == UnrealPropertyKind.Array || m.Kind == UnrealPropertyKind.Map) &&
                                              !string.IsNullOrWhiteSpace(containerHintProp) &&
                                              m.Label.Equals(containerHintProp, StringComparison.OrdinalIgnoreCase);

                        if (drillStruct || drillContainer)
                        {
                            tn.Expand();
                            TreeNode? sub = FindNode(tn.Nodes, depth + 1);
                            if (sub is not null) return sub;
                        }
                    }
                }
                return null;
            }

            TreeNode rootTv = treeUeObjects.Nodes[0];
            TreeNode? match = FindNode(rootTv.Nodes, 0);
            if (match is not null)
            {
                treeUeObjects.SelectedNode = match;
                match.EnsureVisible();
                treeUeObjects.Focus();
            }
        }

        private void OpenUeTreeResolved(string expr)
        {
            if (!_session.Reflection.IsReady) return;

            _session.Reflection.RefreshPlayerAnchorsLive();

            if (!_session.ResolveAddressExpression(
                expr,
                out ulong addr,
                out string anchorKey,
                out string modName,
                out ulong modOff,
                out bool reqDeref))
            {
                SetStatus($"COULD NOT RESOLVE '{expr}' (TRY [GEngine], [GWorld], [UE:Pawn], OR HEX)", 0);
                return;
            }

            if (string.IsNullOrWhiteSpace(anchorKey) && string.IsNullOrWhiteSpace(modName))
            {
                if (_session.Reflection.TryFindStaticPointerTo(addr, out string foundMod, out ulong foundOff))
                {
                    modName = foundMod;
                    modOff = foundOff;
                    reqDeref = true;
                }
            }

            UnrealTreeNode? rootModel = _session.Reflection.BuildRootNode(
                addr, expr.Trim(), anchorKey, modName, modOff, reqDeref);

            if (rootModel is null)
            {
                SetStatus($"ADDRESS 0x{addr:X} IS NOT A VALID UOBJECT INSTANCE", 0);
                return;
            }

            SwitchDissectorMode(showUeTree: true);
            treeUeObjects.BeginUpdate();
            try
            {
                treeUeObjects.Nodes.Clear();
                TreeNode rootTv = CreateWinFormsTreeNode(rootModel);
                treeUeObjects.Nodes.Add(rootTv);
                rootTv.Expand();
                treeUeObjects.SelectedNode = rootTv;
            }
            finally
            {
                treeUeObjects.EndUpdate();
            }

            _lastUePropQuery = string.Empty;
            _lastUePropMatchIdx = -1;
            SetStatus($"OPENED UE TREE AT {expr.Trim()} -> 0x{addr:X} ({rootModel.OwnerClassName})", 100);
        }

        private TreeNode CreateWinFormsTreeNode(UnrealTreeNode model)
        {
            var tn = new TreeNode(model.FormatTreeText()) { Tag = model };
            ApplyUeTreeNodeColor(tn, model);

            if (model.CanExpand)
                tn.Nodes.Add(new TreeNode("Loading...") { Tag = null });

            return tn;
        }

        private static void ApplyUeTreeNodeColor(TreeNode tn, UnrealTreeNode model)
        {
            if (model.Kind == UnrealPropertyKind.Bool)
            {
                tn.ForeColor = model.ValueText.StartsWith("1", StringComparison.Ordinal)
                    ? BTPalette.Emerald
                    : BTPalette.Amber;
            }
            else if (model.Kind is UnrealPropertyKind.Object or UnrealPropertyKind.WeakObject or UnrealPropertyKind.Array or UnrealPropertyKind.Map or UnrealPropertyKind.Class)
            {
                tn.ForeColor = model.CanExpand ? BTPalette.ScarletRed : BTPalette.TextDim;
            }
            else if (model.Kind == UnrealPropertyKind.Struct)
            {
                tn.ForeColor = Color.FromArgb(196, 174, 255);
            }
            else if (model.Kind is UnrealPropertyKind.Name or UnrealPropertyKind.String)
            {
                tn.ForeColor = Color.FromArgb(180, 224, 188);
            }
            else
            {
                tn.ForeColor = BTPalette.Text;
            }
        }

        private void OnUeTreeBeforeExpand(object? sender, TreeViewCancelEventArgs e)
        {
            if (e.Node?.Tag is not UnrealTreeNode ueNode || ueNode.ChildrenLoaded)
                return;

            List<UnrealTreeNode> children = _session.Reflection.ExpandNode(ueNode, maxArrayElements: 128);

            treeUeObjects.BeginUpdate();
            try
            {
                e.Node.Nodes.Clear();
                if (children.Count == 0)
                {
                    e.Node.Nodes.Add(new TreeNode("(No reflected properties / empty)")
                    {
                        ForeColor = BTPalette.TextDim,
                        Tag = null
                    });
                }
                else
                {
                    for (int i = 0; i < children.Count; i++)
                        e.Node.Nodes.Add(CreateWinFormsTreeNode(children[i]));
                }
            }
            finally
            {
                treeUeObjects.EndUpdate();
            }
        }

        private void OnUeTreeNodeDoubleClick(object? sender, TreeNodeMouseClickEventArgs e)
        {
            if (e.Node?.Tag is not UnrealTreeNode ueNode) return;

            if (ueNode.Kind == UnrealPropertyKind.Bool && ueNode.IsEditable)
            {
                treeUeObjects.SelectedNode = e.Node;
                string nextBool = ueNode.ValueText.StartsWith("1", StringComparison.Ordinal) ? "0" : "1";
                WriteSelectedUeNodeValue(nextBool);
                return;
            }

            if (ueNode.IsEditable)
            {
                txtUeEditVal.Inner.Focus();
                txtUeEditVal.Inner.SelectAll();
            }
        }

        private void SyncUeNodeEditor()
        {
            if (treeUeObjects.SelectedNode?.Tag is not UnrealTreeNode node)
            {
                txtUeEditVal.Enabled = false;
                btnUeWriteVal.Enabled = false;
                lblUeNodeInfo.Text = "SELECT A NODE TO EDIT / SAVE";
                return;
            }

            _session.Reflection.RefreshNodeValue(node);
            treeUeObjects.SelectedNode.Text = node.FormatTreeText();
            ApplyUeTreeNodeColor(treeUeObjects.SelectedNode, node);

            txtUeEditVal.Enabled = node.IsEditable;
            btnUeWriteVal.Enabled = node.IsEditable;

            if (node.Kind == UnrealPropertyKind.Bool)
                txtUeEditVal.Text = node.ValueText.StartsWith("1", StringComparison.Ordinal) ? "1" : "0";
            else if (node.IsEditable)
                txtUeEditVal.Text = node.ValueText;
            else
                txtUeEditVal.Text = string.Empty;

            lblUeNodeInfo.Text = node.IsPackedBit
                ? $"BIT {node.BitIndex} (0x{node.BitMask:X2}) @ 0x{node.Address:X}"
                : $"0x{node.Address:X}  |  {node.OwnerClassName}";
        }

        private void WriteSelectedUeNodeValue(string? overrideText = null)
        {
            if (!EnsureAttached() || treeUeObjects.SelectedNode?.Tag is not UnrealTreeNode node)
                return;

            string val = overrideText ?? txtUeEditVal.Text;
            bool ok = _session.Reflection.WriteNodeValue(node, val, _session.EditHistory, out string msg);

            treeUeObjects.SelectedNode.Text = node.FormatTreeText();
            ApplyUeTreeNodeColor(treeUeObjects.SelectedNode, node);
            SyncUeNodeEditor();
            UpdateUndoButtons();
            SetStatus(msg, ok ? 100 : 0);
        }

        private void RefreshUeTreeVisibleNodes(bool forceAllLoaded)
        {
            if (!_session.Reflection.IsReady || treeUeObjects.Nodes.Count == 0) return;

            bool anyChanged = false;
            void Walk(TreeNodeCollection nodes)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    TreeNode tn = nodes[i];
                    if (tn.Tag is UnrealTreeNode model && (forceAllLoaded || tn.IsVisible))
                    {
                        bool couldExpandBefore = model.CanExpand;
                        _session.Reflection.RefreshNodeValue(model);
                        string nextText = model.FormatTreeText();

                        if (tn.Text != nextText)
                        {
                            if (!anyChanged)
                            {
                                treeUeObjects.BeginUpdate();
                                anyChanged = true;
                            }
                            tn.Text = nextText;
                            ApplyUeTreeNodeColor(tn, model);
                        }

                        if (!couldExpandBefore && model.CanExpand && !model.ChildrenLoaded && tn.Nodes.Count == 0)
                        {
                            if (!anyChanged)
                            {
                                treeUeObjects.BeginUpdate();
                                anyChanged = true;
                            }
                            tn.Nodes.Add(new TreeNode("Loading...") { Tag = null });
                        }
                    }

                    if (tn.IsExpanded && tn.Nodes.Count > 0)
                        Walk(tn.Nodes);
                }
            }

            try
            {
                Walk(treeUeObjects.Nodes);
            }
            finally
            {
                if (anyChanged) treeUeObjects.EndUpdate();
            }
        }

        private void FindNextUeProperty()
        {
            string query = txtUePropFilter.Text.Trim();
            if (string.IsNullOrEmpty(query) || treeUeObjects.Nodes.Count == 0)
            {
                SetStatus("EXPAND A UE OBJECT AND TYPE A PROPERTY NAME (E.G. bCanBeDamaged)", 0);
                return;
            }

            var matches = new List<TreeNode>();
            void Collect(TreeNodeCollection nodes)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    TreeNode tn = nodes[i];
                    if (tn.Tag is UnrealTreeNode m &&
                        (m.Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                         m.TypeLabel.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                         m.OwnerClassName.Contains(query, StringComparison.OrdinalIgnoreCase)))
                    {
                        matches.Add(tn);
                    }
                    if (tn.Nodes.Count > 0) Collect(tn.Nodes);
                }
            }

            Collect(treeUeObjects.Nodes);

            if (matches.Count == 0)
            {
                SetStatus($"NO LOADED PROPERTY MATCHED '{query}' (EXPAND PARENT OBJECTS FIRST)", 0);
                return;
            }

            if (!query.Equals(_lastUePropQuery, StringComparison.OrdinalIgnoreCase))
            {
                _lastUePropQuery = query;
                _lastUePropMatchIdx = 0;
            }
            else
            {
                _lastUePropMatchIdx = (_lastUePropMatchIdx + 1) % matches.Count;
            }

            TreeNode hit = matches[_lastUePropMatchIdx];
            treeUeObjects.SelectedNode = hit;
            hit.EnsureVisible();
            treeUeObjects.Focus();
            SetStatus($"MATCH {_lastUePropMatchIdx + 1}/{matches.Count}: {hit.Text}", 100);
        }

        private void AddSelectedUeNodeToWatchTable()
        {
            if (!EnsureAttached() || treeUeObjects.SelectedNode?.Tag is not UnrealTreeNode node)
            {
                SetStatus("SELECT A PROPERTY NODE IN THE UE TREE FIRST", 0);
                return;
            }

            if (node.Address < 0x10000UL)
            {
                SetStatus("SELECTED NODE DOES NOT HAVE A VALID LIVE ADDRESS", 0);
                return;
            }

            _session.EnsureProfileCreated();
            _session.Reflection.RefreshNodeValue(node);

            ScanValueType vt = node.IsPackedBit
                ? ScanValueType.Byte
                : (node.PropertyMeta?.ToScanValueType() ?? ScanValueType.Int32);

            string curVal = node.Kind == UnrealPropertyKind.Bool
                ? (node.ValueText.StartsWith("1", StringComparison.Ordinal) ? "1" : "0")
                : node.ValueText;

            PointerChain? chain = node.BuildPointerChain();

            var entry = new WatchEntry
            {
                Group = string.IsNullOrWhiteSpace(node.OwnerClassName) ? "Unreal" : node.OwnerClassName,
                Label = node.Label,
                ValueType = vt,
                BitMask = node.BitMask,
                BitIndex = node.BitIndex,
                CurrentAddress = node.Address,
                CurrentValue = curVal,
                FrozenValue = curVal,
                ReflectionPath = BuildFullUeTreePath(treeUeObjects.SelectedNode),
                Verified = true,
                MinSanity = node.IsPackedBit ? 0 : -1000000,
                MaxSanity = node.IsPackedBit ? 1 : 100000000
            };

            if (chain is not null)
                entry.PointerChains.Add(chain);

            _session.ActiveProfile!.Entries.Add(entry);
            _session.Watchdog.AddOrUpdateEntry(entry);
            _session.ProfileDirty = true;
            _session.SaveProfile();
            _session.SyncHotkeys();
            RefreshWatchGroupFilterOptions();
            RefreshWatchGrid();
            UpdateRailInfo();

            string bitNote = entry.IsBitField ? $" (BIT {entry.BitIndex}, MASK 0x{entry.BitMask:X2})" : string.Empty;
            string chainNote = entry.HasAnchoredReflectionPath ? $"  |  SELF-HEALING REFLECTION: {entry.ReflectionPath}" : (chain is not null ? $"  |  CHAIN: {chain.FormatChain()}" : "  |  RAW ADDRESS (RUN AUTO PERSIST)");
            SetStatus($"ADDED '{entry.Label}'{bitNote} TO CHEAT TABLE{chainNote}", 100);
        }

        private static string BuildFullUeTreePath(TreeNode node)
        {
            var parts = new List<string>();
            TreeNode? cur = node;
            string rootAnchor = string.Empty;

            while (cur is not null)
            {
                if (cur.Tag is UnrealTreeNode m)
                {
                    bool isRootObj = cur.Parent is null || (m.PropertyMeta is null && !m.IsArrayElement);
                    if (isRootObj)
                    {
                        if (!string.IsNullOrWhiteSpace(m.RootAnchorKey))
                            rootAnchor = m.RootAnchorKey;
                        else
                            parts.Add(m.Label);
                        break;
                    }

                    parts.Add(m.Label);
                }
                cur = cur.Parent;
            }

            parts.Reverse();
            if (!string.IsNullOrWhiteSpace(rootAnchor))
            {
                return parts.Count > 0
                    ? $"[{rootAnchor}].{string.Join(".", parts)}"
                    : $"[{rootAnchor}]";
            }

            return string.Join(".", parts);
        }

        private async Task SearchUeObjectsAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            if (!_session.Reflection.IsReady)
            {
                await InitializeUeReflectionManualAsync();
                if (!_session.Reflection.IsReady) return;
            }

            string query = txtUeObjSearch.Text.Trim();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                SetStatus($"SEARCHING GOBJECTS FOR '{(string.IsNullOrEmpty(query) ? "*" : query)}'...", 40);
                List<UnrealObjectHit> hits = await Task.Run(
                    () => _session.Reflection.SearchObjects(query, maxResults: 150, includeDefaults: false, cts.Token),
                    cts.Token);

                cmbUeObjResults.Items.Clear();
                for (int i = 0; i < hits.Count; i++)
                    cmbUeObjResults.Items.Add(new UeObjectComboItem(hits[i]));

                if (cmbUeObjResults.Items.Count > 0)
                    cmbUeObjResults.SelectedIndex = 0;

                SetStatus($"FOUND {hits.Count} UOBJECT INSTANCE(S) IN GOBJECTS", hits.Count > 0 ? 100 : 0);
            }
            catch (OperationCanceledException)
            {
                SetStatus("GOBJECTS SEARCH CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"GOBJECTS SEARCH ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task OpenSelectedComboUeObjectAsync()
        {
            if (cmbUeObjResults.SelectedItem is not UeObjectComboItem item)
            {
                SetStatus("SEARCH AND SELECT A UOBJECT FIRST", 0);
                return;
            }

            txtUeRootExpr.Text = $"0x{item.Hit.Address:X}";
            await OpenUeTreeFromExpressionAsync(txtUeRootExpr.Text);
        }

        private void OpenSelectedUeNodeInRawDissector()
        {
            if (!EnsureAttached() || treeUeObjects.SelectedNode?.Tag is not UnrealTreeNode node)
            {
                SetStatus("SELECT A NODE IN THE UE TREE FIRST", 0);
                return;
            }

            ulong target = node.DerefObjectAddress >= 0x10000UL ? node.DerefObjectAddress : node.Address;
            if (target < 0x10000UL) return;

            JumpToDissector(target);
        }

        private void JumpToDissector(ulong baseAddress)
        {
            if (!tglProMode.Checked) tglProMode.Checked = true;

            SwitchDissectorMode(showUeTree: false);
            txtDissectAddr.Text = $"0x{baseAddress:X}";
            int size = GetSelectedDissectorSize();

            if (_session.Dissector.Inspect(baseAddress, size, pushHistory: false))
            {
                RenderDissectorGridFull();
                btnDissectBack.Enabled = _session.Dissector.CanGoBack;
                navDissect.Selected = true;
                SetStatus($"DISSECTING 0x{baseAddress:X} ({size} BYTES)", 100);
            }
            else
            {
                SetStatus($"COULD NOT READ MEMORY AT 0x{baseAddress:X}", 0);
            }
        }

        private int GetSelectedDissectorSize()
        {
            return cmbDissectSize.SelectedIndex switch
            {
                0 => 0x200,
                2 => 0x800,
                3 => 0x1000,
                _ => 0x400
            };
        }

        private void InspectDissectorAddressFromInput()
        {
            if (!EnsureAttached()) return;
            if (!_session.ResolveAddressExpression(txtDissectAddr.Text, out ulong addr, out _, out _, out _, out _))
            {
                SetStatus("ENTER A VALID HEX ADDRESS OR ANCHOR (E.G. [GEngine], [UE:Pawn], 0x1A2B3C00)", 0);
                return;
            }

            if (_session.Dissector.Inspect(addr, GetSelectedDissectorSize(), pushHistory: true))
            {
                RenderDissectorGridFull();
                btnDissectBack.Enabled = _session.Dissector.CanGoBack;
                SetStatus($"DISSECTING 0x{_session.Dissector.BaseAddress:X} ({_session.Dissector.ByteSize} BYTES)", 100);
            }
            else
            {
                SetStatus($"FAILED TO READ MEMORY AT 0x{addr:X}", 0);
            }
        }

        private void ApplyDissectorCompareAddress()
        {
            if (!EnsureAttached()) return;
            if (_session.Dissector.BaseAddress < 0x10000UL)
            {
                SetStatus("INSPECT A PRIMARY BASE ADDRESS FIRST", 0);
                return;
            }

            if (!_session.ResolveAddressExpression(txtDissectCompareAddr.Text, out ulong cmpAddr, out _, out _, out _, out _))
            {
                SetStatus("ENTER A VALID 2ND STRUCT HEX ADDRESS OR ANCHOR TO COMPARE", 0);
                return;
            }

            if (_session.Dissector.SetCompareAddress(cmpAddr))
            {
                RenderDissectorGridFull();
                SetStatus($"COMPARING 0x{_session.Dissector.BaseAddress:X} VS 0x{cmpAddr:X} (SAME: {_session.Dissector.SameCount}, DIFF: {_session.Dissector.DiffCount})", 100);
            }
            else
            {
                SetStatus($"FAILED TO READ COMPARE ADDRESS 0x{cmpAddr:X}", 0);
            }
        }

        private void ClearDissectorCompareAddress()
        {
            _session.Dissector.ClearCompareAddress();
            txtDissectCompareAddr.Text = string.Empty;
            tglDissectDiffOnly.Checked = false;
            RenderDissectorGridFull();
            SetStatus("CLEARED STRUCT COMPARE", 100);
        }

        private void DissectorGoBack()
        {
            if (!_session.Dissector.GoBack()) return;
            txtDissectAddr.Text = $"0x{_session.Dissector.BaseAddress:X}";
            RenderDissectorGridFull();
            btnDissectBack.Enabled = _session.Dissector.CanGoBack;
        }

        private void ShiftDissectorBase(long delta)
        {
            if (!EnsureAttached() || _session.Dissector.BaseAddress < 0x10000UL) return;
            long next = unchecked((long)_session.Dissector.BaseAddress + delta);
            if (next < 0x10000L) return;

            ulong nextAddr = (ulong)next;
            txtDissectAddr.Text = $"0x{nextAddr:X}";
            if (_session.Dissector.Inspect(nextAddr, GetSelectedDissectorSize(), pushHistory: false))
            {
                RenderDissectorGridFull();
            }
        }

        private void FollowSelectedDissectorPointer()
        {
            if (!EnsureAttached() || gridDissect.SelectedRows.Count == 0) return;
            if (gridDissect.SelectedRows[0].Tag is not DissectRow row || row.PointerTarget < 0x10000UL)
            {
                SetStatus("SELECTED ROW DOES NOT HOLD A VALID POINTER", 0);
                return;
            }

            txtDissectAddr.Text = $"0x{row.PointerTarget:X}";
            if (_session.Dissector.Inspect(row.PointerTarget, GetSelectedDissectorSize(), pushHistory: true))
            {
                RenderDissectorGridFull();
                btnDissectBack.Enabled = _session.Dissector.CanGoBack;
                SetStatus($"FOLLOWED POINTER +0x{row.Offset:X} -> 0x{row.PointerTarget:X}", 100);
            }
        }

        private void AddSelectedDissectorRowToTable(ScanValueType valueType)
        {
            if (!EnsureAttached() || gridDissect.SelectedRows.Count == 0) return;
            if (gridDissect.SelectedRows[0].Tag is not DissectRow row) return;

            _session.EnsureProfileCreated();
            string curVal = _session.Process.ReadValue(row.Address, valueType, out double num, out _)
                ? ValueCodec.FormatNumber(valueType, num)
                : "0";

            var entry = new WatchEntry
            {
                Group = "Dissector",
                Label = $"Struct_+0x{row.Offset:X}",
                ValueType = valueType,
                CurrentAddress = row.Address,
                CurrentValue = curVal,
                FrozenValue = curVal,
                MinSanity = Math.Min(-100000, num * -10),
                MaxSanity = Math.Max(10000000, Math.Abs(num) * 1000 + 10000)
            };

            _session.ActiveProfile!.Entries.Add(entry);
            _session.Watchdog.AddOrUpdateEntry(entry);
            _session.ProfileDirty = true;
            _session.SaveProfile();
            RefreshWatchGroupFilterOptions();
            RefreshWatchGrid();
            UpdateRailInfo();
            SetStatus($"ADDED 0x{row.Address:X} (+0x{row.Offset:X}) AS {ValueCodec.GetShortTypeName(valueType)} TO CHEAT TABLE", 100);
        }

        private void CopyDissectorStructCode(bool asCSharp)
        {
            if (!EnsureAttached() || _session.Dissector.BaseAddress < 0x10000UL || _session.Dissector.Rows.Count == 0)
            {
                SetStatus("INSPECT A STRUCT FIRST BEFORE EXPORTING", 0);
                return;
            }

            string rawName = txtDissectAddr.Text.Trim();
            string structName = rawName.StartsWith("[", StringComparison.Ordinal)
                ? rawName.Trim('[', ']')
                : $"Struct_{_session.Dissector.BaseAddress:X}";

            IReadOnlyList<WatchEntry> tableEntries = _session.Watchdog.GetSnapshot();
            string code = asCSharp
                ? _session.Dissector.GenerateCSharpStruct(structName, tableEntries)
                : _session.Dissector.GenerateCppStruct(structName, tableEntries);

            Clipboard.SetText(code);
            SetStatus(
                asCSharp
                    ? $"COPIED C# STRUCT ({structName}, 0x{_session.Dissector.ByteSize:X} BYTES) TO CLIPBOARD"
                    : $"COPIED C++ STRUCT ({structName}, 0x{_session.Dissector.ByteSize:X} BYTES) TO CLIPBOARD",
                100);
        }

        private void DumpSelectedUeClassHeader()
        {
            if (!EnsureAttached() || !_session.Reflection.IsReady)
            {
                SetStatus("INITIALIZE UE REFLECTION FIRST", 0);
                return;
            }

            if (treeUeObjects.SelectedNode?.Tag is not UnrealTreeNode node)
            {
                SetStatus("SELECT A UOBJECT OR STRUCT NODE IN THE UE TREE FIRST", 0);
                return;
            }

            ulong structAddr = node.StructMetaAddress;
            if (structAddr < 0x10000UL && node.DerefObjectAddress >= 0x10000UL)
                structAddr = _session.Reflection.ReadObjectClass(node.DerefObjectAddress);
            if (structAddr < 0x10000UL && node.Address >= 0x10000UL)
                structAddr = _session.Reflection.ReadObjectClass(node.Address);

            if (structAddr < 0x10000UL)
            {
                SetStatus("SELECTED NODE HAS NO UCLASS / USTRUCT METADATA", 0);
                return;
            }

            string header = _session.SdkDumper.GenerateSingleClassHeader(structAddr);
            Clipboard.SetText(header);

            string clsName = _session.Reflection.ReadObjectName(structAddr);
            if (string.IsNullOrWhiteSpace(clsName)) clsName = $"UStruct_{structAddr:X}";

            using var sfd = new SaveFileDialog
            {
                Title = $"Save UE Class Header ({clsName}.h)",
                Filter = "C++ Header (*.h)|*.h|All Files (*.*)|*.*",
                InitialDirectory = AppSettings.DumpsDirectory,
                FileName = $"{clsName}.h"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                File.WriteAllText(sfd.FileName, header, Encoding.UTF8);
                SetStatus($"SAVED {Path.GetFileName(sfd.FileName)} (ALSO COPIED TO CLIPBOARD)", 100);
            }
            else
            {
                SetStatus($"COPIED {clsName}.h TO CLIPBOARD", 100);
            }
        }

        private void RenderDissectorGridFull()
        {
            bool hasCompare = _session.Dissector.HasCompareTarget;
            bool diffOnly = hasCompare && tglDissectDiffOnly.Checked;

            lblDissectCompareStats.Text = hasCompare
                ? $"SAME: {_session.Dissector.SameCount}  |  DIFF: {_session.Dissector.DiffCount}"
                : "COMPARE OFF";

            gridDissect.SuspendLayout();
            gridDissect.Rows.Clear();

            List<DissectRow> rows = _session.Dissector.Rows;
            for (int i = 0; i < rows.Count; i++)
            {
                DissectRow r = rows[i];
                if (diffOnly && r.CompareDiffState != "DIFF") continue;

                string cmpVal = hasCompare ? $"{r.CompareInt32Text} / {r.CompareFloatText}" : "-";
                int idx = gridDissect.Rows.Add(
                    $"+0x{r.Offset:X3}",
                    $"0x{r.Address:X}",
                    r.HexBytes,
                    r.Int32Text,
                    r.FloatText,
                    r.DoubleText,
                    r.PointerOrString,
                    cmpVal,
                    r.CompareDiffState,
                    r.HintTag);
                gridDissect.Rows[idx].Tag = r;
                ApplyDissectorRowStyle(gridDissect.Rows[idx], r);
            }

            gridDissect.ResumeLayout();
        }

        private void RefreshDissectorLive()
        {
            if (!_session.Process.IsAttached || !pnlPageDissect.Visible || !tglDissectLive.Checked) return;
            if (_session.Dissector.BaseAddress < 0x10000UL || gridDissect.Rows.Count == 0) return;

            if (!_session.Dissector.Refresh()) return;

            bool hasCompare = _session.Dissector.HasCompareTarget;
            lblDissectCompareStats.Text = hasCompare
                ? $"SAME: {_session.Dissector.SameCount}  |  DIFF: {_session.Dissector.DiffCount}"
                : "COMPARE OFF";

            if (hasCompare && tglDissectDiffOnly.Checked)
            {
                RenderDissectorGridFull();
                return;
            }

            List<DissectRow> rows = _session.Dissector.Rows;
            if (rows.Count != gridDissect.Rows.Count)
            {
                RenderDissectorGridFull();
                return;
            }

            for (int i = 0; i < rows.Count; i++)
            {
                DissectRow r = rows[i];
                DataGridViewRow gr = gridDissect.Rows[i];
                string cmpVal = hasCompare ? $"{r.CompareInt32Text} / {r.CompareFloatText}" : "-";

                if (!Equals(gr.Cells[2].Value, r.HexBytes)) gr.Cells[2].Value = r.HexBytes;
                if (!Equals(gr.Cells[3].Value, r.Int32Text)) gr.Cells[3].Value = r.Int32Text;
                if (!Equals(gr.Cells[4].Value, r.FloatText)) gr.Cells[4].Value = r.FloatText;
                if (!Equals(gr.Cells[5].Value, r.DoubleText)) gr.Cells[5].Value = r.DoubleText;
                if (!Equals(gr.Cells[6].Value, r.PointerOrString)) gr.Cells[6].Value = r.PointerOrString;
                if (!Equals(gr.Cells[7].Value, cmpVal)) gr.Cells[7].Value = cmpVal;
                if (!Equals(gr.Cells[8].Value, r.CompareDiffState)) gr.Cells[8].Value = r.CompareDiffState;
                if (!Equals(gr.Cells[9].Value, r.HintTag)) gr.Cells[9].Value = r.HintTag;
                ApplyDissectorRowStyle(gr, r);
            }
        }

        private static void ApplyDissectorRowStyle(DataGridViewRow gr, DissectRow r)
        {
            if (r.ChangedRecently)
            {
                gr.Cells[2].Style.ForeColor = BTPalette.Amber;
                gr.Cells[3].Style.ForeColor = BTPalette.Amber;
                gr.Cells[4].Style.ForeColor = BTPalette.Amber;
            }
            else
            {
                gr.Cells[2].Style.ForeColor = BTPalette.TextSub;
                gr.Cells[3].Style.ForeColor = BTPalette.Text;
                gr.Cells[4].Style.ForeColor = BTPalette.Text;
            }

            gr.Cells[6].Style.ForeColor = r.PointerTarget != 0 ? BTPalette.ScarletRed : BTPalette.TextSub;

            if (r.CompareDiffState == "SAME")
            {
                gr.Cells[7].Style.ForeColor = BTPalette.Emerald;
                gr.Cells[8].Style.ForeColor = BTPalette.Emerald;
            }
            else if (r.CompareDiffState == "DIFF")
            {
                gr.Cells[7].Style.ForeColor = BTPalette.Amber;
                gr.Cells[8].Style.ForeColor = BTPalette.Amber;
            }
            else
            {
                gr.Cells[7].Style.ForeColor = BTPalette.TextDim;
                gr.Cells[8].Style.ForeColor = BTPalette.TextDim;
            }

            gr.Cells[9].Style.ForeColor = r.HintTag == "UE5 ATTR PAIR" ? BTPalette.Emerald : BTPalette.TextDim;
        }

        private async Task StartCodeWatchAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            if (!TryParseHexAddress(txtCodeWatchAddr.Text, out ulong targetAddr))
            {
                SetStatus("ENTER A VALID HEX ADDRESS TO WATCH (E.G. 0x1A2B3C40)", 0);
                return;
            }

            CodeWatchMode watchMode = cmbCodeWatchMode.SelectedIndex == 1
                ? CodeWatchMode.ReadsAndWrites
                : CodeWatchMode.WritesOnly;

            bool useVeh = AppSettings.Current.EnableVehDebugger;
            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            btnStartCodeWatch.Enabled = false;
            btnStopCodeWatch.Enabled = true;

            try
            {
                var (hits, msg) = await _session.CodeTracker.InspectAccessesAsync(
                    targetAddr,
                    GetSelectedValueType(),
                    watchMode,
                    numCodeWatchSec.Value,
                    useVeh,
                    liveHits =>
                    {
                        if (!IsDisposed && IsHandleCreated)
                        {
                            BeginInvoke((Action)(() =>
                            {
                                _lastCodeHits = liveHits.ToList();
                                RenderCodeHitsGrid();
                            }));
                        }
                    },
                    progress,
                    cts.Token);

                _lastCodeHits = hits;
                RenderCodeHitsGrid();
                if (gridCodeHits.Rows.Count > 0 && gridCodeHits.SelectedRows.Count == 0)
                {
                    gridCodeHits.Rows[0].Selected = true;
                    RenderSelectedCodeHitDetails();
                }

                SetStatus(msg, hits.Count > 0 ? 100 : 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"CODE INSPECTOR ERROR: {ex.Message}", 0);
            }
            finally
            {
                btnStartCodeWatch.Enabled = true;
                btnStopCodeWatch.Enabled = false;
                EndOperation();
            }
        }

        private void RenderCodeHitsGrid()
        {
            ulong? selectedAddr = GetSelectedCodeHit()?.Address;

            gridCodeHits.SuspendLayout();
            gridCodeHits.Rows.Clear();

            for (int i = 0; i < _lastCodeHits.Count; i++)
            {
                CodeInspectorHit h = _lastCodeHits[i];
                string regOff = string.IsNullOrEmpty(h.BaseRegister)
                    ? "-"
                    : (h.RegisterOffset >= 0 ? $"+0x{h.RegisterOffset:X}" : $"-0x{Math.Abs(h.RegisterOffset):X}");

                int r = gridCodeHits.Rows.Add(
                    h.HitCount,
                    h.LocationLabel,
                    h.InstructionText,
                    h.RawBytesHex,
                    string.IsNullOrEmpty(h.BaseRegister) ? "-" : h.BaseRegister,
                    regOff);

                DataGridViewRow row = gridCodeHits.Rows[r];
                row.Tag = h;
                row.Cells[2].Style.ForeColor = BTPalette.ScarletRed;

                if (selectedAddr.HasValue && h.Address == selectedAddr.Value)
                    row.Selected = true;
            }

            gridCodeHits.ResumeLayout();
            if (gridCodeHits.SelectedRows.Count > 0)
                RenderSelectedCodeHitDetails();
        }

        private CodeInspectorHit? GetSelectedCodeHit()
        {
            if (gridCodeHits.SelectedRows.Count == 0) return null;
            return gridCodeHits.SelectedRows[0].Tag as CodeInspectorHit;
        }

        private void RenderSelectedCodeHitDetails()
        {
            CodeInspectorHit? hit = GetSelectedCodeHit();
            if (hit is null) return;

            var sb = new StringBuilder(1024);
            sb.AppendLine($"// {hit.LocationLabel}  (0x{hit.Address:X})  |  Hits: {hit.HitCount}");
            if (!string.IsNullOrEmpty(hit.BaseRegister))
            {
                string sign = hit.RegisterOffset >= 0 ? "+" : "-";
                sb.AppendLine($"// Base Pointer: {hit.BaseRegister} = 0x{hit.LastBaseAddress:X}  ({hit.BaseRegister}{sign}0x{Math.Abs(hit.RegisterOffset):X})");
            }
            sb.AppendLine();
            sb.AppendLine("--- DISASSEMBLY CONTEXT (LOOK ABOVE >> FOR DECRYPTION / MATH) ---");
            if (hit.ContextDisassembly.Count > 0)
            {
                foreach (string line in hit.ContextDisassembly)
                    sb.AppendLine(line);
            }
            else
            {
                sb.AppendLine($">>0x{hit.Address:X}  {hit.InstructionText}");
            }

            if (hit.LastRegisters.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("--- CPU REGISTER SNAPSHOT ---");
                int col = 0;
                foreach (var kv in hit.LastRegisters)
                {
                    sb.Append($"{kv.Key,-4}=0x{kv.Value:X12}   ");
                    if (++col % 2 == 0) sb.AppendLine();
                }
            }

            txtCodeDisasm.Text = sb.ToString();
        }

        private void ApplyNopToSelectedCodeHit()
        {
            if (!EnsureAttached()) return;
            CodeInspectorHit? hit = GetSelectedCodeHit();
            if (hit is null)
            {
                SetStatus("SELECT A CAPTURED INSTRUCTION FIRST", 0);
                return;
            }

            bool ok = _session.CaveManager.ApplyNopPatch(
                hit.Address, hit.InstructionLength, hit.LocationLabel, out _, out string msg);

            UpdatePatchCounterButton();
            SetStatus(msg, ok ? 100 : 0);
        }

        private void ApplyOverrideCaveToSelectedCodeHit()
        {
            if (!EnsureAttached()) return;
            CodeInspectorHit? hit = GetSelectedCodeHit();
            if (hit is null)
            {
                SetStatus("SELECT A CAPTURED INSTRUCTION FIRST", 0);
                return;
            }

            if (string.IsNullOrWhiteSpace(hit.BaseRegister))
            {
                SetStatus("NO BASE REGISTER DETECTED ON SELECTED INSTRUCTION", 0);
                return;
            }

            if (!ValueCodec.TryParseDouble(txtCodeOverrideVal.Text, out double overrideVal))
            {
                SetStatus("ENTER A VALID NUMERIC VALUE FOR FORCE OVERRIDE", 0);
                return;
            }

            ScanValueType vt = GetSelectedValueType();
            if (ValueCodec.GetByteSize(vt) != 4) vt = ScanValueType.Float;

            bool ok = _session.CaveManager.ApplyValueOverrideCave(
                hit.Address, hit.BaseRegister, hit.RegisterOffset, vt, overrideVal,
                hit.LocationLabel, out _, out string msg);

            UpdatePatchCounterButton();
            SetStatus(msg, ok ? 100 : 0);
        }

        private void InspectSelectedCodeHitBaseStruct()
        {
            if (!EnsureAttached()) return;
            CodeInspectorHit? hit = GetSelectedCodeHit();
            if (hit is null || hit.LastBaseAddress < 0x10000UL)
            {
                SetStatus("SELECTED INSTRUCTION HAS NO VALID BASE POINTER TO INSPECT", 0);
                return;
            }

            JumpToDissector(hit.LastBaseAddress);
        }

        private void SendSelectedCodeHitToRootAnchor()
        {
            if (!EnsureAttached()) return;
            CodeInspectorHit? hit = GetSelectedCodeHit();
            if (hit is null)
            {
                SetStatus("SELECT A CAPTURED INSTRUCTION FIRST", 0);
                return;
            }

            AobSignature? sig = _session.AobScanner.CreateSignatureAt(hit.Address, 16);
            if (sig is null)
            {
                SetStatus("COULD NOT CREATE AOB SIGNATURE AT INSTRUCTION", 0);
                return;
            }

            txtAnchorName.Text = "base";
            txtAnchorAob.Text = sig.Pattern;
            if (!string.IsNullOrWhiteSpace(hit.BaseRegister))
            {
                int idx = cmbAnchorReg.Items.IndexOf(hit.BaseRegister.ToUpperInvariant());
                if (idx >= 0) cmbAnchorReg.SelectedIndex = idx;
            }

            navTools.Selected = true;
            SetStatus($"COPIED {hit.LocationLabel} ({hit.BaseRegister}) TO ROOT ANCHOR BAR", 100);
        }

        private void RestoreAllCodePatches()
        {
            int restored = _session.CaveManager.RemoveAllPatches();
            UpdatePatchCounterButton();
            SetStatus(
                restored > 0 ? $"RESTORED {restored} CODE PATCH(ES) / CAVE(S)" : "NO ACTIVE CODE PATCHES",
                restored > 0 ? 100 : 0);
        }

        private void UpdatePatchCounterButton()
        {
            int count = _session.CaveManager.GetActivePatches().Count;
            btnCodeRestorePatches.Text = $"RESTORE PATCHES ({count})";
            btnCodeRestorePatches.Enabled = count > 0;
        }

        private void EnableStudioAaScript()
        {
            if (!EnsureAttached()) return;
            bool ok = _session.ScriptRunner.EnableScript("studio_manual", "Studio Script", txtAaScript.Text, out string msg);
            SetStatus(msg, ok ? 100 : 0);
        }

        private void DisableStudioAaScript()
        {
            bool ok = _session.ScriptRunner.DisableScript("studio_manual", out string msg);
            SetStatus(msg, ok ? 100 : 0);
        }

        private void LoadScriptIntoStudio()
        {
            WatchEntry? selected = GetSelectedWatchEntry();
            if (selected is not null && !string.IsNullOrWhiteSpace(selected.CeScript))
            {
                txtAaScript.Text = selected.CeScript;
                SetStatus($"LOADED SCRIPT '{selected.Label}' FROM CHEAT TABLE", 100);
                return;
            }

            using var ofd = new OpenFileDialog
            {
                Title = "Load Auto Assembler Script (.cea / .txt / .ct)",
                Filter = "Script / Table Files (*.cea;*.txt;*.ct)|*.cea;*.txt;*.ct|All Files (*.*)|*.*",
                InitialDirectory = AppSettings.TablesDirectory
            };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;

            if (Path.GetExtension(ofd.FileName).Equals(".ct", StringComparison.OrdinalIgnoreCase))
            {
                TableImportReport report = CheatTableConverter.ImportCheatEngineCt(ofd.FileName, _session.Process.ProcessName);
                WatchEntry? firstScript = report.Profile?.Entries.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e.CeScript));
                if (firstScript is not null)
                {
                    txtAaScript.Text = firstScript.CeScript;
                    SetStatus($"LOADED SCRIPT '{firstScript.Label}' FROM {Path.GetFileName(ofd.FileName)}", 100);
                }
                else
                {
                    SetStatus("NO AUTO ASSEMBLER SCRIPTS FOUND IN SELECTED .CT FILE", 0);
                }
            }
            else
            {
                txtAaScript.Text = File.ReadAllText(ofd.FileName);
                SetStatus($"LOADED {Path.GetFileName(ofd.FileName)}", 100);
            }
        }

        private void PopulateAaTemplateFromSelection()
        {
            CodeInspectorHit? hit = GetSelectedCodeHit();
            string mod = hit?.ModuleName ?? (_session.Process.IsAttached ? _session.Process.ProcessName + ".exe" : "Game.exe");
            string aob = "90 90 90 90 90";
            int stealLen = 5;

            if (hit is not null && _session.Process.IsAttached)
            {
                AobSignature? sig = _session.AobScanner.CreateSignatureAt(hit.Address, 12);
                if (sig is not null) aob = sig.Pattern;
                stealLen = Math.Max(5, hit.InstructionLength);
            }

            int extraNops = Math.Max(0, stealLen - 5);
            string nopLines = extraNops > 0 ? $"\r\n  nop {extraNops}" : string.Empty;

            txtAaScript.Text =
$@"[ENABLE]
aobscanmodule(INJECT,{mod},{aob})
alloc(newmem,$1000,INJECT)
label(code)
label(return)

newmem:
  // Add your conditional compare or value override here:
  // cmp dword ptr [rcx+0x10], 1
  // jne code
  // mov dword ptr [rcx+0x20], (float)9999

code:
  readmem(INJECT, {stealLen})
  jmp return

INJECT:
  jmp newmem{nopLines}
return:
registersymbol(INJECT)

[DISABLE]
// ByteTools automatically restores the original bytes & frees newmem on disable.";

            SetStatus("GENERATED AOB AUTO ASSEMBLER TEMPLATE", 100);
        }

        private void UpdateAnchorStatusMeta()
        {
            var live = _session.GetAllLiveAnchors();
            pnlPtrPanel.HeaderMeta = live.Count > 0
                ? $"ACTIVE ANCHORS: {string.Join(", ", live.Select(a => a.Key))}"
                : "STATIC CHAINS + MULTI-RESTART .BTPTR POINTERMAPS";
        }

        private void InstallCustomRootAnchorFromUi()
        {
            string modName = cmbAobModule.SelectedItem?.ToString() ?? string.Empty;
            string reg = cmbAnchorReg.SelectedItem?.ToString() ?? "RCX";

            var (ok, msg) = _session.InstallCustomRootAnchor(
                txtAnchorName.Text, modName, txtAnchorAob.Text, reg);

            UpdateAnchorStatusMeta();
            SetStatus(msg, ok ? 100 : 0);
        }

        private void ClearCustomRootAnchors()
        {
            _session.ClearCustomRootAnchors();
            UpdateAnchorStatusMeta();
            SetStatus("CLEARED ALL CUSTOM ROOT ANCHOR CAVES", 100);
        }

        private async Task RunManualPointerClimbAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            if (!TryParseHexAddress(txtPtrTargetAddr.Text, out ulong targetAddr))
            {
                SetStatus("ENTER A VALID HEX ADDRESS (E.G. 0x1A2B3C40)", 0);
                return;
            }

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                _lastPointerResults = await _session.PointerClimber.ClimbToStaticAsync(
                    targetAddr, numPtrDepth.Value, numPtrOffset.Value, 2000, progress, cts.Token);

                if (cts.IsCancellationRequested)
                {
                    SetStatus("POINTER CLIMB CANCELED", 0);
                    return;
                }

                RenderPointerGrid();

                WatchEntry? selected = GetSelectedWatchEntry();
                if (selected is not null && selected.CurrentAddress == targetAddr && _lastPointerResults.Count > 0)
                {
                    lock (selected.SyncRoot) selected.PointerChains = _lastPointerResults.Take(512).ToList();
                    _session.ProfileDirty = true;
                    _session.SaveProfile();
                    RefreshWatchGrid();
                    UpdateRailInfo();
                    SetStatus($"CLIMBED {_lastPointerResults.Count} CHAIN(S) | CLICK SAVE .BTPTR MAP FOR MULTI-RESTART COMPARE", 100);
                }
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"POINTER CLIMB ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private void SavePointermapDialog()
        {
            if (_lastPointerResults.Count == 0)
            {
                SetStatus("RUN CLIMB POINTERS FIRST TO CAPTURE CHAINS FOR A .BTPTR MAP", 0);
                return;
            }

            TryParseHexAddress(txtPtrTargetAddr.Text, out ulong targetAddr);
            string proc = _session.Process.IsAttached ? _session.Process.ProcessName : "game";

            using var sfd = new SaveFileDialog
            {
                Title = "Save ByteTools Pointermap (.btptr)",
                Filter = "ByteTools Pointermap (*.btptr)|*.btptr",
                InitialDirectory = AppSettings.PointermapsDirectory,
                FileName = $"{proc}_run1.btptr"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                PointermapSummary sum = PointermapManager.SavePointermap(sfd.FileName, proc, targetAddr, _lastPointerResults);
                SetStatus($"SAVED {sum.ChainCount:N0} CHAINS TO {Path.GetFileName(sum.FilePath)} | RESTART GAME & COMPARE", 100);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"SAVE POINTERMAP ERROR: {ex.Message}", 0);
            }
        }

        private void ComparePointermapDialog()
        {
            using var ofd1 = new OpenFileDialog
            {
                Title = "Select Run 1 Pointermap (.btptr) to Intersect",
                Filter = "ByteTools Pointermap (*.btptr)|*.btptr",
                InitialDirectory = AppSettings.PointermapsDirectory
            };
            if (ofd1.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                if (_session.Process.IsAttached && TryParseHexAddress(txtPtrTargetAddr.Text, out ulong liveTarget))
                {
                    _lastPointerResults = PointermapManager.IntersectWithLiveTarget(
                        ofd1.FileName, liveTarget, _session.Process, out int origCount, out int survived);

                    RenderPointerGrid();
                    SetStatus(
                        $"POINTERMAP COMPARE: {survived:N0} OF {origCount:N0} CHAINS SURVIVED RESTART (TARGET 0x{liveTarget:X})",
                        survived > 0 ? 100 : 0);
                    return;
                }

                using var ofd2 = new OpenFileDialog
                {
                    Title = "Select Run 2 Pointermap (.btptr) for Offline Intersection",
                    Filter = "ByteTools Pointermap (*.btptr)|*.btptr",
                    InitialDirectory = AppSettings.PointermapsDirectory
                };
                if (ofd2.ShowDialog(this) != DialogResult.OK) return;

                _lastPointerResults = PointermapManager.IntersectTwoPointermaps(
                    ofd1.FileName, ofd2.FileName, out int cA, out int cB);

                RenderPointerGrid();
                SetStatus($"OFFLINE INTERSECT: {_lastPointerResults.Count:N0} SURVIVED (RUN 1: {cA:N0}, RUN 2: {cB:N0})",
                    _lastPointerResults.Count > 0 ? 100 : 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"POINTERMAP COMPARE ERROR: {ex.Message}", 0);
            }
        }

        private void RenderPointerGrid()
        {
            gridPointers.SuspendLayout();
            gridPointers.Rows.Clear();
            int cap = Math.Min(250, _lastPointerResults.Count);
            for (int i = 0; i < cap; i++)
            {
                PointerChain chain = _lastPointerResults[i];
                int r = gridPointers.Rows.Add(
                    chain.FormatChain(),
                    chain.Offsets.Length,
                    chain.Confidence,
                    $"0x{chain.ResolvedAddress:X}");
                gridPointers.Rows[r].Tag = chain;
            }
            gridPointers.ResumeLayout();
        }

        private void BindSelectedPointerChainToWatch()
        {
            WatchEntry? target = GetSelectedWatchEntry();
            if (target is null)
            {
                SetStatus("SELECT A STAT IN 'CHEAT TABLE' TO BIND POINTERS TO", 0);
                return;
            }

            if (_lastPointerResults.Count == 0)
            {
                SetStatus("RUN CLIMB POINTERS OR COMPARE .BTPTR MAP FIRST", 0);
                return;
            }

            if (gridPointers.SelectedRows.Count > 0 && gridPointers.SelectedRows[0].Tag is PointerChain picked)
            {
                var merged = new List<PointerChain> { picked };
                merged.AddRange(_lastPointerResults.Where(c => c != picked).Take(255));
                lock (target.SyncRoot) target.PointerChains = merged;
            }
            else
            {
                lock (target.SyncRoot) target.PointerChains = _lastPointerResults.Take(256).ToList();
            }

            _session.ProfileDirty = true;
            _session.SaveProfile();
            RefreshWatchGrid();
            UpdateRailInfo();
            SetStatus($"BOUND {target.PointerChains.Count} POINTER CHAIN(S) TO '{target.Label}'", 100);
        }

        private async Task RunAobScanAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            string pattern = txtAobPattern.Text.Trim();
            if (!AobScanner.TryParsePattern(pattern, out _, out _))
            {
                SetStatus("INVALID AOB PATTERN (USE HEX BYTES + ?? WILDCARDS)", 0);
                return;
            }

            string selectedMod = cmbAobModule.SelectedItem?.ToString() ?? string.Empty;
            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();

            try
            {
                _lastAobResults = selectedMod == "[ALL MEMORY]"
                    ? await _session.AobScanner.ScanAllModulesAsync(pattern, 64, progress, cts.Token)
                    : await _session.AobScanner.ScanModuleAsync(selectedMod, pattern, 64, progress, cts.Token);

                if (cts.IsCancellationRequested)
                {
                    SetStatus("OPERATION CANCELED", 0);
                    return;
                }

                gridAob.SuspendLayout();
                gridAob.Rows.Clear();
                foreach (ulong addr in _lastAobResults)
                {
                    ModuleEntry? mod = _session.Process.FindModuleContaining(addr);
                    string modName = mod?.Name ?? "Heap";
                    string off = mod is not null ? $"+0x{addr - mod.BaseAddress:X}" : "-";
                    int r = gridAob.Rows.Add($"0x{addr:X}", modName, off);
                    gridAob.Rows[r].Tag = addr;
                }
                gridAob.ResumeLayout();
            }
            catch (OperationCanceledException)
            {
                SetStatus("AOB SCAN CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"AOB ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private void CaptureSignatureFromSelectedWatch()
        {
            if (!EnsureAttached()) return;
            WatchEntry? entry = GetSelectedWatchEntry();
            if (entry is null || entry.CurrentAddress < 0x10000UL)
            {
                SetStatus("SELECT A LIVE STAT IN 'CHEAT TABLE' FIRST", 0);
                return;
            }

            AobSignature? sig = _session.AobScanner.CreateSignatureAt(entry.CurrentAddress, 16);
            if (sig is null)
            {
                SetStatus("FAILED TO READ BYTES AT SELECTED ADDRESS", 0);
                return;
            }

            lock (entry.SyncRoot) entry.AobSignature = sig;
            txtAobPattern.Text = sig.Pattern;
            _session.ProfileDirty = true;
            _session.SaveProfile();
            RefreshWatchGrid();
            SetStatus($"CAPTURED 16-BYTE SIGNATURE FOR '{entry.Label}'", 100);
        }

        private void AddSelectedAobHitToWatch()
        {
            if (!EnsureAttached()) return;

            var addrs = gridAob.SelectedRows
                .Cast<DataGridViewRow>()
                .OrderBy(r => r.Index)
                .Select(r => r.Tag)
                .OfType<ulong>()
                .ToList();

            if (addrs.Count == 0) return;

            ScanValueType type = GetSelectedValueType();
            _session.EnsureProfileCreated();

            foreach (ulong addr in addrs)
            {
                string curVal = _session.Process.ReadValue(addr, type, out double v, out _)
                    ? ValueCodec.FormatNumber(type, v)
                    : "0";

                var entry = new WatchEntry
                {
                    Group = "AOB",
                    Label = $"AOB_{addr:X}",
                    ValueType = type,
                    CurrentAddress = addr,
                    CurrentValue = curVal,
                    FrozenValue = curVal,
                    AobSignature = new AobSignature
                    {
                        ModuleName = _session.Process.FindModuleContaining(addr)?.Name ?? string.Empty,
                        Pattern = txtAobPattern.Text.Trim()
                    },
                    MinSanity = -1000000,
                    MaxSanity = 100000000
                };

                _session.ActiveProfile!.Entries.Add(entry);
                _session.Watchdog.AddOrUpdateEntry(entry);
            }

            _session.ProfileDirty = true;
            _session.SaveProfile();
            RefreshWatchGroupFilterOptions();
            RefreshWatchGrid();
            UpdateRailInfo();
            SetStatus(
                addrs.Count == 1
                    ? $"ADDED AOB ADDRESS 0x{addrs[0]:X} TO CHEAT TABLE"
                    : $"ADDED {addrs.Count} AOB ADDRESSES TO CHEAT TABLE",
                100);
        }

        private void RefreshDumperModules()
        {
            if (!EnsureAttached()) return;
            _session.Process.RefreshModules();
            PopulateModuleCombosAndDumpGrid();
            SetStatus($"REFRESHED {_session.Process.Modules.Count} LOADED MODULES", 100);
        }

        private void SelectDumperModuleFromGrid()
        {
            if (gridDumpModules.SelectedRows.Count == 0 || gridDumpModules.SelectedRows[0].Tag is not ModuleEntry mod)
                return;

            int idx = cmbDumpModule.Items.IndexOf(mod);
            if (idx >= 0) cmbDumpModule.SelectedIndex = idx;
            txtDumpRegionAddr.Text = $"0x{mod.BaseAddress:X}";
            SetStatus($"SELECTED MODULE {mod.Name} (0x{mod.BaseAddress:X})", 100);
        }

        private async Task DumpSelectedPeModuleAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            ModuleEntry? mod = cmbDumpModule.SelectedItem as ModuleEntry;
            if (mod is null && gridDumpModules.SelectedRows.Count > 0)
                mod = gridDumpModules.SelectedRows[0].Tag as ModuleEntry;

            if (mod is null)
            {
                SetStatus("SELECT A LOADED .EXE OR .DLL MODULE TO DUMP", 0);
                return;
            }

            string ext = Path.GetExtension(mod.Name);
            if (string.IsNullOrWhiteSpace(ext)) ext = ".bin";
            string defaultName = $"{Path.GetFileNameWithoutExtension(mod.Name)}_dump{ext}";

            using var sfd = new SaveFileDialog
            {
                Title = $"Dump PE Module ({mod.Name})",
                Filter = $"Executable / DLL (*{ext})|*{ext}|All Files (*.*)|*.*",
                InitialDirectory = AppSettings.DumpsDirectory,
                FileName = defaultName
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                DumpResult res = await _session.Dumper.DumpPeModuleAsync(
                    mod, sfd.FileName, tglDumpFixPe.Checked, tglDumpRebasePe.Checked, progress, cts.Token);
                SetStatus(res.Message, res.Success ? 100 : 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"PE DUMP ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task DumpEngineReportAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            using var sfd = new SaveFileDialog
            {
                Title = "Save Engine Report",
                Filter = "Text Report (*.txt)|*.txt",
                InitialDirectory = AppSettings.DumpsDirectory,
                FileName = $"{_session.Process.ProcessName}_report.txt"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                DumpResult res = await _session.Dumper.GenerateEngineReportAsync(
                    _session.CurrentEngine, _session.EngineDetector, _session.UnrealAnchor, sfd.FileName, progress, cts.Token);
                SetStatus(res.Message, res.Success ? 100 : 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"REPORT ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task DumpUeSdkHeadersAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            if (!_session.Reflection.IsReady)
            {
                await InitializeUeReflectionManualAsync();
                if (!_session.Reflection.IsReady) return;
            }

            string defaultDir = Path.Combine(AppSettings.DumpsDirectory, $"{_session.Process.ProcessName}_SDK");
            using var fbd = new FolderBrowserDialog
            {
                Description = "Select output folder for external UE4/UE5 SDK headers (.h)",
                UseDescriptionForTitle = true,
                SelectedPath = AppSettings.DumpsDirectory
            };

            string targetDir = fbd.ShowDialog(this) == DialogResult.OK
                ? Path.Combine(fbd.SelectedPath, $"{_session.Process.ProcessName}_SDK")
                : defaultDir;

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                DumpResult res = await _session.SdkDumper.DumpFullSdkHeadersAsync(targetDir, progress, cts.Token);
                SetStatus(res.Message, res.Success ? 100 : 0);
            }
            catch (OperationCanceledException)
            {
                SetStatus("UE SDK DUMP CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"UE SDK DUMP ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task DumpUeUsmapAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            if (!_session.Reflection.IsReady)
            {
                await InitializeUeReflectionManualAsync();
                if (!_session.Reflection.IsReady) return;
            }

            using var sfd = new SaveFileDialog
            {
                Title = "Save Unreal Engine Mappings (.usmap)",
                Filter = "Unreal Mappings (*.usmap)|*.usmap",
                InitialDirectory = AppSettings.DumpsDirectory,
                FileName = $"{_session.Process.ProcessName}.usmap"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                DumpResult res = await _session.SdkDumper.DumpUsmapAsync(sfd.FileName, progress, cts.Token);
                SetStatus(res.Message, res.Success ? 100 : 0);
            }
            catch (OperationCanceledException)
            {
                SetStatus(".USMAP DUMP CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($".USMAP DUMP ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task DumpStringsAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            ModuleEntry? mod = cmbDumpModule.SelectedItem as ModuleEntry;
            string prefix = mod is not null ? Path.GetFileNameWithoutExtension(mod.Name) : _session.Process.ProcessName;

            using var sfd = new SaveFileDialog
            {
                Title = "Dump Process Strings",
                Filter = "Strings Text (*.txt)|*.txt",
                InitialDirectory = AppSettings.DumpsDirectory,
                FileName = $"{prefix}_strings.txt"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                DumpResult res = await _session.Dumper.DumpStringsAsync(
                    mod,
                    sfd.FileName,
                    numDumpMinStrLen.Value,
                    txtDumpStringsFilter.Text,
                    tglDumpUtf16.Checked,
                    250_000,
                    progress,
                    cts.Token);
                SetStatus(res.Message, res.Success ? 100 : 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"STRING DUMP ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task DumpRawRegionAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            if (!TryParseHexAddress(txtDumpRegionAddr.Text, out ulong baseAddr))
            {
                SetStatus("ENTER A VALID HEX BASE ADDRESS FOR RAW REGION DUMP", 0);
                return;
            }

            ulong byteLen = (ulong)numDumpRegionKb.Value * 1024UL;

            using var sfd = new SaveFileDialog
            {
                Title = "Dump Raw Memory Region",
                Filter = "Binary Dump (*.bin)|*.bin",
                InitialDirectory = AppSettings.DumpsDirectory,
                FileName = $"{_session.Process.ProcessName}_0x{baseAddr:X}.bin"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                DumpResult res = await _session.Dumper.DumpRawRegionAsync(baseAddr, byteLen, sfd.FileName, progress, cts.Token);
                SetStatus(res.Message, res.Success ? 100 : 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"REGION DUMP ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private void OpenDumpsFolder()
        {
            try
            {
                Directory.CreateDirectory(AppSettings.DumpsDirectory);
                Process.Start(new ProcessStartInfo(AppSettings.DumpsDirectory) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                SetStatus($"COULD NOT OPEN DUMPS DIR: {ex.Message}", 0);
            }
        }

        private void UpdateCodeEngineStatusLabels()
        {
            bool vehOn = tglEnableVehDebugger.Checked;
            bool is64 = !_session.Process.IsAttached || _session.Process.Is64Bit;
            string? dll = VehDebugClient.FindVehDllPath(is64);

            if (!vehOn)
            {
                lblCodeEngineMode.Text = "WIN32 DEBUGGER (NO INJECT)";
                lblCodeEngineMode.ForeColor = BTPalette.TextSub;
                lblVehStatusNote.Text = "VEH mode is OFF (zero DLL injection). Enable only for single-player games that crash or are incompatible with Win32 DebugActiveProcess.";
                lblVehStatusNote.ForeColor = BTPalette.TextSub;
            }
            else if (dll is not null)
            {
                lblCodeEngineMode.Text = $"OPT-IN VEH ({Path.GetFileName(dll)})";
                lblCodeEngineMode.ForeColor = BTPalette.Amber;
                lblVehStatusNote.Text = $"VEH mode ON | detected {Path.GetFileName(dll)}. Agent injects temporarily during Code Lab watch and unloads on Stop.";
                lblVehStatusNote.ForeColor = BTPalette.Emerald;
            }
            else
            {
                string needed = is64 ? "ByteToolsVeh64.dll" : "ByteToolsVeh32.dll";
                lblCodeEngineMode.Text = $"VEH ON (MISSING {needed})";
                lblCodeEngineMode.ForeColor = BTPalette.Danger;
                lblVehStatusNote.Text = $"VEH mode ON, but {needed} was not found in the app folder. Build Native\\ByteToolsVeh\\build_veh.bat or turn VEH off.";
                lblVehStatusNote.ForeColor = BTPalette.Amber;
            }
        }

        private void SaveSettingsFromUi()
        {
            ByteToolsSettings s = AppSettings.Current;
            s.SafeFreezeBounds = tglSafeFreeze.Checked;
            s.AutoVerifyCandidates = tglAutoVerify.Checked;
            s.AutoClimbPointers = tglAutoClimb.Checked;
            s.AutoLoadProfiles = tglAutoLoadProfiles.Checked;
            s.AutoAnchorUnrealEngine = tglAutoUnrealAnchor.Checked;
            s.EnableGlobalHotkeys = tglGlobalHotkeys.Checked;
            s.HotkeyAudioFeedback = tglHotkeyBeep.Checked;
            s.SkipUnpagedMemory = tglSkipUnpagedMemory.Checked;
            s.ScanMappedMemory = tglScanMappedMemory.Checked;
            s.EnableVehDebugger = tglEnableVehDebugger.Checked;
            s.FreezeIntervalMs = numFreezeMs.Value;
            s.ScanChunkSizeMB = numScanChunkMb.Value;
            s.MaxPointerDepth = numPtrDepth.Value;
            s.MaxPointerOffset = numPtrOffset.Value;
            s.EasyModeDefault = tglSmartMode.Checked;
            s.ProModeEnabled = tglProMode.Checked;
            s.DefaultAuthorName = txtDefaultAuthor.Text.Trim();
            s.OverlayToggleHotkey = hkOverlayToggle.Hotkey;
            s.ScanHotkeyUnknownInitial = hkScanUnknown.Hotkey;
            s.ScanHotkeyIncreased = hkScanIncreased.Hotkey;
            s.ScanHotkeyDecreased = hkScanDecreased.Hotkey;
            s.ScanHotkeyChanged = hkScanChanged.Hotkey;
            s.ScanHotkeyUnchanged = hkScanUnchanged.Hotkey;
            s.ScanHotkeyReset = hkScanReset.Hotkey;
            s.AutoAnchorUnityEngine = tglAutoUnityAnchor.Checked;
            AppSettings.Save();

            _session.SyncSettings();
            _session.SyncHotkeys();
            SyncGlobalActionHotkeys();
            UpdateCodeEngineStatusLabels();
            SetStatus("SETTINGS SAVED", 100);
        }

        private void RefreshProfilesGrid()
        {
            _savedProfiles = ProfileManager.LoadAllProfiles();
            gridProfiles.SuspendLayout();
            gridProfiles.Rows.Clear();

            foreach (GameCheatProfile p in _savedProfiles)
            {
                int r = gridProfiles.Rows.Add(
                    p.GameName,
                    p.ExecutableName,
                    p.EngineType.ToString(),
                    $"{p.Entries.Count} ({p.PortableEntryCount})",
                    string.IsNullOrWhiteSpace(p.Author) ? "-" : p.Author,
                    p.LastPlayedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                gridProfiles.Rows[r].Tag = p;
            }
            gridProfiles.ResumeLayout();
        }

        private void DeleteSelectedProfile()
        {
            if (gridProfiles.SelectedRows.Count == 0 || gridProfiles.SelectedRows[0].Tag is not GameCheatProfile p) return;

            if (ProfileManager.DeleteProfile(p.ExecutableName))
            {
                RefreshProfilesGrid();
                SetStatus($"DELETED PROFILE '{p.ExecutableName}'", 100);
            }
        }

        private void SaveActiveProfile(bool showStatus = false)
        {
            if (_session.ActiveProfile is null) return;
            _session.SaveProfile(force: showStatus);

            if (showStatus)
            {
                RefreshProfilesGrid();
                UpdateRailInfo();
                SetStatus($"SAVED TABLE ({_session.ActiveProfile.Entries.Count} STATS, {_session.ActiveProfile.PortableEntryCount} PORTABLE)", 100);
            }
        }

        private void UpdateRailInfo()
        {
            if (!_session.Process.IsAttached)
            {
                lblRailInfo.Text = "PID: --\r\nARCH: --\r\nSTATS: 0  |  PORT: 0";
                return;
            }

            int statCount = _session.ActiveProfile?.Entries.Count ?? 0;
            int portCount = _session.ActiveProfile?.PortableEntryCount ?? 0;
            string arch = _session.Process.Is64Bit ? "x64" : "x86";
            lblRailInfo.Text = $"PID: {_session.Process.Pid}\r\nARCH: {arch}\r\nSTATS: {statCount}  |  PORT: {portCount}";
        }

        private bool EnsureAttached()
        {
            if (_session.Process.IsAttached) return true;
            SetStatus("ATTACH TO A SINGLE-PLAYER GAME FIRST", 0);
            return false;
        }

        private ScanCompareMode GetSelectedCompareMode()
        {
            return cmbCompareMode.SelectedIndex switch
            {
                1 => ScanCompareMode.Decreased,
                2 => ScanCompareMode.Increased,
                3 => ScanCompareMode.Changed,
                4 => ScanCompareMode.Unchanged,
                5 => ScanCompareMode.Between,
                6 => ScanCompareMode.UnknownInitial,
                _ => ScanCompareMode.Exact
            };
        }

        private ScanValueType GetSelectedValueType()
        {
            return cmbValueType.SelectedItem is ScanValueType t ? t : ScanValueType.Int32;
        }

        private IProgress<(int Percent, string Status)> CreateProgress()
        {
            return new Progress<(int Percent, string Status)>(p =>
             {
                 prgScan.StatusText = p.Status;
                 prgScan.Value = p.Percent;
             });
        }

        private CancellationTokenSource BeginOperation()
        {
            CancelActiveOperation();
            _opRunning = true;
            _opCts = new CancellationTokenSource();
            btnCancelOp.Visible = true;
            prgScan.BeginOperationTracking();
            return _opCts;
        }

        private void EndOperation()
        {
            _opRunning = false;
            btnCancelOp.Visible = false;
            prgScan.EndOperationTracking();
            if (_opCts is not null)
            {
                _opCts.Dispose();
                _opCts = null;
            }
        }

        private void CancelActiveOperation()
        {
            if (_opCts is not null)
            {
                try { _opCts.Cancel(); } catch { }
            }
        }

        private void SetStatus(string text, int progress)
        {
            prgScan.StatusText = text;
            prgScan.Value = Math.Clamp(progress, 0, 100);
        }

        private static bool TryParseHexAddress(string input, out ulong address)
        {
            address = 0;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string clean = input.Trim();
            if (clean.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) clean = clean[2..];
            return ulong.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out address) && address >= 0x10000UL;
        }

        private void OpenInLiveMemoryViewer(ulong address)
        {
            if (!EnsureAttached() || address < 0x10000UL) return;

            if (_memoryViewerForm is null || _memoryViewerForm.IsDisposed)
            {
                _memoryViewerPanel = new BTMemoryViewerPanel(_session);
                _memoryViewerPanel.StatusReported += (msg, pct) => SetStatus(msg, pct);

                _memoryViewerForm = new Form
                {
                    Text = $"ByteTools | Live Memory & Disassembly Viewer",
                    Size = new Size(1060, 680),
                    StartPosition = FormStartPosition.CenterParent,
                    BackColor = Color.FromArgb(9, 9, 12),
                    ForeColor = Color.FromArgb(238, 238, 242)
                };
                _memoryViewerForm.Controls.Add(_memoryViewerPanel);
            }

            _memoryViewerPanel!.InspectAddress(address);
            if (!_memoryViewerForm.Visible) _memoryViewerForm.Show(this);
            _memoryViewerForm.BringToFront();
        }

        private void aboutButton_Click(object sender, EventArgs e)
        {
            using var dlg = new AboutForm();
            dlg.ShowDialog(this);
        }

        private void bmacLink_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            AboutForm.OpenExternalUrl(AboutForm.DonateUrl);
        }
    }
}