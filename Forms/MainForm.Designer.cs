#pragma warning disable WFO1000
#nullable enable

using System.Drawing;
using System.Windows.Forms;
using ByteTools_Modding_Engine.UI;

namespace ByteTools_Modding_Engine
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer? components = null;
        private System.Windows.Forms.Timer tmrLiveHitRefresh = null!;
        private System.Windows.Forms.Timer tmrDissectRefresh = null!;
        private BTContextMenu ctxGridHits = null!;
        private ToolStripMenuItem mHitAdd = null!;
        private ToolStripMenuItem mHitAddEdit = null!;
        private ToolStripSeparator mHitSep1 = null!;
        private ToolStripMenuItem mHitNudge = null!;
        private ToolStripMenuItem mHitTrace = null!;
        private ToolStripMenuItem mHitDissect = null!;
        private ToolStripMenuItem mHitBrowseMem = null!;
        private ToolStripMenuItem mHitFindUnityObj = null!;
        private ToolStripSeparator mHitSep2 = null!;
        private ToolStripMenuItem mHitCopy = null!;
        private ToolStripMenuItem mHitSelectAll = null!;
        private ToolStripMenuItem mHitPurge = null!;
        private BTContextMenu ctxGridWatch = null!;
        private ToolStripMenuItem mWatchChange = null!;
        private ToolStripMenuItem mWatchRename = null!;
        private ToolStripMenuItem mWatchFreeze = null!;
        private ToolStripSeparator mWatchSep1 = null!;
        private ToolStripMenuItem mWatchPersist = null!;
        private ToolStripMenuItem mWatchTrace = null!;
        private ToolStripMenuItem mWatchDissect = null!;
        private ToolStripMenuItem mWatchBrowseMem = null!;
        private ToolStripMenuItem mWatchFindUnityObj = null!;
        private ToolStripSeparator mWatchSep2 = null!;
        private ToolStripMenuItem mWatchCopy = null!;
        private ToolStripMenuItem mWatchSelectAll = null!;
        private ToolStripSeparator mWatchSep3 = null!;
        private ToolStripMenuItem mWatchDelete = null!;
        private BTContextMenu ctxGridCodeHits = null!;
        private ToolStripMenuItem mCodeBrowseMem = null!;
        private ToolStripMenuItem mCodeInspectBase = null!;
        private ToolStripMenuItem mCodeNop = null!;
        private ToolStripSeparator mCodeSep1 = null!;
        private ToolStripMenuItem mCodeCopyAddr = null!;
        private DataGridViewTextBoxColumn colHitAddress = null!;
        private DataGridViewTextBoxColumn colHitType = null!;
        private DataGridViewTextBoxColumn colHitValue = null!;
        private DataGridViewTextBoxColumn colHitPrev = null!;
        private DataGridViewTextBoxColumn colHitStatus = null!;
        private DataGridViewTextBoxColumn colHitLocation = null!;
        private DataGridViewTextBoxColumn colWatchFreeze = null!;
        private DataGridViewTextBoxColumn colWatchGroup = null!;
        private DataGridViewTextBoxColumn colWatchLabel = null!;
        private DataGridViewTextBoxColumn colWatchType = null!;
        private DataGridViewTextBoxColumn colWatchValue = null!;
        private DataGridViewTextBoxColumn colWatchHotkey = null!;
        private DataGridViewTextBoxColumn colWatchAddress = null!;
        private DataGridViewTextBoxColumn colWatchPersist = null!;
        private DataGridViewTextBoxColumn colWatchStatus = null!;
        private DataGridViewTextBoxColumn colDissectOffset = null!;
        private DataGridViewTextBoxColumn colDissectAddress = null!;
        private DataGridViewTextBoxColumn colDissectHex = null!;
        private DataGridViewTextBoxColumn colDissectInt32 = null!;
        private DataGridViewTextBoxColumn colDissectFloat = null!;
        private DataGridViewTextBoxColumn colDissectDouble = null!;
        private DataGridViewTextBoxColumn colDissectPtrStr = null!;
        private DataGridViewTextBoxColumn colDissectCmpVal = null!;
        private DataGridViewTextBoxColumn colDissectDiff = null!;
        private DataGridViewTextBoxColumn colDissectHint = null!;
        private DataGridViewTextBoxColumn colPtrChain = null!;
        private DataGridViewTextBoxColumn colPtrDepth = null!;
        private DataGridViewTextBoxColumn colPtrConf = null!;
        private DataGridViewTextBoxColumn colPtrAddr = null!;
        private DataGridViewTextBoxColumn colAobAddress = null!;
        private DataGridViewTextBoxColumn colAobModule = null!;
        private DataGridViewTextBoxColumn colAobOffset = null!;
        private DataGridViewTextBoxColumn colDumpName = null!;
        private DataGridViewTextBoxColumn colDumpBase = null!;
        private DataGridViewTextBoxColumn colDumpSize = null!;
        private DataGridViewTextBoxColumn colDumpPath = null!;
        private DataGridViewTextBoxColumn colProfGame = null!;
        private DataGridViewTextBoxColumn colProfExe = null!;
        private DataGridViewTextBoxColumn colProfEngine = null!;
        private DataGridViewTextBoxColumn colProfCount = null!;
        private DataGridViewTextBoxColumn colProfAuthor = null!;
        private DataGridViewTextBoxColumn colProfUpdated = null!;
        private BTWindowFrame frameRoot = null!;
        private Panel pnlRail = null!;
        private BTNavTab navEasy = null!;
        private BTNavTab navWatch = null!;
        private BTNavTab navDissect = null!;
        private BTNavTab navCodeLab = null!;
        private BTNavTab navTools = null!;
        private BTNavTab navDumper = null!;
        private BTNavTab navSettings = null!;
        private BTToggle tglProMode = null!;
        private BTDivider divRail = null!;
        private BTBadge bdgEngine = null!;
        private Label lblRailInfo = null!;
        private BTButton btnQuickSave = null!;
        private Panel pnlContent = null!;
        private Panel pnlAttachBar = null!;
        private BTComboBox cmbProcess = null!;
        private BTButton btnRefreshProcs = null!;
        private BTButton btnAttach = null!;
        private BTBadge bdgAttachState = null!;
        private Panel pnlStatusBar = null!;
        private BTProgressBar prgScan = null!;
        private BTButton btnCancelOp = null!;
        private Panel pnlPages = null!;
        private Panel pnlPageEasy = null!;
        private BTWizardBanner wizBanner = null!;
        private BTPanel pnlEasyControls = null!;
        private BTPresetChipBar presetBar = null!;
        private Label lblStatName = null!;
        private BTTextBox txtStatName = null!;
        private Label lblScanValue = null!;
        private BTTextBox txtScanValue = null!;
        private Label lblScanMax = null!;
        private BTTextBox txtScanValueMax = null!;
        private Label lblCompareMode = null!;
        private BTComboBox cmbCompareMode = null!;
        private Label lblValueType = null!;
        private BTComboBox cmbValueType = null!;
        private BTToggle tglSmartMode = null!;
        private Label lblTransformMode = null!;
        private BTComboBox cmbTransformMode = null!;
        private Label lblTransformA = null!;
        private BTTextBox txtTransformParamA = null!;
        private Label lblTransformB = null!;
        private BTTextBox txtTransformParamB = null!;
        private Label lblTransformHint = null!;
        private BTButton btnFirstScan = null!;
        private BTButton btnNextScan = null!;
        private BTButton btnVerifyTop = null!;
        private BTButton btnStartBisect = null!;
        private BTButton btnSymbolFind = null!;
        private BTButton btnResetScan = null!;
        private Label lblEasyHint = null!;
        private Panel pnlBisectBar = null!;
        private Label lblBisectPrompt = null!;
        private BTButton btnBisectYes = null!;
        private BTButton btnBisectNo = null!;
        private BTButton btnBisectUndo = null!;
        private BTButton btnBisectCancel = null!;
        private BTPanel pnlEasyResults = null!;
        private Panel pnlHitActions = null!;
        private BTButton btnAddSelected = null!;
        private BTButton btnTestNudge = null!;
        private BTButton btnTraceHitWriter = null!;
        private BTButton btnDissectHit = null!;
        private BTButton btnPurgeMirrors = null!;
        private Label lblHitCount = null!;
        private BTDataGrid gridHits = null!;
        private Panel pnlPageWatch = null!;
        private BTPanel pnlWatchTop = null!;
        private Label lblWatchGroup = null!;
        private BTTextBox txtWatchGroup = null!;
        private Label lblWatchLabel = null!;
        private BTTextBox txtWatchLabel = null!;
        private Label lblWatchValue = null!;
        private BTTextBox txtWatchValue = null!;
        private Label lblWatchHotkey = null!;
        private BTHotkeyBox hkWatchEntry = null!;
        private Label lblHotkeyAction = null!;
        private BTComboBox cmbHotkeyAction = null!;
        private Label lblHotkeyStep = null!;
        private BTTextBox txtHotkeyStep = null!;
        private BTButton btnApplyHotkey = null!;
        private BTButton btnRestoreAllWrites = null!;
        private BTButton btnSetWatchValue = null!;
        private BTButton btnToggleFreeze = null!;
        private BTButton btnUndoWrite = null!;
        private BTButton btnClimbPointer = null!;
        private BTButton btnReResolveAll = null!;
        private BTButton btnTraceWatchWriter = null!;
        private BTButton btnDissectWatch = null!;
        private BTButton btnRunCtScript = null!;
        private BTButton btnRemoveWatch = null!;
        private BTPanel pnlWatchGridHost = null!;
        private Panel pnlTableBar = null!;
        private BTComboBox cmbWatchGroupFilter = null!;
        private BTButton btnImportTable = null!;
        private BTButton btnExportBvt = null!;
        private BTButton btnExportCt = null!;
        private BTButton btnMakePortable = null!;
        private Label lblTableSummary = null!;
        private BTDataGrid gridWatch = null!;
        private Panel pnlPageDissect = null!;
        private Panel pnlDissectModeBar = null!;
        private BTButton btnModeRawStruct = null!;
        private BTButton btnModeUeTree = null!;
        private BTButton btnUeInitReflect = null!;
        private Label lblUeReflectStatus = null!;
        private Panel pnlDissectRawContainer = null!;
        private BTPanel pnlDissectTop = null!;
        private BTTextBox txtDissectAddr = null!;
        private BTComboBox cmbDissectSize = null!;
        private BTButton btnDissectGo = null!;
        private BTButton btnDissectBack = null!;
        private BTButton btnDissectShiftDown = null!;
        private BTButton btnDissectShiftUp = null!;
        private BTButton btnDissectFollowPtr = null!;
        private BTToggle tglDissectLive = null!;
        private Label lblDissectCompare = null!;
        private BTTextBox txtDissectCompareAddr = null!;
        private BTButton btnDissectCompare = null!;
        private BTButton btnDissectClearCompare = null!;
        private BTToggle tglDissectDiffOnly = null!;
        private Label lblDissectCompareStats = null!;
        private BTButton btnDissectAddFloat = null!;
        private BTButton btnDissectAddInt = null!;
        private BTButton btnDissectAddDouble = null!;
        private BTButton btnDissectCopyCpp = null!;
        private BTButton btnDissectCopyCs = null!;
        private Label lblDissectHint = null!;
        private BTPanel pnlDissectGridHost = null!;
        private BTDataGrid gridDissect = null!;
        private Panel pnlDissectUeContainer = null!;
        private BTPanel pnlUeTreeTop = null!;
        private BTTextBox txtUeRootExpr = null!;
        private BTButton btnUeInspectRoot = null!;
        private BTButton btnUeQuickEngine = null!;
        private BTButton btnUeQuickWorld = null!;
        private BTButton btnUeQuickPawn = null!;
        private BTButton btnUeRefreshTree = null!;
        private BTToggle tglUeLiveRefresh = null!;
        private BTButton btnUeOpenRaw = null!;
        private BTTextBox txtUePropFilter = null!;
        private BTButton btnUeFindProp = null!;
        private BTTextBox txtUeEditVal = null!;
        private BTButton btnUeWriteVal = null!;
        private BTButton btnUeAddChain = null!;
        private BTButton btnUeDumpClassH = null!;
        private Label lblUeNodeInfo = null!;
        private BTTextBox txtUeObjSearch = null!;
        private BTButton btnUeObjSearch = null!;
        private BTComboBox cmbUeObjResults = null!;
        private BTButton btnUeOpenSelectedObj = null!;
        private BTPanel pnlUeTreeHost = null!;
        private TreeView treeUeObjects = null!;
        private BTButton btnModeUnityTree = null!;
        private BTButton btnUnityInitReflect = null!;
        private Panel pnlDissectUnityContainer = null!;
        private BTPanel pnlUnityTreeTop = null!;
        private BTTextBox txtUnityRootExpr = null!;
        private BTButton btnUnityInspectRoot = null!;
        private BTButton btnUnityLoadSingletons = null!;
        private BTButton btnUnityLoadScene = null!;
        private BTButton btnUnityRefreshTree = null!;
        private BTToggle tglUnityLiveRefresh = null!;
        private BTButton btnUnityOpenRaw = null!;
        private BTTextBox txtUnityPropFilter = null!;
        private BTButton btnUnityFindProp = null!;
        private BTTextBox txtUnityEditVal = null!;
        private BTButton btnUnityWriteVal = null!;
        private BTButton btnUnityAddChain = null!;
        private BTButton btnUnityDumpClass = null!;
        private Label lblUnityNodeInfo = null!;
        private BTComboBox cmbUnitySearchScope = null!;
        private BTTextBox txtUnityObjSearch = null!;
        private BTButton btnUnityObjSearch = null!;
        private BTComboBox cmbUnityObjResults = null!;
        private BTButton btnUnityOpenSelectedObj = null!;
        private BTPanel pnlUnityTreeHost = null!;
        private TreeView treeUnityObjects = null!;
        private BTButton btnDumpUnitySdk = null!;
        private BTButton btnDumpUnityJson = null!;
        private BTToggle tglAutoUnityAnchor = null!;
        private Panel pnlPageCodeLab = null!;
        private BTPanel pnlCodeTop = null!;
        private BTTextBox txtCodeWatchAddr = null!;
        private BTComboBox cmbCodeWatchMode = null!;
        private BTNumericStepper numCodeWatchSec = null!;
        private BTButton btnStartCodeWatch = null!;
        private BTButton btnStopCodeWatch = null!;
        private Label lblCodeEngineMode = null!;
        private BTButton btnCodeNop = null!;
        private BTTextBox txtCodeOverrideVal = null!;
        private BTButton btnCodeOverride = null!;
        private BTButton btnCodeInspectBase = null!;
        private BTButton btnCodeMakeRoot = null!;
        private BTButton btnCodeRestorePatches = null!;
        private BTPanel pnlCodeHitsHost = null!;
        private BTDataGrid gridCodeHits = null!;
        private Panel pnlCodeBottom = null!;
        private BTPanel pnlCodeTraceHost = null!;
        private TextBox txtCodeDisasm = null!;
        private BTPanel pnlAaStudioHost = null!;
        private Panel pnlAaBar = null!;
        private BTButton btnRunAaScript = null!;
        private BTButton btnStopAaScript = null!;
        private BTButton btnLoadCtScript = null!;
        private BTButton btnAaTemplate = null!;
        private TextBox txtAaScript = null!;
        private Panel pnlPageTools = null!;
        private BTPanel pnlPtrPanel = null!;
        private Panel pnlPtrBar = null!;
        private BTTextBox txtPtrTargetAddr = null!;
        private BTNumericStepper numPtrDepth = null!;
        private BTNumericStepper numPtrOffset = null!;
        private BTButton btnRunPtrClimb = null!;
        private BTButton btnAttachChainToWatch = null!;
        private BTButton btnSavePointermap = null!;
        private BTButton btnComparePointermap = null!;
        private Panel pnlRootAnchorBar = null!;
        private BTTextBox txtAnchorName = null!;
        private BTTextBox txtAnchorAob = null!;
        private BTComboBox cmbAnchorReg = null!;
        private BTButton btnInstallAnchor = null!;
        private BTButton btnClearAnchors = null!;
        private BTDataGrid gridPointers = null!;
        private BTPanel pnlAobPanel = null!;
        private Panel pnlAobBar = null!;
        private BTComboBox cmbAobModule = null!;
        private BTTextBox txtAobPattern = null!;
        private BTButton btnRunAobScan = null!;
        private BTButton btnMakeSig = null!;
        private BTButton btnAobAddWatch = null!;
        private BTDataGrid gridAob = null!;
        private Panel pnlPageDumper = null!;
        private BTPanel pnlDumpTop = null!;
        private BTComboBox cmbDumpModule = null!;
        private BTButton btnDumpRefreshMods = null!;
        private BTButton btnDumpPe = null!;
        private BTButton btnDumpEngineReport = null!;
        private BTButton btnDumpUeSdk = null!;
        private BTButton btnDumpUsmap = null!;
        private BTButton btnOpenDumpsFolder = null!;
        private BTToggle tglDumpFixPe = null!;
        private BTToggle tglDumpRebasePe = null!;
        private BTToggle tglDumpUtf16 = null!;
        private BTTextBox txtDumpStringsFilter = null!;
        private BTNumericStepper numDumpMinStrLen = null!;
        private BTButton btnDumpStrings = null!;
        private BTTextBox txtDumpRegionAddr = null!;
        private BTNumericStepper numDumpRegionKb = null!;
        private BTButton btnDumpRegion = null!;
        private BTPanel pnlDumpModulesHost = null!;
        private BTDataGrid gridDumpModules = null!;
        private Panel pnlPageSettings = null!;
        private Panel pnlSettingsTabBar = null!;
        private BTButton btnSetTabGeneral = null!;
        private BTButton btnSetTabPerf = null!;
        private BTButton btnSetTabHotkeys = null!;
        private BTButton btnSetTabVeh = null!;
        private Panel pnlSettingsTabHost = null!;
        private BTPanel pnlSettingsGeneral = null!;
        private BTPanel pnlSettingsPerf = null!;
        private BTPanel pnlSettingsHotkeys = null!;
        private BTPanel pnlSettingsVeh = null!;
        private Label lblHkOverlayToggle = null!;
        private BTHotkeyBox hkOverlayToggle = null!;
        private Label lblHkScanUnknown = null!;
        private BTHotkeyBox hkScanUnknown = null!;
        private Label lblHkScanIncreased = null!;
        private BTHotkeyBox hkScanIncreased = null!;
        private Label lblHkScanDecreased = null!;
        private BTHotkeyBox hkScanDecreased = null!;
        private Label lblHkScanChanged = null!;
        private BTHotkeyBox hkScanChanged = null!;
        private Label lblHkScanUnchanged = null!;
        private BTHotkeyBox hkScanUnchanged = null!;
        private Label lblHkScanReset = null!;
        private BTHotkeyBox hkScanReset = null!;
        private BTToggle tglSafeFreeze = null!;
        private BTToggle tglAutoVerify = null!;
        private BTToggle tglAutoClimb = null!;
        private BTToggle tglAutoLoadProfiles = null!;
        private BTToggle tglAutoUnrealAnchor = null!;
        private BTToggle tglGlobalHotkeys = null!;
        private BTToggle tglHotkeyBeep = null!;
        private BTToggle tglSkipUnpagedMemory = null!;
        private BTToggle tglScanMappedMemory = null!;
        private BTToggle tglEnableVehDebugger = null!;
        private Label lblFreezeMs = null!;
        private BTNumericStepper numFreezeMs = null!;
        private Label lblChunkMb = null!;
        private BTNumericStepper numScanChunkMb = null!;
        private Label lblDefaultAuthor = null!;
        private BTTextBox txtDefaultAuthor = null!;
        private Label lblVehStatusNote = null!;
        private BTButton btnSaveSettings = null!;
        private BTButton btnCheckUpdates = null!;
        private BTPanel pnlProfilesPanel = null!;
        private Panel pnlProfileBar = null!;
        private BTButton btnRefreshProfiles = null!;
        private BTButton btnImportProfile = null!;
        private BTButton btnExportProfile = null!;
        private BTButton btnDeleteProfile = null!;
        private BTDataGrid gridProfiles = null!;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            DataGridViewCellStyle dataGridViewCellStyle4 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle5 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle6 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle7 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle8 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle9 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle10 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle11 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle12 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle13 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle14 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle15 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle1 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle2 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle3 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle16 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle17 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle18 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle19 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle20 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle21 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle22 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle23 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle24 = new DataGridViewCellStyle();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));
            tmrLiveHitRefresh = new System.Windows.Forms.Timer(components);
            tmrDissectRefresh = new System.Windows.Forms.Timer(components);
            frameRoot = new BTWindowFrame();
            aboutButton = new BTButton();
            pnlContent = new Panel();
            pnlPages = new Panel();
            pnlPageWatch = new Panel();
            pnlWatchGridHost = new BTPanel();
            gridWatch = new BTDataGrid();
            colWatchFreeze = new DataGridViewTextBoxColumn();
            colWatchGroup = new DataGridViewTextBoxColumn();
            colWatchLabel = new DataGridViewTextBoxColumn();
            colWatchType = new DataGridViewTextBoxColumn();
            colWatchValue = new DataGridViewTextBoxColumn();
            colWatchHotkey = new DataGridViewTextBoxColumn();
            colWatchAddress = new DataGridViewTextBoxColumn();
            colWatchPersist = new DataGridViewTextBoxColumn();
            colWatchStatus = new DataGridViewTextBoxColumn();
            ctxGridWatch = new BTContextMenu();
            mWatchChange = new ToolStripMenuItem();
            mWatchRename = new ToolStripMenuItem();
            mWatchFreeze = new ToolStripMenuItem();
            mWatchSep1 = new ToolStripSeparator();
            mWatchPersist = new ToolStripMenuItem();
            mWatchTrace = new ToolStripMenuItem();
            mWatchDissect = new ToolStripMenuItem();
            mWatchFindUnityObj = new ToolStripMenuItem();
            mWatchBrowseMem = new ToolStripMenuItem();
            mWatchSep2 = new ToolStripSeparator();
            mWatchCopy = new ToolStripMenuItem();
            mWatchSelectAll = new ToolStripMenuItem();
            mWatchSep3 = new ToolStripSeparator();
            mWatchDelete = new ToolStripMenuItem();
            pnlTableBar = new Panel();
            lblTableSummary = new Label();
            btnMakePortable = new BTButton();
            btnExportCt = new BTButton();
            btnExportBvt = new BTButton();
            btnImportTable = new BTButton();
            cmbWatchGroupFilter = new BTComboBox();
            pnlWatchTop = new BTPanel();
            btnRemoveWatch = new BTButton();
            btnRunCtScript = new BTButton();
            btnDissectWatch = new BTButton();
            btnTraceWatchWriter = new BTButton();
            btnReResolveAll = new BTButton();
            btnClimbPointer = new BTButton();
            btnUndoWrite = new BTButton();
            btnToggleFreeze = new BTButton();
            btnSetWatchValue = new BTButton();
            btnRestoreAllWrites = new BTButton();
            btnApplyHotkey = new BTButton();
            txtHotkeyStep = new BTTextBox();
            lblHotkeyStep = new Label();
            cmbHotkeyAction = new BTComboBox();
            lblHotkeyAction = new Label();
            hkWatchEntry = new BTHotkeyBox();
            lblWatchHotkey = new Label();
            txtWatchValue = new BTTextBox();
            lblWatchValue = new Label();
            txtWatchLabel = new BTTextBox();
            lblWatchLabel = new Label();
            txtWatchGroup = new BTTextBox();
            lblWatchGroup = new Label();
            pnlPageEasy = new Panel();
            pnlEasyResults = new BTPanel();
            gridHits = new BTDataGrid();
            colHitAddress = new DataGridViewTextBoxColumn();
            colHitType = new DataGridViewTextBoxColumn();
            colHitValue = new DataGridViewTextBoxColumn();
            colHitPrev = new DataGridViewTextBoxColumn();
            colHitStatus = new DataGridViewTextBoxColumn();
            colHitLocation = new DataGridViewTextBoxColumn();
            ctxGridHits = new BTContextMenu();
            mHitAdd = new ToolStripMenuItem();
            mHitAddEdit = new ToolStripMenuItem();
            mHitSep1 = new ToolStripSeparator();
            mHitNudge = new ToolStripMenuItem();
            mHitTrace = new ToolStripMenuItem();
            mHitDissect = new ToolStripMenuItem();
            mHitFindUnityObj = new ToolStripMenuItem();
            mHitBrowseMem = new ToolStripMenuItem();
            mHitSep2 = new ToolStripSeparator();
            mHitCopy = new ToolStripMenuItem();
            mHitSelectAll = new ToolStripMenuItem();
            mHitPurge = new ToolStripMenuItem();
            pnlHitActions = new Panel();
            lblHitCount = new Label();
            btnPurgeMirrors = new BTButton();
            btnDissectHit = new BTButton();
            btnTraceHitWriter = new BTButton();
            btnTestNudge = new BTButton();
            btnAddSelected = new BTButton();
            pnlBisectBar = new Panel();
            btnBisectCancel = new BTButton();
            btnBisectUndo = new BTButton();
            btnBisectNo = new BTButton();
            btnBisectYes = new BTButton();
            lblBisectPrompt = new Label();
            pnlEasyControls = new BTPanel();
            lblEasyHint = new Label();
            btnResetScan = new BTButton();
            btnSymbolFind = new BTButton();
            btnStartBisect = new BTButton();
            btnVerifyTop = new BTButton();
            btnNextScan = new BTButton();
            btnFirstScan = new BTButton();
            lblTransformHint = new Label();
            txtTransformParamB = new BTTextBox();
            lblTransformB = new Label();
            txtTransformParamA = new BTTextBox();
            lblTransformA = new Label();
            cmbTransformMode = new BTComboBox();
            lblTransformMode = new Label();
            tglSmartMode = new BTToggle();
            cmbValueType = new BTComboBox();
            lblValueType = new Label();
            cmbCompareMode = new BTComboBox();
            lblCompareMode = new Label();
            txtScanValueMax = new BTTextBox();
            lblScanMax = new Label();
            txtScanValue = new BTTextBox();
            lblScanValue = new Label();
            txtStatName = new BTTextBox();
            lblStatName = new Label();
            presetBar = new BTPresetChipBar();
            wizBanner = new BTWizardBanner();
            pnlPageCodeLab = new Panel();
            pnlCodeBottom = new Panel();
            pnlAaStudioHost = new BTPanel();
            txtAaScript = new TextBox();
            pnlAaBar = new Panel();
            btnAaTemplate = new BTButton();
            btnLoadCtScript = new BTButton();
            btnStopAaScript = new BTButton();
            btnRunAaScript = new BTButton();
            pnlCodeTraceHost = new BTPanel();
            txtCodeDisasm = new TextBox();
            pnlCodeHitsHost = new BTPanel();
            gridCodeHits = new BTDataGrid();
            colCodeHitsCount = new DataGridViewTextBoxColumn();
            colCodeHitsLocation = new DataGridViewTextBoxColumn();
            colCodeHitsInstruction = new DataGridViewTextBoxColumn();
            colCodeHitsBytes = new DataGridViewTextBoxColumn();
            colCodeHitsBaseReg = new DataGridViewTextBoxColumn();
            colCodeHitsOffset = new DataGridViewTextBoxColumn();
            ctxGridCodeHits = new BTContextMenu();
            mCodeBrowseMem = new ToolStripMenuItem();
            mCodeInspectBase = new ToolStripMenuItem();
            mCodeNop = new ToolStripMenuItem();
            mCodeSep1 = new ToolStripSeparator();
            mCodeCopyAddr = new ToolStripMenuItem();
            pnlCodeTop = new BTPanel();
            btnCodeRestorePatches = new BTButton();
            btnCodeMakeRoot = new BTButton();
            btnCodeInspectBase = new BTButton();
            btnCodeOverride = new BTButton();
            txtCodeOverrideVal = new BTTextBox();
            btnCodeNop = new BTButton();
            lblCodeEngineMode = new Label();
            btnStopCodeWatch = new BTButton();
            btnStartCodeWatch = new BTButton();
            numCodeWatchSec = new BTNumericStepper();
            cmbCodeWatchMode = new BTComboBox();
            txtCodeWatchAddr = new BTTextBox();
            pnlPageDissect = new Panel();
            pnlDissectUeContainer = new Panel();
            pnlUeTreeHost = new BTPanel();
            treeUeObjects = new TreeView();
            pnlUeTreeTop = new BTPanel();
            btnUeOpenSelectedObj = new BTButton();
            cmbUeObjResults = new BTComboBox();
            btnUeObjSearch = new BTButton();
            txtUeObjSearch = new BTTextBox();
            lblUeNodeInfo = new Label();
            btnUeAddChain = new BTButton();
            btnUeWriteVal = new BTButton();
            txtUeEditVal = new BTTextBox();
            btnUeFindProp = new BTButton();
            txtUePropFilter = new BTTextBox();
            btnUeOpenRaw = new BTButton();
            tglUeLiveRefresh = new BTToggle();
            btnUeRefreshTree = new BTButton();
            btnUeQuickPawn = new BTButton();
            btnUeQuickWorld = new BTButton();
            btnUeQuickEngine = new BTButton();
            btnUeInspectRoot = new BTButton();
            txtUeRootExpr = new BTTextBox();
            btnUeDumpClassH = new BTButton();
            pnlDissectUnityContainer = new Panel();
            pnlUnityTreeHost = new BTPanel();
            treeUnityObjects = new TreeView();
            pnlUnityTreeTop = new BTPanel();
            btnUnityOpenSelectedObj = new BTButton();
            cmbUnityObjResults = new BTComboBox();
            btnUnityObjSearch = new BTButton();
            txtUnityObjSearch = new BTTextBox();
            cmbUnitySearchScope = new BTComboBox();
            lblUnityNodeInfo = new Label();
            btnUnityDumpClass = new BTButton();
            btnUnityAddChain = new BTButton();
            btnUnityWriteVal = new BTButton();
            txtUnityEditVal = new BTTextBox();
            btnUnityFindProp = new BTButton();
            txtUnityPropFilter = new BTTextBox();
            btnUnityOpenRaw = new BTButton();
            tglUnityLiveRefresh = new BTToggle();
            btnUnityRefreshTree = new BTButton();
            btnUnityLoadScene = new BTButton();
            btnUnityLoadSingletons = new BTButton();
            btnUnityInspectRoot = new BTButton();
            txtUnityRootExpr = new BTTextBox();
            pnlDissectRawContainer = new Panel();
            pnlDissectGridHost = new BTPanel();
            gridDissect = new BTDataGrid();
            colDissectOffset = new DataGridViewTextBoxColumn();
            colDissectAddress = new DataGridViewTextBoxColumn();
            colDissectHex = new DataGridViewTextBoxColumn();
            colDissectInt32 = new DataGridViewTextBoxColumn();
            colDissectFloat = new DataGridViewTextBoxColumn();
            colDissectDouble = new DataGridViewTextBoxColumn();
            colDissectPtrStr = new DataGridViewTextBoxColumn();
            colDissectCmpVal = new DataGridViewTextBoxColumn();
            colDissectDiff = new DataGridViewTextBoxColumn();
            colDissectHint = new DataGridViewTextBoxColumn();
            pnlDissectTop = new BTPanel();
            lblDissectHint = new Label();
            btnDissectAddDouble = new BTButton();
            btnDissectAddInt = new BTButton();
            btnDissectAddFloat = new BTButton();
            lblDissectCompareStats = new Label();
            tglDissectDiffOnly = new BTToggle();
            btnDissectClearCompare = new BTButton();
            btnDissectCompare = new BTButton();
            txtDissectCompareAddr = new BTTextBox();
            lblDissectCompare = new Label();
            tglDissectLive = new BTToggle();
            btnDissectFollowPtr = new BTButton();
            btnDissectShiftUp = new BTButton();
            btnDissectShiftDown = new BTButton();
            btnDissectBack = new BTButton();
            btnDissectGo = new BTButton();
            cmbDissectSize = new BTComboBox();
            txtDissectAddr = new BTTextBox();
            btnDissectCopyCs = new BTButton();
            btnDissectCopyCpp = new BTButton();
            pnlDissectModeBar = new Panel();
            lblUeReflectStatus = new Label();
            btnUnityInitReflect = new BTButton();
            btnUeInitReflect = new BTButton();
            btnModeUnityTree = new BTButton();
            btnModeUeTree = new BTButton();
            btnModeRawStruct = new BTButton();
            pnlPageSettings = new Panel();
            pnlProfilesPanel = new BTPanel();
            gridProfiles = new BTDataGrid();
            colProfGame = new DataGridViewTextBoxColumn();
            colProfExe = new DataGridViewTextBoxColumn();
            colProfEngine = new DataGridViewTextBoxColumn();
            colProfCount = new DataGridViewTextBoxColumn();
            colProfAuthor = new DataGridViewTextBoxColumn();
            colProfUpdated = new DataGridViewTextBoxColumn();
            pnlProfileBar = new Panel();
            btnDeleteProfile = new BTButton();
            btnExportProfile = new BTButton();
            btnImportProfile = new BTButton();
            btnRefreshProfiles = new BTButton();
            pnlSettingsTabHost = new Panel();
            pnlSettingsGeneral = new BTPanel();
            txtDefaultAuthor = new BTTextBox();
            lblDefaultAuthor = new Label();
            tglAutoUnrealAnchor = new BTToggle();
            tglAutoLoadProfiles = new BTToggle();
            tglAutoClimb = new BTToggle();
            tglAutoVerify = new BTToggle();
            tglSafeFreeze = new BTToggle();
            tglAutoUnityAnchor = new BTToggle();
            pnlSettingsPerf = new BTPanel();
            numScanChunkMb = new BTNumericStepper();
            lblChunkMb = new Label();
            numFreezeMs = new BTNumericStepper();
            lblFreezeMs = new Label();
            tglScanMappedMemory = new BTToggle();
            tglSkipUnpagedMemory = new BTToggle();
            pnlSettingsVeh = new BTPanel();
            lblVehStatusNote = new Label();
            tglEnableVehDebugger = new BTToggle();
            pnlSettingsHotkeys = new BTPanel();
            tglHotkeyBeep = new BTToggle();
            tglGlobalHotkeys = new BTToggle();
            hkScanReset = new BTHotkeyBox();
            lblHkScanReset = new Label();
            hkScanUnchanged = new BTHotkeyBox();
            lblHkScanUnchanged = new Label();
            hkScanChanged = new BTHotkeyBox();
            lblHkScanChanged = new Label();
            hkScanDecreased = new BTHotkeyBox();
            lblHkScanDecreased = new Label();
            hkScanIncreased = new BTHotkeyBox();
            lblHkScanIncreased = new Label();
            hkScanUnknown = new BTHotkeyBox();
            lblHkScanUnknown = new Label();
            hkOverlayToggle = new BTHotkeyBox();
            lblHkOverlayToggle = new Label();
            pnlSettingsTabBar = new Panel();
            btnCheckUpdates = new BTButton();
            btnSaveSettings = new BTButton();
            btnSetTabVeh = new BTButton();
            btnSetTabHotkeys = new BTButton();
            btnSetTabPerf = new BTButton();
            btnSetTabGeneral = new BTButton();
            pnlPageTools = new Panel();
            pnlAobPanel = new BTPanel();
            gridAob = new BTDataGrid();
            colAobAddress = new DataGridViewTextBoxColumn();
            colAobModule = new DataGridViewTextBoxColumn();
            colAobOffset = new DataGridViewTextBoxColumn();
            pnlAobBar = new Panel();
            btnAobAddWatch = new BTButton();
            btnMakeSig = new BTButton();
            btnRunAobScan = new BTButton();
            txtAobPattern = new BTTextBox();
            cmbAobModule = new BTComboBox();
            pnlPtrPanel = new BTPanel();
            gridPointers = new BTDataGrid();
            colPtrChain = new DataGridViewTextBoxColumn();
            colPtrDepth = new DataGridViewTextBoxColumn();
            colPtrConf = new DataGridViewTextBoxColumn();
            colPtrAddr = new DataGridViewTextBoxColumn();
            pnlRootAnchorBar = new Panel();
            btnClearAnchors = new BTButton();
            btnInstallAnchor = new BTButton();
            cmbAnchorReg = new BTComboBox();
            txtAnchorAob = new BTTextBox();
            txtAnchorName = new BTTextBox();
            pnlPtrBar = new Panel();
            btnComparePointermap = new BTButton();
            btnSavePointermap = new BTButton();
            btnAttachChainToWatch = new BTButton();
            btnRunPtrClimb = new BTButton();
            numPtrOffset = new BTNumericStepper();
            numPtrDepth = new BTNumericStepper();
            txtPtrTargetAddr = new BTTextBox();
            pnlPageDumper = new Panel();
            pnlDumpModulesHost = new BTPanel();
            gridDumpModules = new BTDataGrid();
            colDumpName = new DataGridViewTextBoxColumn();
            colDumpBase = new DataGridViewTextBoxColumn();
            colDumpSize = new DataGridViewTextBoxColumn();
            colDumpPath = new DataGridViewTextBoxColumn();
            pnlDumpTop = new BTPanel();
            btnDumpRegion = new BTButton();
            numDumpRegionKb = new BTNumericStepper();
            txtDumpRegionAddr = new BTTextBox();
            btnDumpStrings = new BTButton();
            numDumpMinStrLen = new BTNumericStepper();
            txtDumpStringsFilter = new BTTextBox();
            tglDumpUtf16 = new BTToggle();
            tglDumpRebasePe = new BTToggle();
            tglDumpFixPe = new BTToggle();
            btnOpenDumpsFolder = new BTButton();
            btnDumpEngineReport = new BTButton();
            btnDumpPe = new BTButton();
            btnDumpRefreshMods = new BTButton();
            cmbDumpModule = new BTComboBox();
            btnDumpUsmap = new BTButton();
            btnDumpUeSdk = new BTButton();
            btnDumpUnityJson = new BTButton();
            btnDumpUnitySdk = new BTButton();
            pnlStatusBar = new Panel();
            prgScan = new BTProgressBar();
            btnCancelOp = new BTButton();
            pnlAttachBar = new Panel();
            bdgAttachState = new BTBadge();
            btnAttach = new BTButton();
            btnRefreshProcs = new BTButton();
            cmbProcess = new BTComboBox();
            pnlRail = new Panel();
            bmacLink = new LinkLabel();
            label2 = new Label();
            btDivider1 = new BTDivider();
            btnQuickSave = new BTButton();
            lblRailInfo = new Label();
            bdgEngine = new BTBadge();
            divRail = new BTDivider();
            tglProMode = new BTToggle();
            navSettings = new BTNavTab();
            navDumper = new BTNavTab();
            navTools = new BTNavTab();
            navCodeLab = new BTNavTab();
            navDissect = new BTNavTab();
            navWatch = new BTNavTab();
            navEasy = new BTNavTab();
            frameRoot.SuspendLayout();
            pnlContent.SuspendLayout();
            pnlPages.SuspendLayout();
            pnlPageWatch.SuspendLayout();
            pnlWatchGridHost.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)gridWatch).BeginInit();
            ctxGridWatch.SuspendLayout();
            pnlTableBar.SuspendLayout();
            pnlWatchTop.SuspendLayout();
            pnlPageEasy.SuspendLayout();
            pnlEasyResults.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)gridHits).BeginInit();
            ctxGridHits.SuspendLayout();
            pnlHitActions.SuspendLayout();
            pnlBisectBar.SuspendLayout();
            pnlEasyControls.SuspendLayout();
            pnlPageCodeLab.SuspendLayout();
            pnlCodeBottom.SuspendLayout();
            pnlAaStudioHost.SuspendLayout();
            pnlAaBar.SuspendLayout();
            pnlCodeTraceHost.SuspendLayout();
            pnlCodeHitsHost.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)gridCodeHits).BeginInit();
            ctxGridCodeHits.SuspendLayout();
            pnlCodeTop.SuspendLayout();
            pnlPageDissect.SuspendLayout();
            pnlDissectUeContainer.SuspendLayout();
            pnlUeTreeHost.SuspendLayout();
            pnlUeTreeTop.SuspendLayout();
            pnlDissectUnityContainer.SuspendLayout();
            pnlUnityTreeHost.SuspendLayout();
            pnlUnityTreeTop.SuspendLayout();
            pnlDissectRawContainer.SuspendLayout();
            pnlDissectGridHost.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)gridDissect).BeginInit();
            pnlDissectTop.SuspendLayout();
            pnlDissectModeBar.SuspendLayout();
            pnlPageSettings.SuspendLayout();
            pnlProfilesPanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)gridProfiles).BeginInit();
            pnlProfileBar.SuspendLayout();
            pnlSettingsTabHost.SuspendLayout();
            pnlSettingsGeneral.SuspendLayout();
            pnlSettingsPerf.SuspendLayout();
            pnlSettingsVeh.SuspendLayout();
            pnlSettingsHotkeys.SuspendLayout();
            pnlSettingsTabBar.SuspendLayout();
            pnlPageTools.SuspendLayout();
            pnlAobPanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)gridAob).BeginInit();
            pnlAobBar.SuspendLayout();
            pnlPtrPanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)gridPointers).BeginInit();
            pnlRootAnchorBar.SuspendLayout();
            pnlPtrBar.SuspendLayout();
            pnlPageDumper.SuspendLayout();
            pnlDumpModulesHost.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)gridDumpModules).BeginInit();
            pnlDumpTop.SuspendLayout();
            pnlStatusBar.SuspendLayout();
            pnlAttachBar.SuspendLayout();
            pnlRail.SuspendLayout();
            SuspendLayout();
            // 
            // tmrLiveHitRefresh
            // 
            tmrLiveHitRefresh.Interval = 500;
            tmrLiveHitRefresh.Tick += tmrLiveHitRefresh_Tick;
            // 
            // tmrDissectRefresh
            // 
            tmrDissectRefresh.Interval = 220;
            tmrDissectRefresh.Tick += tmrDissectRefresh_Tick;
            // 
            // frameRoot
            // 
            frameRoot.AllowMaximize = false;
            frameRoot.AppIcon = Properties.Resources.btlogo1;
            frameRoot.AppIconSize = 30;
            frameRoot.AppTitle = "ByteTools";
            frameRoot.BackColor = Color.FromArgb(11, 12, 16);
            frameRoot.Controls.Add(aboutButton);
            frameRoot.Controls.Add(pnlContent);
            frameRoot.Controls.Add(pnlRail);
            frameRoot.Dock = DockStyle.Fill;
            frameRoot.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            frameRoot.ForeColor = Color.FromArgb(238, 240, 244);
            frameRoot.Location = new Point(0, 0);
            frameRoot.MinimumSize = new Size(1240, 740);
            frameRoot.Name = "frameRoot";
            frameRoot.Padding = new Padding(1, 45, 1, 1);
            frameRoot.Size = new Size(1340, 780);
            frameRoot.StatusBadge = "Detached";
            frameRoot.StatusColor = Color.FromArgb(108, 113, 128);
            frameRoot.TabIndex = 0;
            // 
            // aboutButton
            // 
            aboutButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            aboutButton.BackColor = Color.Transparent;
            aboutButton.ChamferSize = 5;
            aboutButton.Font = new Font("Segoe UI", 8.25F);
            aboutButton.Icon = BTIcon.Info;
            aboutButton.Location = new Point(1109, 8);
            aboutButton.Name = "aboutButton";
            aboutButton.Size = new Size(86, 28);
            aboutButton.TabIndex = 26;
            aboutButton.Text = "About";
            aboutButton.Tone = BTButtonTone.Ghost;
            aboutButton.Click += aboutButton_Click;
            // 
            // pnlContent
            // 
            pnlContent.BackColor = Color.FromArgb(11, 12, 16);
            pnlContent.Controls.Add(pnlPages);
            pnlContent.Controls.Add(pnlStatusBar);
            pnlContent.Controls.Add(pnlAttachBar);
            pnlContent.Dock = DockStyle.Fill;
            pnlContent.Location = new Point(213, 45);
            pnlContent.Name = "pnlContent";
            pnlContent.Padding = new Padding(12);
            pnlContent.Size = new Size(1126, 734);
            pnlContent.TabIndex = 0;
            // 
            // pnlPages
            // 
            pnlPages.BackColor = Color.FromArgb(11, 12, 16);
            pnlPages.Controls.Add(pnlPageSettings);
            pnlPages.Controls.Add(pnlPageWatch);
            pnlPages.Controls.Add(pnlPageEasy);
            pnlPages.Controls.Add(pnlPageCodeLab);
            pnlPages.Controls.Add(pnlPageDissect);
            pnlPages.Controls.Add(pnlPageTools);
            pnlPages.Controls.Add(pnlPageDumper);
            pnlPages.Dock = DockStyle.Fill;
            pnlPages.Location = new Point(12, 58);
            pnlPages.Name = "pnlPages";
            pnlPages.Padding = new Padding(0, 8, 0, 8);
            pnlPages.Size = new Size(1102, 636);
            pnlPages.TabIndex = 0;
            // 
            // pnlPageWatch
            // 
            pnlPageWatch.BackColor = Color.FromArgb(11, 12, 16);
            pnlPageWatch.Controls.Add(pnlWatchGridHost);
            pnlPageWatch.Controls.Add(pnlWatchTop);
            pnlPageWatch.Dock = DockStyle.Fill;
            pnlPageWatch.Location = new Point(0, 8);
            pnlPageWatch.Name = "pnlPageWatch";
            pnlPageWatch.Size = new Size(1102, 620);
            pnlPageWatch.TabIndex = 1;
            pnlPageWatch.Visible = false;
            // 
            // pnlWatchGridHost
            // 
            pnlWatchGridHost.BackColor = Color.Transparent;
            pnlWatchGridHost.ChamferSize = 8;
            pnlWatchGridHost.Controls.Add(gridWatch);
            pnlWatchGridHost.Controls.Add(pnlTableBar);
            pnlWatchGridHost.Dock = DockStyle.Fill;
            pnlWatchGridHost.Font = new Font("Segoe UI", 9F);
            pnlWatchGridHost.ForeColor = Color.FromArgb(238, 240, 244);
            pnlWatchGridHost.HeaderMeta = "";
            pnlWatchGridHost.HeaderTitle = "Cheat Table";
            pnlWatchGridHost.Location = new Point(0, 148);
            pnlWatchGridHost.Name = "pnlWatchGridHost";
            pnlWatchGridHost.Padding = new Padding(12, 38, 12, 12);
            pnlWatchGridHost.ShowHeader = true;
            pnlWatchGridHost.Size = new Size(1102, 472);
            pnlWatchGridHost.TabIndex = 0;
            // 
            // gridWatch
            // 
            gridWatch.AllowUserToAddRows = false;
            gridWatch.AllowUserToDeleteRows = false;
            gridWatch.AllowUserToResizeRows = false;
            dataGridViewCellStyle4.BackColor = Color.FromArgb(16, 18, 24);
            dataGridViewCellStyle4.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle4.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle4.SelectionForeColor = Color.White;
            gridWatch.AlternatingRowsDefaultCellStyle = dataGridViewCellStyle4;
            gridWatch.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridWatch.BackgroundColor = Color.FromArgb(13, 14, 19);
            gridWatch.BorderStyle = BorderStyle.None;
            gridWatch.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            gridWatch.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dataGridViewCellStyle5.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle5.BackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle5.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            dataGridViewCellStyle5.ForeColor = Color.FromArgb(164, 169, 182);
            dataGridViewCellStyle5.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle5.SelectionBackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle5.SelectionForeColor = Color.FromArgb(164, 169, 182);
            gridWatch.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle5;
            gridWatch.ColumnHeadersHeight = 34;
            gridWatch.Columns.AddRange(new DataGridViewColumn[] { colWatchFreeze, colWatchGroup, colWatchLabel, colWatchType, colWatchValue, colWatchHotkey, colWatchAddress, colWatchPersist, colWatchStatus });
            gridWatch.ContextMenuStrip = ctxGridWatch;
            dataGridViewCellStyle6.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle6.BackColor = Color.FromArgb(13, 14, 19);
            dataGridViewCellStyle6.Font = new Font("Consolas", 8.75F);
            dataGridViewCellStyle6.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle6.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle6.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle6.SelectionForeColor = Color.White;
            dataGridViewCellStyle6.WrapMode = DataGridViewTriState.False;
            gridWatch.DefaultCellStyle = dataGridViewCellStyle6;
            gridWatch.Dock = DockStyle.Fill;
            gridWatch.EnableHeadersVisualStyles = false;
            gridWatch.GridColor = Color.FromArgb(34, 37, 46);
            gridWatch.Location = new Point(12, 78);
            gridWatch.Name = "gridWatch";
            gridWatch.ReadOnly = true;
            gridWatch.RowHeadersVisible = false;
            gridWatch.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridWatch.Size = new Size(1078, 382);
            gridWatch.TabIndex = 0;
            gridWatch.CellDoubleClick += gridWatch_CellDoubleClick;
            gridWatch.CellMouseDown += Grid_CellMouseDown;
            gridWatch.SelectionChanged += gridWatch_SelectionChanged;
            // 
            // colWatchFreeze
            // 
            colWatchFreeze.FillWeight = 8F;
            colWatchFreeze.HeaderText = "Lock";
            colWatchFreeze.Name = "colWatchFreeze";
            colWatchFreeze.ReadOnly = true;
            // 
            // colWatchGroup
            // 
            colWatchGroup.FillWeight = 11F;
            colWatchGroup.HeaderText = "Group";
            colWatchGroup.Name = "colWatchGroup";
            colWatchGroup.ReadOnly = true;
            // 
            // colWatchLabel
            // 
            colWatchLabel.FillWeight = 18F;
            colWatchLabel.HeaderText = "Stat";
            colWatchLabel.Name = "colWatchLabel";
            colWatchLabel.ReadOnly = true;
            // 
            // colWatchType
            // 
            colWatchType.FillWeight = 7F;
            colWatchType.HeaderText = "Type";
            colWatchType.Name = "colWatchType";
            colWatchType.ReadOnly = true;
            // 
            // colWatchValue
            // 
            colWatchValue.FillWeight = 13F;
            colWatchValue.HeaderText = "Value";
            colWatchValue.Name = "colWatchValue";
            colWatchValue.ReadOnly = true;
            // 
            // colWatchHotkey
            // 
            colWatchHotkey.FillWeight = 9F;
            colWatchHotkey.HeaderText = "Hotkey";
            colWatchHotkey.Name = "colWatchHotkey";
            colWatchHotkey.ReadOnly = true;
            // 
            // colWatchAddress
            // 
            colWatchAddress.FillWeight = 14F;
            colWatchAddress.HeaderText = "Address";
            colWatchAddress.Name = "colWatchAddress";
            colWatchAddress.ReadOnly = true;
            // 
            // colWatchPersist
            // 
            colWatchPersist.FillWeight = 11F;
            colWatchPersist.HeaderText = "Persist";
            colWatchPersist.Name = "colWatchPersist";
            colWatchPersist.ReadOnly = true;
            // 
            // colWatchStatus
            // 
            colWatchStatus.FillWeight = 9F;
            colWatchStatus.HeaderText = "Status";
            colWatchStatus.Name = "colWatchStatus";
            colWatchStatus.ReadOnly = true;
            // 
            // ctxGridWatch
            // 
            ctxGridWatch.BackColor = Color.FromArgb(30, 33, 42);
            ctxGridWatch.Font = new Font("Segoe UI", 9F);
            ctxGridWatch.ForeColor = Color.FromArgb(238, 240, 244);
            ctxGridWatch.Items.AddRange(new ToolStripItem[] { mWatchChange, mWatchRename, mWatchFreeze, mWatchSep1, mWatchPersist, mWatchTrace, mWatchDissect, mWatchFindUnityObj, mWatchBrowseMem, mWatchSep2, mWatchCopy, mWatchSelectAll, mWatchSep3, mWatchDelete });
            ctxGridWatch.Name = "ctxGridWatch";
            ctxGridWatch.ShowImageMargin = false;
            ctxGridWatch.Size = new Size(233, 264);
            ctxGridWatch.Opening += ctxGridWatch_Opening;
            // 
            // mWatchChange
            // 
            mWatchChange.Name = "mWatchChange";
            mWatchChange.Size = new Size(232, 22);
            mWatchChange.Text = "Change / Set Value...";
            mWatchChange.Click += mWatchChange_Click;
            // 
            // mWatchRename
            // 
            mWatchRename.Name = "mWatchRename";
            mWatchRename.Size = new Size(232, 22);
            mWatchRename.Text = "Edit Name / Group / Hotkey...";
            mWatchRename.Click += mWatchRename_Click;
            // 
            // mWatchFreeze
            // 
            mWatchFreeze.Name = "mWatchFreeze";
            mWatchFreeze.Size = new Size(232, 22);
            mWatchFreeze.Text = "Toggle Freeze / Script";
            mWatchFreeze.Click += mWatchFreeze_Click;
            // 
            // mWatchSep1
            // 
            mWatchSep1.Name = "mWatchSep1";
            mWatchSep1.Size = new Size(229, 6);
            // 
            // mWatchPersist
            // 
            mWatchPersist.Name = "mWatchPersist";
            mWatchPersist.Size = new Size(232, 22);
            mWatchPersist.Text = "Auto Persist (Pointer / Code Hook)";
            mWatchPersist.Click += mWatchPersist_Click;
            // 
            // mWatchTrace
            // 
            mWatchTrace.Name = "mWatchTrace";
            mWatchTrace.Size = new Size(232, 22);
            mWatchTrace.Text = "Find What Writes (Code Lab)";
            mWatchTrace.Click += mWatchTrace_Click;
            // 
            // mWatchDissect
            // 
            mWatchDissect.Name = "mWatchDissect";
            mWatchDissect.Size = new Size(232, 22);
            mWatchDissect.Text = "Inspect in Struct Dissector";
            mWatchDissect.Click += mWatchDissect_Click;
            // 
            // mWatchFindUnityObj
            // 
            mWatchFindUnityObj.Name = "mWatchFindUnityObj";
            mWatchFindUnityObj.Size = new Size(232, 22);
            mWatchFindUnityObj.Text = "Find Owning Unity Object";
            mWatchFindUnityObj.Click += mWatchFindUnityObj_Click;
            // 
            // mWatchBrowseMem
            // 
            mWatchBrowseMem.Name = "mWatchBrowseMem";
            mWatchBrowseMem.Size = new Size(232, 22);
            mWatchBrowseMem.Text = "Browse Memory Region";
            mWatchBrowseMem.Click += mWatchBrowseMem_Click;
            // 
            // mWatchSep2
            // 
            mWatchSep2.Name = "mWatchSep2";
            mWatchSep2.Size = new Size(229, 6);
            // 
            // mWatchCopy
            // 
            mWatchCopy.Name = "mWatchCopy";
            mWatchCopy.Size = new Size(232, 22);
            mWatchCopy.Text = "Copy Address(es)";
            mWatchCopy.Click += mWatchCopy_Click;
            // 
            // mWatchSelectAll
            // 
            mWatchSelectAll.Name = "mWatchSelectAll";
            mWatchSelectAll.Size = new Size(232, 22);
            mWatchSelectAll.Text = "Select All (Ctrl+A)";
            mWatchSelectAll.Click += mWatchSelectAll_Click;
            // 
            // mWatchSep3
            // 
            mWatchSep3.Name = "mWatchSep3";
            mWatchSep3.Size = new Size(229, 6);
            // 
            // mWatchDelete
            // 
            mWatchDelete.Name = "mWatchDelete";
            mWatchDelete.Size = new Size(232, 22);
            mWatchDelete.Text = "Delete Selected";
            mWatchDelete.Click += mWatchDelete_Click;
            // 
            // pnlTableBar
            // 
            pnlTableBar.BackColor = Color.Transparent;
            pnlTableBar.Controls.Add(lblTableSummary);
            pnlTableBar.Controls.Add(btnMakePortable);
            pnlTableBar.Controls.Add(btnExportCt);
            pnlTableBar.Controls.Add(btnExportBvt);
            pnlTableBar.Controls.Add(btnImportTable);
            pnlTableBar.Controls.Add(cmbWatchGroupFilter);
            pnlTableBar.Dock = DockStyle.Top;
            pnlTableBar.Location = new Point(12, 38);
            pnlTableBar.Name = "pnlTableBar";
            pnlTableBar.Size = new Size(1078, 40);
            pnlTableBar.TabIndex = 1;
            // 
            // lblTableSummary
            // 
            lblTableSummary.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblTableSummary.Font = new Font("Segoe UI", 8F);
            lblTableSummary.ForeColor = Color.FromArgb(164, 169, 182);
            lblTableSummary.Location = new Point(811, 8);
            lblTableSummary.Name = "lblTableSummary";
            lblTableSummary.Size = new Size(263, 20);
            lblTableSummary.TabIndex = 5;
            lblTableSummary.Text = "0 stats · 0 portable";
            lblTableSummary.TextAlign = ContentAlignment.MiddleRight;
            // 
            // btnMakePortable
            // 
            btnMakePortable.BackColor = Color.Transparent;
            btnMakePortable.ChamferSize = 6;
            btnMakePortable.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnMakePortable.Location = new Point(627, 2);
            btnMakePortable.Name = "btnMakePortable";
            btnMakePortable.Size = new Size(176, 32);
            btnMakePortable.TabIndex = 4;
            btnMakePortable.Text = "Make Portable";
            btnMakePortable.Tone = BTButtonTone.Secondary;
            btnMakePortable.Click += btnMakePortable_Click;
            // 
            // btnExportCt
            // 
            btnExportCt.BackColor = Color.Transparent;
            btnExportCt.ChamferSize = 6;
            btnExportCt.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnExportCt.Icon = BTIcon.Share;
            btnExportCt.Location = new Point(495, 2);
            btnExportCt.Name = "btnExportCt";
            btnExportCt.Size = new Size(124, 32);
            btnExportCt.TabIndex = 3;
            btnExportCt.Text = "Export .ct";
            btnExportCt.Tone = BTButtonTone.Secondary;
            btnExportCt.Click += btnExportCt_Click;
            // 
            // btnExportBvt
            // 
            btnExportBvt.BackColor = Color.Transparent;
            btnExportBvt.ChamferSize = 6;
            btnExportBvt.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnExportBvt.Icon = BTIcon.Share;
            btnExportBvt.Location = new Point(339, 2);
            btnExportBvt.Name = "btnExportBvt";
            btnExportBvt.Size = new Size(148, 32);
            btnExportBvt.TabIndex = 2;
            btnExportBvt.Text = "Export .btt";
            btnExportBvt.Tone = BTButtonTone.Secondary;
            btnExportBvt.Click += btnExportBvt_Click;
            // 
            // btnImportTable
            // 
            btnImportTable.BackColor = Color.Transparent;
            btnImportTable.ChamferSize = 6;
            btnImportTable.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnImportTable.Icon = BTIcon.Import;
            btnImportTable.Location = new Point(173, 2);
            btnImportTable.Name = "btnImportTable";
            btnImportTable.Size = new Size(158, 32);
            btnImportTable.TabIndex = 1;
            btnImportTable.Text = "Import .btt / .ct";
            btnImportTable.Tone = BTButtonTone.Secondary;
            btnImportTable.Click += btnImportTable_Click;
            // 
            // cmbWatchGroupFilter
            // 
            cmbWatchGroupFilter.BackColor = Color.FromArgb(13, 14, 19);
            cmbWatchGroupFilter.DrawMode = DrawMode.OwnerDrawFixed;
            cmbWatchGroupFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbWatchGroupFilter.Font = new Font("Segoe UI", 9F);
            cmbWatchGroupFilter.ForeColor = Color.FromArgb(238, 240, 244);
            cmbWatchGroupFilter.ItemHeight = 26;
            cmbWatchGroupFilter.Items.AddRange(new object[] { "[ALL GROUPS]" });
            cmbWatchGroupFilter.Location = new Point(0, 2);
            cmbWatchGroupFilter.Name = "cmbWatchGroupFilter";
            cmbWatchGroupFilter.Size = new Size(165, 32);
            cmbWatchGroupFilter.TabIndex = 0;
            cmbWatchGroupFilter.SelectedIndexChanged += cmbWatchGroupFilter_SelectedIndexChanged;
            // 
            // pnlWatchTop
            // 
            pnlWatchTop.BackColor = Color.Transparent;
            pnlWatchTop.ChamferSize = 8;
            pnlWatchTop.Controls.Add(btnRemoveWatch);
            pnlWatchTop.Controls.Add(btnRunCtScript);
            pnlWatchTop.Controls.Add(btnDissectWatch);
            pnlWatchTop.Controls.Add(btnTraceWatchWriter);
            pnlWatchTop.Controls.Add(btnReResolveAll);
            pnlWatchTop.Controls.Add(btnClimbPointer);
            pnlWatchTop.Controls.Add(btnUndoWrite);
            pnlWatchTop.Controls.Add(btnToggleFreeze);
            pnlWatchTop.Controls.Add(btnSetWatchValue);
            pnlWatchTop.Controls.Add(btnRestoreAllWrites);
            pnlWatchTop.Controls.Add(btnApplyHotkey);
            pnlWatchTop.Controls.Add(txtHotkeyStep);
            pnlWatchTop.Controls.Add(lblHotkeyStep);
            pnlWatchTop.Controls.Add(cmbHotkeyAction);
            pnlWatchTop.Controls.Add(lblHotkeyAction);
            pnlWatchTop.Controls.Add(hkWatchEntry);
            pnlWatchTop.Controls.Add(lblWatchHotkey);
            pnlWatchTop.Controls.Add(txtWatchValue);
            pnlWatchTop.Controls.Add(lblWatchValue);
            pnlWatchTop.Controls.Add(txtWatchLabel);
            pnlWatchTop.Controls.Add(lblWatchLabel);
            pnlWatchTop.Controls.Add(txtWatchGroup);
            pnlWatchTop.Controls.Add(lblWatchGroup);
            pnlWatchTop.Dock = DockStyle.Top;
            pnlWatchTop.Font = new Font("Segoe UI", 9F);
            pnlWatchTop.ForeColor = Color.FromArgb(238, 240, 244);
            pnlWatchTop.HeaderMeta = "";
            pnlWatchTop.HeaderTitle = "Stat Editor & Hotkeys";
            pnlWatchTop.Location = new Point(0, 0);
            pnlWatchTop.Name = "pnlWatchTop";
            pnlWatchTop.Padding = new Padding(12, 38, 12, 12);
            pnlWatchTop.ShowHeader = true;
            pnlWatchTop.Size = new Size(1102, 148);
            pnlWatchTop.TabIndex = 1;
            // 
            // btnRemoveWatch
            // 
            btnRemoveWatch.BackColor = Color.Transparent;
            btnRemoveWatch.ChamferSize = 6;
            btnRemoveWatch.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnRemoveWatch.Icon = BTIcon.Delete;
            btnRemoveWatch.Location = new Point(990, 98);
            btnRemoveWatch.Name = "btnRemoveWatch";
            btnRemoveWatch.Size = new Size(100, 34);
            btnRemoveWatch.TabIndex = 22;
            btnRemoveWatch.Text = "Delete";
            btnRemoveWatch.Tone = BTButtonTone.Danger;
            btnRemoveWatch.Click += btnRemoveWatch_Click;
            // 
            // btnRunCtScript
            // 
            btnRunCtScript.BackColor = Color.Transparent;
            btnRunCtScript.ChamferSize = 6;
            btnRunCtScript.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnRunCtScript.Location = new Point(850, 98);
            btnRunCtScript.Name = "btnRunCtScript";
            btnRunCtScript.Size = new Size(134, 34);
            btnRunCtScript.TabIndex = 21;
            btnRunCtScript.Text = "Toggle Script";
            btnRunCtScript.Tone = BTButtonTone.Secondary;
            btnRunCtScript.Click += btnRunCtScript_Click;
            // 
            // btnDissectWatch
            // 
            btnDissectWatch.BackColor = Color.Transparent;
            btnDissectWatch.ChamferSize = 6;
            btnDissectWatch.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnDissectWatch.Location = new Point(726, 98);
            btnDissectWatch.Name = "btnDissectWatch";
            btnDissectWatch.Size = new Size(118, 34);
            btnDissectWatch.TabIndex = 20;
            btnDissectWatch.Text = "Dissector";
            btnDissectWatch.Tone = BTButtonTone.Secondary;
            btnDissectWatch.Click += btnDissectWatch_Click;
            // 
            // btnTraceWatchWriter
            // 
            btnTraceWatchWriter.BackColor = Color.Transparent;
            btnTraceWatchWriter.ChamferSize = 6;
            btnTraceWatchWriter.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnTraceWatchWriter.Location = new Point(602, 98);
            btnTraceWatchWriter.Name = "btnTraceWatchWriter";
            btnTraceWatchWriter.Size = new Size(118, 34);
            btnTraceWatchWriter.TabIndex = 19;
            btnTraceWatchWriter.Text = "Find Writer";
            btnTraceWatchWriter.Tone = BTButtonTone.Secondary;
            btnTraceWatchWriter.Click += btnTraceWatchWriter_Click;
            // 
            // btnReResolveAll
            // 
            btnReResolveAll.BackColor = Color.Transparent;
            btnReResolveAll.ChamferSize = 6;
            btnReResolveAll.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnReResolveAll.Location = new Point(502, 98);
            btnReResolveAll.Name = "btnReResolveAll";
            btnReResolveAll.Size = new Size(94, 34);
            btnReResolveAll.TabIndex = 18;
            btnReResolveAll.Text = "Heal All";
            btnReResolveAll.Tone = BTButtonTone.Ghost;
            btnReResolveAll.Click += btnReResolveAll_Click;
            // 
            // btnClimbPointer
            // 
            btnClimbPointer.BackColor = Color.Transparent;
            btnClimbPointer.ChamferSize = 6;
            btnClimbPointer.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnClimbPointer.Location = new Point(376, 98);
            btnClimbPointer.Name = "btnClimbPointer";
            btnClimbPointer.Size = new Size(120, 34);
            btnClimbPointer.TabIndex = 17;
            btnClimbPointer.Text = "Auto Persist";
            btnClimbPointer.Tone = BTButtonTone.Secondary;
            btnClimbPointer.Click += btnClimbPointer_Click;
            // 
            // btnUndoWrite
            // 
            btnUndoWrite.BackColor = Color.Transparent;
            btnUndoWrite.ChamferSize = 6;
            btnUndoWrite.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUndoWrite.Icon = BTIcon.Undo;
            btnUndoWrite.Location = new Point(258, 98);
            btnUndoWrite.Name = "btnUndoWrite";
            btnUndoWrite.Size = new Size(112, 34);
            btnUndoWrite.TabIndex = 16;
            btnUndoWrite.Text = "Undo";
            btnUndoWrite.Tone = BTButtonTone.Secondary;
            btnUndoWrite.Click += btnUndoWrite_Click;
            // 
            // btnToggleFreeze
            // 
            btnToggleFreeze.BackColor = Color.Transparent;
            btnToggleFreeze.ChamferSize = 6;
            btnToggleFreeze.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnToggleFreeze.Location = new Point(126, 98);
            btnToggleFreeze.Name = "btnToggleFreeze";
            btnToggleFreeze.Size = new Size(126, 34);
            btnToggleFreeze.TabIndex = 15;
            btnToggleFreeze.Text = "Toggle Freeze";
            btnToggleFreeze.Tone = BTButtonTone.Success;
            btnToggleFreeze.Click += btnToggleFreeze_Click;
            // 
            // btnSetWatchValue
            // 
            btnSetWatchValue.BackColor = Color.Transparent;
            btnSetWatchValue.ChamferSize = 6;
            btnSetWatchValue.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnSetWatchValue.Location = new Point(12, 98);
            btnSetWatchValue.Name = "btnSetWatchValue";
            btnSetWatchValue.Size = new Size(108, 34);
            btnSetWatchValue.TabIndex = 14;
            btnSetWatchValue.Text = "Set Value";
            btnSetWatchValue.Tone = BTButtonTone.Primary;
            btnSetWatchValue.Click += btnSetWatchValue_Click;
            // 
            // btnRestoreAllWrites
            // 
            btnRestoreAllWrites.BackColor = Color.Transparent;
            btnRestoreAllWrites.ChamferSize = 6;
            btnRestoreAllWrites.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnRestoreAllWrites.Icon = BTIcon.Undo;
            btnRestoreAllWrites.Location = new Point(976, 55);
            btnRestoreAllWrites.Name = "btnRestoreAllWrites";
            btnRestoreAllWrites.Size = new Size(114, 32);
            btnRestoreAllWrites.TabIndex = 13;
            btnRestoreAllWrites.Text = "Restore All";
            btnRestoreAllWrites.Tone = BTButtonTone.Ghost;
            btnRestoreAllWrites.Click += btnRestoreAllWrites_Click;
            // 
            // btnApplyHotkey
            // 
            btnApplyHotkey.BackColor = Color.Transparent;
            btnApplyHotkey.ChamferSize = 6;
            btnApplyHotkey.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnApplyHotkey.Location = new Point(848, 55);
            btnApplyHotkey.Name = "btnApplyHotkey";
            btnApplyHotkey.Size = new Size(122, 32);
            btnApplyHotkey.TabIndex = 12;
            btnApplyHotkey.Text = "Save Info";
            btnApplyHotkey.Tone = BTButtonTone.Secondary;
            btnApplyHotkey.Click += btnApplyHotkey_Click;
            // 
            // txtHotkeyStep
            // 
            txtHotkeyStep.BackColor = Color.Transparent;
            txtHotkeyStep.Location = new Point(756, 55);
            txtHotkeyStep.Name = "txtHotkeyStep";
            txtHotkeyStep.PlaceholderText = "100";
            txtHotkeyStep.ReadOnly = false;
            txtHotkeyStep.Size = new Size(84, 32);
            txtHotkeyStep.TabIndex = 11;
            txtHotkeyStep.Text = "100";
            txtHotkeyStep.UseMonospace = true;
            // 
            // lblHotkeyStep
            // 
            lblHotkeyStep.Font = new Font("Segoe UI", 8F);
            lblHotkeyStep.ForeColor = Color.FromArgb(108, 113, 128);
            lblHotkeyStep.Location = new Point(756, 38);
            lblHotkeyStep.Name = "lblHotkeyStep";
            lblHotkeyStep.Size = new Size(84, 16);
            lblHotkeyStep.TabIndex = 10;
            lblHotkeyStep.Text = "Add step";
            // 
            // cmbHotkeyAction
            // 
            cmbHotkeyAction.BackColor = Color.FromArgb(13, 14, 19);
            cmbHotkeyAction.DrawMode = DrawMode.OwnerDrawFixed;
            cmbHotkeyAction.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbHotkeyAction.Font = new Font("Segoe UI", 9F);
            cmbHotkeyAction.ForeColor = Color.FromArgb(238, 240, 244);
            cmbHotkeyAction.ItemHeight = 26;
            cmbHotkeyAction.Items.AddRange(new object[] { "Toggle Freeze", "Set Value", "Add Step (+N)" });
            cmbHotkeyAction.Location = new Point(604, 55);
            cmbHotkeyAction.Name = "cmbHotkeyAction";
            cmbHotkeyAction.Size = new Size(144, 32);
            cmbHotkeyAction.TabIndex = 9;
            // 
            // lblHotkeyAction
            // 
            lblHotkeyAction.Font = new Font("Segoe UI", 8F);
            lblHotkeyAction.ForeColor = Color.FromArgb(108, 113, 128);
            lblHotkeyAction.Location = new Point(604, 38);
            lblHotkeyAction.Name = "lblHotkeyAction";
            lblHotkeyAction.Size = new Size(144, 16);
            lblHotkeyAction.TabIndex = 8;
            lblHotkeyAction.Text = "Hotkey action";
            // 
            // hkWatchEntry
            // 
            hkWatchEntry.BackColor = Color.Transparent;
            hkWatchEntry.Font = new Font("Consolas", 8.5F, FontStyle.Bold);
            hkWatchEntry.Hotkey = "";
            hkWatchEntry.Location = new Point(470, 55);
            hkWatchEntry.Name = "hkWatchEntry";
            hkWatchEntry.Size = new Size(126, 32);
            hkWatchEntry.TabIndex = 7;
            hkWatchEntry.CaptureStateChanged += HotkeyBox_CaptureStateChanged;
            // 
            // lblWatchHotkey
            // 
            lblWatchHotkey.Font = new Font("Segoe UI", 8F);
            lblWatchHotkey.ForeColor = Color.FromArgb(108, 113, 128);
            lblWatchHotkey.Location = new Point(468, 38);
            lblWatchHotkey.Name = "lblWatchHotkey";
            lblWatchHotkey.Size = new Size(137, 16);
            lblWatchHotkey.TabIndex = 6;
            lblWatchHotkey.Text = "Hotkey (right-click clear)";
            // 
            // txtWatchValue
            // 
            txtWatchValue.BackColor = Color.Transparent;
            txtWatchValue.Location = new Point(330, 55);
            txtWatchValue.Name = "txtWatchValue";
            txtWatchValue.PlaceholderText = "9999";
            txtWatchValue.ReadOnly = false;
            txtWatchValue.Size = new Size(132, 32);
            txtWatchValue.TabIndex = 5;
            txtWatchValue.UseMonospace = true;
            txtWatchValue.KeyDown += txtWatchValue_KeyDown;
            // 
            // lblWatchValue
            // 
            lblWatchValue.Font = new Font("Segoe UI", 8F);
            lblWatchValue.ForeColor = Color.FromArgb(108, 113, 128);
            lblWatchValue.Location = new Point(330, 38);
            lblWatchValue.Name = "lblWatchValue";
            lblWatchValue.Size = new Size(132, 16);
            lblWatchValue.TabIndex = 4;
            lblWatchValue.Text = "New value";
            // 
            // txtWatchLabel
            // 
            txtWatchLabel.BackColor = Color.Transparent;
            txtWatchLabel.Location = new Point(146, 55);
            txtWatchLabel.Name = "txtWatchLabel";
            txtWatchLabel.PlaceholderText = "Selected stat";
            txtWatchLabel.ReadOnly = false;
            txtWatchLabel.Size = new Size(176, 32);
            txtWatchLabel.TabIndex = 3;
            txtWatchLabel.UseMonospace = false;
            // 
            // lblWatchLabel
            // 
            lblWatchLabel.Font = new Font("Segoe UI", 8F);
            lblWatchLabel.ForeColor = Color.FromArgb(108, 113, 128);
            lblWatchLabel.Location = new Point(146, 38);
            lblWatchLabel.Name = "lblWatchLabel";
            lblWatchLabel.Size = new Size(176, 16);
            lblWatchLabel.TabIndex = 2;
            lblWatchLabel.Text = "Stat name";
            // 
            // txtWatchGroup
            // 
            txtWatchGroup.BackColor = Color.Transparent;
            txtWatchGroup.Location = new Point(12, 55);
            txtWatchGroup.Name = "txtWatchGroup";
            txtWatchGroup.PlaceholderText = "Player, Combat...";
            txtWatchGroup.ReadOnly = false;
            txtWatchGroup.Size = new Size(126, 32);
            txtWatchGroup.TabIndex = 1;
            txtWatchGroup.UseMonospace = false;
            // 
            // lblWatchGroup
            // 
            lblWatchGroup.Font = new Font("Segoe UI", 8F);
            lblWatchGroup.ForeColor = Color.FromArgb(108, 113, 128);
            lblWatchGroup.Location = new Point(12, 38);
            lblWatchGroup.Name = "lblWatchGroup";
            lblWatchGroup.Size = new Size(126, 16);
            lblWatchGroup.TabIndex = 0;
            lblWatchGroup.Text = "Group";
            // 
            // pnlPageEasy
            // 
            pnlPageEasy.BackColor = Color.FromArgb(11, 12, 16);
            pnlPageEasy.Controls.Add(pnlEasyResults);
            pnlPageEasy.Controls.Add(pnlBisectBar);
            pnlPageEasy.Controls.Add(pnlEasyControls);
            pnlPageEasy.Controls.Add(wizBanner);
            pnlPageEasy.Dock = DockStyle.Fill;
            pnlPageEasy.Location = new Point(0, 8);
            pnlPageEasy.Name = "pnlPageEasy";
            pnlPageEasy.Size = new Size(1102, 620);
            pnlPageEasy.TabIndex = 0;
            // 
            // pnlEasyResults
            // 
            pnlEasyResults.BackColor = Color.Transparent;
            pnlEasyResults.ChamferSize = 8;
            pnlEasyResults.Controls.Add(gridHits);
            pnlEasyResults.Controls.Add(pnlHitActions);
            pnlEasyResults.Dock = DockStyle.Fill;
            pnlEasyResults.Font = new Font("Segoe UI", 9F);
            pnlEasyResults.ForeColor = Color.FromArgb(238, 240, 244);
            pnlEasyResults.HeaderMeta = "";
            pnlEasyResults.HeaderTitle = "Candidate Addresses";
            pnlEasyResults.Location = new Point(0, 314);
            pnlEasyResults.Name = "pnlEasyResults";
            pnlEasyResults.Padding = new Padding(12, 38, 12, 12);
            pnlEasyResults.ShowHeader = true;
            pnlEasyResults.Size = new Size(1102, 306);
            pnlEasyResults.TabIndex = 3;
            // 
            // gridHits
            // 
            gridHits.AllowUserToAddRows = false;
            gridHits.AllowUserToDeleteRows = false;
            gridHits.AllowUserToResizeRows = false;
            dataGridViewCellStyle7.BackColor = Color.FromArgb(16, 18, 24);
            dataGridViewCellStyle7.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle7.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle7.SelectionForeColor = Color.White;
            gridHits.AlternatingRowsDefaultCellStyle = dataGridViewCellStyle7;
            gridHits.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridHits.BackgroundColor = Color.FromArgb(13, 14, 19);
            gridHits.BorderStyle = BorderStyle.None;
            gridHits.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            gridHits.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dataGridViewCellStyle8.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle8.BackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle8.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            dataGridViewCellStyle8.ForeColor = Color.FromArgb(164, 169, 182);
            dataGridViewCellStyle8.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle8.SelectionBackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle8.SelectionForeColor = Color.FromArgb(164, 169, 182);
            gridHits.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle8;
            gridHits.ColumnHeadersHeight = 34;
            gridHits.Columns.AddRange(new DataGridViewColumn[] { colHitAddress, colHitType, colHitValue, colHitPrev, colHitStatus, colHitLocation });
            gridHits.ContextMenuStrip = ctxGridHits;
            dataGridViewCellStyle9.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle9.BackColor = Color.FromArgb(13, 14, 19);
            dataGridViewCellStyle9.Font = new Font("Consolas", 8.75F);
            dataGridViewCellStyle9.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle9.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle9.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle9.SelectionForeColor = Color.White;
            dataGridViewCellStyle9.WrapMode = DataGridViewTriState.False;
            gridHits.DefaultCellStyle = dataGridViewCellStyle9;
            gridHits.Dock = DockStyle.Fill;
            gridHits.EnableHeadersVisualStyles = false;
            gridHits.GridColor = Color.FromArgb(34, 37, 46);
            gridHits.Location = new Point(12, 78);
            gridHits.Name = "gridHits";
            gridHits.ReadOnly = true;
            gridHits.RowHeadersVisible = false;
            gridHits.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridHits.Size = new Size(1078, 216);
            gridHits.TabIndex = 0;
            gridHits.CellDoubleClick += gridHits_CellDoubleClick;
            gridHits.CellMouseDown += Grid_CellMouseDown;
            // 
            // colHitAddress
            // 
            colHitAddress.FillWeight = 16F;
            colHitAddress.HeaderText = "Address";
            colHitAddress.Name = "colHitAddress";
            colHitAddress.ReadOnly = true;
            // 
            // colHitType
            // 
            colHitType.FillWeight = 8F;
            colHitType.HeaderText = "Type";
            colHitType.Name = "colHitType";
            colHitType.ReadOnly = true;
            // 
            // colHitValue
            // 
            colHitValue.FillWeight = 14F;
            colHitValue.HeaderText = "Value";
            colHitValue.Name = "colHitValue";
            colHitValue.ReadOnly = true;
            // 
            // colHitPrev
            // 
            colHitPrev.FillWeight = 12F;
            colHitPrev.HeaderText = "Previous";
            colHitPrev.Name = "colHitPrev";
            colHitPrev.ReadOnly = true;
            // 
            // colHitStatus
            // 
            colHitStatus.FillWeight = 15F;
            colHitStatus.HeaderText = "Status";
            colHitStatus.Name = "colHitStatus";
            colHitStatus.ReadOnly = true;
            // 
            // colHitLocation
            // 
            colHitLocation.FillWeight = 35F;
            colHitLocation.HeaderText = "Location";
            colHitLocation.Name = "colHitLocation";
            colHitLocation.ReadOnly = true;
            // 
            // ctxGridHits
            // 
            ctxGridHits.BackColor = Color.FromArgb(30, 33, 42);
            ctxGridHits.Font = new Font("Segoe UI", 9F);
            ctxGridHits.ForeColor = Color.FromArgb(238, 240, 244);
            ctxGridHits.Items.AddRange(new ToolStripItem[] { mHitAdd, mHitAddEdit, mHitSep1, mHitNudge, mHitTrace, mHitDissect, mHitFindUnityObj, mHitBrowseMem, mHitSep2, mHitCopy, mHitSelectAll, mHitPurge });
            ctxGridHits.Name = "ctxGridHits";
            ctxGridHits.ShowImageMargin = false;
            ctxGridHits.Size = new Size(217, 236);
            ctxGridHits.Opening += ctxGridHits_Opening;
            // 
            // mHitAdd
            // 
            mHitAdd.Name = "mHitAdd";
            mHitAdd.Size = new Size(216, 22);
            mHitAdd.Text = "Add to Cheat Table (+ Auto Ptr)";
            mHitAdd.Click += mHitAdd_Click;
            // 
            // mHitAddEdit
            // 
            mHitAddEdit.Name = "mHitAddEdit";
            mHitAddEdit.Size = new Size(216, 22);
            mHitAddEdit.Text = "Add && Change Value...";
            mHitAddEdit.Click += mHitAddEdit_Click;
            // 
            // mHitSep1
            // 
            mHitSep1.Name = "mHitSep1";
            mHitSep1.Size = new Size(213, 6);
            // 
            // mHitNudge
            // 
            mHitNudge.Name = "mHitNudge";
            mHitNudge.Size = new Size(216, 22);
            mHitNudge.Text = "Test Nudge (-1)";
            mHitNudge.Click += mHitNudge_Click;
            // 
            // mHitTrace
            // 
            mHitTrace.Name = "mHitTrace";
            mHitTrace.Size = new Size(216, 22);
            mHitTrace.Text = "Find Writer / Trace (Code Lab)";
            mHitTrace.Click += mHitTrace_Click;
            // 
            // mHitDissect
            // 
            mHitDissect.Name = "mHitDissect";
            mHitDissect.Size = new Size(216, 22);
            mHitDissect.Text = "Inspect in Struct Dissector";
            mHitDissect.Click += mHitDissect_Click;
            // 
            // mHitFindUnityObj
            // 
            mHitFindUnityObj.Name = "mHitFindUnityObj";
            mHitFindUnityObj.Size = new Size(216, 22);
            mHitFindUnityObj.Text = "Find Owning Unity Object";
            mHitFindUnityObj.Click += mHitFindUnityObj_Click;
            // 
            // mHitBrowseMem
            // 
            mHitBrowseMem.Name = "mHitBrowseMem";
            mHitBrowseMem.Size = new Size(216, 22);
            mHitBrowseMem.Text = "Browse Memory Region";
            mHitBrowseMem.Click += mHitBrowseMem_Click;
            // 
            // mHitSep2
            // 
            mHitSep2.Name = "mHitSep2";
            mHitSep2.Size = new Size(213, 6);
            // 
            // mHitCopy
            // 
            mHitCopy.Name = "mHitCopy";
            mHitCopy.Size = new Size(216, 22);
            mHitCopy.Text = "Copy Address(es)";
            mHitCopy.Click += mHitCopy_Click;
            // 
            // mHitSelectAll
            // 
            mHitSelectAll.Name = "mHitSelectAll";
            mHitSelectAll.Size = new Size(216, 22);
            mHitSelectAll.Text = "Select All (Ctrl+A)";
            mHitSelectAll.Click += mHitSelectAll_Click;
            // 
            // mHitPurge
            // 
            mHitPurge.Name = "mHitPurge";
            mHitPurge.Size = new Size(216, 22);
            mHitPurge.Text = "Hide Fakes / Mirrors";
            mHitPurge.Click += mHitPurge_Click;
            // 
            // pnlHitActions
            // 
            pnlHitActions.BackColor = Color.Transparent;
            pnlHitActions.Controls.Add(lblHitCount);
            pnlHitActions.Controls.Add(btnPurgeMirrors);
            pnlHitActions.Controls.Add(btnDissectHit);
            pnlHitActions.Controls.Add(btnTraceHitWriter);
            pnlHitActions.Controls.Add(btnTestNudge);
            pnlHitActions.Controls.Add(btnAddSelected);
            pnlHitActions.Dock = DockStyle.Top;
            pnlHitActions.Location = new Point(12, 38);
            pnlHitActions.Name = "pnlHitActions";
            pnlHitActions.Size = new Size(1078, 40);
            pnlHitActions.TabIndex = 1;
            // 
            // lblHitCount
            // 
            lblHitCount.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblHitCount.Font = new Font("Segoe UI", 8F);
            lblHitCount.ForeColor = Color.FromArgb(164, 169, 182);
            lblHitCount.Location = new Point(820, 9);
            lblHitCount.Name = "lblHitCount";
            lblHitCount.Size = new Size(254, 20);
            lblHitCount.TabIndex = 5;
            lblHitCount.Text = "0 candidates";
            lblHitCount.TextAlign = ContentAlignment.MiddleRight;
            // 
            // btnPurgeMirrors
            // 
            btnPurgeMirrors.BackColor = Color.Transparent;
            btnPurgeMirrors.ChamferSize = 6;
            btnPurgeMirrors.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnPurgeMirrors.Location = new Point(676, 2);
            btnPurgeMirrors.Name = "btnPurgeMirrors";
            btnPurgeMirrors.Size = new Size(138, 32);
            btnPurgeMirrors.TabIndex = 4;
            btnPurgeMirrors.Text = "Hide Fakes";
            btnPurgeMirrors.Tone = BTButtonTone.Ghost;
            btnPurgeMirrors.Click += btnPurgeMirrors_Click;
            // 
            // btnDissectHit
            // 
            btnDissectHit.BackColor = Color.Transparent;
            btnDissectHit.ChamferSize = 6;
            btnDissectHit.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnDissectHit.Location = new Point(532, 2);
            btnDissectHit.Name = "btnDissectHit";
            btnDissectHit.Size = new Size(138, 32);
            btnDissectHit.TabIndex = 3;
            btnDissectHit.Text = "Inspect Struct";
            btnDissectHit.Tone = BTButtonTone.Secondary;
            btnDissectHit.Click += btnDissectHit_Click;
            // 
            // btnTraceHitWriter
            // 
            btnTraceHitWriter.BackColor = Color.Transparent;
            btnTraceHitWriter.ChamferSize = 6;
            btnTraceHitWriter.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnTraceHitWriter.Location = new Point(347, 2);
            btnTraceHitWriter.Name = "btnTraceHitWriter";
            btnTraceHitWriter.Size = new Size(179, 32);
            btnTraceHitWriter.TabIndex = 2;
            btnTraceHitWriter.Text = "Find Writer";
            btnTraceHitWriter.Tone = BTButtonTone.Secondary;
            btnTraceHitWriter.Click += btnTraceHitWriter_Click;
            // 
            // btnTestNudge
            // 
            btnTestNudge.BackColor = Color.Transparent;
            btnTestNudge.ChamferSize = 6;
            btnTestNudge.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnTestNudge.Location = new Point(202, 2);
            btnTestNudge.Name = "btnTestNudge";
            btnTestNudge.Size = new Size(139, 32);
            btnTestNudge.TabIndex = 1;
            btnTestNudge.Text = "Test Nudge (-1)";
            btnTestNudge.Tone = BTButtonTone.Secondary;
            btnTestNudge.Click += btnTestNudge_Click;
            // 
            // btnAddSelected
            // 
            btnAddSelected.BackColor = Color.Transparent;
            btnAddSelected.ChamferSize = 6;
            btnAddSelected.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnAddSelected.Icon = BTIcon.Add;
            btnAddSelected.Location = new Point(0, 2);
            btnAddSelected.Name = "btnAddSelected";
            btnAddSelected.Size = new Size(196, 32);
            btnAddSelected.TabIndex = 0;
            btnAddSelected.Text = "Add to Table";
            btnAddSelected.Tone = BTButtonTone.Success;
            btnAddSelected.Click += btnAddSelected_Click;
            // 
            // pnlBisectBar
            // 
            pnlBisectBar.BackColor = Color.FromArgb(46, 20, 25);
            pnlBisectBar.Controls.Add(btnBisectCancel);
            pnlBisectBar.Controls.Add(btnBisectUndo);
            pnlBisectBar.Controls.Add(btnBisectNo);
            pnlBisectBar.Controls.Add(btnBisectYes);
            pnlBisectBar.Controls.Add(lblBisectPrompt);
            pnlBisectBar.Dock = DockStyle.Top;
            pnlBisectBar.Location = new Point(0, 268);
            pnlBisectBar.Name = "pnlBisectBar";
            pnlBisectBar.Size = new Size(1102, 46);
            pnlBisectBar.TabIndex = 2;
            pnlBisectBar.Visible = false;
            // 
            // btnBisectCancel
            // 
            btnBisectCancel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBisectCancel.BackColor = Color.Transparent;
            btnBisectCancel.ChamferSize = 6;
            btnBisectCancel.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnBisectCancel.Icon = BTIcon.Cancel;
            btnBisectCancel.Location = new Point(1002, 6);
            btnBisectCancel.Name = "btnBisectCancel";
            btnBisectCancel.Size = new Size(88, 34);
            btnBisectCancel.TabIndex = 4;
            btnBisectCancel.Text = "Cancel";
            btnBisectCancel.Tone = BTButtonTone.Ghost;
            btnBisectCancel.Click += btnBisectCancel_Click;
            // 
            // btnBisectUndo
            // 
            btnBisectUndo.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBisectUndo.BackColor = Color.Transparent;
            btnBisectUndo.ChamferSize = 6;
            btnBisectUndo.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnBisectUndo.Icon = BTIcon.Undo;
            btnBisectUndo.Location = new Point(904, 6);
            btnBisectUndo.Name = "btnBisectUndo";
            btnBisectUndo.Size = new Size(90, 34);
            btnBisectUndo.TabIndex = 3;
            btnBisectUndo.Text = "Undo";
            btnBisectUndo.Tone = BTButtonTone.Secondary;
            btnBisectUndo.Click += btnBisectUndo_Click;
            // 
            // btnBisectNo
            // 
            btnBisectNo.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBisectNo.BackColor = Color.Transparent;
            btnBisectNo.ChamferSize = 6;
            btnBisectNo.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnBisectNo.Location = new Point(764, 6);
            btnBisectNo.Name = "btnBisectNo";
            btnBisectNo.Size = new Size(132, 34);
            btnBisectNo.TabIndex = 2;
            btnBisectNo.Text = "No Change";
            btnBisectNo.Tone = BTButtonTone.Secondary;
            btnBisectNo.Click += btnBisectNo_Click;
            // 
            // btnBisectYes
            // 
            btnBisectYes.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBisectYes.BackColor = Color.Transparent;
            btnBisectYes.ChamferSize = 6;
            btnBisectYes.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnBisectYes.Location = new Point(610, 6);
            btnBisectYes.Name = "btnBisectYes";
            btnBisectYes.Size = new Size(146, 34);
            btnBisectYes.TabIndex = 1;
            btnBisectYes.Text = "Yes, Changed";
            btnBisectYes.Tone = BTButtonTone.Success;
            btnBisectYes.Click += btnBisectYes_Click;
            // 
            // lblBisectPrompt
            // 
            lblBisectPrompt.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblBisectPrompt.Font = new Font("Segoe UI", 8F);
            lblBisectPrompt.ForeColor = Color.FromArgb(238, 240, 244);
            lblBisectPrompt.Location = new Point(12, 11);
            lblBisectPrompt.Name = "lblBisectPrompt";
            lblBisectPrompt.Size = new Size(590, 24);
            lblBisectPrompt.TabIndex = 0;
            lblBisectPrompt.Text = "Bisect step 1 - did the stat change in-game?";
            lblBisectPrompt.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlEasyControls
            // 
            pnlEasyControls.BackColor = Color.Transparent;
            pnlEasyControls.ChamferSize = 8;
            pnlEasyControls.Controls.Add(lblEasyHint);
            pnlEasyControls.Controls.Add(btnResetScan);
            pnlEasyControls.Controls.Add(btnSymbolFind);
            pnlEasyControls.Controls.Add(btnStartBisect);
            pnlEasyControls.Controls.Add(btnVerifyTop);
            pnlEasyControls.Controls.Add(btnNextScan);
            pnlEasyControls.Controls.Add(btnFirstScan);
            pnlEasyControls.Controls.Add(lblTransformHint);
            pnlEasyControls.Controls.Add(txtTransformParamB);
            pnlEasyControls.Controls.Add(lblTransformB);
            pnlEasyControls.Controls.Add(txtTransformParamA);
            pnlEasyControls.Controls.Add(lblTransformA);
            pnlEasyControls.Controls.Add(cmbTransformMode);
            pnlEasyControls.Controls.Add(lblTransformMode);
            pnlEasyControls.Controls.Add(tglSmartMode);
            pnlEasyControls.Controls.Add(cmbValueType);
            pnlEasyControls.Controls.Add(lblValueType);
            pnlEasyControls.Controls.Add(cmbCompareMode);
            pnlEasyControls.Controls.Add(lblCompareMode);
            pnlEasyControls.Controls.Add(txtScanValueMax);
            pnlEasyControls.Controls.Add(lblScanMax);
            pnlEasyControls.Controls.Add(txtScanValue);
            pnlEasyControls.Controls.Add(lblScanValue);
            pnlEasyControls.Controls.Add(txtStatName);
            pnlEasyControls.Controls.Add(lblStatName);
            pnlEasyControls.Controls.Add(presetBar);
            pnlEasyControls.Dock = DockStyle.Top;
            pnlEasyControls.Font = new Font("Segoe UI", 9F);
            pnlEasyControls.ForeColor = Color.FromArgb(238, 240, 244);
            pnlEasyControls.HeaderMeta = "";
            pnlEasyControls.HeaderTitle = "Guided Stat Finder";
            pnlEasyControls.Location = new Point(0, 34);
            pnlEasyControls.Name = "pnlEasyControls";
            pnlEasyControls.Padding = new Padding(12, 38, 12, 12);
            pnlEasyControls.ShowHeader = true;
            pnlEasyControls.Size = new Size(1102, 234);
            pnlEasyControls.TabIndex = 1;
            // 
            // lblEasyHint
            // 
            lblEasyHint.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblEasyHint.Font = new Font("Segoe UI", 8.5F);
            lblEasyHint.ForeColor = Color.FromArgb(164, 169, 182);
            lblEasyHint.Location = new Point(12, 204);
            lblEasyHint.Name = "lblEasyHint";
            lblEasyHint.Size = new Size(1078, 22);
            lblEasyHint.TabIndex = 25;
            lblEasyHint.Text = "Step 1: Select a running single-player game above and click Attach Game.";
            // 
            // btnResetScan
            // 
            btnResetScan.BackColor = Color.Transparent;
            btnResetScan.ChamferSize = 6;
            btnResetScan.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnResetScan.Location = new Point(832, 164);
            btnResetScan.Name = "btnResetScan";
            btnResetScan.Size = new Size(112, 34);
            btnResetScan.TabIndex = 24;
            btnResetScan.Text = "New Scan";
            btnResetScan.Tone = BTButtonTone.Ghost;
            btnResetScan.Click += btnResetScan_Click;
            // 
            // btnSymbolFind
            // 
            btnSymbolFind.BackColor = Color.Transparent;
            btnSymbolFind.ChamferSize = 6;
            btnSymbolFind.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnSymbolFind.Location = new Point(656, 164);
            btnSymbolFind.Name = "btnSymbolFind";
            btnSymbolFind.Size = new Size(168, 34);
            btnSymbolFind.TabIndex = 23;
            btnSymbolFind.Text = "Symbol Find";
            btnSymbolFind.Tone = BTButtonTone.Secondary;
            btnSymbolFind.Click += btnSymbolFind_Click;
            // 
            // btnStartBisect
            // 
            btnStartBisect.BackColor = Color.Transparent;
            btnStartBisect.ChamferSize = 6;
            btnStartBisect.Enabled = false;
            btnStartBisect.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnStartBisect.Location = new Point(490, 164);
            btnStartBisect.Name = "btnStartBisect";
            btnStartBisect.Size = new Size(158, 34);
            btnStartBisect.TabIndex = 22;
            btnStartBisect.Text = "4. Smart Bisect";
            btnStartBisect.Tone = BTButtonTone.Secondary;
            btnStartBisect.Click += btnStartBisect_Click;
            // 
            // btnVerifyTop
            // 
            btnVerifyTop.BackColor = Color.Transparent;
            btnVerifyTop.ChamferSize = 6;
            btnVerifyTop.Enabled = false;
            btnVerifyTop.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnVerifyTop.Location = new Point(320, 164);
            btnVerifyTop.Name = "btnVerifyTop";
            btnVerifyTop.Size = new Size(162, 34);
            btnVerifyTop.TabIndex = 21;
            btnVerifyTop.Text = "3. Smart Verify";
            btnVerifyTop.Tone = BTButtonTone.Secondary;
            btnVerifyTop.Click += btnVerifyTop_Click;
            // 
            // btnNextScan
            // 
            btnNextScan.BackColor = Color.Transparent;
            btnNextScan.ChamferSize = 6;
            btnNextScan.Enabled = false;
            btnNextScan.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnNextScan.Location = new Point(168, 164);
            btnNextScan.Name = "btnNextScan";
            btnNextScan.Size = new Size(144, 34);
            btnNextScan.TabIndex = 20;
            btnNextScan.Text = "2. Next Filter";
            btnNextScan.Tone = BTButtonTone.Secondary;
            btnNextScan.Click += btnNextScan_Click;
            // 
            // btnFirstScan
            // 
            btnFirstScan.BackColor = Color.Transparent;
            btnFirstScan.ChamferSize = 6;
            btnFirstScan.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnFirstScan.Icon = BTIcon.Search;
            btnFirstScan.Location = new Point(12, 164);
            btnFirstScan.Name = "btnFirstScan";
            btnFirstScan.Size = new Size(148, 34);
            btnFirstScan.TabIndex = 19;
            btnFirstScan.Text = "1. Find Value";
            btnFirstScan.Tone = BTButtonTone.Primary;
            btnFirstScan.Click += btnFirstScan_Click;
            // 
            // lblTransformHint
            // 
            lblTransformHint.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblTransformHint.Font = new Font("Segoe UI", 8F);
            lblTransformHint.ForeColor = Color.FromArgb(108, 113, 128);
            lblTransformHint.Location = new Point(640, 133);
            lblTransformHint.Name = "lblTransformHint";
            lblTransformHint.Size = new Size(448, 18);
            lblTransformHint.TabIndex = 18;
            lblTransformHint.Text = "Optional formula for x10/x100, Big-Endian, A*v+B, or constant XOR keys.";
            // 
            // txtTransformParamB
            // 
            txtTransformParamB.BackColor = Color.Transparent;
            txtTransformParamB.Enabled = false;
            txtTransformParamB.Location = new Point(540, 125);
            txtTransformParamB.Name = "txtTransformParamB";
            txtTransformParamB.PlaceholderText = "1";
            txtTransformParamB.ReadOnly = false;
            txtTransformParamB.Size = new Size(90, 32);
            txtTransformParamB.TabIndex = 17;
            txtTransformParamB.Text = "1";
            txtTransformParamB.UseMonospace = true;
            // 
            // lblTransformB
            // 
            lblTransformB.Font = new Font("Segoe UI", 8F);
            lblTransformB.ForeColor = Color.FromArgb(108, 113, 128);
            lblTransformB.Location = new Point(514, 134);
            lblTransformB.Name = "lblTransformB";
            lblTransformB.Size = new Size(24, 18);
            lblTransformB.TabIndex = 16;
            lblTransformB.Text = "B:";
            // 
            // txtTransformParamA
            // 
            txtTransformParamA.BackColor = Color.Transparent;
            txtTransformParamA.Enabled = false;
            txtTransformParamA.Location = new Point(390, 125);
            txtTransformParamA.Name = "txtTransformParamA";
            txtTransformParamA.PlaceholderText = "2 or 0x1234";
            txtTransformParamA.ReadOnly = false;
            txtTransformParamA.Size = new Size(116, 32);
            txtTransformParamA.TabIndex = 15;
            txtTransformParamA.Text = "2";
            txtTransformParamA.UseMonospace = true;
            // 
            // lblTransformA
            // 
            lblTransformA.Font = new Font("Segoe UI", 8F);
            lblTransformA.ForeColor = Color.FromArgb(108, 113, 128);
            lblTransformA.Location = new Point(295, 134);
            lblTransformA.Name = "lblTransformA";
            lblTransformA.Size = new Size(92, 18);
            lblTransformA.TabIndex = 14;
            lblTransformA.Text = "A / XOR hex";
            // 
            // cmbTransformMode
            // 
            cmbTransformMode.BackColor = Color.FromArgb(13, 14, 19);
            cmbTransformMode.DrawMode = DrawMode.OwnerDrawFixed;
            cmbTransformMode.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTransformMode.Font = new Font("Segoe UI", 8.75F);
            cmbTransformMode.ForeColor = Color.FromArgb(238, 240, 244);
            cmbTransformMode.ItemHeight = 24;
            cmbTransformMode.Items.AddRange(new object[] { "None (Standard)", "Scaled x10 (I32)", "Scaled x100 (I32)", "Scaled x1000 (I32)", "Big-Endian I32", "Big-Endian F32", "Linear (A*v + B)", "XOR Constant (Hex)" });
            cmbTransformMode.Location = new Point(100, 126);
            cmbTransformMode.Name = "cmbTransformMode";
            cmbTransformMode.Size = new Size(185, 30);
            cmbTransformMode.TabIndex = 13;
            cmbTransformMode.SelectedIndexChanged += cmbTransformMode_SelectedIndexChanged;
            // 
            // lblTransformMode
            // 
            lblTransformMode.Font = new Font("Segoe UI", 8F);
            lblTransformMode.ForeColor = Color.FromArgb(108, 113, 128);
            lblTransformMode.Location = new Point(12, 134);
            lblTransformMode.Name = "lblTransformMode";
            lblTransformMode.Size = new Size(86, 18);
            lblTransformMode.TabIndex = 12;
            lblTransformMode.Text = "Formula";
            // 
            // tglSmartMode
            // 
            tglSmartMode.BackColor = Color.Transparent;
            tglSmartMode.Checked = true;
            tglSmartMode.Font = new Font("Segoe UI", 8.75F);
            tglSmartMode.Label = "Auto type (Easy)";
            tglSmartMode.Location = new Point(740, 91);
            tglSmartMode.Name = "tglSmartMode";
            tglSmartMode.Size = new Size(190, 24);
            tglSmartMode.TabIndex = 11;
            tglSmartMode.CheckedChanged += tglSmartMode_CheckedChanged;
            // 
            // cmbValueType
            // 
            cmbValueType.BackColor = Color.FromArgb(13, 14, 19);
            cmbValueType.DrawMode = DrawMode.OwnerDrawFixed;
            cmbValueType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbValueType.Enabled = false;
            cmbValueType.Font = new Font("Segoe UI", 9F);
            cmbValueType.ForeColor = Color.FromArgb(238, 240, 244);
            cmbValueType.ItemHeight = 26;
            cmbValueType.Location = new Point(614, 87);
            cmbValueType.Name = "cmbValueType";
            cmbValueType.Size = new Size(116, 32);
            cmbValueType.TabIndex = 10;
            // 
            // lblValueType
            // 
            lblValueType.Font = new Font("Segoe UI", 8F);
            lblValueType.ForeColor = Color.FromArgb(108, 113, 128);
            lblValueType.Location = new Point(614, 70);
            lblValueType.Name = "lblValueType";
            lblValueType.Size = new Size(116, 16);
            lblValueType.TabIndex = 9;
            lblValueType.Text = "Manual type";
            // 
            // cmbCompareMode
            // 
            cmbCompareMode.BackColor = Color.FromArgb(13, 14, 19);
            cmbCompareMode.DrawMode = DrawMode.OwnerDrawFixed;
            cmbCompareMode.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbCompareMode.Font = new Font("Segoe UI", 9F);
            cmbCompareMode.ForeColor = Color.FromArgb(238, 240, 244);
            cmbCompareMode.ItemHeight = 26;
            cmbCompareMode.Items.AddRange(new object[] { "Exact Value", "Decreased", "Increased", "Changed", "Unchanged", "Between Range", "Unknown Initial" });
            cmbCompareMode.Location = new Point(461, 87);
            cmbCompareMode.Name = "cmbCompareMode";
            cmbCompareMode.Size = new Size(145, 32);
            cmbCompareMode.TabIndex = 8;
            cmbCompareMode.SelectedIndexChanged += cmbCompareMode_SelectedIndexChanged;
            // 
            // lblCompareMode
            // 
            lblCompareMode.Font = new Font("Segoe UI", 8F);
            lblCompareMode.ForeColor = Color.FromArgb(108, 113, 128);
            lblCompareMode.Location = new Point(461, 70);
            lblCompareMode.Name = "lblCompareMode";
            lblCompareMode.Size = new Size(145, 16);
            lblCompareMode.TabIndex = 7;
            lblCompareMode.Text = "Scan filter";
            // 
            // txtScanValueMax
            // 
            txtScanValueMax.BackColor = Color.Transparent;
            txtScanValueMax.Enabled = false;
            txtScanValueMax.Location = new Point(358, 87);
            txtScanValueMax.Name = "txtScanValueMax";
            txtScanValueMax.PlaceholderText = "Optional";
            txtScanValueMax.ReadOnly = false;
            txtScanValueMax.Size = new Size(95, 32);
            txtScanValueMax.TabIndex = 6;
            txtScanValueMax.UseMonospace = true;
            // 
            // lblScanMax
            // 
            lblScanMax.Font = new Font("Segoe UI", 8F);
            lblScanMax.ForeColor = Color.FromArgb(108, 113, 128);
            lblScanMax.Location = new Point(358, 70);
            lblScanMax.Name = "lblScanMax";
            lblScanMax.Size = new Size(95, 16);
            lblScanMax.TabIndex = 5;
            lblScanMax.Text = "Max (range)";
            // 
            // txtScanValue
            // 
            txtScanValue.BackColor = Color.Transparent;
            txtScanValue.Location = new Point(205, 87);
            txtScanValue.Name = "txtScanValue";
            txtScanValue.PlaceholderText = "e.g. 100";
            txtScanValue.ReadOnly = false;
            txtScanValue.Size = new Size(145, 32);
            txtScanValue.TabIndex = 4;
            txtScanValue.UseMonospace = true;
            txtScanValue.KeyDown += txtScanValue_KeyDown;
            // 
            // lblScanValue
            // 
            lblScanValue.Font = new Font("Segoe UI", 8F);
            lblScanValue.ForeColor = Color.FromArgb(108, 113, 128);
            lblScanValue.Location = new Point(205, 70);
            lblScanValue.Name = "lblScanValue";
            lblScanValue.Size = new Size(145, 16);
            lblScanValue.TabIndex = 3;
            lblScanValue.Text = "Current value";
            // 
            // txtStatName
            // 
            txtStatName.BackColor = Color.Transparent;
            txtStatName.Location = new Point(12, 87);
            txtStatName.Name = "txtStatName";
            txtStatName.PlaceholderText = "Health, Ammo, Gold...";
            txtStatName.ReadOnly = false;
            txtStatName.Size = new Size(185, 32);
            txtStatName.TabIndex = 2;
            txtStatName.UseMonospace = false;
            // 
            // lblStatName
            // 
            lblStatName.Font = new Font("Segoe UI", 8F);
            lblStatName.ForeColor = Color.FromArgb(108, 113, 128);
            lblStatName.Location = new Point(12, 70);
            lblStatName.Name = "lblStatName";
            lblStatName.Size = new Size(185, 16);
            lblStatName.TabIndex = 1;
            lblStatName.Text = "Stat label / symbol";
            // 
            // presetBar
            // 
            presetBar.ActivePreset = GuidedScanPreset.ExactSmart;
            presetBar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            presetBar.BackColor = Color.Transparent;
            presetBar.Font = new Font("Consolas", 7.75F, FontStyle.Bold);
            presetBar.Location = new Point(12, 38);
            presetBar.Name = "presetBar";
            presetBar.Size = new Size(1078, 26);
            presetBar.TabIndex = 0;
            presetBar.PresetSelected += presetBar_PresetSelected;
            // 
            // wizBanner
            // 
            wizBanner.BackColor = Color.Transparent;
            wizBanner.CurrentStep = 1;
            wizBanner.Dock = DockStyle.Top;
            wizBanner.Font = new Font("Consolas", 8F, FontStyle.Bold);
            wizBanner.Location = new Point(0, 0);
            wizBanner.Name = "wizBanner";
            wizBanner.Size = new Size(1102, 34);
            wizBanner.TabIndex = 0;
            // 
            // pnlPageCodeLab
            // 
            pnlPageCodeLab.BackColor = Color.FromArgb(11, 12, 16);
            pnlPageCodeLab.Controls.Add(pnlCodeBottom);
            pnlPageCodeLab.Controls.Add(pnlCodeHitsHost);
            pnlPageCodeLab.Controls.Add(pnlCodeTop);
            pnlPageCodeLab.Dock = DockStyle.Fill;
            pnlPageCodeLab.Location = new Point(0, 8);
            pnlPageCodeLab.Name = "pnlPageCodeLab";
            pnlPageCodeLab.Size = new Size(1102, 620);
            pnlPageCodeLab.TabIndex = 3;
            pnlPageCodeLab.Visible = false;
            // 
            // pnlCodeBottom
            // 
            pnlCodeBottom.BackColor = Color.FromArgb(11, 12, 16);
            pnlCodeBottom.Controls.Add(pnlAaStudioHost);
            pnlCodeBottom.Controls.Add(pnlCodeTraceHost);
            pnlCodeBottom.Dock = DockStyle.Fill;
            pnlCodeBottom.Location = new Point(0, 322);
            pnlCodeBottom.Name = "pnlCodeBottom";
            pnlCodeBottom.Size = new Size(1102, 298);
            pnlCodeBottom.TabIndex = 0;
            // 
            // pnlAaStudioHost
            // 
            pnlAaStudioHost.BackColor = Color.Transparent;
            pnlAaStudioHost.ChamferSize = 8;
            pnlAaStudioHost.Controls.Add(txtAaScript);
            pnlAaStudioHost.Controls.Add(pnlAaBar);
            pnlAaStudioHost.Dock = DockStyle.Fill;
            pnlAaStudioHost.Font = new Font("Segoe UI", 9F);
            pnlAaStudioHost.ForeColor = Color.FromArgb(238, 240, 244);
            pnlAaStudioHost.HeaderMeta = "";
            pnlAaStudioHost.HeaderTitle = "Auto Assembler Script";
            pnlAaStudioHost.Location = new Point(510, 0);
            pnlAaStudioHost.Name = "pnlAaStudioHost";
            pnlAaStudioHost.Padding = new Padding(12, 38, 12, 12);
            pnlAaStudioHost.ShowHeader = true;
            pnlAaStudioHost.Size = new Size(592, 298);
            pnlAaStudioHost.TabIndex = 0;
            // 
            // txtAaScript
            // 
            txtAaScript.AcceptsReturn = true;
            txtAaScript.AcceptsTab = true;
            txtAaScript.BackColor = Color.FromArgb(13, 14, 19);
            txtAaScript.BorderStyle = BorderStyle.FixedSingle;
            txtAaScript.Dock = DockStyle.Fill;
            txtAaScript.Font = new Font("Consolas", 8.5F);
            txtAaScript.ForeColor = Color.FromArgb(238, 240, 244);
            txtAaScript.Location = new Point(12, 76);
            txtAaScript.Multiline = true;
            txtAaScript.Name = "txtAaScript";
            txtAaScript.ScrollBars = ScrollBars.Both;
            txtAaScript.Size = new Size(568, 210);
            txtAaScript.TabIndex = 0;
            txtAaScript.WordWrap = false;
            // 
            // pnlAaBar
            // 
            pnlAaBar.BackColor = Color.Transparent;
            pnlAaBar.Controls.Add(btnAaTemplate);
            pnlAaBar.Controls.Add(btnLoadCtScript);
            pnlAaBar.Controls.Add(btnStopAaScript);
            pnlAaBar.Controls.Add(btnRunAaScript);
            pnlAaBar.Dock = DockStyle.Top;
            pnlAaBar.Location = new Point(12, 38);
            pnlAaBar.Name = "pnlAaBar";
            pnlAaBar.Size = new Size(568, 38);
            pnlAaBar.TabIndex = 1;
            // 
            // btnAaTemplate
            // 
            btnAaTemplate.BackColor = Color.Transparent;
            btnAaTemplate.ChamferSize = 6;
            btnAaTemplate.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnAaTemplate.Location = new Point(432, 2);
            btnAaTemplate.Name = "btnAaTemplate";
            btnAaTemplate.Size = new Size(120, 30);
            btnAaTemplate.TabIndex = 3;
            btnAaTemplate.Text = "AOB Template";
            btnAaTemplate.Tone = BTButtonTone.Ghost;
            btnAaTemplate.Click += btnAaTemplate_Click;
            // 
            // btnLoadCtScript
            // 
            btnLoadCtScript.BackColor = Color.Transparent;
            btnLoadCtScript.ChamferSize = 6;
            btnLoadCtScript.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnLoadCtScript.Icon = BTIcon.Import;
            btnLoadCtScript.Location = new Point(260, 2);
            btnLoadCtScript.Name = "btnLoadCtScript";
            btnLoadCtScript.Size = new Size(166, 30);
            btnLoadCtScript.TabIndex = 2;
            btnLoadCtScript.Text = "Load Selected .ct";
            btnLoadCtScript.Tone = BTButtonTone.Secondary;
            btnLoadCtScript.Click += btnLoadCtScript_Click;
            // 
            // btnStopAaScript
            // 
            btnStopAaScript.BackColor = Color.Transparent;
            btnStopAaScript.ChamferSize = 6;
            btnStopAaScript.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnStopAaScript.Icon = BTIcon.Stop;
            btnStopAaScript.Location = new Point(130, 2);
            btnStopAaScript.Name = "btnStopAaScript";
            btnStopAaScript.Size = new Size(124, 30);
            btnStopAaScript.TabIndex = 1;
            btnStopAaScript.Text = "Disable Script";
            btnStopAaScript.Tone = BTButtonTone.Danger;
            btnStopAaScript.Click += btnStopAaScript_Click;
            // 
            // btnRunAaScript
            // 
            btnRunAaScript.BackColor = Color.Transparent;
            btnRunAaScript.ChamferSize = 6;
            btnRunAaScript.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnRunAaScript.Icon = BTIcon.Play;
            btnRunAaScript.Location = new Point(0, 2);
            btnRunAaScript.Name = "btnRunAaScript";
            btnRunAaScript.Size = new Size(124, 30);
            btnRunAaScript.TabIndex = 0;
            btnRunAaScript.Text = "Enable Script";
            btnRunAaScript.Tone = BTButtonTone.Success;
            btnRunAaScript.Click += btnRunAaScript_Click;
            // 
            // pnlCodeTraceHost
            // 
            pnlCodeTraceHost.BackColor = Color.Transparent;
            pnlCodeTraceHost.ChamferSize = 8;
            pnlCodeTraceHost.Controls.Add(txtCodeDisasm);
            pnlCodeTraceHost.Dock = DockStyle.Left;
            pnlCodeTraceHost.Font = new Font("Segoe UI", 9F);
            pnlCodeTraceHost.ForeColor = Color.FromArgb(238, 240, 244);
            pnlCodeTraceHost.HeaderMeta = "";
            pnlCodeTraceHost.HeaderTitle = "Disassembly Context";
            pnlCodeTraceHost.Location = new Point(0, 0);
            pnlCodeTraceHost.Name = "pnlCodeTraceHost";
            pnlCodeTraceHost.Padding = new Padding(12, 38, 12, 12);
            pnlCodeTraceHost.ShowHeader = true;
            pnlCodeTraceHost.Size = new Size(510, 298);
            pnlCodeTraceHost.TabIndex = 1;
            // 
            // txtCodeDisasm
            // 
            txtCodeDisasm.BackColor = Color.FromArgb(13, 14, 19);
            txtCodeDisasm.BorderStyle = BorderStyle.FixedSingle;
            txtCodeDisasm.Dock = DockStyle.Fill;
            txtCodeDisasm.Font = new Font("Consolas", 8.5F);
            txtCodeDisasm.ForeColor = Color.FromArgb(238, 240, 244);
            txtCodeDisasm.Location = new Point(12, 38);
            txtCodeDisasm.Multiline = true;
            txtCodeDisasm.Name = "txtCodeDisasm";
            txtCodeDisasm.ReadOnly = true;
            txtCodeDisasm.ScrollBars = ScrollBars.Both;
            txtCodeDisasm.Size = new Size(486, 248);
            txtCodeDisasm.TabIndex = 0;
            txtCodeDisasm.Text = "Run Find Writes / Accesses on any stat or HUD copy\r\nto inspect surrounding instructions and CPU registers.";
            txtCodeDisasm.WordWrap = false;
            // 
            // pnlCodeHitsHost
            // 
            pnlCodeHitsHost.BackColor = Color.Transparent;
            pnlCodeHitsHost.ChamferSize = 8;
            pnlCodeHitsHost.Controls.Add(gridCodeHits);
            pnlCodeHitsHost.Dock = DockStyle.Top;
            pnlCodeHitsHost.Font = new Font("Segoe UI", 9F);
            pnlCodeHitsHost.ForeColor = Color.FromArgb(238, 240, 244);
            pnlCodeHitsHost.HeaderMeta = "";
            pnlCodeHitsHost.HeaderTitle = "Captured Instructions";
            pnlCodeHitsHost.Location = new Point(0, 124);
            pnlCodeHitsHost.Name = "pnlCodeHitsHost";
            pnlCodeHitsHost.Padding = new Padding(12, 38, 12, 12);
            pnlCodeHitsHost.ShowHeader = true;
            pnlCodeHitsHost.Size = new Size(1102, 198);
            pnlCodeHitsHost.TabIndex = 1;
            // 
            // gridCodeHits
            // 
            gridCodeHits.AllowUserToAddRows = false;
            gridCodeHits.AllowUserToDeleteRows = false;
            gridCodeHits.AllowUserToResizeRows = false;
            dataGridViewCellStyle10.BackColor = Color.FromArgb(16, 18, 24);
            dataGridViewCellStyle10.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle10.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle10.SelectionForeColor = Color.White;
            gridCodeHits.AlternatingRowsDefaultCellStyle = dataGridViewCellStyle10;
            gridCodeHits.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridCodeHits.BackgroundColor = Color.FromArgb(13, 14, 19);
            gridCodeHits.BorderStyle = BorderStyle.None;
            gridCodeHits.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            gridCodeHits.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dataGridViewCellStyle11.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle11.BackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle11.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            dataGridViewCellStyle11.ForeColor = Color.FromArgb(164, 169, 182);
            dataGridViewCellStyle11.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle11.SelectionBackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle11.SelectionForeColor = Color.FromArgb(164, 169, 182);
            gridCodeHits.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle11;
            gridCodeHits.ColumnHeadersHeight = 34;
            gridCodeHits.Columns.AddRange(new DataGridViewColumn[] { colCodeHitsCount, colCodeHitsLocation, colCodeHitsInstruction, colCodeHitsBytes, colCodeHitsBaseReg, colCodeHitsOffset });
            gridCodeHits.ContextMenuStrip = ctxGridCodeHits;
            dataGridViewCellStyle12.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle12.BackColor = Color.FromArgb(13, 14, 19);
            dataGridViewCellStyle12.Font = new Font("Consolas", 8.75F);
            dataGridViewCellStyle12.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle12.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle12.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle12.SelectionForeColor = Color.White;
            dataGridViewCellStyle12.WrapMode = DataGridViewTriState.False;
            gridCodeHits.DefaultCellStyle = dataGridViewCellStyle12;
            gridCodeHits.Dock = DockStyle.Fill;
            gridCodeHits.EnableHeadersVisualStyles = false;
            gridCodeHits.GridColor = Color.FromArgb(34, 37, 46);
            gridCodeHits.Location = new Point(12, 38);
            gridCodeHits.MultiSelect = false;
            gridCodeHits.Name = "gridCodeHits";
            gridCodeHits.ReadOnly = true;
            gridCodeHits.RowHeadersVisible = false;
            gridCodeHits.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridCodeHits.Size = new Size(1078, 148);
            gridCodeHits.TabIndex = 0;
            gridCodeHits.CellDoubleClick += gridCodeHits_CellDoubleClick;
            gridCodeHits.CellMouseDown += Grid_CellMouseDown;
            gridCodeHits.SelectionChanged += gridCodeHits_SelectionChanged;
            // 
            // colCodeHitsCount
            // 
            colCodeHitsCount.FillWeight = 8F;
            colCodeHitsCount.HeaderText = "Hits";
            colCodeHitsCount.Name = "colCodeHitsCount";
            colCodeHitsCount.ReadOnly = true;
            // 
            // colCodeHitsLocation
            // 
            colCodeHitsLocation.FillWeight = 22F;
            colCodeHitsLocation.HeaderText = "Location";
            colCodeHitsLocation.Name = "colCodeHitsLocation";
            colCodeHitsLocation.ReadOnly = true;
            // 
            // colCodeHitsInstruction
            // 
            colCodeHitsInstruction.FillWeight = 32F;
            colCodeHitsInstruction.HeaderText = "Instruction";
            colCodeHitsInstruction.Name = "colCodeHitsInstruction";
            colCodeHitsInstruction.ReadOnly = true;
            // 
            // colCodeHitsBytes
            // 
            colCodeHitsBytes.FillWeight = 18F;
            colCodeHitsBytes.HeaderText = "Bytes";
            colCodeHitsBytes.Name = "colCodeHitsBytes";
            colCodeHitsBytes.ReadOnly = true;
            // 
            // colCodeHitsBaseReg
            // 
            colCodeHitsBaseReg.FillWeight = 10F;
            colCodeHitsBaseReg.HeaderText = "Base Reg";
            colCodeHitsBaseReg.Name = "colCodeHitsBaseReg";
            colCodeHitsBaseReg.ReadOnly = true;
            // 
            // colCodeHitsOffset
            // 
            colCodeHitsOffset.FillWeight = 10F;
            colCodeHitsOffset.HeaderText = "Offset";
            colCodeHitsOffset.Name = "colCodeHitsOffset";
            colCodeHitsOffset.ReadOnly = true;
            // 
            // ctxGridCodeHits
            // 
            ctxGridCodeHits.BackColor = Color.FromArgb(30, 33, 42);
            ctxGridCodeHits.Font = new Font("Segoe UI", 9F);
            ctxGridCodeHits.ForeColor = Color.FromArgb(238, 240, 244);
            ctxGridCodeHits.Items.AddRange(new ToolStripItem[] { mCodeBrowseMem, mCodeInspectBase, mCodeNop, mCodeSep1, mCodeCopyAddr });
            ctxGridCodeHits.Name = "ctxGridCodeHits";
            ctxGridCodeHits.ShowImageMargin = false;
            ctxGridCodeHits.Size = new Size(219, 98);
            ctxGridCodeHits.Opening += ctxGridCodeHits_Opening;
            // 
            // mCodeBrowseMem
            // 
            mCodeBrowseMem.Name = "mCodeBrowseMem";
            mCodeBrowseMem.Size = new Size(218, 22);
            mCodeBrowseMem.Text = "Show in Live Disassembler / Hex";
            mCodeBrowseMem.Click += mCodeBrowseMem_Click;
            // 
            // mCodeInspectBase
            // 
            mCodeInspectBase.Name = "mCodeInspectBase";
            mCodeInspectBase.Size = new Size(218, 22);
            mCodeInspectBase.Text = "Inspect Base Struct";
            mCodeInspectBase.Click += mCodeInspectBase_Click;
            // 
            // mCodeNop
            // 
            mCodeNop.Name = "mCodeNop";
            mCodeNop.Size = new Size(218, 22);
            mCodeNop.Text = "NOP Instruction";
            mCodeNop.Click += mCodeNop_Click;
            // 
            // mCodeSep1
            // 
            mCodeSep1.Name = "mCodeSep1";
            mCodeSep1.Size = new Size(215, 6);
            // 
            // mCodeCopyAddr
            // 
            mCodeCopyAddr.Name = "mCodeCopyAddr";
            mCodeCopyAddr.Size = new Size(218, 22);
            mCodeCopyAddr.Text = "Copy Instruction Address";
            mCodeCopyAddr.Click += mCodeCopyAddr_Click;
            // 
            // pnlCodeTop
            // 
            pnlCodeTop.BackColor = Color.Transparent;
            pnlCodeTop.ChamferSize = 8;
            pnlCodeTop.Controls.Add(btnCodeRestorePatches);
            pnlCodeTop.Controls.Add(btnCodeMakeRoot);
            pnlCodeTop.Controls.Add(btnCodeInspectBase);
            pnlCodeTop.Controls.Add(btnCodeOverride);
            pnlCodeTop.Controls.Add(txtCodeOverrideVal);
            pnlCodeTop.Controls.Add(btnCodeNop);
            pnlCodeTop.Controls.Add(lblCodeEngineMode);
            pnlCodeTop.Controls.Add(btnStopCodeWatch);
            pnlCodeTop.Controls.Add(btnStartCodeWatch);
            pnlCodeTop.Controls.Add(numCodeWatchSec);
            pnlCodeTop.Controls.Add(cmbCodeWatchMode);
            pnlCodeTop.Controls.Add(txtCodeWatchAddr);
            pnlCodeTop.Dock = DockStyle.Top;
            pnlCodeTop.Font = new Font("Segoe UI", 9F);
            pnlCodeTop.ForeColor = Color.FromArgb(238, 240, 244);
            pnlCodeTop.HeaderMeta = "";
            pnlCodeTop.HeaderTitle = "Live Code Inspector";
            pnlCodeTop.Location = new Point(0, 0);
            pnlCodeTop.Name = "pnlCodeTop";
            pnlCodeTop.Padding = new Padding(12, 38, 12, 12);
            pnlCodeTop.ShowHeader = true;
            pnlCodeTop.Size = new Size(1102, 124);
            pnlCodeTop.TabIndex = 2;
            // 
            // btnCodeRestorePatches
            // 
            btnCodeRestorePatches.BackColor = Color.Transparent;
            btnCodeRestorePatches.ChamferSize = 6;
            btnCodeRestorePatches.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnCodeRestorePatches.Icon = BTIcon.Undo;
            btnCodeRestorePatches.Location = new Point(836, 80);
            btnCodeRestorePatches.Name = "btnCodeRestorePatches";
            btnCodeRestorePatches.Size = new Size(188, 32);
            btnCodeRestorePatches.TabIndex = 11;
            btnCodeRestorePatches.Text = "Restore Patches (0)";
            btnCodeRestorePatches.Tone = BTButtonTone.Ghost;
            btnCodeRestorePatches.Click += btnCodeRestorePatches_Click;
            // 
            // btnCodeMakeRoot
            // 
            btnCodeMakeRoot.BackColor = Color.Transparent;
            btnCodeMakeRoot.ChamferSize = 6;
            btnCodeMakeRoot.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnCodeMakeRoot.Location = new Point(650, 80);
            btnCodeMakeRoot.Name = "btnCodeMakeRoot";
            btnCodeMakeRoot.Size = new Size(180, 32);
            btnCodeMakeRoot.TabIndex = 10;
            btnCodeMakeRoot.Text = "Send to Anchor";
            btnCodeMakeRoot.Tone = BTButtonTone.Secondary;
            btnCodeMakeRoot.Click += btnCodeMakeRoot_Click;
            // 
            // btnCodeInspectBase
            // 
            btnCodeInspectBase.BackColor = Color.Transparent;
            btnCodeInspectBase.ChamferSize = 6;
            btnCodeInspectBase.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnCodeInspectBase.Location = new Point(474, 80);
            btnCodeInspectBase.Name = "btnCodeInspectBase";
            btnCodeInspectBase.Size = new Size(168, 32);
            btnCodeInspectBase.TabIndex = 9;
            btnCodeInspectBase.Text = "Inspect Base";
            btnCodeInspectBase.Tone = BTButtonTone.Secondary;
            btnCodeInspectBase.Click += btnCodeInspectBase_Click;
            // 
            // btnCodeOverride
            // 
            btnCodeOverride.BackColor = Color.Transparent;
            btnCodeOverride.ChamferSize = 6;
            btnCodeOverride.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnCodeOverride.Location = new Point(290, 80);
            btnCodeOverride.Name = "btnCodeOverride";
            btnCodeOverride.Size = new Size(176, 32);
            btnCodeOverride.TabIndex = 8;
            btnCodeOverride.Text = "Override Cave";
            btnCodeOverride.Tone = BTButtonTone.Secondary;
            btnCodeOverride.Click += btnCodeOverride_Click;
            // 
            // txtCodeOverrideVal
            // 
            txtCodeOverrideVal.BackColor = Color.Transparent;
            txtCodeOverrideVal.Location = new Point(176, 80);
            txtCodeOverrideVal.Name = "txtCodeOverrideVal";
            txtCodeOverrideVal.PlaceholderText = "9999";
            txtCodeOverrideVal.ReadOnly = false;
            txtCodeOverrideVal.Size = new Size(106, 32);
            txtCodeOverrideVal.TabIndex = 7;
            txtCodeOverrideVal.Text = "9999";
            txtCodeOverrideVal.UseMonospace = true;
            // 
            // btnCodeNop
            // 
            btnCodeNop.BackColor = Color.Transparent;
            btnCodeNop.ChamferSize = 6;
            btnCodeNop.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnCodeNop.Location = new Point(12, 80);
            btnCodeNop.Name = "btnCodeNop";
            btnCodeNop.Size = new Size(156, 32);
            btnCodeNop.TabIndex = 6;
            btnCodeNop.Text = "NOP Instruction";
            btnCodeNop.Tone = BTButtonTone.Danger;
            btnCodeNop.Click += btnCodeNop_Click;
            // 
            // lblCodeEngineMode
            // 
            lblCodeEngineMode.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblCodeEngineMode.Font = new Font("Segoe UI", 8F);
            lblCodeEngineMode.ForeColor = Color.FromArgb(164, 169, 182);
            lblCodeEngineMode.Location = new Point(790, 46);
            lblCodeEngineMode.Name = "lblCodeEngineMode";
            lblCodeEngineMode.Size = new Size(298, 20);
            lblCodeEngineMode.TabIndex = 5;
            lblCodeEngineMode.Text = "Win32 debugger (no inject)";
            lblCodeEngineMode.TextAlign = ContentAlignment.MiddleRight;
            // 
            // btnStopCodeWatch
            // 
            btnStopCodeWatch.BackColor = Color.Transparent;
            btnStopCodeWatch.ChamferSize = 6;
            btnStopCodeWatch.Enabled = false;
            btnStopCodeWatch.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnStopCodeWatch.Icon = BTIcon.Stop;
            btnStopCodeWatch.Location = new Point(694, 39);
            btnStopCodeWatch.Name = "btnStopCodeWatch";
            btnStopCodeWatch.Size = new Size(88, 34);
            btnStopCodeWatch.TabIndex = 4;
            btnStopCodeWatch.Text = "Stop";
            btnStopCodeWatch.Tone = BTButtonTone.Danger;
            btnStopCodeWatch.Click += btnStopCodeWatch_Click;
            // 
            // btnStartCodeWatch
            // 
            btnStartCodeWatch.BackColor = Color.Transparent;
            btnStartCodeWatch.ChamferSize = 6;
            btnStartCodeWatch.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnStartCodeWatch.Icon = BTIcon.Search;
            btnStartCodeWatch.Location = new Point(494, 39);
            btnStartCodeWatch.Name = "btnStartCodeWatch";
            btnStartCodeWatch.Size = new Size(192, 34);
            btnStartCodeWatch.TabIndex = 3;
            btnStartCodeWatch.Text = "Find Writes / Accesses";
            btnStartCodeWatch.Tone = BTButtonTone.Primary;
            btnStartCodeWatch.Click += btnStartCodeWatch_Click;
            // 
            // numCodeWatchSec
            // 
            numCodeWatchSec.BackColor = Color.Transparent;
            numCodeWatchSec.Font = new Font("Consolas", 9F, FontStyle.Bold);
            numCodeWatchSec.Location = new Point(374, 40);
            numCodeWatchSec.Maximum = 120;
            numCodeWatchSec.Minimum = 3;
            numCodeWatchSec.Name = "numCodeWatchSec";
            numCodeWatchSec.Size = new Size(112, 32);
            numCodeWatchSec.Step = 5;
            numCodeWatchSec.Suffix = " SEC";
            numCodeWatchSec.TabIndex = 2;
            numCodeWatchSec.Value = 20;
            // 
            // cmbCodeWatchMode
            // 
            cmbCodeWatchMode.BackColor = Color.FromArgb(13, 14, 19);
            cmbCodeWatchMode.DrawMode = DrawMode.OwnerDrawFixed;
            cmbCodeWatchMode.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbCodeWatchMode.Font = new Font("Segoe UI", 9F);
            cmbCodeWatchMode.ForeColor = Color.FromArgb(238, 240, 244);
            cmbCodeWatchMode.ItemHeight = 26;
            cmbCodeWatchMode.Items.AddRange(new object[] { "Writes Only", "Reads & Writes" });
            cmbCodeWatchMode.Location = new Point(206, 40);
            cmbCodeWatchMode.Name = "cmbCodeWatchMode";
            cmbCodeWatchMode.Size = new Size(160, 32);
            cmbCodeWatchMode.TabIndex = 1;
            // 
            // txtCodeWatchAddr
            // 
            txtCodeWatchAddr.BackColor = Color.Transparent;
            txtCodeWatchAddr.Location = new Point(12, 40);
            txtCodeWatchAddr.Name = "txtCodeWatchAddr";
            txtCodeWatchAddr.PlaceholderText = "Target Hex (0x...)";
            txtCodeWatchAddr.ReadOnly = false;
            txtCodeWatchAddr.Size = new Size(186, 32);
            txtCodeWatchAddr.TabIndex = 0;
            txtCodeWatchAddr.UseMonospace = true;
            // 
            // pnlPageDissect
            // 
            pnlPageDissect.BackColor = Color.FromArgb(11, 12, 16);
            pnlPageDissect.Controls.Add(pnlDissectUeContainer);
            pnlPageDissect.Controls.Add(pnlDissectUnityContainer);
            pnlPageDissect.Controls.Add(pnlDissectRawContainer);
            pnlPageDissect.Controls.Add(pnlDissectModeBar);
            pnlPageDissect.Dock = DockStyle.Fill;
            pnlPageDissect.Location = new Point(0, 8);
            pnlPageDissect.Name = "pnlPageDissect";
            pnlPageDissect.Size = new Size(1102, 620);
            pnlPageDissect.TabIndex = 2;
            pnlPageDissect.Visible = false;
            // 
            // pnlDissectUeContainer
            // 
            pnlDissectUeContainer.BackColor = Color.FromArgb(11, 12, 16);
            pnlDissectUeContainer.Controls.Add(pnlUeTreeHost);
            pnlDissectUeContainer.Controls.Add(pnlUeTreeTop);
            pnlDissectUeContainer.Dock = DockStyle.Fill;
            pnlDissectUeContainer.Location = new Point(0, 38);
            pnlDissectUeContainer.Name = "pnlDissectUeContainer";
            pnlDissectUeContainer.Size = new Size(1102, 582);
            pnlDissectUeContainer.TabIndex = 0;
            pnlDissectUeContainer.Visible = false;
            // 
            // pnlUeTreeHost
            // 
            pnlUeTreeHost.BackColor = Color.Transparent;
            pnlUeTreeHost.ChamferSize = 8;
            pnlUeTreeHost.Controls.Add(treeUeObjects);
            pnlUeTreeHost.Dock = DockStyle.Fill;
            pnlUeTreeHost.Font = new Font("Segoe UI", 9F);
            pnlUeTreeHost.ForeColor = Color.FromArgb(238, 240, 244);
            pnlUeTreeHost.HeaderMeta = "";
            pnlUeTreeHost.HeaderTitle = "UObject Hierarchy";
            pnlUeTreeHost.Location = new Point(0, 164);
            pnlUeTreeHost.Name = "pnlUeTreeHost";
            pnlUeTreeHost.Padding = new Padding(12, 38, 12, 12);
            pnlUeTreeHost.ShowHeader = true;
            pnlUeTreeHost.Size = new Size(1102, 418);
            pnlUeTreeHost.TabIndex = 0;
            // 
            // treeUeObjects
            // 
            treeUeObjects.BackColor = Color.FromArgb(13, 14, 19);
            treeUeObjects.BorderStyle = BorderStyle.FixedSingle;
            treeUeObjects.Dock = DockStyle.Fill;
            treeUeObjects.Font = new Font("Consolas", 9F);
            treeUeObjects.ForeColor = Color.FromArgb(238, 240, 244);
            treeUeObjects.FullRowSelect = true;
            treeUeObjects.HideSelection = false;
            treeUeObjects.ItemHeight = 22;
            treeUeObjects.LineColor = Color.FromArgb(44, 48, 58);
            treeUeObjects.Location = new Point(12, 38);
            treeUeObjects.Name = "treeUeObjects";
            treeUeObjects.Size = new Size(1078, 368);
            treeUeObjects.TabIndex = 0;
            treeUeObjects.BeforeExpand += OnUeTreeBeforeExpand;
            treeUeObjects.AfterSelect += treeUeObjects_AfterSelect;
            treeUeObjects.NodeMouseDoubleClick += OnUeTreeNodeDoubleClick;
            // 
            // pnlUeTreeTop
            // 
            pnlUeTreeTop.BackColor = Color.Transparent;
            pnlUeTreeTop.ChamferSize = 8;
            pnlUeTreeTop.Controls.Add(btnUeOpenSelectedObj);
            pnlUeTreeTop.Controls.Add(cmbUeObjResults);
            pnlUeTreeTop.Controls.Add(btnUeObjSearch);
            pnlUeTreeTop.Controls.Add(txtUeObjSearch);
            pnlUeTreeTop.Controls.Add(lblUeNodeInfo);
            pnlUeTreeTop.Controls.Add(btnUeAddChain);
            pnlUeTreeTop.Controls.Add(btnUeWriteVal);
            pnlUeTreeTop.Controls.Add(txtUeEditVal);
            pnlUeTreeTop.Controls.Add(btnUeFindProp);
            pnlUeTreeTop.Controls.Add(txtUePropFilter);
            pnlUeTreeTop.Controls.Add(btnUeOpenRaw);
            pnlUeTreeTop.Controls.Add(tglUeLiveRefresh);
            pnlUeTreeTop.Controls.Add(btnUeRefreshTree);
            pnlUeTreeTop.Controls.Add(btnUeQuickPawn);
            pnlUeTreeTop.Controls.Add(btnUeQuickWorld);
            pnlUeTreeTop.Controls.Add(btnUeQuickEngine);
            pnlUeTreeTop.Controls.Add(btnUeInspectRoot);
            pnlUeTreeTop.Controls.Add(txtUeRootExpr);
            pnlUeTreeTop.Controls.Add(btnUeDumpClassH);
            pnlUeTreeTop.Dock = DockStyle.Top;
            pnlUeTreeTop.Font = new Font("Segoe UI", 9F);
            pnlUeTreeTop.ForeColor = Color.FromArgb(238, 240, 244);
            pnlUeTreeTop.HeaderMeta = "";
            pnlUeTreeTop.HeaderTitle = "Unreal Object Tree";
            pnlUeTreeTop.Location = new Point(0, 0);
            pnlUeTreeTop.Name = "pnlUeTreeTop";
            pnlUeTreeTop.Padding = new Padding(12, 38, 12, 12);
            pnlUeTreeTop.ShowHeader = true;
            pnlUeTreeTop.Size = new Size(1102, 164);
            pnlUeTreeTop.TabIndex = 1;
            // 
            // btnUeOpenSelectedObj
            // 
            btnUeOpenSelectedObj.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnUeOpenSelectedObj.BackColor = Color.Transparent;
            btnUeOpenSelectedObj.ChamferSize = 6;
            btnUeOpenSelectedObj.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUeOpenSelectedObj.Location = new Point(938, 119);
            btnUeOpenSelectedObj.Name = "btnUeOpenSelectedObj";
            btnUeOpenSelectedObj.Size = new Size(152, 34);
            btnUeOpenSelectedObj.TabIndex = 17;
            btnUeOpenSelectedObj.Text = "Open UObject";
            btnUeOpenSelectedObj.Tone = BTButtonTone.Secondary;
            btnUeOpenSelectedObj.Click += btnUeOpenSelectedObj_Click;
            // 
            // cmbUeObjResults
            // 
            cmbUeObjResults.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            cmbUeObjResults.BackColor = Color.FromArgb(13, 14, 19);
            cmbUeObjResults.DrawMode = DrawMode.OwnerDrawFixed;
            cmbUeObjResults.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbUeObjResults.Font = new Font("Consolas", 8.5F);
            cmbUeObjResults.ForeColor = Color.FromArgb(238, 240, 244);
            cmbUeObjResults.ItemHeight = 26;
            cmbUeObjResults.Location = new Point(370, 120);
            cmbUeObjResults.Name = "cmbUeObjResults";
            cmbUeObjResults.Size = new Size(560, 32);
            cmbUeObjResults.TabIndex = 16;
            // 
            // btnUeObjSearch
            // 
            btnUeObjSearch.BackColor = Color.Transparent;
            btnUeObjSearch.ChamferSize = 6;
            btnUeObjSearch.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUeObjSearch.Location = new Point(248, 119);
            btnUeObjSearch.Name = "btnUeObjSearch";
            btnUeObjSearch.Size = new Size(116, 34);
            btnUeObjSearch.TabIndex = 15;
            btnUeObjSearch.Text = "Find UObject";
            btnUeObjSearch.Tone = BTButtonTone.Secondary;
            btnUeObjSearch.Click += btnUeObjSearch_Click;
            // 
            // txtUeObjSearch
            // 
            txtUeObjSearch.BackColor = Color.Transparent;
            txtUeObjSearch.Location = new Point(12, 120);
            txtUeObjSearch.Name = "txtUeObjSearch";
            txtUeObjSearch.PlaceholderText = "GObjects search (e.g. Character, Ability)";
            txtUeObjSearch.ReadOnly = false;
            txtUeObjSearch.Size = new Size(230, 32);
            txtUeObjSearch.TabIndex = 14;
            txtUeObjSearch.UseMonospace = false;
            txtUeObjSearch.KeyDown += txtUeObjSearch_KeyDown;
            // 
            // lblUeNodeInfo
            // 
            lblUeNodeInfo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblUeNodeInfo.Font = new Font("Segoe UI", 8F);
            lblUeNodeInfo.ForeColor = Color.FromArgb(164, 169, 182);
            lblUeNodeInfo.Location = new Point(938, 85);
            lblUeNodeInfo.Name = "lblUeNodeInfo";
            lblUeNodeInfo.Size = new Size(152, 22);
            lblUeNodeInfo.TabIndex = 13;
            lblUeNodeInfo.Text = "Select a node";
            lblUeNodeInfo.TextAlign = ContentAlignment.MiddleRight;
            // 
            // btnUeAddChain
            // 
            btnUeAddChain.BackColor = Color.Transparent;
            btnUeAddChain.ChamferSize = 6;
            btnUeAddChain.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUeAddChain.Icon = BTIcon.Add;
            btnUeAddChain.Location = new Point(618, 79);
            btnUeAddChain.Name = "btnUeAddChain";
            btnUeAddChain.Size = new Size(176, 34);
            btnUeAddChain.TabIndex = 12;
            btnUeAddChain.Text = "Add Chain";
            btnUeAddChain.Tone = BTButtonTone.Success;
            btnUeAddChain.Click += btnUeAddChain_Click;
            // 
            // btnUeWriteVal
            // 
            btnUeWriteVal.BackColor = Color.Transparent;
            btnUeWriteVal.ChamferSize = 6;
            btnUeWriteVal.Enabled = false;
            btnUeWriteVal.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUeWriteVal.Location = new Point(500, 79);
            btnUeWriteVal.Name = "btnUeWriteVal";
            btnUeWriteVal.Size = new Size(112, 34);
            btnUeWriteVal.TabIndex = 11;
            btnUeWriteVal.Text = "Set / Flip";
            btnUeWriteVal.Tone = BTButtonTone.Secondary;
            btnUeWriteVal.Click += btnUeWriteVal_Click;
            // 
            // txtUeEditVal
            // 
            txtUeEditVal.BackColor = Color.Transparent;
            txtUeEditVal.Enabled = false;
            txtUeEditVal.Location = new Point(370, 80);
            txtUeEditVal.Name = "txtUeEditVal";
            txtUeEditVal.PlaceholderText = "0 / 1 / Value";
            txtUeEditVal.ReadOnly = false;
            txtUeEditVal.Size = new Size(124, 32);
            txtUeEditVal.TabIndex = 10;
            txtUeEditVal.UseMonospace = true;
            txtUeEditVal.KeyDown += txtUeEditVal_KeyDown;
            // 
            // btnUeFindProp
            // 
            btnUeFindProp.BackColor = Color.Transparent;
            btnUeFindProp.ChamferSize = 6;
            btnUeFindProp.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUeFindProp.Icon = BTIcon.Search;
            btnUeFindProp.Location = new Point(248, 79);
            btnUeFindProp.Name = "btnUeFindProp";
            btnUeFindProp.Size = new Size(116, 34);
            btnUeFindProp.TabIndex = 9;
            btnUeFindProp.Text = "Find / Next";
            btnUeFindProp.Tone = BTButtonTone.Secondary;
            btnUeFindProp.Click += btnUeFindProp_Click;
            // 
            // txtUePropFilter
            // 
            txtUePropFilter.BackColor = Color.Transparent;
            txtUePropFilter.Location = new Point(12, 80);
            txtUePropFilter.Name = "txtUePropFilter";
            txtUePropFilter.PlaceholderText = "Find prop (e.g. bCanBeDamaged)";
            txtUePropFilter.ReadOnly = false;
            txtUePropFilter.Size = new Size(230, 32);
            txtUePropFilter.TabIndex = 8;
            txtUePropFilter.UseMonospace = false;
            txtUePropFilter.KeyDown += txtUePropFilter_KeyDown;
            // 
            // btnUeOpenRaw
            // 
            btnUeOpenRaw.BackColor = Color.Transparent;
            btnUeOpenRaw.ChamferSize = 6;
            btnUeOpenRaw.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUeOpenRaw.Location = new Point(966, 39);
            btnUeOpenRaw.Name = "btnUeOpenRaw";
            btnUeOpenRaw.Size = new Size(124, 34);
            btnUeOpenRaw.TabIndex = 7;
            btnUeOpenRaw.Text = "Raw Spy";
            btnUeOpenRaw.Tone = BTButtonTone.Ghost;
            btnUeOpenRaw.Click += btnUeOpenRaw_Click;
            // 
            // tglUeLiveRefresh
            // 
            tglUeLiveRefresh.BackColor = Color.Transparent;
            tglUeLiveRefresh.Checked = true;
            tglUeLiveRefresh.Font = new Font("Segoe UI", 8.25F);
            tglUeLiveRefresh.Label = "Live values";
            tglUeLiveRefresh.Location = new Point(824, 45);
            tglUeLiveRefresh.Name = "tglUeLiveRefresh";
            tglUeLiveRefresh.Size = new Size(136, 24);
            tglUeLiveRefresh.TabIndex = 6;
            // 
            // btnUeRefreshTree
            // 
            btnUeRefreshTree.BackColor = Color.Transparent;
            btnUeRefreshTree.ChamferSize = 6;
            btnUeRefreshTree.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUeRefreshTree.Icon = BTIcon.Refresh;
            btnUeRefreshTree.Location = new Point(698, 39);
            btnUeRefreshTree.Name = "btnUeRefreshTree";
            btnUeRefreshTree.Size = new Size(116, 34);
            btnUeRefreshTree.TabIndex = 5;
            btnUeRefreshTree.Text = "Refresh";
            btnUeRefreshTree.Tone = BTButtonTone.Ghost;
            btnUeRefreshTree.Click += btnUeRefreshTree_Click;
            // 
            // btnUeQuickPawn
            // 
            btnUeQuickPawn.BackColor = Color.Transparent;
            btnUeQuickPawn.ChamferSize = 6;
            btnUeQuickPawn.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            btnUeQuickPawn.Location = new Point(586, 39);
            btnUeQuickPawn.Name = "btnUeQuickPawn";
            btnUeQuickPawn.Size = new Size(106, 34);
            btnUeQuickPawn.TabIndex = 4;
            btnUeQuickPawn.Text = "[UE:Pawn]";
            btnUeQuickPawn.Tone = BTButtonTone.Secondary;
            btnUeQuickPawn.Click += btnUeQuickPawn_Click;
            // 
            // btnUeQuickWorld
            // 
            btnUeQuickWorld.BackColor = Color.Transparent;
            btnUeQuickWorld.ChamferSize = 6;
            btnUeQuickWorld.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            btnUeQuickWorld.Location = new Point(480, 39);
            btnUeQuickWorld.Name = "btnUeQuickWorld";
            btnUeQuickWorld.Size = new Size(100, 34);
            btnUeQuickWorld.TabIndex = 3;
            btnUeQuickWorld.Text = "[GWorld]";
            btnUeQuickWorld.Tone = BTButtonTone.Secondary;
            btnUeQuickWorld.Click += btnUeQuickWorld_Click;
            // 
            // btnUeQuickEngine
            // 
            btnUeQuickEngine.BackColor = Color.Transparent;
            btnUeQuickEngine.ChamferSize = 6;
            btnUeQuickEngine.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            btnUeQuickEngine.Location = new Point(370, 39);
            btnUeQuickEngine.Name = "btnUeQuickEngine";
            btnUeQuickEngine.Size = new Size(104, 34);
            btnUeQuickEngine.TabIndex = 2;
            btnUeQuickEngine.Text = "[GEngine]";
            btnUeQuickEngine.Tone = BTButtonTone.Secondary;
            btnUeQuickEngine.Click += btnUeQuickEngine_Click;
            // 
            // btnUeInspectRoot
            // 
            btnUeInspectRoot.BackColor = Color.Transparent;
            btnUeInspectRoot.ChamferSize = 6;
            btnUeInspectRoot.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUeInspectRoot.Location = new Point(248, 39);
            btnUeInspectRoot.Name = "btnUeInspectRoot";
            btnUeInspectRoot.Size = new Size(116, 34);
            btnUeInspectRoot.TabIndex = 1;
            btnUeInspectRoot.Text = "Open Tree";
            btnUeInspectRoot.Tone = BTButtonTone.Primary;
            btnUeInspectRoot.Click += btnUeInspectRoot_Click;
            // 
            // txtUeRootExpr
            // 
            txtUeRootExpr.BackColor = Color.Transparent;
            txtUeRootExpr.Location = new Point(12, 40);
            txtUeRootExpr.Name = "txtUeRootExpr";
            txtUeRootExpr.PlaceholderText = "[GEngine], [UE:Pawn], 0x...";
            txtUeRootExpr.ReadOnly = false;
            txtUeRootExpr.Size = new Size(230, 32);
            txtUeRootExpr.TabIndex = 0;
            txtUeRootExpr.Text = "[GEngine]";
            txtUeRootExpr.UseMonospace = true;
            txtUeRootExpr.KeyDown += txtUeRootExpr_KeyDown;
            // 
            // btnUeDumpClassH
            // 
            btnUeDumpClassH.BackColor = Color.Transparent;
            btnUeDumpClassH.ChamferSize = 6;
            btnUeDumpClassH.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUeDumpClassH.Icon = BTIcon.Download;
            btnUeDumpClassH.Location = new Point(800, 79);
            btnUeDumpClassH.Name = "btnUeDumpClassH";
            btnUeDumpClassH.Size = new Size(132, 34);
            btnUeDumpClassH.TabIndex = 18;
            btnUeDumpClassH.Text = "Dump .h";
            btnUeDumpClassH.Tone = BTButtonTone.Secondary;
            btnUeDumpClassH.Click += btnUeDumpClassH_Click;
            // 
            // pnlDissectUnityContainer
            // 
            pnlDissectUnityContainer.BackColor = Color.FromArgb(11, 12, 16);
            pnlDissectUnityContainer.Controls.Add(pnlUnityTreeHost);
            pnlDissectUnityContainer.Controls.Add(pnlUnityTreeTop);
            pnlDissectUnityContainer.Dock = DockStyle.Fill;
            pnlDissectUnityContainer.Location = new Point(0, 38);
            pnlDissectUnityContainer.Name = "pnlDissectUnityContainer";
            pnlDissectUnityContainer.Size = new Size(1102, 582);
            pnlDissectUnityContainer.TabIndex = 3;
            pnlDissectUnityContainer.Visible = false;
            // 
            // pnlUnityTreeHost
            // 
            pnlUnityTreeHost.BackColor = Color.Transparent;
            pnlUnityTreeHost.ChamferSize = 8;
            pnlUnityTreeHost.Controls.Add(treeUnityObjects);
            pnlUnityTreeHost.Dock = DockStyle.Fill;
            pnlUnityTreeHost.Font = new Font("Segoe UI", 9F);
            pnlUnityTreeHost.ForeColor = Color.FromArgb(238, 240, 244);
            pnlUnityTreeHost.HeaderMeta = "";
            pnlUnityTreeHost.HeaderTitle = "Unity Object Hierarchy";
            pnlUnityTreeHost.Location = new Point(0, 164);
            pnlUnityTreeHost.Name = "pnlUnityTreeHost";
            pnlUnityTreeHost.Padding = new Padding(12, 38, 12, 12);
            pnlUnityTreeHost.ShowHeader = true;
            pnlUnityTreeHost.Size = new Size(1102, 418);
            pnlUnityTreeHost.TabIndex = 0;
            // 
            // treeUnityObjects
            // 
            treeUnityObjects.BackColor = Color.FromArgb(13, 14, 19);
            treeUnityObjects.BorderStyle = BorderStyle.FixedSingle;
            treeUnityObjects.Dock = DockStyle.Fill;
            treeUnityObjects.Font = new Font("Consolas", 9F);
            treeUnityObjects.ForeColor = Color.FromArgb(238, 240, 244);
            treeUnityObjects.FullRowSelect = true;
            treeUnityObjects.HideSelection = false;
            treeUnityObjects.ItemHeight = 22;
            treeUnityObjects.LineColor = Color.FromArgb(44, 48, 58);
            treeUnityObjects.Location = new Point(12, 38);
            treeUnityObjects.Name = "treeUnityObjects";
            treeUnityObjects.Size = new Size(1078, 368);
            treeUnityObjects.TabIndex = 0;
            treeUnityObjects.BeforeExpand += OnUnityTreeBeforeExpand;
            treeUnityObjects.AfterSelect += treeUnityObjects_AfterSelect;
            treeUnityObjects.NodeMouseDoubleClick += OnUnityTreeNodeDoubleClick;
            // 
            // pnlUnityTreeTop
            // 
            pnlUnityTreeTop.BackColor = Color.Transparent;
            pnlUnityTreeTop.ChamferSize = 8;
            pnlUnityTreeTop.Controls.Add(btnUnityOpenSelectedObj);
            pnlUnityTreeTop.Controls.Add(cmbUnityObjResults);
            pnlUnityTreeTop.Controls.Add(btnUnityObjSearch);
            pnlUnityTreeTop.Controls.Add(txtUnityObjSearch);
            pnlUnityTreeTop.Controls.Add(cmbUnitySearchScope);
            pnlUnityTreeTop.Controls.Add(lblUnityNodeInfo);
            pnlUnityTreeTop.Controls.Add(btnUnityDumpClass);
            pnlUnityTreeTop.Controls.Add(btnUnityAddChain);
            pnlUnityTreeTop.Controls.Add(btnUnityWriteVal);
            pnlUnityTreeTop.Controls.Add(txtUnityEditVal);
            pnlUnityTreeTop.Controls.Add(btnUnityFindProp);
            pnlUnityTreeTop.Controls.Add(txtUnityPropFilter);
            pnlUnityTreeTop.Controls.Add(btnUnityOpenRaw);
            pnlUnityTreeTop.Controls.Add(tglUnityLiveRefresh);
            pnlUnityTreeTop.Controls.Add(btnUnityRefreshTree);
            pnlUnityTreeTop.Controls.Add(btnUnityLoadScene);
            pnlUnityTreeTop.Controls.Add(btnUnityLoadSingletons);
            pnlUnityTreeTop.Controls.Add(btnUnityInspectRoot);
            pnlUnityTreeTop.Controls.Add(txtUnityRootExpr);
            pnlUnityTreeTop.Dock = DockStyle.Top;
            pnlUnityTreeTop.Font = new Font("Segoe UI", 9F);
            pnlUnityTreeTop.ForeColor = Color.FromArgb(238, 240, 244);
            pnlUnityTreeTop.HeaderMeta = "";
            pnlUnityTreeTop.HeaderTitle = "Unity Object Tree";
            pnlUnityTreeTop.Location = new Point(0, 0);
            pnlUnityTreeTop.Name = "pnlUnityTreeTop";
            pnlUnityTreeTop.Padding = new Padding(12, 38, 12, 12);
            pnlUnityTreeTop.ShowHeader = true;
            pnlUnityTreeTop.Size = new Size(1102, 164);
            pnlUnityTreeTop.TabIndex = 1;
            // 
            // btnUnityOpenSelectedObj
            // 
            btnUnityOpenSelectedObj.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnUnityOpenSelectedObj.BackColor = Color.Transparent;
            btnUnityOpenSelectedObj.ChamferSize = 6;
            btnUnityOpenSelectedObj.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityOpenSelectedObj.Location = new Point(938, 119);
            btnUnityOpenSelectedObj.Name = "btnUnityOpenSelectedObj";
            btnUnityOpenSelectedObj.Size = new Size(152, 34);
            btnUnityOpenSelectedObj.TabIndex = 18;
            btnUnityOpenSelectedObj.Text = "Open Object";
            btnUnityOpenSelectedObj.Tone = BTButtonTone.Secondary;
            btnUnityOpenSelectedObj.Click += btnUnityOpenSelectedObj_Click;
            // 
            // cmbUnityObjResults
            // 
            cmbUnityObjResults.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            cmbUnityObjResults.BackColor = Color.FromArgb(13, 14, 19);
            cmbUnityObjResults.DrawMode = DrawMode.OwnerDrawFixed;
            cmbUnityObjResults.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbUnityObjResults.Font = new Font("Consolas", 8.5F);
            cmbUnityObjResults.ForeColor = Color.FromArgb(238, 240, 244);
            cmbUnityObjResults.ItemHeight = 26;
            cmbUnityObjResults.Location = new Point(458, 120);
            cmbUnityObjResults.Name = "cmbUnityObjResults";
            cmbUnityObjResults.Size = new Size(472, 32);
            cmbUnityObjResults.TabIndex = 17;
            // 
            // btnUnityObjSearch
            // 
            btnUnityObjSearch.BackColor = Color.Transparent;
            btnUnityObjSearch.ChamferSize = 6;
            btnUnityObjSearch.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityObjSearch.Icon = BTIcon.Search;
            btnUnityObjSearch.Location = new Point(340, 119);
            btnUnityObjSearch.Name = "btnUnityObjSearch";
            btnUnityObjSearch.Size = new Size(112, 34);
            btnUnityObjSearch.TabIndex = 16;
            btnUnityObjSearch.Text = "Search";
            btnUnityObjSearch.Tone = BTButtonTone.Secondary;
            btnUnityObjSearch.Click += btnUnityObjSearch_Click;
            // 
            // txtUnityObjSearch
            // 
            txtUnityObjSearch.BackColor = Color.Transparent;
            txtUnityObjSearch.Location = new Point(146, 120);
            txtUnityObjSearch.Name = "txtUnityObjSearch";
            txtUnityObjSearch.PlaceholderText = "Filter (e.g. Player, Health)";
            txtUnityObjSearch.ReadOnly = false;
            txtUnityObjSearch.Size = new Size(188, 32);
            txtUnityObjSearch.TabIndex = 15;
            txtUnityObjSearch.UseMonospace = false;
            txtUnityObjSearch.KeyDown += txtUnityObjSearch_KeyDown;
            // 
            // cmbUnitySearchScope
            // 
            cmbUnitySearchScope.BackColor = Color.FromArgb(13, 14, 19);
            cmbUnitySearchScope.DrawMode = DrawMode.OwnerDrawFixed;
            cmbUnitySearchScope.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbUnitySearchScope.Font = new Font("Segoe UI", 8.75F);
            cmbUnitySearchScope.ForeColor = Color.FromArgb(238, 240, 244);
            cmbUnitySearchScope.ItemHeight = 26;
            cmbUnitySearchScope.Items.AddRange(new object[] { "Live Objects", "Live Fields", "Singletons", "Scene GOM", "Classes (Static)" });
            cmbUnitySearchScope.Location = new Point(12, 120);
            cmbUnitySearchScope.Name = "cmbUnitySearchScope";
            cmbUnitySearchScope.Size = new Size(128, 32);
            cmbUnitySearchScope.TabIndex = 14;
            // 
            // lblUnityNodeInfo
            // 
            lblUnityNodeInfo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblUnityNodeInfo.Font = new Font("Segoe UI", 8F);
            lblUnityNodeInfo.ForeColor = Color.FromArgb(164, 169, 182);
            lblUnityNodeInfo.Location = new Point(956, 85);
            lblUnityNodeInfo.Name = "lblUnityNodeInfo";
            lblUnityNodeInfo.Size = new Size(134, 22);
            lblUnityNodeInfo.TabIndex = 13;
            lblUnityNodeInfo.Text = "Select a node";
            lblUnityNodeInfo.TextAlign = ContentAlignment.MiddleRight;
            // 
            // btnUnityDumpClass
            // 
            btnUnityDumpClass.BackColor = Color.Transparent;
            btnUnityDumpClass.ChamferSize = 6;
            btnUnityDumpClass.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityDumpClass.Icon = BTIcon.Download;
            btnUnityDumpClass.Location = new Point(812, 79);
            btnUnityDumpClass.Name = "btnUnityDumpClass";
            btnUnityDumpClass.Size = new Size(138, 34);
            btnUnityDumpClass.TabIndex = 12;
            btnUnityDumpClass.Text = "Dump .cs";
            btnUnityDumpClass.Tone = BTButtonTone.Secondary;
            btnUnityDumpClass.Click += btnUnityDumpClass_Click;
            // 
            // btnUnityAddChain
            // 
            btnUnityAddChain.BackColor = Color.Transparent;
            btnUnityAddChain.ChamferSize = 6;
            btnUnityAddChain.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityAddChain.Icon = BTIcon.Add;
            btnUnityAddChain.Location = new Point(638, 79);
            btnUnityAddChain.Name = "btnUnityAddChain";
            btnUnityAddChain.Size = new Size(168, 34);
            btnUnityAddChain.TabIndex = 11;
            btnUnityAddChain.Text = "Add Chain";
            btnUnityAddChain.Tone = BTButtonTone.Success;
            btnUnityAddChain.Click += btnUnityAddChain_Click;
            // 
            // btnUnityWriteVal
            // 
            btnUnityWriteVal.BackColor = Color.Transparent;
            btnUnityWriteVal.ChamferSize = 6;
            btnUnityWriteVal.Enabled = false;
            btnUnityWriteVal.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityWriteVal.Location = new Point(520, 79);
            btnUnityWriteVal.Name = "btnUnityWriteVal";
            btnUnityWriteVal.Size = new Size(112, 34);
            btnUnityWriteVal.TabIndex = 10;
            btnUnityWriteVal.Text = "Set / Flip";
            btnUnityWriteVal.Tone = BTButtonTone.Secondary;
            btnUnityWriteVal.Click += btnUnityWriteVal_Click;
            // 
            // txtUnityEditVal
            // 
            txtUnityEditVal.BackColor = Color.Transparent;
            txtUnityEditVal.Enabled = false;
            txtUnityEditVal.Location = new Point(390, 80);
            txtUnityEditVal.Name = "txtUnityEditVal";
            txtUnityEditVal.PlaceholderText = "0 / 1 / Value";
            txtUnityEditVal.ReadOnly = false;
            txtUnityEditVal.Size = new Size(124, 32);
            txtUnityEditVal.TabIndex = 9;
            txtUnityEditVal.UseMonospace = true;
            txtUnityEditVal.KeyDown += txtUnityEditVal_KeyDown;
            // 
            // btnUnityFindProp
            // 
            btnUnityFindProp.BackColor = Color.Transparent;
            btnUnityFindProp.ChamferSize = 6;
            btnUnityFindProp.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityFindProp.Icon = BTIcon.Search;
            btnUnityFindProp.Location = new Point(268, 79);
            btnUnityFindProp.Name = "btnUnityFindProp";
            btnUnityFindProp.Size = new Size(116, 34);
            btnUnityFindProp.TabIndex = 8;
            btnUnityFindProp.Text = "Find / Next";
            btnUnityFindProp.Tone = BTButtonTone.Secondary;
            btnUnityFindProp.Click += btnUnityFindProp_Click;
            // 
            // txtUnityPropFilter
            // 
            txtUnityPropFilter.BackColor = Color.Transparent;
            txtUnityPropFilter.Location = new Point(12, 80);
            txtUnityPropFilter.Name = "txtUnityPropFilter";
            txtUnityPropFilter.PlaceholderText = "Find field (e.g. godMode, health)";
            txtUnityPropFilter.ReadOnly = false;
            txtUnityPropFilter.Size = new Size(250, 32);
            txtUnityPropFilter.TabIndex = 7;
            txtUnityPropFilter.UseMonospace = false;
            txtUnityPropFilter.KeyDown += txtUnityPropFilter_KeyDown;
            // 
            // btnUnityOpenRaw
            // 
            btnUnityOpenRaw.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnUnityOpenRaw.BackColor = Color.Transparent;
            btnUnityOpenRaw.ChamferSize = 6;
            btnUnityOpenRaw.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityOpenRaw.Location = new Point(948, 39);
            btnUnityOpenRaw.Name = "btnUnityOpenRaw";
            btnUnityOpenRaw.Size = new Size(142, 34);
            btnUnityOpenRaw.TabIndex = 6;
            btnUnityOpenRaw.Text = "Raw Spy";
            btnUnityOpenRaw.Tone = BTButtonTone.Ghost;
            btnUnityOpenRaw.Click += btnUnityOpenRaw_Click;
            // 
            // tglUnityLiveRefresh
            // 
            tglUnityLiveRefresh.BackColor = Color.Transparent;
            tglUnityLiveRefresh.Checked = true;
            tglUnityLiveRefresh.Font = new Font("Segoe UI", 8.25F);
            tglUnityLiveRefresh.Label = "Live values";
            tglUnityLiveRefresh.Location = new Point(804, 45);
            tglUnityLiveRefresh.Name = "tglUnityLiveRefresh";
            tglUnityLiveRefresh.Size = new Size(136, 24);
            tglUnityLiveRefresh.TabIndex = 5;
            // 
            // btnUnityRefreshTree
            // 
            btnUnityRefreshTree.BackColor = Color.Transparent;
            btnUnityRefreshTree.ChamferSize = 6;
            btnUnityRefreshTree.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityRefreshTree.Icon = BTIcon.Refresh;
            btnUnityRefreshTree.Location = new Point(682, 39);
            btnUnityRefreshTree.Name = "btnUnityRefreshTree";
            btnUnityRefreshTree.Size = new Size(112, 34);
            btnUnityRefreshTree.TabIndex = 4;
            btnUnityRefreshTree.Text = "Refresh";
            btnUnityRefreshTree.Tone = BTButtonTone.Ghost;
            btnUnityRefreshTree.Click += btnUnityRefreshTree_Click;
            // 
            // btnUnityLoadScene
            // 
            btnUnityLoadScene.BackColor = Color.Transparent;
            btnUnityLoadScene.ChamferSize = 6;
            btnUnityLoadScene.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityLoadScene.Location = new Point(542, 39);
            btnUnityLoadScene.Name = "btnUnityLoadScene";
            btnUnityLoadScene.Size = new Size(134, 34);
            btnUnityLoadScene.TabIndex = 3;
            btnUnityLoadScene.Text = "Live Objects";
            btnUnityLoadScene.Tone = BTButtonTone.Secondary;
            btnUnityLoadScene.Click += btnUnityLoadScene_Click;
            // 
            // btnUnityLoadSingletons
            // 
            btnUnityLoadSingletons.BackColor = Color.Transparent;
            btnUnityLoadSingletons.ChamferSize = 6;
            btnUnityLoadSingletons.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityLoadSingletons.Location = new Point(390, 39);
            btnUnityLoadSingletons.Name = "btnUnityLoadSingletons";
            btnUnityLoadSingletons.Size = new Size(146, 34);
            btnUnityLoadSingletons.TabIndex = 2;
            btnUnityLoadSingletons.Text = "Singletons";
            btnUnityLoadSingletons.Tone = BTButtonTone.Secondary;
            btnUnityLoadSingletons.Click += btnUnityLoadSingletons_Click;
            // 
            // btnUnityInspectRoot
            // 
            btnUnityInspectRoot.BackColor = Color.Transparent;
            btnUnityInspectRoot.ChamferSize = 6;
            btnUnityInspectRoot.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityInspectRoot.Location = new Point(268, 39);
            btnUnityInspectRoot.Name = "btnUnityInspectRoot";
            btnUnityInspectRoot.Size = new Size(116, 34);
            btnUnityInspectRoot.TabIndex = 1;
            btnUnityInspectRoot.Text = "Open Tree";
            btnUnityInspectRoot.Tone = BTButtonTone.Primary;
            btnUnityInspectRoot.Click += btnUnityInspectRoot_Click;
            // 
            // txtUnityRootExpr
            // 
            txtUnityRootExpr.BackColor = Color.Transparent;
            txtUnityRootExpr.Location = new Point(12, 40);
            txtUnityRootExpr.Name = "txtUnityRootExpr";
            txtUnityRootExpr.PlaceholderText = "[UNITY:Singleton:...] or 0x...";
            txtUnityRootExpr.ReadOnly = false;
            txtUnityRootExpr.Size = new Size(250, 32);
            txtUnityRootExpr.TabIndex = 0;
            txtUnityRootExpr.UseMonospace = true;
            txtUnityRootExpr.KeyDown += txtUnityRootExpr_KeyDown;
            // 
            // pnlDissectRawContainer
            // 
            pnlDissectRawContainer.BackColor = Color.FromArgb(11, 12, 16);
            pnlDissectRawContainer.Controls.Add(pnlDissectGridHost);
            pnlDissectRawContainer.Controls.Add(pnlDissectTop);
            pnlDissectRawContainer.Dock = DockStyle.Fill;
            pnlDissectRawContainer.Location = new Point(0, 38);
            pnlDissectRawContainer.Name = "pnlDissectRawContainer";
            pnlDissectRawContainer.Size = new Size(1102, 582);
            pnlDissectRawContainer.TabIndex = 1;
            // 
            // pnlDissectGridHost
            // 
            pnlDissectGridHost.BackColor = Color.Transparent;
            pnlDissectGridHost.ChamferSize = 8;
            pnlDissectGridHost.Controls.Add(gridDissect);
            pnlDissectGridHost.Dock = DockStyle.Fill;
            pnlDissectGridHost.Font = new Font("Segoe UI", 9F);
            pnlDissectGridHost.ForeColor = Color.FromArgb(238, 240, 244);
            pnlDissectGridHost.HeaderMeta = "";
            pnlDissectGridHost.HeaderTitle = "Live Memory View";
            pnlDissectGridHost.Location = new Point(0, 158);
            pnlDissectGridHost.Name = "pnlDissectGridHost";
            pnlDissectGridHost.Padding = new Padding(12, 38, 12, 12);
            pnlDissectGridHost.ShowHeader = true;
            pnlDissectGridHost.Size = new Size(1102, 424);
            pnlDissectGridHost.TabIndex = 0;
            // 
            // gridDissect
            // 
            gridDissect.AllowUserToAddRows = false;
            gridDissect.AllowUserToDeleteRows = false;
            gridDissect.AllowUserToResizeRows = false;
            dataGridViewCellStyle13.BackColor = Color.FromArgb(16, 18, 24);
            dataGridViewCellStyle13.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle13.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle13.SelectionForeColor = Color.White;
            gridDissect.AlternatingRowsDefaultCellStyle = dataGridViewCellStyle13;
            gridDissect.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridDissect.BackgroundColor = Color.FromArgb(13, 14, 19);
            gridDissect.BorderStyle = BorderStyle.None;
            gridDissect.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            gridDissect.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dataGridViewCellStyle14.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle14.BackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle14.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            dataGridViewCellStyle14.ForeColor = Color.FromArgb(164, 169, 182);
            dataGridViewCellStyle14.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle14.SelectionBackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle14.SelectionForeColor = Color.FromArgb(164, 169, 182);
            gridDissect.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle14;
            gridDissect.ColumnHeadersHeight = 34;
            gridDissect.Columns.AddRange(new DataGridViewColumn[] { colDissectOffset, colDissectAddress, colDissectHex, colDissectInt32, colDissectFloat, colDissectDouble, colDissectPtrStr, colDissectCmpVal, colDissectDiff, colDissectHint });
            dataGridViewCellStyle15.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle15.BackColor = Color.FromArgb(13, 14, 19);
            dataGridViewCellStyle15.Font = new Font("Consolas", 8.75F);
            dataGridViewCellStyle15.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle15.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle15.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle15.SelectionForeColor = Color.White;
            dataGridViewCellStyle15.WrapMode = DataGridViewTriState.False;
            gridDissect.DefaultCellStyle = dataGridViewCellStyle15;
            gridDissect.Dock = DockStyle.Fill;
            gridDissect.EnableHeadersVisualStyles = false;
            gridDissect.GridColor = Color.FromArgb(34, 37, 46);
            gridDissect.Location = new Point(12, 38);
            gridDissect.MultiSelect = false;
            gridDissect.Name = "gridDissect";
            gridDissect.ReadOnly = true;
            gridDissect.RowHeadersVisible = false;
            gridDissect.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridDissect.Size = new Size(1078, 374);
            gridDissect.TabIndex = 0;
            gridDissect.CellDoubleClick += gridDissect_CellDoubleClick;
            // 
            // colDissectOffset
            // 
            colDissectOffset.FillWeight = 7F;
            colDissectOffset.HeaderText = "Offset";
            colDissectOffset.Name = "colDissectOffset";
            colDissectOffset.ReadOnly = true;
            // 
            // colDissectAddress
            // 
            colDissectAddress.FillWeight = 13F;
            colDissectAddress.HeaderText = "Address";
            colDissectAddress.Name = "colDissectAddress";
            colDissectAddress.ReadOnly = true;
            // 
            // colDissectHex
            // 
            colDissectHex.FillWeight = 11F;
            colDissectHex.HeaderText = "Hex Bytes";
            colDissectHex.Name = "colDissectHex";
            colDissectHex.ReadOnly = true;
            // 
            // colDissectInt32
            // 
            colDissectInt32.FillWeight = 10F;
            colDissectInt32.HeaderText = "Int32";
            colDissectInt32.Name = "colDissectInt32";
            colDissectInt32.ReadOnly = true;
            // 
            // colDissectFloat
            // 
            colDissectFloat.FillWeight = 9F;
            colDissectFloat.HeaderText = "Float";
            colDissectFloat.Name = "colDissectFloat";
            colDissectFloat.ReadOnly = true;
            // 
            // colDissectDouble
            // 
            colDissectDouble.FillWeight = 8F;
            colDissectDouble.HeaderText = "Double";
            colDissectDouble.Name = "colDissectDouble";
            colDissectDouble.ReadOnly = true;
            // 
            // colDissectPtrStr
            // 
            colDissectPtrStr.FillWeight = 16F;
            colDissectPtrStr.HeaderText = "Pointer / String";
            colDissectPtrStr.Name = "colDissectPtrStr";
            colDissectPtrStr.ReadOnly = true;
            // 
            // colDissectCmpVal
            // 
            colDissectCmpVal.FillWeight = 13F;
            colDissectCmpVal.HeaderText = "2nd Struct";
            colDissectCmpVal.Name = "colDissectCmpVal";
            colDissectCmpVal.ReadOnly = true;
            // 
            // colDissectDiff
            // 
            colDissectDiff.FillWeight = 5F;
            colDissectDiff.HeaderText = "Diff";
            colDissectDiff.Name = "colDissectDiff";
            colDissectDiff.ReadOnly = true;
            // 
            // colDissectHint
            // 
            colDissectHint.FillWeight = 8F;
            colDissectHint.HeaderText = "Hint";
            colDissectHint.Name = "colDissectHint";
            colDissectHint.ReadOnly = true;
            // 
            // pnlDissectTop
            // 
            pnlDissectTop.BackColor = Color.Transparent;
            pnlDissectTop.ChamferSize = 8;
            pnlDissectTop.Controls.Add(lblDissectHint);
            pnlDissectTop.Controls.Add(btnDissectAddDouble);
            pnlDissectTop.Controls.Add(btnDissectAddInt);
            pnlDissectTop.Controls.Add(btnDissectAddFloat);
            pnlDissectTop.Controls.Add(lblDissectCompareStats);
            pnlDissectTop.Controls.Add(tglDissectDiffOnly);
            pnlDissectTop.Controls.Add(btnDissectClearCompare);
            pnlDissectTop.Controls.Add(btnDissectCompare);
            pnlDissectTop.Controls.Add(txtDissectCompareAddr);
            pnlDissectTop.Controls.Add(lblDissectCompare);
            pnlDissectTop.Controls.Add(tglDissectLive);
            pnlDissectTop.Controls.Add(btnDissectFollowPtr);
            pnlDissectTop.Controls.Add(btnDissectShiftUp);
            pnlDissectTop.Controls.Add(btnDissectShiftDown);
            pnlDissectTop.Controls.Add(btnDissectBack);
            pnlDissectTop.Controls.Add(btnDissectGo);
            pnlDissectTop.Controls.Add(cmbDissectSize);
            pnlDissectTop.Controls.Add(txtDissectAddr);
            pnlDissectTop.Controls.Add(btnDissectCopyCs);
            pnlDissectTop.Controls.Add(btnDissectCopyCpp);
            pnlDissectTop.Dock = DockStyle.Top;
            pnlDissectTop.Font = new Font("Segoe UI", 9F);
            pnlDissectTop.ForeColor = Color.FromArgb(238, 240, 244);
            pnlDissectTop.HeaderMeta = "";
            pnlDissectTop.HeaderTitle = "Struct Dissector";
            pnlDissectTop.Location = new Point(0, 0);
            pnlDissectTop.Name = "pnlDissectTop";
            pnlDissectTop.Padding = new Padding(12, 38, 12, 12);
            pnlDissectTop.ShowHeader = true;
            pnlDissectTop.Size = new Size(1102, 158);
            pnlDissectTop.TabIndex = 1;
            // 
            // lblDissectHint
            // 
            lblDissectHint.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblDissectHint.Font = new Font("Segoe UI", 8.25F);
            lblDissectHint.ForeColor = Color.FromArgb(164, 169, 182);
            lblDissectHint.Location = new Point(798, 122);
            lblDissectHint.Name = "lblDissectHint";
            lblDissectHint.Size = new Size(292, 20);
            lblDissectHint.TabIndex = 17;
            lblDissectHint.Text = "Equal offsets highlight green, diffs highlight amber. Double-click a pointer row to drill down.";
            // 
            // btnDissectAddDouble
            // 
            btnDissectAddDouble.BackColor = Color.Transparent;
            btnDissectAddDouble.ChamferSize = 6;
            btnDissectAddDouble.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnDissectAddDouble.Icon = BTIcon.Add;
            btnDissectAddDouble.Location = new Point(368, 118);
            btnDissectAddDouble.Name = "btnDissectAddDouble";
            btnDissectAddDouble.Size = new Size(178, 28);
            btnDissectAddDouble.TabIndex = 16;
            btnDissectAddDouble.Text = "Add as Double";
            btnDissectAddDouble.Tone = BTButtonTone.Secondary;
            btnDissectAddDouble.Click += btnDissectAddDouble_Click;
            // 
            // btnDissectAddInt
            // 
            btnDissectAddInt.BackColor = Color.Transparent;
            btnDissectAddInt.ChamferSize = 6;
            btnDissectAddInt.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnDissectAddInt.Icon = BTIcon.Add;
            btnDissectAddInt.Location = new Point(192, 118);
            btnDissectAddInt.Name = "btnDissectAddInt";
            btnDissectAddInt.Size = new Size(168, 28);
            btnDissectAddInt.TabIndex = 15;
            btnDissectAddInt.Text = "Add as Int32";
            btnDissectAddInt.Tone = BTButtonTone.Secondary;
            btnDissectAddInt.Click += btnDissectAddInt_Click;
            // 
            // btnDissectAddFloat
            // 
            btnDissectAddFloat.BackColor = Color.Transparent;
            btnDissectAddFloat.ChamferSize = 6;
            btnDissectAddFloat.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnDissectAddFloat.Icon = BTIcon.Add;
            btnDissectAddFloat.Location = new Point(12, 118);
            btnDissectAddFloat.Name = "btnDissectAddFloat";
            btnDissectAddFloat.Size = new Size(172, 28);
            btnDissectAddFloat.TabIndex = 14;
            btnDissectAddFloat.Text = "Add as Float";
            btnDissectAddFloat.Tone = BTButtonTone.Success;
            btnDissectAddFloat.Click += btnDissectAddFloat_Click;
            // 
            // lblDissectCompareStats
            // 
            lblDissectCompareStats.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblDissectCompareStats.Font = new Font("Segoe UI", 8F);
            lblDissectCompareStats.ForeColor = Color.FromArgb(164, 169, 182);
            lblDissectCompareStats.Location = new Point(710, 85);
            lblDissectCompareStats.Name = "lblDissectCompareStats";
            lblDissectCompareStats.Size = new Size(378, 20);
            lblDissectCompareStats.TabIndex = 13;
            lblDissectCompareStats.Text = "Compare off";
            lblDissectCompareStats.TextAlign = ContentAlignment.MiddleRight;
            // 
            // tglDissectDiffOnly
            // 
            tglDissectDiffOnly.BackColor = Color.Transparent;
            tglDissectDiffOnly.Checked = false;
            tglDissectDiffOnly.Font = new Font("Segoe UI", 8.25F);
            tglDissectDiffOnly.Label = "Diffs only";
            tglDissectDiffOnly.Location = new Point(570, 84);
            tglDissectDiffOnly.Name = "tglDissectDiffOnly";
            tglDissectDiffOnly.Size = new Size(130, 24);
            tglDissectDiffOnly.TabIndex = 12;
            tglDissectDiffOnly.CheckedChanged += tglDissectDiffOnly_CheckedChanged;
            // 
            // btnDissectClearCompare
            // 
            btnDissectClearCompare.BackColor = Color.Transparent;
            btnDissectClearCompare.ChamferSize = 6;
            btnDissectClearCompare.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnDissectClearCompare.Location = new Point(458, 79);
            btnDissectClearCompare.Name = "btnDissectClearCompare";
            btnDissectClearCompare.Size = new Size(102, 32);
            btnDissectClearCompare.TabIndex = 11;
            btnDissectClearCompare.Text = "Clear";
            btnDissectClearCompare.Tone = BTButtonTone.Ghost;
            btnDissectClearCompare.Click += btnDissectClearCompare_Click;
            // 
            // btnDissectCompare
            // 
            btnDissectCompare.BackColor = Color.Transparent;
            btnDissectCompare.ChamferSize = 6;
            btnDissectCompare.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnDissectCompare.Location = new Point(338, 79);
            btnDissectCompare.Name = "btnDissectCompare";
            btnDissectCompare.Size = new Size(112, 32);
            btnDissectCompare.TabIndex = 10;
            btnDissectCompare.Text = "Compare";
            btnDissectCompare.Tone = BTButtonTone.Secondary;
            btnDissectCompare.Click += btnDissectCompare_Click;
            // 
            // txtDissectCompareAddr
            // 
            txtDissectCompareAddr.BackColor = Color.Transparent;
            txtDissectCompareAddr.Location = new Point(122, 79);
            txtDissectCompareAddr.Name = "txtDissectCompareAddr";
            txtDissectCompareAddr.PlaceholderText = "2nd Struct Hex (e.g. Enemy)";
            txtDissectCompareAddr.ReadOnly = false;
            txtDissectCompareAddr.Size = new Size(208, 32);
            txtDissectCompareAddr.TabIndex = 9;
            txtDissectCompareAddr.UseMonospace = true;
            txtDissectCompareAddr.KeyDown += txtDissectCompareAddr_KeyDown;
            // 
            // lblDissectCompare
            // 
            lblDissectCompare.Font = new Font("Segoe UI", 8F);
            lblDissectCompare.ForeColor = Color.FromArgb(108, 113, 128);
            lblDissectCompare.Location = new Point(12, 86);
            lblDissectCompare.Name = "lblDissectCompare";
            lblDissectCompare.Size = new Size(106, 18);
            lblDissectCompare.TabIndex = 8;
            lblDissectCompare.Text = "Compare 2nd";
            // 
            // tglDissectLive
            // 
            tglDissectLive.BackColor = Color.Transparent;
            tglDissectLive.Checked = true;
            tglDissectLive.Font = new Font("Segoe UI", 8.5F);
            tglDissectLive.Label = "Live watch";
            tglDissectLive.Location = new Point(878, 45);
            tglDissectLive.Name = "tglDissectLive";
            tglDissectLive.Size = new Size(140, 24);
            tglDissectLive.TabIndex = 7;
            // 
            // btnDissectFollowPtr
            // 
            btnDissectFollowPtr.BackColor = Color.Transparent;
            btnDissectFollowPtr.ChamferSize = 6;
            btnDissectFollowPtr.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDissectFollowPtr.Location = new Point(712, 39);
            btnDissectFollowPtr.Name = "btnDissectFollowPtr";
            btnDissectFollowPtr.Size = new Size(154, 34);
            btnDissectFollowPtr.TabIndex = 6;
            btnDissectFollowPtr.Text = "Follow Pointer";
            btnDissectFollowPtr.Tone = BTButtonTone.Secondary;
            btnDissectFollowPtr.Click += btnDissectFollowPtr_Click;
            // 
            // btnDissectShiftUp
            // 
            btnDissectShiftUp.BackColor = Color.Transparent;
            btnDissectShiftUp.ChamferSize = 6;
            btnDissectShiftUp.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDissectShiftUp.Location = new Point(628, 39);
            btnDissectShiftUp.Name = "btnDissectShiftUp";
            btnDissectShiftUp.Size = new Size(76, 34);
            btnDissectShiftUp.TabIndex = 5;
            btnDissectShiftUp.Text = "+0x40";
            btnDissectShiftUp.Tone = BTButtonTone.Ghost;
            btnDissectShiftUp.Click += btnDissectShiftUp_Click;
            // 
            // btnDissectShiftDown
            // 
            btnDissectShiftDown.BackColor = Color.Transparent;
            btnDissectShiftDown.ChamferSize = 6;
            btnDissectShiftDown.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDissectShiftDown.Location = new Point(544, 39);
            btnDissectShiftDown.Name = "btnDissectShiftDown";
            btnDissectShiftDown.Size = new Size(76, 34);
            btnDissectShiftDown.TabIndex = 4;
            btnDissectShiftDown.Text = "-0x40";
            btnDissectShiftDown.Tone = BTButtonTone.Ghost;
            btnDissectShiftDown.Click += btnDissectShiftDown_Click;
            // 
            // btnDissectBack
            // 
            btnDissectBack.BackColor = Color.Transparent;
            btnDissectBack.ChamferSize = 6;
            btnDissectBack.Enabled = false;
            btnDissectBack.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDissectBack.Icon = BTIcon.Back;
            btnDissectBack.Location = new Point(450, 39);
            btnDissectBack.Name = "btnDissectBack";
            btnDissectBack.Size = new Size(86, 34);
            btnDissectBack.TabIndex = 3;
            btnDissectBack.Text = "Back";
            btnDissectBack.Tone = BTButtonTone.Secondary;
            btnDissectBack.Click += btnDissectBack_Click;
            // 
            // btnDissectGo
            // 
            btnDissectGo.BackColor = Color.Transparent;
            btnDissectGo.ChamferSize = 6;
            btnDissectGo.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDissectGo.Location = new Point(338, 39);
            btnDissectGo.Name = "btnDissectGo";
            btnDissectGo.Size = new Size(104, 34);
            btnDissectGo.TabIndex = 2;
            btnDissectGo.Text = "Inspect";
            btnDissectGo.Tone = BTButtonTone.Primary;
            btnDissectGo.Click += btnDissectGo_Click;
            // 
            // cmbDissectSize
            // 
            cmbDissectSize.BackColor = Color.FromArgb(13, 14, 19);
            cmbDissectSize.DrawMode = DrawMode.OwnerDrawFixed;
            cmbDissectSize.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDissectSize.Font = new Font("Segoe UI", 9F);
            cmbDissectSize.ForeColor = Color.FromArgb(238, 240, 244);
            cmbDissectSize.ItemHeight = 26;
            cmbDissectSize.Items.AddRange(new object[] { "0x200 (512 B)", "0x400 (1 KB)", "0x800 (2 KB)", "0x1000 (4 KB)" });
            cmbDissectSize.Location = new Point(206, 40);
            cmbDissectSize.Name = "cmbDissectSize";
            cmbDissectSize.Size = new Size(124, 32);
            cmbDissectSize.TabIndex = 1;
            // 
            // txtDissectAddr
            // 
            txtDissectAddr.BackColor = Color.Transparent;
            txtDissectAddr.Location = new Point(12, 40);
            txtDissectAddr.Name = "txtDissectAddr";
            txtDissectAddr.PlaceholderText = "Hex or [GEngine] / [UE:Pawn]";
            txtDissectAddr.ReadOnly = false;
            txtDissectAddr.Size = new Size(186, 32);
            txtDissectAddr.TabIndex = 0;
            txtDissectAddr.UseMonospace = true;
            txtDissectAddr.KeyDown += txtDissectAddr_KeyDown;
            // 
            // btnDissectCopyCs
            // 
            btnDissectCopyCs.BackColor = Color.Transparent;
            btnDissectCopyCs.ChamferSize = 6;
            btnDissectCopyCs.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnDissectCopyCs.Icon = BTIcon.Copy;
            btnDissectCopyCs.Location = new Point(680, 118);
            btnDissectCopyCs.Name = "btnDissectCopyCs";
            btnDissectCopyCs.Size = new Size(110, 28);
            btnDissectCopyCs.TabIndex = 19;
            btnDissectCopyCs.Text = "Copy C#";
            btnDissectCopyCs.Tone = BTButtonTone.Secondary;
            btnDissectCopyCs.Click += btnDissectCopyCs_Click;
            // 
            // btnDissectCopyCpp
            // 
            btnDissectCopyCpp.BackColor = Color.Transparent;
            btnDissectCopyCpp.ChamferSize = 6;
            btnDissectCopyCpp.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            btnDissectCopyCpp.Icon = BTIcon.Copy;
            btnDissectCopyCpp.Location = new Point(554, 118);
            btnDissectCopyCpp.Name = "btnDissectCopyCpp";
            btnDissectCopyCpp.Size = new Size(118, 28);
            btnDissectCopyCpp.TabIndex = 18;
            btnDissectCopyCpp.Text = "Copy C++";
            btnDissectCopyCpp.Tone = BTButtonTone.Secondary;
            btnDissectCopyCpp.Click += btnDissectCopyCpp_Click;
            // 
            // pnlDissectModeBar
            // 
            pnlDissectModeBar.BackColor = Color.FromArgb(11, 12, 16);
            pnlDissectModeBar.Controls.Add(lblUeReflectStatus);
            pnlDissectModeBar.Controls.Add(btnUnityInitReflect);
            pnlDissectModeBar.Controls.Add(btnUeInitReflect);
            pnlDissectModeBar.Controls.Add(btnModeUnityTree);
            pnlDissectModeBar.Controls.Add(btnModeUeTree);
            pnlDissectModeBar.Controls.Add(btnModeRawStruct);
            pnlDissectModeBar.Dock = DockStyle.Top;
            pnlDissectModeBar.Location = new Point(0, 0);
            pnlDissectModeBar.Name = "pnlDissectModeBar";
            pnlDissectModeBar.Size = new Size(1102, 38);
            pnlDissectModeBar.TabIndex = 2;
            // 
            // lblUeReflectStatus
            // 
            lblUeReflectStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblUeReflectStatus.Font = new Font("Segoe UI", 8F);
            lblUeReflectStatus.ForeColor = Color.FromArgb(108, 113, 128);
            lblUeReflectStatus.Location = new Point(762, 8);
            lblUeReflectStatus.Name = "lblUeReflectStatus";
            lblUeReflectStatus.Size = new Size(336, 20);
            lblUeReflectStatus.TabIndex = 3;
            lblUeReflectStatus.Text = "UE reflection: standby";
            lblUeReflectStatus.TextAlign = ContentAlignment.MiddleRight;
            // 
            // btnUnityInitReflect
            // 
            btnUnityInitReflect.BackColor = Color.Transparent;
            btnUnityInitReflect.ChamferSize = 6;
            btnUnityInitReflect.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUnityInitReflect.Location = new Point(608, 2);
            btnUnityInitReflect.Name = "btnUnityInitReflect";
            btnUnityInitReflect.Size = new Size(148, 32);
            btnUnityInitReflect.TabIndex = 4;
            btnUnityInitReflect.Text = "Probe Unity";
            btnUnityInitReflect.Tone = BTButtonTone.Secondary;
            btnUnityInitReflect.Click += btnUnityInitReflect_Click;
            // 
            // btnUeInitReflect
            // 
            btnUeInitReflect.BackColor = Color.Transparent;
            btnUeInitReflect.ChamferSize = 6;
            btnUeInitReflect.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnUeInitReflect.Location = new Point(468, 2);
            btnUeInitReflect.Name = "btnUeInitReflect";
            btnUeInitReflect.Size = new Size(134, 32);
            btnUeInitReflect.TabIndex = 2;
            btnUeInitReflect.Text = "Probe UE";
            btnUeInitReflect.Tone = BTButtonTone.Secondary;
            btnUeInitReflect.Click += btnUeInitReflect_Click;
            // 
            // btnModeUnityTree
            // 
            btnModeUnityTree.BackColor = Color.Transparent;
            btnModeUnityTree.ChamferSize = 6;
            btnModeUnityTree.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnModeUnityTree.Icon = BTIcon.Tree;
            btnModeUnityTree.LinkedPanel = pnlDissectUnityContainer;
            btnModeUnityTree.Location = new Point(300, 2);
            btnModeUnityTree.Name = "btnModeUnityTree";
            btnModeUnityTree.Size = new Size(162, 32);
            btnModeUnityTree.TabIndex = 2;
            btnModeUnityTree.Text = "Unity Object Tree";
            btnModeUnityTree.Tone = BTButtonTone.Secondary;
            btnModeUnityTree.Click += btnModeUnityTree_Click;
            // 
            // btnModeUeTree
            // 
            btnModeUeTree.BackColor = Color.Transparent;
            btnModeUeTree.ChamferSize = 6;
            btnModeUeTree.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnModeUeTree.Icon = BTIcon.Tree;
            btnModeUeTree.LinkedPanel = pnlDissectUeContainer;
            btnModeUeTree.Location = new Point(148, 2);
            btnModeUeTree.Name = "btnModeUeTree";
            btnModeUeTree.Selected = true;
            btnModeUeTree.Size = new Size(146, 32);
            btnModeUeTree.TabIndex = 1;
            btnModeUeTree.Text = "UE Object Tree";
            btnModeUeTree.Tone = BTButtonTone.Primary;
            btnModeUeTree.Click += btnModeUeTree_Click;
            // 
            // btnModeRawStruct
            // 
            btnModeRawStruct.BackColor = Color.Transparent;
            btnModeRawStruct.ChamferSize = 6;
            btnModeRawStruct.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnModeRawStruct.Icon = BTIcon.View;
            btnModeRawStruct.LinkedPanel = pnlDissectRawContainer;
            btnModeRawStruct.Location = new Point(0, 2);
            btnModeRawStruct.Name = "btnModeRawStruct";
            btnModeRawStruct.Size = new Size(142, 32);
            btnModeRawStruct.TabIndex = 0;
            btnModeRawStruct.Text = "Raw Struct Spy";
            btnModeRawStruct.Tone = BTButtonTone.Secondary;
            btnModeRawStruct.Click += btnModeRawStruct_Click;
            // 
            // pnlPageSettings
            // 
            pnlPageSettings.BackColor = Color.FromArgb(11, 12, 16);
            pnlPageSettings.Controls.Add(pnlProfilesPanel);
            pnlPageSettings.Controls.Add(pnlSettingsTabHost);
            pnlPageSettings.Controls.Add(pnlSettingsTabBar);
            pnlPageSettings.Dock = DockStyle.Fill;
            pnlPageSettings.Location = new Point(0, 8);
            pnlPageSettings.Name = "pnlPageSettings";
            pnlPageSettings.Size = new Size(1102, 620);
            pnlPageSettings.TabIndex = 6;
            pnlPageSettings.Visible = false;
            // 
            // pnlProfilesPanel
            // 
            pnlProfilesPanel.BackColor = Color.Transparent;
            pnlProfilesPanel.ChamferSize = 8;
            pnlProfilesPanel.Controls.Add(gridProfiles);
            pnlProfilesPanel.Controls.Add(pnlProfileBar);
            pnlProfilesPanel.Dock = DockStyle.Fill;
            pnlProfilesPanel.Font = new Font("Segoe UI", 9F);
            pnlProfilesPanel.ForeColor = Color.FromArgb(238, 240, 244);
            pnlProfilesPanel.HeaderMeta = "";
            pnlProfilesPanel.HeaderTitle = "Saved Profiles & Tables";
            pnlProfilesPanel.Location = new Point(0, 230);
            pnlProfilesPanel.Name = "pnlProfilesPanel";
            pnlProfilesPanel.Padding = new Padding(12, 38, 12, 12);
            pnlProfilesPanel.ShowHeader = true;
            pnlProfilesPanel.Size = new Size(1102, 390);
            pnlProfilesPanel.TabIndex = 0;
            // 
            // gridProfiles
            // 
            gridProfiles.AllowUserToAddRows = false;
            gridProfiles.AllowUserToDeleteRows = false;
            gridProfiles.AllowUserToResizeRows = false;
            dataGridViewCellStyle1.BackColor = Color.FromArgb(16, 18, 24);
            dataGridViewCellStyle1.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle1.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle1.SelectionForeColor = Color.White;
            gridProfiles.AlternatingRowsDefaultCellStyle = dataGridViewCellStyle1;
            gridProfiles.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridProfiles.BackgroundColor = Color.FromArgb(13, 14, 19);
            gridProfiles.BorderStyle = BorderStyle.None;
            gridProfiles.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            gridProfiles.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dataGridViewCellStyle2.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle2.BackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle2.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            dataGridViewCellStyle2.ForeColor = Color.FromArgb(164, 169, 182);
            dataGridViewCellStyle2.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle2.SelectionBackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle2.SelectionForeColor = Color.FromArgb(164, 169, 182);
            gridProfiles.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle2;
            gridProfiles.ColumnHeadersHeight = 34;
            gridProfiles.Columns.AddRange(new DataGridViewColumn[] { colProfGame, colProfExe, colProfEngine, colProfCount, colProfAuthor, colProfUpdated });
            dataGridViewCellStyle3.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle3.BackColor = Color.FromArgb(13, 14, 19);
            dataGridViewCellStyle3.Font = new Font("Consolas", 8.75F);
            dataGridViewCellStyle3.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle3.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle3.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle3.SelectionForeColor = Color.White;
            dataGridViewCellStyle3.WrapMode = DataGridViewTriState.False;
            gridProfiles.DefaultCellStyle = dataGridViewCellStyle3;
            gridProfiles.Dock = DockStyle.Fill;
            gridProfiles.EnableHeadersVisualStyles = false;
            gridProfiles.GridColor = Color.FromArgb(34, 37, 46);
            gridProfiles.Location = new Point(12, 80);
            gridProfiles.MultiSelect = false;
            gridProfiles.Name = "gridProfiles";
            gridProfiles.ReadOnly = true;
            gridProfiles.RowHeadersVisible = false;
            gridProfiles.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridProfiles.Size = new Size(1078, 298);
            gridProfiles.TabIndex = 0;
            gridProfiles.CellDoubleClick += gridProfiles_CellDoubleClick;
            // 
            // colProfGame
            // 
            colProfGame.FillWeight = 25F;
            colProfGame.HeaderText = "Game / Table";
            colProfGame.Name = "colProfGame";
            colProfGame.ReadOnly = true;
            // 
            // colProfExe
            // 
            colProfExe.FillWeight = 21F;
            colProfExe.HeaderText = "Executable";
            colProfExe.Name = "colProfExe";
            colProfExe.ReadOnly = true;
            // 
            // colProfEngine
            // 
            colProfEngine.FillWeight = 15F;
            colProfEngine.HeaderText = "Engine";
            colProfEngine.Name = "colProfEngine";
            colProfEngine.ReadOnly = true;
            // 
            // colProfCount
            // 
            colProfCount.FillWeight = 12F;
            colProfCount.HeaderText = "Stats (Port)";
            colProfCount.Name = "colProfCount";
            colProfCount.ReadOnly = true;
            // 
            // colProfAuthor
            // 
            colProfAuthor.FillWeight = 12F;
            colProfAuthor.HeaderText = "Author";
            colProfAuthor.Name = "colProfAuthor";
            colProfAuthor.ReadOnly = true;
            // 
            // colProfUpdated
            // 
            colProfUpdated.FillWeight = 15F;
            colProfUpdated.HeaderText = "Last Played";
            colProfUpdated.Name = "colProfUpdated";
            colProfUpdated.ReadOnly = true;
            // 
            // pnlProfileBar
            // 
            pnlProfileBar.BackColor = Color.Transparent;
            pnlProfileBar.Controls.Add(btnDeleteProfile);
            pnlProfileBar.Controls.Add(btnExportProfile);
            pnlProfileBar.Controls.Add(btnImportProfile);
            pnlProfileBar.Controls.Add(btnRefreshProfiles);
            pnlProfileBar.Dock = DockStyle.Top;
            pnlProfileBar.Location = new Point(12, 38);
            pnlProfileBar.Name = "pnlProfileBar";
            pnlProfileBar.Size = new Size(1078, 42);
            pnlProfileBar.TabIndex = 1;
            // 
            // btnDeleteProfile
            // 
            btnDeleteProfile.BackColor = Color.Transparent;
            btnDeleteProfile.ChamferSize = 6;
            btnDeleteProfile.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDeleteProfile.Icon = BTIcon.Delete;
            btnDeleteProfile.Location = new Point(472, 4);
            btnDeleteProfile.Name = "btnDeleteProfile";
            btnDeleteProfile.Size = new Size(145, 32);
            btnDeleteProfile.TabIndex = 3;
            btnDeleteProfile.Text = "Delete";
            btnDeleteProfile.Tone = BTButtonTone.Danger;
            btnDeleteProfile.Click += btnDeleteProfile_Click;
            // 
            // btnExportProfile
            // 
            btnExportProfile.BackColor = Color.Transparent;
            btnExportProfile.ChamferSize = 6;
            btnExportProfile.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnExportProfile.Icon = BTIcon.Share;
            btnExportProfile.Location = new Point(302, 4);
            btnExportProfile.Name = "btnExportProfile";
            btnExportProfile.Size = new Size(162, 32);
            btnExportProfile.TabIndex = 2;
            btnExportProfile.Text = "Export .btt / .ct";
            btnExportProfile.Tone = BTButtonTone.Secondary;
            btnExportProfile.Click += btnExportProfile_Click;
            // 
            // btnImportProfile
            // 
            btnImportProfile.BackColor = Color.Transparent;
            btnImportProfile.ChamferSize = 6;
            btnImportProfile.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnImportProfile.Icon = BTIcon.Import;
            btnImportProfile.Location = new Point(128, 4);
            btnImportProfile.Name = "btnImportProfile";
            btnImportProfile.Size = new Size(166, 32);
            btnImportProfile.TabIndex = 1;
            btnImportProfile.Text = "Import .btt / .ct";
            btnImportProfile.Tone = BTButtonTone.Secondary;
            btnImportProfile.Click += btnImportProfile_Click;
            // 
            // btnRefreshProfiles
            // 
            btnRefreshProfiles.BackColor = Color.Transparent;
            btnRefreshProfiles.ChamferSize = 6;
            btnRefreshProfiles.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnRefreshProfiles.Icon = BTIcon.Refresh;
            btnRefreshProfiles.Location = new Point(0, 4);
            btnRefreshProfiles.Name = "btnRefreshProfiles";
            btnRefreshProfiles.Size = new Size(120, 32);
            btnRefreshProfiles.TabIndex = 0;
            btnRefreshProfiles.Text = "Refresh";
            btnRefreshProfiles.Tone = BTButtonTone.Secondary;
            btnRefreshProfiles.Click += btnRefreshProfiles_Click;
            // 
            // pnlSettingsTabHost
            // 
            pnlSettingsTabHost.BackColor = Color.FromArgb(11, 12, 16);
            pnlSettingsTabHost.Controls.Add(pnlSettingsGeneral);
            pnlSettingsTabHost.Controls.Add(pnlSettingsPerf);
            pnlSettingsTabHost.Controls.Add(pnlSettingsVeh);
            pnlSettingsTabHost.Controls.Add(pnlSettingsHotkeys);
            pnlSettingsTabHost.Dock = DockStyle.Top;
            pnlSettingsTabHost.Location = new Point(0, 38);
            pnlSettingsTabHost.Name = "pnlSettingsTabHost";
            pnlSettingsTabHost.Size = new Size(1102, 192);
            pnlSettingsTabHost.TabIndex = 1;
            // 
            // pnlSettingsGeneral
            // 
            pnlSettingsGeneral.BackColor = Color.Transparent;
            pnlSettingsGeneral.ChamferSize = 8;
            pnlSettingsGeneral.Controls.Add(txtDefaultAuthor);
            pnlSettingsGeneral.Controls.Add(lblDefaultAuthor);
            pnlSettingsGeneral.Controls.Add(tglAutoUnrealAnchor);
            pnlSettingsGeneral.Controls.Add(tglAutoLoadProfiles);
            pnlSettingsGeneral.Controls.Add(tglAutoClimb);
            pnlSettingsGeneral.Controls.Add(tglAutoVerify);
            pnlSettingsGeneral.Controls.Add(tglSafeFreeze);
            pnlSettingsGeneral.Controls.Add(tglAutoUnityAnchor);
            pnlSettingsGeneral.Dock = DockStyle.Fill;
            pnlSettingsGeneral.Font = new Font("Segoe UI", 9F);
            pnlSettingsGeneral.ForeColor = Color.FromArgb(238, 240, 244);
            pnlSettingsGeneral.HeaderMeta = "";
            pnlSettingsGeneral.HeaderTitle = "General & Automation";
            pnlSettingsGeneral.Location = new Point(0, 0);
            pnlSettingsGeneral.Name = "pnlSettingsGeneral";
            pnlSettingsGeneral.Padding = new Padding(12, 38, 12, 12);
            pnlSettingsGeneral.ShowHeader = true;
            pnlSettingsGeneral.Size = new Size(1102, 192);
            pnlSettingsGeneral.TabIndex = 0;
            // 
            // txtDefaultAuthor
            // 
            txtDefaultAuthor.BackColor = Color.Transparent;
            txtDefaultAuthor.Location = new Point(680, 114);
            txtDefaultAuthor.Name = "txtDefaultAuthor";
            txtDefaultAuthor.PlaceholderText = "Your handle (for .btt exports)";
            txtDefaultAuthor.ReadOnly = false;
            txtDefaultAuthor.Size = new Size(290, 32);
            txtDefaultAuthor.TabIndex = 6;
            txtDefaultAuthor.UseMonospace = false;
            // 
            // lblDefaultAuthor
            // 
            lblDefaultAuthor.Font = new Font("Segoe UI", 8F);
            lblDefaultAuthor.ForeColor = Color.FromArgb(108, 113, 128);
            lblDefaultAuthor.Location = new Point(526, 122);
            lblDefaultAuthor.Name = "lblDefaultAuthor";
            lblDefaultAuthor.Size = new Size(148, 20);
            lblDefaultAuthor.TabIndex = 5;
            lblDefaultAuthor.Text = "Table author";
            // 
            // tglAutoUnrealAnchor
            // 
            tglAutoUnrealAnchor.BackColor = Color.Transparent;
            tglAutoUnrealAnchor.Checked = true;
            tglAutoUnrealAnchor.Font = new Font("Segoe UI", 8.5F);
            tglAutoUnrealAnchor.Label = "Auto-Anchor Unreal Engine (GWorld / LocalPlayer) on attach";
            tglAutoUnrealAnchor.Location = new Point(526, 82);
            tglAutoUnrealAnchor.Name = "tglAutoUnrealAnchor";
            tglAutoUnrealAnchor.Size = new Size(460, 24);
            tglAutoUnrealAnchor.TabIndex = 4;
            // 
            // tglAutoLoadProfiles
            // 
            tglAutoLoadProfiles.BackColor = Color.Transparent;
            tglAutoLoadProfiles.Checked = true;
            tglAutoLoadProfiles.Font = new Font("Segoe UI", 8.5F);
            tglAutoLoadProfiles.Label = "Auto-Load and heal saved game profiles when attaching";
            tglAutoLoadProfiles.Location = new Point(526, 46);
            tglAutoLoadProfiles.Name = "tglAutoLoadProfiles";
            tglAutoLoadProfiles.Size = new Size(460, 24);
            tglAutoLoadProfiles.TabIndex = 3;
            // 
            // tglAutoClimb
            // 
            tglAutoClimb.BackColor = Color.Transparent;
            tglAutoClimb.Checked = false;
            tglAutoClimb.Font = new Font("Segoe UI", 8.5F);
            tglAutoClimb.Label = "Auto-Climb static pointers in background when adding a stat";
            tglAutoClimb.Location = new Point(14, 118);
            tglAutoClimb.Name = "tglAutoClimb";
            tglAutoClimb.Size = new Size(490, 24);
            tglAutoClimb.TabIndex = 2;
            // 
            // tglAutoVerify
            // 
            tglAutoVerify.BackColor = Color.Transparent;
            tglAutoVerify.Checked = true;
            tglAutoVerify.Font = new Font("Segoe UI", 8.5F);
            tglAutoVerify.Label = "Auto-Verify candidates when 15 or fewer matches remain";
            tglAutoVerify.Location = new Point(14, 82);
            tglAutoVerify.Name = "tglAutoVerify";
            tglAutoVerify.Size = new Size(490, 24);
            tglAutoVerify.TabIndex = 1;
            // 
            // tglSafeFreeze
            // 
            tglSafeFreeze.BackColor = Color.Transparent;
            tglSafeFreeze.Checked = true;
            tglSafeFreeze.Font = new Font("Segoe UI", 8.5F);
            tglSafeFreeze.Label = "Safe Freeze Watchdog (pause writes if value goes out of bounds)";
            tglSafeFreeze.Location = new Point(14, 46);
            tglSafeFreeze.Name = "tglSafeFreeze";
            tglSafeFreeze.Size = new Size(490, 24);
            tglSafeFreeze.TabIndex = 0;
            // 
            // tglAutoUnityAnchor
            // 
            tglAutoUnityAnchor.BackColor = Color.Transparent;
            tglAutoUnityAnchor.Checked = true;
            tglAutoUnityAnchor.Font = new Font("Segoe UI", 8.5F);
            tglAutoUnityAnchor.Label = "Auto-Anchor Unity Engine (Mono / IL2CPP Singletons) on attach";
            tglAutoUnityAnchor.Location = new Point(14, 152);
            tglAutoUnityAnchor.Name = "tglAutoUnityAnchor";
            tglAutoUnityAnchor.Size = new Size(490, 24);
            tglAutoUnityAnchor.TabIndex = 7;
            // 
            // pnlSettingsPerf
            // 
            pnlSettingsPerf.BackColor = Color.Transparent;
            pnlSettingsPerf.ChamferSize = 8;
            pnlSettingsPerf.Controls.Add(numScanChunkMb);
            pnlSettingsPerf.Controls.Add(lblChunkMb);
            pnlSettingsPerf.Controls.Add(numFreezeMs);
            pnlSettingsPerf.Controls.Add(lblFreezeMs);
            pnlSettingsPerf.Controls.Add(tglScanMappedMemory);
            pnlSettingsPerf.Controls.Add(tglSkipUnpagedMemory);
            pnlSettingsPerf.Dock = DockStyle.Fill;
            pnlSettingsPerf.Font = new Font("Segoe UI", 9F);
            pnlSettingsPerf.ForeColor = Color.FromArgb(238, 240, 244);
            pnlSettingsPerf.HeaderMeta = "";
            pnlSettingsPerf.HeaderTitle = "Scanning & Performance";
            pnlSettingsPerf.Location = new Point(0, 0);
            pnlSettingsPerf.Name = "pnlSettingsPerf";
            pnlSettingsPerf.Padding = new Padding(12, 38, 12, 12);
            pnlSettingsPerf.ShowHeader = true;
            pnlSettingsPerf.Size = new Size(1102, 192);
            pnlSettingsPerf.TabIndex = 1;
            pnlSettingsPerf.Visible = false;
            // 
            // numScanChunkMb
            // 
            numScanChunkMb.BackColor = Color.Transparent;
            numScanChunkMb.Font = new Font("Consolas", 9.25F, FontStyle.Bold);
            numScanChunkMb.Location = new Point(726, 96);
            numScanChunkMb.Maximum = 16;
            numScanChunkMb.Minimum = 2;
            numScanChunkMb.Name = "numScanChunkMb";
            numScanChunkMb.Size = new Size(140, 30);
            numScanChunkMb.Step = 2;
            numScanChunkMb.Suffix = " MB";
            numScanChunkMb.TabIndex = 5;
            numScanChunkMb.Value = 4;
            // 
            // lblChunkMb
            // 
            lblChunkMb.Font = new Font("Segoe UI", 8F);
            lblChunkMb.ForeColor = Color.FromArgb(108, 113, 128);
            lblChunkMb.Location = new Point(550, 104);
            lblChunkMb.Name = "lblChunkMb";
            lblChunkMb.Size = new Size(170, 20);
            lblChunkMb.TabIndex = 4;
            lblChunkMb.Text = "Scan read buffer";
            // 
            // numFreezeMs
            // 
            numFreezeMs.BackColor = Color.Transparent;
            numFreezeMs.Font = new Font("Consolas", 9.25F, FontStyle.Bold);
            numFreezeMs.Location = new Point(726, 50);
            numFreezeMs.Maximum = 1000;
            numFreezeMs.Minimum = 15;
            numFreezeMs.Name = "numFreezeMs";
            numFreezeMs.Size = new Size(140, 30);
            numFreezeMs.Step = 10;
            numFreezeMs.Suffix = " ms";
            numFreezeMs.TabIndex = 3;
            numFreezeMs.Value = 50;
            // 
            // lblFreezeMs
            // 
            lblFreezeMs.Font = new Font("Segoe UI", 8F);
            lblFreezeMs.ForeColor = Color.FromArgb(108, 113, 128);
            lblFreezeMs.Location = new Point(550, 58);
            lblFreezeMs.Name = "lblFreezeMs";
            lblFreezeMs.Size = new Size(170, 20);
            lblFreezeMs.TabIndex = 2;
            lblFreezeMs.Text = "Freeze loop interval";
            // 
            // tglScanMappedMemory
            // 
            tglScanMappedMemory.BackColor = Color.Transparent;
            tglScanMappedMemory.Checked = false;
            tglScanMappedMemory.Font = new Font("Segoe UI", 8.5F);
            tglScanMappedMemory.Label = "Scan Mapped Memory (older 32-bit / native C++ games; slower)";
            tglScanMappedMemory.Location = new Point(14, 100);
            tglScanMappedMemory.Name = "tglScanMappedMemory";
            tglScanMappedMemory.Size = new Size(510, 24);
            tglScanMappedMemory.TabIndex = 1;
            // 
            // tglSkipUnpagedMemory
            // 
            tglSkipUnpagedMemory.BackColor = Color.Transparent;
            tglSkipUnpagedMemory.Checked = false;
            tglSkipUnpagedMemory.Font = new Font("Segoe UI", 8.5F);
            tglSkipUnpagedMemory.Label = "Skip unpaged memory during scans (faster on huge UE5 games)";
            tglSkipUnpagedMemory.Location = new Point(14, 54);
            tglSkipUnpagedMemory.Name = "tglSkipUnpagedMemory";
            tglSkipUnpagedMemory.Size = new Size(510, 24);
            tglSkipUnpagedMemory.TabIndex = 0;
            // 
            // pnlSettingsVeh
            // 
            pnlSettingsVeh.BackColor = Color.Transparent;
            pnlSettingsVeh.ChamferSize = 8;
            pnlSettingsVeh.Controls.Add(lblVehStatusNote);
            pnlSettingsVeh.Controls.Add(tglEnableVehDebugger);
            pnlSettingsVeh.Dock = DockStyle.Fill;
            pnlSettingsVeh.Font = new Font("Segoe UI", 9F);
            pnlSettingsVeh.ForeColor = Color.FromArgb(238, 240, 244);
            pnlSettingsVeh.HeaderMeta = "";
            pnlSettingsVeh.HeaderTitle = "Debugger Engine (Opt-In VEH)";
            pnlSettingsVeh.Location = new Point(0, 0);
            pnlSettingsVeh.Name = "pnlSettingsVeh";
            pnlSettingsVeh.Padding = new Padding(12, 38, 12, 12);
            pnlSettingsVeh.ShowHeader = true;
            pnlSettingsVeh.Size = new Size(1102, 192);
            pnlSettingsVeh.TabIndex = 3;
            pnlSettingsVeh.Visible = false;
            // 
            // lblVehStatusNote
            // 
            lblVehStatusNote.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblVehStatusNote.Font = new Font("Segoe UI", 8.5F);
            lblVehStatusNote.ForeColor = Color.FromArgb(164, 169, 182);
            lblVehStatusNote.Location = new Point(14, 86);
            lblVehStatusNote.Name = "lblVehStatusNote";
            lblVehStatusNote.Size = new Size(1070, 56);
            lblVehStatusNote.TabIndex = 1;
            lblVehStatusNote.Text = "VEH mode stays OFF by default (zero DLL injection). Turn it on only for single-player games that crash or are incompatible with Win32 DebugActiveProcess.";
            // 
            // tglEnableVehDebugger
            // 
            tglEnableVehDebugger.BackColor = Color.Transparent;
            tglEnableVehDebugger.Checked = false;
            tglEnableVehDebugger.Font = new Font("Segoe UI", 8.75F);
            tglEnableVehDebugger.Label = "Enable opt-in VEH debugger (injects ByteToolsVeh DLL when Win32 debugging is blocked)";
            tglEnableVehDebugger.Location = new Point(14, 48);
            tglEnableVehDebugger.Name = "tglEnableVehDebugger";
            tglEnableVehDebugger.Size = new Size(1060, 24);
            tglEnableVehDebugger.TabIndex = 0;
            tglEnableVehDebugger.CheckedChanged += tglEnableVehDebugger_CheckedChanged;
            // 
            // pnlSettingsHotkeys
            // 
            pnlSettingsHotkeys.BackColor = Color.Transparent;
            pnlSettingsHotkeys.ChamferSize = 8;
            pnlSettingsHotkeys.Controls.Add(tglHotkeyBeep);
            pnlSettingsHotkeys.Controls.Add(tglGlobalHotkeys);
            pnlSettingsHotkeys.Controls.Add(hkScanReset);
            pnlSettingsHotkeys.Controls.Add(lblHkScanReset);
            pnlSettingsHotkeys.Controls.Add(hkScanUnchanged);
            pnlSettingsHotkeys.Controls.Add(lblHkScanUnchanged);
            pnlSettingsHotkeys.Controls.Add(hkScanChanged);
            pnlSettingsHotkeys.Controls.Add(lblHkScanChanged);
            pnlSettingsHotkeys.Controls.Add(hkScanDecreased);
            pnlSettingsHotkeys.Controls.Add(lblHkScanDecreased);
            pnlSettingsHotkeys.Controls.Add(hkScanIncreased);
            pnlSettingsHotkeys.Controls.Add(lblHkScanIncreased);
            pnlSettingsHotkeys.Controls.Add(hkScanUnknown);
            pnlSettingsHotkeys.Controls.Add(lblHkScanUnknown);
            pnlSettingsHotkeys.Controls.Add(hkOverlayToggle);
            pnlSettingsHotkeys.Controls.Add(lblHkOverlayToggle);
            pnlSettingsHotkeys.Dock = DockStyle.Fill;
            pnlSettingsHotkeys.Font = new Font("Segoe UI", 9F);
            pnlSettingsHotkeys.ForeColor = Color.FromArgb(238, 240, 244);
            pnlSettingsHotkeys.HeaderMeta = "";
            pnlSettingsHotkeys.HeaderTitle = "Global Scan & Overlay Hotkeys";
            pnlSettingsHotkeys.Location = new Point(0, 0);
            pnlSettingsHotkeys.Name = "pnlSettingsHotkeys";
            pnlSettingsHotkeys.Padding = new Padding(12, 38, 12, 12);
            pnlSettingsHotkeys.ShowHeader = true;
            pnlSettingsHotkeys.Size = new Size(1102, 192);
            pnlSettingsHotkeys.TabIndex = 2;
            pnlSettingsHotkeys.Visible = false;
            // 
            // tglHotkeyBeep
            // 
            tglHotkeyBeep.BackColor = Color.Transparent;
            tglHotkeyBeep.Checked = true;
            tglHotkeyBeep.Font = new Font("Segoe UI", 8.5F);
            tglHotkeyBeep.Label = "Play subtle audio cue when a hotkey triggers";
            tglHotkeyBeep.Location = new Point(456, 44);
            tglHotkeyBeep.Name = "tglHotkeyBeep";
            tglHotkeyBeep.Size = new Size(380, 24);
            tglHotkeyBeep.TabIndex = 1;
            // 
            // tglGlobalHotkeys
            // 
            tglGlobalHotkeys.BackColor = Color.Transparent;
            tglGlobalHotkeys.Checked = true;
            tglGlobalHotkeys.Font = new Font("Segoe UI", 8.5F);
            tglGlobalHotkeys.Label = "Enable Global In-Game Hotkeys (F1-F12 / Numpad)";
            tglGlobalHotkeys.Location = new Point(14, 44);
            tglGlobalHotkeys.Name = "tglGlobalHotkeys";
            tglGlobalHotkeys.Size = new Size(420, 24);
            tglGlobalHotkeys.TabIndex = 0;
            // 
            // hkScanReset
            // 
            hkScanReset.BackColor = Color.Transparent;
            hkScanReset.Font = new Font("Consolas", 8.5F, FontStyle.Bold);
            hkScanReset.Hotkey = "Ctrl+Delete";
            hkScanReset.Location = new Point(576, 120);
            hkScanReset.Name = "hkScanReset";
            hkScanReset.Size = new Size(118, 28);
            hkScanReset.TabIndex = 15;
            hkScanReset.CaptureStateChanged += HotkeyBox_CaptureStateChanged;
            // 
            // lblHkScanReset
            // 
            lblHkScanReset.AutoSize = true;
            lblHkScanReset.BackColor = Color.Transparent;
            lblHkScanReset.Font = new Font("Segoe UI", 8F);
            lblHkScanReset.ForeColor = Color.FromArgb(164, 169, 182);
            lblHkScanReset.Location = new Point(490, 127);
            lblHkScanReset.Name = "lblHkScanReset";
            lblHkScanReset.Size = new Size(61, 13);
            lblHkScanReset.TabIndex = 14;
            lblHkScanReset.Text = "Reset scan";
            // 
            // hkScanUnchanged
            // 
            hkScanUnchanged.BackColor = Color.Transparent;
            hkScanUnchanged.Font = new Font("Consolas", 8.5F, FontStyle.Bold);
            hkScanUnchanged.Hotkey = "Ctrl+Num/";
            hkScanUnchanged.Location = new Point(356, 120);
            hkScanUnchanged.Name = "hkScanUnchanged";
            hkScanUnchanged.Size = new Size(118, 28);
            hkScanUnchanged.TabIndex = 13;
            hkScanUnchanged.CaptureStateChanged += HotkeyBox_CaptureStateChanged;
            // 
            // lblHkScanUnchanged
            // 
            lblHkScanUnchanged.AutoSize = true;
            lblHkScanUnchanged.BackColor = Color.Transparent;
            lblHkScanUnchanged.Font = new Font("Segoe UI", 8F);
            lblHkScanUnchanged.ForeColor = Color.FromArgb(164, 169, 182);
            lblHkScanUnchanged.Location = new Point(258, 127);
            lblHkScanUnchanged.Name = "lblHkScanUnchanged";
            lblHkScanUnchanged.Size = new Size(67, 13);
            lblHkScanUnchanged.TabIndex = 12;
            lblHkScanUnchanged.Text = "Unchanged";
            // 
            // hkScanChanged
            // 
            hkScanChanged.BackColor = Color.Transparent;
            hkScanChanged.Font = new Font("Consolas", 8.5F, FontStyle.Bold);
            hkScanChanged.Hotkey = "Ctrl+Num*";
            hkScanChanged.Location = new Point(124, 120);
            hkScanChanged.Name = "hkScanChanged";
            hkScanChanged.Size = new Size(118, 28);
            hkScanChanged.TabIndex = 11;
            hkScanChanged.CaptureStateChanged += HotkeyBox_CaptureStateChanged;
            // 
            // lblHkScanChanged
            // 
            lblHkScanChanged.AutoSize = true;
            lblHkScanChanged.BackColor = Color.Transparent;
            lblHkScanChanged.Font = new Font("Segoe UI", 8F);
            lblHkScanChanged.ForeColor = Color.FromArgb(164, 169, 182);
            lblHkScanChanged.Location = new Point(16, 127);
            lblHkScanChanged.Name = "lblHkScanChanged";
            lblHkScanChanged.Size = new Size(84, 13);
            lblHkScanChanged.TabIndex = 10;
            lblHkScanChanged.Text = "Changed value";
            // 
            // hkScanDecreased
            // 
            hkScanDecreased.BackColor = Color.Transparent;
            hkScanDecreased.Font = new Font("Consolas", 8.5F, FontStyle.Bold);
            hkScanDecreased.Hotkey = "Ctrl+Num-";
            hkScanDecreased.Location = new Point(796, 82);
            hkScanDecreased.Name = "hkScanDecreased";
            hkScanDecreased.Size = new Size(118, 28);
            hkScanDecreased.TabIndex = 9;
            hkScanDecreased.CaptureStateChanged += HotkeyBox_CaptureStateChanged;
            // 
            // lblHkScanDecreased
            // 
            lblHkScanDecreased.AutoSize = true;
            lblHkScanDecreased.BackColor = Color.Transparent;
            lblHkScanDecreased.Font = new Font("Segoe UI", 8F);
            lblHkScanDecreased.ForeColor = Color.FromArgb(164, 169, 182);
            lblHkScanDecreased.Location = new Point(710, 89);
            lblHkScanDecreased.Name = "lblHkScanDecreased";
            lblHkScanDecreased.Size = new Size(60, 13);
            lblHkScanDecreased.TabIndex = 8;
            lblHkScanDecreased.Text = "Decreased";
            // 
            // hkScanIncreased
            // 
            hkScanIncreased.BackColor = Color.Transparent;
            hkScanIncreased.Font = new Font("Consolas", 8.5F, FontStyle.Bold);
            hkScanIncreased.Hotkey = "Ctrl+Num+";
            hkScanIncreased.Location = new Point(576, 82);
            hkScanIncreased.Name = "hkScanIncreased";
            hkScanIncreased.Size = new Size(118, 28);
            hkScanIncreased.TabIndex = 7;
            hkScanIncreased.CaptureStateChanged += HotkeyBox_CaptureStateChanged;
            // 
            // lblHkScanIncreased
            // 
            lblHkScanIncreased.AutoSize = true;
            lblHkScanIncreased.BackColor = Color.Transparent;
            lblHkScanIncreased.Font = new Font("Segoe UI", 8F);
            lblHkScanIncreased.ForeColor = Color.FromArgb(164, 169, 182);
            lblHkScanIncreased.Location = new Point(490, 89);
            lblHkScanIncreased.Name = "lblHkScanIncreased";
            lblHkScanIncreased.Size = new Size(56, 13);
            lblHkScanIncreased.TabIndex = 6;
            lblHkScanIncreased.Text = "Increased";
            // 
            // hkScanUnknown
            // 
            hkScanUnknown.BackColor = Color.Transparent;
            hkScanUnknown.Font = new Font("Consolas", 8.5F, FontStyle.Bold);
            hkScanUnknown.Hotkey = "Ctrl+Num0";
            hkScanUnknown.Location = new Point(356, 82);
            hkScanUnknown.Name = "hkScanUnknown";
            hkScanUnknown.Size = new Size(118, 28);
            hkScanUnknown.TabIndex = 5;
            hkScanUnknown.CaptureStateChanged += HotkeyBox_CaptureStateChanged;
            // 
            // lblHkScanUnknown
            // 
            lblHkScanUnknown.AutoSize = true;
            lblHkScanUnknown.BackColor = Color.Transparent;
            lblHkScanUnknown.Font = new Font("Segoe UI", 8F);
            lblHkScanUnknown.ForeColor = Color.FromArgb(164, 169, 182);
            lblHkScanUnknown.Location = new Point(258, 89);
            lblHkScanUnknown.Name = "lblHkScanUnknown";
            lblHkScanUnknown.Size = new Size(78, 13);
            lblHkScanUnknown.TabIndex = 4;
            lblHkScanUnknown.Text = "Unknown init";
            // 
            // hkOverlayToggle
            // 
            hkOverlayToggle.BackColor = Color.Transparent;
            hkOverlayToggle.Font = new Font("Consolas", 8.5F, FontStyle.Bold);
            hkOverlayToggle.Hotkey = "Insert";
            hkOverlayToggle.Location = new Point(124, 82);
            hkOverlayToggle.Name = "hkOverlayToggle";
            hkOverlayToggle.Size = new Size(118, 28);
            hkOverlayToggle.TabIndex = 3;
            hkOverlayToggle.CaptureStateChanged += HotkeyBox_CaptureStateChanged;
            // 
            // lblHkOverlayToggle
            // 
            lblHkOverlayToggle.AutoSize = true;
            lblHkOverlayToggle.BackColor = Color.Transparent;
            lblHkOverlayToggle.Font = new Font("Segoe UI", 8F);
            lblHkOverlayToggle.ForeColor = Color.FromArgb(164, 169, 182);
            lblHkOverlayToggle.Location = new Point(16, 89);
            lblHkOverlayToggle.Name = "lblHkOverlayToggle";
            lblHkOverlayToggle.Size = new Size(82, 13);
            lblHkOverlayToggle.TabIndex = 2;
            lblHkOverlayToggle.Text = "Overlay toggle";
            // 
            // pnlSettingsTabBar
            // 
            pnlSettingsTabBar.BackColor = Color.FromArgb(11, 12, 16);
            pnlSettingsTabBar.Controls.Add(btnCheckUpdates);
            pnlSettingsTabBar.Controls.Add(btnSaveSettings);
            pnlSettingsTabBar.Controls.Add(btnSetTabVeh);
            pnlSettingsTabBar.Controls.Add(btnSetTabHotkeys);
            pnlSettingsTabBar.Controls.Add(btnSetTabPerf);
            pnlSettingsTabBar.Controls.Add(btnSetTabGeneral);
            pnlSettingsTabBar.Dock = DockStyle.Top;
            pnlSettingsTabBar.Location = new Point(0, 0);
            pnlSettingsTabBar.Name = "pnlSettingsTabBar";
            pnlSettingsTabBar.Size = new Size(1102, 38);
            pnlSettingsTabBar.TabIndex = 2;
            // 
            // btnCheckUpdates
            // 
            btnCheckUpdates.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCheckUpdates.BackColor = Color.Transparent;
            btnCheckUpdates.ChamferSize = 6;
            btnCheckUpdates.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnCheckUpdates.Location = new Point(944, 2);
            btnCheckUpdates.Name = "btnCheckUpdates";
            btnCheckUpdates.Size = new Size(158, 32);
            btnCheckUpdates.TabIndex = 5;
            btnCheckUpdates.Text = "Check Updates";
            btnCheckUpdates.Tone = BTButtonTone.Secondary;
            btnCheckUpdates.Click += btnCheckUpdates_Click;
            // 
            // btnSaveSettings
            // 
            btnSaveSettings.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnSaveSettings.BackColor = Color.Transparent;
            btnSaveSettings.ChamferSize = 6;
            btnSaveSettings.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnSaveSettings.Icon = BTIcon.Save;
            btnSaveSettings.Location = new Point(784, 2);
            btnSaveSettings.Name = "btnSaveSettings";
            btnSaveSettings.Size = new Size(154, 32);
            btnSaveSettings.TabIndex = 4;
            btnSaveSettings.Text = "Save Settings";
            btnSaveSettings.Tone = BTButtonTone.Success;
            btnSaveSettings.Click += btnSaveSettings_Click;
            // 
            // btnSetTabVeh
            // 
            btnSetTabVeh.BackColor = Color.Transparent;
            btnSetTabVeh.ChamferSize = 6;
            btnSetTabVeh.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnSetTabVeh.Icon = BTIcon.Bug;
            btnSetTabVeh.LinkedPanel = pnlSettingsVeh;
            btnSetTabVeh.Location = new Point(471, 2);
            btnSetTabVeh.Name = "btnSetTabVeh";
            btnSetTabVeh.Size = new Size(156, 32);
            btnSetTabVeh.TabIndex = 3;
            btnSetTabVeh.Text = "Debugger (VEH)";
            btnSetTabVeh.Tone = BTButtonTone.Secondary;
            // 
            // btnSetTabHotkeys
            // 
            btnSetTabHotkeys.BackColor = Color.Transparent;
            btnSetTabHotkeys.ChamferSize = 6;
            btnSetTabHotkeys.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnSetTabHotkeys.Icon = BTIcon.Pin;
            btnSetTabHotkeys.LinkedPanel = pnlSettingsHotkeys;
            btnSetTabHotkeys.Location = new Point(341, 2);
            btnSetTabHotkeys.Name = "btnSetTabHotkeys";
            btnSetTabHotkeys.Size = new Size(124, 32);
            btnSetTabHotkeys.TabIndex = 2;
            btnSetTabHotkeys.Text = "Hotkeys";
            btnSetTabHotkeys.Tone = BTButtonTone.Secondary;
            // 
            // btnSetTabPerf
            // 
            btnSetTabPerf.BackColor = Color.Transparent;
            btnSetTabPerf.ChamferSize = 6;
            btnSetTabPerf.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnSetTabPerf.Icon = BTIcon.Zap;
            btnSetTabPerf.LinkedPanel = pnlSettingsPerf;
            btnSetTabPerf.Location = new Point(144, 2);
            btnSetTabPerf.Name = "btnSetTabPerf";
            btnSetTabPerf.Size = new Size(191, 32);
            btnSetTabPerf.TabIndex = 1;
            btnSetTabPerf.Text = "Scan & Performance";
            btnSetTabPerf.Tone = BTButtonTone.Secondary;
            // 
            // btnSetTabGeneral
            // 
            btnSetTabGeneral.BackColor = Color.Transparent;
            btnSetTabGeneral.ChamferSize = 6;
            btnSetTabGeneral.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnSetTabGeneral.Icon = BTIcon.Check;
            btnSetTabGeneral.LinkedPanel = pnlSettingsGeneral;
            btnSetTabGeneral.Location = new Point(0, 2);
            btnSetTabGeneral.Name = "btnSetTabGeneral";
            btnSetTabGeneral.Selected = true;
            btnSetTabGeneral.Size = new Size(138, 32);
            btnSetTabGeneral.TabIndex = 0;
            btnSetTabGeneral.Text = "General";
            btnSetTabGeneral.Tone = BTButtonTone.Primary;
            // 
            // pnlPageTools
            // 
            pnlPageTools.BackColor = Color.FromArgb(11, 12, 16);
            pnlPageTools.Controls.Add(pnlAobPanel);
            pnlPageTools.Controls.Add(pnlPtrPanel);
            pnlPageTools.Dock = DockStyle.Fill;
            pnlPageTools.Location = new Point(0, 8);
            pnlPageTools.Name = "pnlPageTools";
            pnlPageTools.Size = new Size(1102, 620);
            pnlPageTools.TabIndex = 4;
            pnlPageTools.Visible = false;
            // 
            // pnlAobPanel
            // 
            pnlAobPanel.BackColor = Color.Transparent;
            pnlAobPanel.ChamferSize = 8;
            pnlAobPanel.Controls.Add(gridAob);
            pnlAobPanel.Controls.Add(pnlAobBar);
            pnlAobPanel.Dock = DockStyle.Fill;
            pnlAobPanel.Font = new Font("Segoe UI", 9F);
            pnlAobPanel.ForeColor = Color.FromArgb(238, 240, 244);
            pnlAobPanel.HeaderMeta = "";
            pnlAobPanel.HeaderTitle = "AOB Signature Scanner";
            pnlAobPanel.Location = new Point(0, 326);
            pnlAobPanel.Name = "pnlAobPanel";
            pnlAobPanel.Padding = new Padding(12, 38, 12, 12);
            pnlAobPanel.ShowHeader = true;
            pnlAobPanel.Size = new Size(1102, 294);
            pnlAobPanel.TabIndex = 0;
            // 
            // gridAob
            // 
            gridAob.AllowUserToAddRows = false;
            gridAob.AllowUserToDeleteRows = false;
            gridAob.AllowUserToResizeRows = false;
            dataGridViewCellStyle16.BackColor = Color.FromArgb(16, 18, 24);
            dataGridViewCellStyle16.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle16.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle16.SelectionForeColor = Color.White;
            gridAob.AlternatingRowsDefaultCellStyle = dataGridViewCellStyle16;
            gridAob.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridAob.BackgroundColor = Color.FromArgb(13, 14, 19);
            gridAob.BorderStyle = BorderStyle.None;
            gridAob.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            gridAob.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dataGridViewCellStyle17.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle17.BackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle17.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            dataGridViewCellStyle17.ForeColor = Color.FromArgb(164, 169, 182);
            dataGridViewCellStyle17.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle17.SelectionBackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle17.SelectionForeColor = Color.FromArgb(164, 169, 182);
            gridAob.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle17;
            gridAob.ColumnHeadersHeight = 34;
            gridAob.Columns.AddRange(new DataGridViewColumn[] { colAobAddress, colAobModule, colAobOffset });
            dataGridViewCellStyle18.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle18.BackColor = Color.FromArgb(13, 14, 19);
            dataGridViewCellStyle18.Font = new Font("Consolas", 8.75F);
            dataGridViewCellStyle18.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle18.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle18.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle18.SelectionForeColor = Color.White;
            dataGridViewCellStyle18.WrapMode = DataGridViewTriState.False;
            gridAob.DefaultCellStyle = dataGridViewCellStyle18;
            gridAob.Dock = DockStyle.Fill;
            gridAob.EnableHeadersVisualStyles = false;
            gridAob.GridColor = Color.FromArgb(34, 37, 46);
            gridAob.Location = new Point(12, 80);
            gridAob.Name = "gridAob";
            gridAob.ReadOnly = true;
            gridAob.RowHeadersVisible = false;
            gridAob.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridAob.Size = new Size(1078, 202);
            gridAob.TabIndex = 0;
            gridAob.CellMouseDown += Grid_CellMouseDown;
            // 
            // colAobAddress
            // 
            colAobAddress.FillWeight = 34F;
            colAobAddress.HeaderText = "Address";
            colAobAddress.Name = "colAobAddress";
            colAobAddress.ReadOnly = true;
            // 
            // colAobModule
            // 
            colAobModule.FillWeight = 33F;
            colAobModule.HeaderText = "Module";
            colAobModule.Name = "colAobModule";
            colAobModule.ReadOnly = true;
            // 
            // colAobOffset
            // 
            colAobOffset.FillWeight = 33F;
            colAobOffset.HeaderText = "Offset";
            colAobOffset.Name = "colAobOffset";
            colAobOffset.ReadOnly = true;
            // 
            // pnlAobBar
            // 
            pnlAobBar.BackColor = Color.Transparent;
            pnlAobBar.Controls.Add(btnAobAddWatch);
            pnlAobBar.Controls.Add(btnMakeSig);
            pnlAobBar.Controls.Add(btnRunAobScan);
            pnlAobBar.Controls.Add(txtAobPattern);
            pnlAobBar.Controls.Add(cmbAobModule);
            pnlAobBar.Dock = DockStyle.Top;
            pnlAobBar.Location = new Point(12, 38);
            pnlAobBar.Name = "pnlAobBar";
            pnlAobBar.Size = new Size(1078, 42);
            pnlAobBar.TabIndex = 1;
            // 
            // btnAobAddWatch
            // 
            btnAobAddWatch.BackColor = Color.Transparent;
            btnAobAddWatch.ChamferSize = 6;
            btnAobAddWatch.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnAobAddWatch.Icon = BTIcon.Add;
            btnAobAddWatch.Location = new Point(803, 3);
            btnAobAddWatch.Name = "btnAobAddWatch";
            btnAobAddWatch.Size = new Size(134, 34);
            btnAobAddWatch.TabIndex = 4;
            btnAobAddWatch.Text = "Add to Table";
            btnAobAddWatch.Tone = BTButtonTone.Success;
            btnAobAddWatch.Click += btnAobAddWatch_Click;
            // 
            // btnMakeSig
            // 
            btnMakeSig.BackColor = Color.Transparent;
            btnMakeSig.ChamferSize = 6;
            btnMakeSig.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnMakeSig.Location = new Point(655, 3);
            btnMakeSig.Name = "btnMakeSig";
            btnMakeSig.Size = new Size(140, 34);
            btnMakeSig.TabIndex = 3;
            btnMakeSig.Text = "Capture Stat";
            btnMakeSig.Tone = BTButtonTone.Secondary;
            btnMakeSig.Click += btnMakeSig_Click;
            // 
            // btnRunAobScan
            // 
            btnRunAobScan.BackColor = Color.Transparent;
            btnRunAobScan.ChamferSize = 6;
            btnRunAobScan.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnRunAobScan.Icon = BTIcon.Search;
            btnRunAobScan.Location = new Point(531, 3);
            btnRunAobScan.Name = "btnRunAobScan";
            btnRunAobScan.Size = new Size(116, 34);
            btnRunAobScan.TabIndex = 2;
            btnRunAobScan.Text = "Scan AOB";
            btnRunAobScan.Tone = BTButtonTone.Primary;
            btnRunAobScan.Click += btnRunAobScan_Click;
            // 
            // txtAobPattern
            // 
            txtAobPattern.BackColor = Color.Transparent;
            txtAobPattern.Location = new Point(183, 3);
            txtAobPattern.Name = "txtAobPattern";
            txtAobPattern.PlaceholderText = "48 8B 05 ?? ?? ?? ?? F3 0F 10";
            txtAobPattern.ReadOnly = false;
            txtAobPattern.Size = new Size(340, 32);
            txtAobPattern.TabIndex = 1;
            txtAobPattern.UseMonospace = true;
            // 
            // cmbAobModule
            // 
            cmbAobModule.BackColor = Color.FromArgb(13, 14, 19);
            cmbAobModule.DrawMode = DrawMode.OwnerDrawFixed;
            cmbAobModule.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbAobModule.Font = new Font("Segoe UI", 9F);
            cmbAobModule.ForeColor = Color.FromArgb(238, 240, 244);
            cmbAobModule.ItemHeight = 26;
            cmbAobModule.Location = new Point(0, 4);
            cmbAobModule.Name = "cmbAobModule";
            cmbAobModule.Size = new Size(175, 32);
            cmbAobModule.TabIndex = 0;
            // 
            // pnlPtrPanel
            // 
            pnlPtrPanel.BackColor = Color.Transparent;
            pnlPtrPanel.ChamferSize = 8;
            pnlPtrPanel.Controls.Add(gridPointers);
            pnlPtrPanel.Controls.Add(pnlRootAnchorBar);
            pnlPtrPanel.Controls.Add(pnlPtrBar);
            pnlPtrPanel.Dock = DockStyle.Top;
            pnlPtrPanel.Font = new Font("Segoe UI", 9F);
            pnlPtrPanel.ForeColor = Color.FromArgb(238, 240, 244);
            pnlPtrPanel.HeaderMeta = "";
            pnlPtrPanel.HeaderTitle = "Pointer Climber & Root Anchors";
            pnlPtrPanel.Location = new Point(0, 0);
            pnlPtrPanel.Name = "pnlPtrPanel";
            pnlPtrPanel.Padding = new Padding(12, 38, 12, 12);
            pnlPtrPanel.ShowHeader = true;
            pnlPtrPanel.Size = new Size(1102, 326);
            pnlPtrPanel.TabIndex = 1;
            // 
            // gridPointers
            // 
            gridPointers.AllowUserToAddRows = false;
            gridPointers.AllowUserToDeleteRows = false;
            gridPointers.AllowUserToResizeRows = false;
            dataGridViewCellStyle19.BackColor = Color.FromArgb(16, 18, 24);
            dataGridViewCellStyle19.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle19.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle19.SelectionForeColor = Color.White;
            gridPointers.AlternatingRowsDefaultCellStyle = dataGridViewCellStyle19;
            gridPointers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridPointers.BackgroundColor = Color.FromArgb(13, 14, 19);
            gridPointers.BorderStyle = BorderStyle.None;
            gridPointers.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            gridPointers.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dataGridViewCellStyle20.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle20.BackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle20.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            dataGridViewCellStyle20.ForeColor = Color.FromArgb(164, 169, 182);
            dataGridViewCellStyle20.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle20.SelectionBackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle20.SelectionForeColor = Color.FromArgb(164, 169, 182);
            gridPointers.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle20;
            gridPointers.ColumnHeadersHeight = 34;
            gridPointers.Columns.AddRange(new DataGridViewColumn[] { colPtrChain, colPtrDepth, colPtrConf, colPtrAddr });
            dataGridViewCellStyle21.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle21.BackColor = Color.FromArgb(13, 14, 19);
            dataGridViewCellStyle21.Font = new Font("Consolas", 8.75F);
            dataGridViewCellStyle21.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle21.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle21.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle21.SelectionForeColor = Color.White;
            dataGridViewCellStyle21.WrapMode = DataGridViewTriState.False;
            gridPointers.DefaultCellStyle = dataGridViewCellStyle21;
            gridPointers.Dock = DockStyle.Fill;
            gridPointers.EnableHeadersVisualStyles = false;
            gridPointers.GridColor = Color.FromArgb(34, 37, 46);
            gridPointers.Location = new Point(12, 122);
            gridPointers.MultiSelect = false;
            gridPointers.Name = "gridPointers";
            gridPointers.ReadOnly = true;
            gridPointers.RowHeadersVisible = false;
            gridPointers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridPointers.Size = new Size(1078, 192);
            gridPointers.TabIndex = 0;
            // 
            // colPtrChain
            // 
            colPtrChain.FillWeight = 58F;
            colPtrChain.HeaderText = "Pointer Chain";
            colPtrChain.Name = "colPtrChain";
            colPtrChain.ReadOnly = true;
            // 
            // colPtrDepth
            // 
            colPtrDepth.FillWeight = 10F;
            colPtrDepth.HeaderText = "Depth";
            colPtrDepth.Name = "colPtrDepth";
            colPtrDepth.ReadOnly = true;
            // 
            // colPtrConf
            // 
            colPtrConf.FillWeight = 10F;
            colPtrConf.HeaderText = "Score";
            colPtrConf.Name = "colPtrConf";
            colPtrConf.ReadOnly = true;
            // 
            // colPtrAddr
            // 
            colPtrAddr.FillWeight = 22F;
            colPtrAddr.HeaderText = "Resolved";
            colPtrAddr.Name = "colPtrAddr";
            colPtrAddr.ReadOnly = true;
            // 
            // pnlRootAnchorBar
            // 
            pnlRootAnchorBar.BackColor = Color.Transparent;
            pnlRootAnchorBar.Controls.Add(btnClearAnchors);
            pnlRootAnchorBar.Controls.Add(btnInstallAnchor);
            pnlRootAnchorBar.Controls.Add(cmbAnchorReg);
            pnlRootAnchorBar.Controls.Add(txtAnchorAob);
            pnlRootAnchorBar.Controls.Add(txtAnchorName);
            pnlRootAnchorBar.Dock = DockStyle.Top;
            pnlRootAnchorBar.Location = new Point(12, 80);
            pnlRootAnchorBar.Name = "pnlRootAnchorBar";
            pnlRootAnchorBar.Size = new Size(1078, 42);
            pnlRootAnchorBar.TabIndex = 1;
            // 
            // btnClearAnchors
            // 
            btnClearAnchors.BackColor = Color.Transparent;
            btnClearAnchors.ChamferSize = 6;
            btnClearAnchors.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnClearAnchors.Icon = BTIcon.Delete;
            btnClearAnchors.Location = new Point(792, 3);
            btnClearAnchors.Name = "btnClearAnchors";
            btnClearAnchors.Size = new Size(124, 34);
            btnClearAnchors.TabIndex = 4;
            btnClearAnchors.Text = "Clear Caves";
            btnClearAnchors.Tone = BTButtonTone.Ghost;
            btnClearAnchors.Click += btnClearAnchors_Click;
            // 
            // btnInstallAnchor
            // 
            btnInstallAnchor.BackColor = Color.Transparent;
            btnInstallAnchor.ChamferSize = 6;
            btnInstallAnchor.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnInstallAnchor.Location = new Point(591, 3);
            btnInstallAnchor.Name = "btnInstallAnchor";
            btnInstallAnchor.Size = new Size(195, 34);
            btnInstallAnchor.TabIndex = 3;
            btnInstallAnchor.Text = "Install Anchor";
            btnInstallAnchor.Tone = BTButtonTone.Secondary;
            btnInstallAnchor.Click += btnInstallAnchor_Click;
            // 
            // cmbAnchorReg
            // 
            cmbAnchorReg.BackColor = Color.FromArgb(13, 14, 19);
            cmbAnchorReg.DrawMode = DrawMode.OwnerDrawFixed;
            cmbAnchorReg.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbAnchorReg.Font = new Font("Segoe UI", 9F);
            cmbAnchorReg.ForeColor = Color.FromArgb(238, 240, 244);
            cmbAnchorReg.ItemHeight = 26;
            cmbAnchorReg.Items.AddRange(new object[] { "RCX", "RDX", "RBX", "RAX", "RSI", "RDI", "RBP", "R8", "R9", "R10", "R11", "R12", "R13", "R14", "R15" });
            cmbAnchorReg.Location = new Point(491, 4);
            cmbAnchorReg.Name = "cmbAnchorReg";
            cmbAnchorReg.Size = new Size(92, 32);
            cmbAnchorReg.TabIndex = 2;
            // 
            // txtAnchorAob
            // 
            txtAnchorAob.BackColor = Color.Transparent;
            txtAnchorAob.Location = new Point(113, 4);
            txtAnchorAob.Name = "txtAnchorAob";
            txtAnchorAob.PlaceholderText = "Root Cave AOB (e.g. 48 8B 01 4C 8B C2 44 8B A4)";
            txtAnchorAob.ReadOnly = false;
            txtAnchorAob.Size = new Size(370, 32);
            txtAnchorAob.TabIndex = 1;
            txtAnchorAob.UseMonospace = true;
            // 
            // txtAnchorName
            // 
            txtAnchorName.BackColor = Color.Transparent;
            txtAnchorName.Location = new Point(0, 4);
            txtAnchorName.Name = "txtAnchorName";
            txtAnchorName.PlaceholderText = "base";
            txtAnchorName.ReadOnly = false;
            txtAnchorName.Size = new Size(105, 32);
            txtAnchorName.TabIndex = 0;
            txtAnchorName.Text = "base";
            txtAnchorName.UseMonospace = true;
            // 
            // pnlPtrBar
            // 
            pnlPtrBar.BackColor = Color.Transparent;
            pnlPtrBar.Controls.Add(btnComparePointermap);
            pnlPtrBar.Controls.Add(btnSavePointermap);
            pnlPtrBar.Controls.Add(btnAttachChainToWatch);
            pnlPtrBar.Controls.Add(btnRunPtrClimb);
            pnlPtrBar.Controls.Add(numPtrOffset);
            pnlPtrBar.Controls.Add(numPtrDepth);
            pnlPtrBar.Controls.Add(txtPtrTargetAddr);
            pnlPtrBar.Dock = DockStyle.Top;
            pnlPtrBar.Location = new Point(12, 38);
            pnlPtrBar.Name = "pnlPtrBar";
            pnlPtrBar.Size = new Size(1078, 42);
            pnlPtrBar.TabIndex = 2;
            // 
            // btnComparePointermap
            // 
            btnComparePointermap.BackColor = Color.Transparent;
            btnComparePointermap.ChamferSize = 6;
            btnComparePointermap.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnComparePointermap.Location = new Point(878, 3);
            btnComparePointermap.Name = "btnComparePointermap";
            btnComparePointermap.Size = new Size(194, 34);
            btnComparePointermap.TabIndex = 6;
            btnComparePointermap.Text = "Compare .btptr";
            btnComparePointermap.Tone = BTButtonTone.Secondary;
            btnComparePointermap.Click += btnComparePointermap_Click;
            // 
            // btnSavePointermap
            // 
            btnSavePointermap.BackColor = Color.Transparent;
            btnSavePointermap.ChamferSize = 6;
            btnSavePointermap.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnSavePointermap.Icon = BTIcon.Save;
            btnSavePointermap.Location = new Point(714, 3);
            btnSavePointermap.Name = "btnSavePointermap";
            btnSavePointermap.Size = new Size(158, 34);
            btnSavePointermap.TabIndex = 5;
            btnSavePointermap.Text = "Save .btptr";
            btnSavePointermap.Tone = BTButtonTone.Secondary;
            btnSavePointermap.Click += btnSavePointermap_Click;
            // 
            // btnAttachChainToWatch
            // 
            btnAttachChainToWatch.BackColor = Color.Transparent;
            btnAttachChainToWatch.ChamferSize = 6;
            btnAttachChainToWatch.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnAttachChainToWatch.Location = new Point(542, 3);
            btnAttachChainToWatch.Name = "btnAttachChainToWatch";
            btnAttachChainToWatch.Size = new Size(166, 34);
            btnAttachChainToWatch.TabIndex = 4;
            btnAttachChainToWatch.Text = "Bind to Stat";
            btnAttachChainToWatch.Tone = BTButtonTone.Success;
            btnAttachChainToWatch.Click += btnAttachChainToWatch_Click;
            // 
            // btnRunPtrClimb
            // 
            btnRunPtrClimb.BackColor = Color.Transparent;
            btnRunPtrClimb.ChamferSize = 6;
            btnRunPtrClimb.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            btnRunPtrClimb.Location = new Point(402, 3);
            btnRunPtrClimb.Name = "btnRunPtrClimb";
            btnRunPtrClimb.Size = new Size(134, 34);
            btnRunPtrClimb.TabIndex = 3;
            btnRunPtrClimb.Text = "Climb Pointers";
            btnRunPtrClimb.Tone = BTButtonTone.Primary;
            btnRunPtrClimb.Click += btnRunPtrClimb_Click;
            // 
            // numPtrOffset
            // 
            numPtrOffset.BackColor = Color.Transparent;
            numPtrOffset.Font = new Font("Consolas", 9F, FontStyle.Bold);
            numPtrOffset.Location = new Point(280, 4);
            numPtrOffset.Maximum = 32768;
            numPtrOffset.Minimum = 256;
            numPtrOffset.Name = "numPtrOffset";
            numPtrOffset.Size = new Size(116, 32);
            numPtrOffset.Step = 256;
            numPtrOffset.Suffix = " B";
            numPtrOffset.TabIndex = 2;
            numPtrOffset.Value = 4096;
            // 
            // numPtrDepth
            // 
            numPtrDepth.BackColor = Color.Transparent;
            numPtrDepth.Font = new Font("Consolas", 9F, FontStyle.Bold);
            numPtrDepth.Location = new Point(170, 4);
            numPtrDepth.Maximum = 8;
            numPtrDepth.Minimum = 1;
            numPtrDepth.Name = "numPtrDepth";
            numPtrDepth.Size = new Size(104, 32);
            numPtrDepth.Step = 1;
            numPtrDepth.Suffix = " LVL";
            numPtrDepth.TabIndex = 1;
            numPtrDepth.Value = 6;
            // 
            // txtPtrTargetAddr
            // 
            txtPtrTargetAddr.BackColor = Color.Transparent;
            txtPtrTargetAddr.Location = new Point(0, 3);
            txtPtrTargetAddr.Name = "txtPtrTargetAddr";
            txtPtrTargetAddr.PlaceholderText = "Target Hex (0x...)";
            txtPtrTargetAddr.ReadOnly = false;
            txtPtrTargetAddr.Size = new Size(164, 32);
            txtPtrTargetAddr.TabIndex = 0;
            txtPtrTargetAddr.UseMonospace = true;
            // 
            // pnlPageDumper
            // 
            pnlPageDumper.BackColor = Color.FromArgb(11, 12, 16);
            pnlPageDumper.Controls.Add(pnlDumpModulesHost);
            pnlPageDumper.Controls.Add(pnlDumpTop);
            pnlPageDumper.Dock = DockStyle.Fill;
            pnlPageDumper.Location = new Point(0, 8);
            pnlPageDumper.Name = "pnlPageDumper";
            pnlPageDumper.Size = new Size(1102, 620);
            pnlPageDumper.TabIndex = 5;
            pnlPageDumper.Visible = false;
            // 
            // pnlDumpModulesHost
            // 
            pnlDumpModulesHost.BackColor = Color.Transparent;
            pnlDumpModulesHost.ChamferSize = 8;
            pnlDumpModulesHost.Controls.Add(gridDumpModules);
            pnlDumpModulesHost.Dock = DockStyle.Fill;
            pnlDumpModulesHost.Font = new Font("Segoe UI", 9F);
            pnlDumpModulesHost.ForeColor = Color.FromArgb(238, 240, 244);
            pnlDumpModulesHost.HeaderMeta = "";
            pnlDumpModulesHost.HeaderTitle = "Loaded Modules";
            pnlDumpModulesHost.Location = new Point(0, 206);
            pnlDumpModulesHost.Name = "pnlDumpModulesHost";
            pnlDumpModulesHost.Padding = new Padding(12, 38, 12, 12);
            pnlDumpModulesHost.ShowHeader = true;
            pnlDumpModulesHost.Size = new Size(1102, 414);
            pnlDumpModulesHost.TabIndex = 0;
            // 
            // gridDumpModules
            // 
            gridDumpModules.AllowUserToAddRows = false;
            gridDumpModules.AllowUserToDeleteRows = false;
            gridDumpModules.AllowUserToResizeRows = false;
            dataGridViewCellStyle22.BackColor = Color.FromArgb(16, 18, 24);
            dataGridViewCellStyle22.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle22.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle22.SelectionForeColor = Color.White;
            gridDumpModules.AlternatingRowsDefaultCellStyle = dataGridViewCellStyle22;
            gridDumpModules.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridDumpModules.BackgroundColor = Color.FromArgb(13, 14, 19);
            gridDumpModules.BorderStyle = BorderStyle.None;
            gridDumpModules.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            gridDumpModules.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dataGridViewCellStyle23.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle23.BackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle23.Font = new Font("Consolas", 8.25F, FontStyle.Bold);
            dataGridViewCellStyle23.ForeColor = Color.FromArgb(164, 169, 182);
            dataGridViewCellStyle23.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle23.SelectionBackColor = Color.FromArgb(24, 26, 33);
            dataGridViewCellStyle23.SelectionForeColor = Color.FromArgb(164, 169, 182);
            gridDumpModules.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle23;
            gridDumpModules.ColumnHeadersHeight = 34;
            gridDumpModules.Columns.AddRange(new DataGridViewColumn[] { colDumpName, colDumpBase, colDumpSize, colDumpPath });
            dataGridViewCellStyle24.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle24.BackColor = Color.FromArgb(13, 14, 19);
            dataGridViewCellStyle24.Font = new Font("Consolas", 8.75F);
            dataGridViewCellStyle24.ForeColor = Color.FromArgb(238, 240, 244);
            dataGridViewCellStyle24.Padding = new Padding(8, 0, 8, 0);
            dataGridViewCellStyle24.SelectionBackColor = Color.FromArgb(46, 20, 25);
            dataGridViewCellStyle24.SelectionForeColor = Color.White;
            dataGridViewCellStyle24.WrapMode = DataGridViewTriState.False;
            gridDumpModules.DefaultCellStyle = dataGridViewCellStyle24;
            gridDumpModules.Dock = DockStyle.Fill;
            gridDumpModules.EnableHeadersVisualStyles = false;
            gridDumpModules.GridColor = Color.FromArgb(34, 37, 46);
            gridDumpModules.Location = new Point(12, 38);
            gridDumpModules.MultiSelect = false;
            gridDumpModules.Name = "gridDumpModules";
            gridDumpModules.ReadOnly = true;
            gridDumpModules.RowHeadersVisible = false;
            gridDumpModules.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridDumpModules.Size = new Size(1078, 364);
            gridDumpModules.TabIndex = 0;
            gridDumpModules.CellDoubleClick += gridDumpModules_CellDoubleClick;
            // 
            // colDumpName
            // 
            colDumpName.FillWeight = 24F;
            colDumpName.HeaderText = "Module";
            colDumpName.Name = "colDumpName";
            colDumpName.ReadOnly = true;
            // 
            // colDumpBase
            // 
            colDumpBase.FillWeight = 18F;
            colDumpBase.HeaderText = "Base Address";
            colDumpBase.Name = "colDumpBase";
            colDumpBase.ReadOnly = true;
            // 
            // colDumpSize
            // 
            colDumpSize.FillWeight = 13F;
            colDumpSize.HeaderText = "Size";
            colDumpSize.Name = "colDumpSize";
            colDumpSize.ReadOnly = true;
            // 
            // colDumpPath
            // 
            colDumpPath.FillWeight = 45F;
            colDumpPath.HeaderText = "Path";
            colDumpPath.Name = "colDumpPath";
            colDumpPath.ReadOnly = true;
            // 
            // pnlDumpTop
            // 
            pnlDumpTop.BackColor = Color.Transparent;
            pnlDumpTop.ChamferSize = 8;
            pnlDumpTop.Controls.Add(btnDumpRegion);
            pnlDumpTop.Controls.Add(numDumpRegionKb);
            pnlDumpTop.Controls.Add(txtDumpRegionAddr);
            pnlDumpTop.Controls.Add(btnDumpStrings);
            pnlDumpTop.Controls.Add(numDumpMinStrLen);
            pnlDumpTop.Controls.Add(txtDumpStringsFilter);
            pnlDumpTop.Controls.Add(tglDumpUtf16);
            pnlDumpTop.Controls.Add(tglDumpRebasePe);
            pnlDumpTop.Controls.Add(tglDumpFixPe);
            pnlDumpTop.Controls.Add(btnOpenDumpsFolder);
            pnlDumpTop.Controls.Add(btnDumpEngineReport);
            pnlDumpTop.Controls.Add(btnDumpPe);
            pnlDumpTop.Controls.Add(btnDumpRefreshMods);
            pnlDumpTop.Controls.Add(cmbDumpModule);
            pnlDumpTop.Controls.Add(btnDumpUsmap);
            pnlDumpTop.Controls.Add(btnDumpUeSdk);
            pnlDumpTop.Controls.Add(btnDumpUnityJson);
            pnlDumpTop.Controls.Add(btnDumpUnitySdk);
            pnlDumpTop.Dock = DockStyle.Top;
            pnlDumpTop.Font = new Font("Segoe UI", 9F);
            pnlDumpTop.ForeColor = Color.FromArgb(238, 240, 244);
            pnlDumpTop.HeaderMeta = "";
            pnlDumpTop.HeaderTitle = "Game & Memory Dumper";
            pnlDumpTop.Location = new Point(0, 0);
            pnlDumpTop.Name = "pnlDumpTop";
            pnlDumpTop.Padding = new Padding(12, 38, 12, 12);
            pnlDumpTop.ShowHeader = true;
            pnlDumpTop.Size = new Size(1102, 206);
            pnlDumpTop.TabIndex = 1;
            // 
            // btnDumpRegion
            // 
            btnDumpRegion.BackColor = Color.Transparent;
            btnDumpRegion.ChamferSize = 6;
            btnDumpRegion.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDumpRegion.Icon = BTIcon.Download;
            btnDumpRegion.Location = new Point(896, 115);
            btnDumpRegion.Name = "btnDumpRegion";
            btnDumpRegion.Size = new Size(146, 34);
            btnDumpRegion.TabIndex = 13;
            btnDumpRegion.Text = "Dump Raw .bin";
            btnDumpRegion.Tone = BTButtonTone.Secondary;
            btnDumpRegion.Click += btnDumpRegion_Click;
            // 
            // numDumpRegionKb
            // 
            numDumpRegionKb.BackColor = Color.Transparent;
            numDumpRegionKb.Font = new Font("Consolas", 9F, FontStyle.Bold);
            numDumpRegionKb.Location = new Point(754, 116);
            numDumpRegionKb.Maximum = 65536;
            numDumpRegionKb.Minimum = 4;
            numDumpRegionKb.Name = "numDumpRegionKb";
            numDumpRegionKb.Size = new Size(134, 32);
            numDumpRegionKb.Step = 256;
            numDumpRegionKb.Suffix = " KB";
            numDumpRegionKb.TabIndex = 12;
            numDumpRegionKb.Value = 1024;
            // 
            // txtDumpRegionAddr
            // 
            txtDumpRegionAddr.BackColor = Color.Transparent;
            txtDumpRegionAddr.Location = new Point(580, 116);
            txtDumpRegionAddr.Name = "txtDumpRegionAddr";
            txtDumpRegionAddr.PlaceholderText = "Raw Hex (0x...)";
            txtDumpRegionAddr.ReadOnly = false;
            txtDumpRegionAddr.Size = new Size(166, 32);
            txtDumpRegionAddr.TabIndex = 11;
            txtDumpRegionAddr.UseMonospace = true;
            // 
            // btnDumpStrings
            // 
            btnDumpStrings.BackColor = Color.Transparent;
            btnDumpStrings.ChamferSize = 6;
            btnDumpStrings.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDumpStrings.Icon = BTIcon.Download;
            btnDumpStrings.Location = new Point(412, 115);
            btnDumpStrings.Name = "btnDumpStrings";
            btnDumpStrings.Size = new Size(154, 34);
            btnDumpStrings.TabIndex = 10;
            btnDumpStrings.Text = "Dump Strings";
            btnDumpStrings.Tone = BTButtonTone.Secondary;
            btnDumpStrings.Click += btnDumpStrings_Click;
            // 
            // numDumpMinStrLen
            // 
            numDumpMinStrLen.BackColor = Color.Transparent;
            numDumpMinStrLen.Font = new Font("Consolas", 9F, FontStyle.Bold);
            numDumpMinStrLen.Location = new Point(280, 116);
            numDumpMinStrLen.Maximum = 32;
            numDumpMinStrLen.Minimum = 3;
            numDumpMinStrLen.Name = "numDumpMinStrLen";
            numDumpMinStrLen.Size = new Size(124, 32);
            numDumpMinStrLen.Step = 1;
            numDumpMinStrLen.Suffix = " CHR";
            numDumpMinStrLen.TabIndex = 9;
            numDumpMinStrLen.Value = 5;
            // 
            // txtDumpStringsFilter
            // 
            txtDumpStringsFilter.BackColor = Color.Transparent;
            txtDumpStringsFilter.Location = new Point(12, 116);
            txtDumpStringsFilter.Name = "txtDumpStringsFilter";
            txtDumpStringsFilter.PlaceholderText = "String filter (optional, e.g. Health, Player)";
            txtDumpStringsFilter.ReadOnly = false;
            txtDumpStringsFilter.Size = new Size(260, 32);
            txtDumpStringsFilter.TabIndex = 8;
            txtDumpStringsFilter.UseMonospace = false;
            // 
            // tglDumpUtf16
            // 
            tglDumpUtf16.BackColor = Color.Transparent;
            tglDumpUtf16.Checked = true;
            tglDumpUtf16.Font = new Font("Segoe UI", 8.5F);
            tglDumpUtf16.Label = "Include UTF-16LE (Unreal FString)";
            tglDumpUtf16.Location = new Point(642, 82);
            tglDumpUtf16.Name = "tglDumpUtf16";
            tglDumpUtf16.Size = new Size(260, 24);
            tglDumpUtf16.TabIndex = 7;
            // 
            // tglDumpRebasePe
            // 
            tglDumpRebasePe.BackColor = Color.Transparent;
            tglDumpRebasePe.Checked = true;
            tglDumpRebasePe.Font = new Font("Segoe UI", 8.5F);
            tglDumpRebasePe.Label = "Rebase ImageBase to runtime base";
            tglDumpRebasePe.Location = new Point(362, 82);
            tglDumpRebasePe.Name = "tglDumpRebasePe";
            tglDumpRebasePe.Size = new Size(270, 24);
            tglDumpRebasePe.TabIndex = 6;
            // 
            // tglDumpFixPe
            // 
            tglDumpFixPe.BackColor = Color.Transparent;
            tglDumpFixPe.Checked = true;
            tglDumpFixPe.Font = new Font("Segoe UI", 8.5F);
            tglDumpFixPe.Label = "Fix PE section layout (Ghidra / x64dbg / IDA)";
            tglDumpFixPe.Location = new Point(12, 82);
            tglDumpFixPe.Name = "tglDumpFixPe";
            tglDumpFixPe.Size = new Size(340, 24);
            tglDumpFixPe.TabIndex = 5;
            // 
            // btnOpenDumpsFolder
            // 
            btnOpenDumpsFolder.BackColor = Color.Transparent;
            btnOpenDumpsFolder.ChamferSize = 6;
            btnOpenDumpsFolder.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnOpenDumpsFolder.Icon = BTIcon.Folder;
            btnOpenDumpsFolder.Location = new Point(802, 39);
            btnOpenDumpsFolder.Name = "btnOpenDumpsFolder";
            btnOpenDumpsFolder.Size = new Size(156, 34);
            btnOpenDumpsFolder.TabIndex = 4;
            btnOpenDumpsFolder.Text = "Open Folder";
            btnOpenDumpsFolder.Tone = BTButtonTone.Ghost;
            btnOpenDumpsFolder.Click += btnOpenDumpsFolder_Click;
            // 
            // btnDumpEngineReport
            // 
            btnDumpEngineReport.BackColor = Color.Transparent;
            btnDumpEngineReport.ChamferSize = 6;
            btnDumpEngineReport.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDumpEngineReport.Location = new Point(610, 39);
            btnDumpEngineReport.Name = "btnDumpEngineReport";
            btnDumpEngineReport.Size = new Size(184, 34);
            btnDumpEngineReport.TabIndex = 3;
            btnDumpEngineReport.Text = "Engine Report";
            btnDumpEngineReport.Tone = BTButtonTone.Secondary;
            btnDumpEngineReport.Click += btnDumpEngineReport_Click;
            // 
            // btnDumpPe
            // 
            btnDumpPe.BackColor = Color.Transparent;
            btnDumpPe.ChamferSize = 6;
            btnDumpPe.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDumpPe.Icon = BTIcon.Download;
            btnDumpPe.Location = new Point(434, 39);
            btnDumpPe.Name = "btnDumpPe";
            btnDumpPe.Size = new Size(168, 34);
            btnDumpPe.TabIndex = 2;
            btnDumpPe.Text = "Dump PE Module";
            btnDumpPe.Tone = BTButtonTone.Primary;
            btnDumpPe.Click += btnDumpPe_Click;
            // 
            // btnDumpRefreshMods
            // 
            btnDumpRefreshMods.BackColor = Color.Transparent;
            btnDumpRefreshMods.ChamferSize = 6;
            btnDumpRefreshMods.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDumpRefreshMods.Icon = BTIcon.Refresh;
            btnDumpRefreshMods.Location = new Point(330, 39);
            btnDumpRefreshMods.Name = "btnDumpRefreshMods";
            btnDumpRefreshMods.Size = new Size(96, 34);
            btnDumpRefreshMods.TabIndex = 1;
            btnDumpRefreshMods.Text = "Refresh";
            btnDumpRefreshMods.Tone = BTButtonTone.Secondary;
            btnDumpRefreshMods.Click += btnDumpRefreshMods_Click;
            // 
            // cmbDumpModule
            // 
            cmbDumpModule.BackColor = Color.FromArgb(13, 14, 19);
            cmbDumpModule.DrawMode = DrawMode.OwnerDrawFixed;
            cmbDumpModule.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDumpModule.Font = new Font("Segoe UI", 9F);
            cmbDumpModule.ForeColor = Color.FromArgb(238, 240, 244);
            cmbDumpModule.ItemHeight = 26;
            cmbDumpModule.Location = new Point(12, 40);
            cmbDumpModule.Name = "cmbDumpModule";
            cmbDumpModule.Size = new Size(310, 32);
            cmbDumpModule.TabIndex = 0;
            // 
            // btnDumpUsmap
            // 
            btnDumpUsmap.BackColor = Color.Transparent;
            btnDumpUsmap.ChamferSize = 6;
            btnDumpUsmap.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDumpUsmap.Location = new Point(204, 156);
            btnDumpUsmap.Name = "btnDumpUsmap";
            btnDumpUsmap.Size = new Size(168, 34);
            btnDumpUsmap.TabIndex = 15;
            btnDumpUsmap.Text = "Dump .usmap";
            btnDumpUsmap.Tone = BTButtonTone.Secondary;
            btnDumpUsmap.Click += btnDumpUsmap_Click;
            // 
            // btnDumpUeSdk
            // 
            btnDumpUeSdk.BackColor = Color.Transparent;
            btnDumpUeSdk.ChamferSize = 6;
            btnDumpUeSdk.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDumpUeSdk.Icon = BTIcon.Download;
            btnDumpUeSdk.Location = new Point(12, 156);
            btnDumpUeSdk.Name = "btnDumpUeSdk";
            btnDumpUeSdk.Size = new Size(184, 34);
            btnDumpUeSdk.TabIndex = 14;
            btnDumpUeSdk.Text = "Dump UE SDK (.h)";
            btnDumpUeSdk.Tone = BTButtonTone.Secondary;
            btnDumpUeSdk.Click += btnDumpUeSdk_Click;
            // 
            // btnDumpUnityJson
            // 
            btnDumpUnityJson.BackColor = Color.Transparent;
            btnDumpUnityJson.ChamferSize = 6;
            btnDumpUnityJson.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDumpUnityJson.Location = new Point(588, 156);
            btnDumpUnityJson.Name = "btnDumpUnityJson";
            btnDumpUnityJson.Size = new Size(184, 34);
            btnDumpUnityJson.TabIndex = 17;
            btnDumpUnityJson.Text = "Dump Unity JSON";
            btnDumpUnityJson.Tone = BTButtonTone.Secondary;
            btnDumpUnityJson.Click += btnDumpUnityJson_Click;
            // 
            // btnDumpUnitySdk
            // 
            btnDumpUnitySdk.BackColor = Color.Transparent;
            btnDumpUnitySdk.ChamferSize = 6;
            btnDumpUnitySdk.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnDumpUnitySdk.Icon = BTIcon.Download;
            btnDumpUnitySdk.Location = new Point(388, 156);
            btnDumpUnitySdk.Name = "btnDumpUnitySdk";
            btnDumpUnitySdk.Size = new Size(192, 34);
            btnDumpUnitySdk.TabIndex = 16;
            btnDumpUnitySdk.Text = "Dump Unity SDK (.cs)";
            btnDumpUnitySdk.Tone = BTButtonTone.Secondary;
            btnDumpUnitySdk.Click += btnDumpUnitySdk_Click;
            // 
            // pnlStatusBar
            // 
            pnlStatusBar.BackColor = Color.FromArgb(11, 12, 16);
            pnlStatusBar.Controls.Add(prgScan);
            pnlStatusBar.Controls.Add(btnCancelOp);
            pnlStatusBar.Dock = DockStyle.Bottom;
            pnlStatusBar.Location = new Point(12, 694);
            pnlStatusBar.Name = "pnlStatusBar";
            pnlStatusBar.Size = new Size(1102, 28);
            pnlStatusBar.TabIndex = 1;
            // 
            // prgScan
            // 
            prgScan.BackColor = Color.Transparent;
            prgScan.Dock = DockStyle.Fill;
            prgScan.Font = new Font("Segoe UI", 8.25F);
            prgScan.Location = new Point(0, 0);
            prgScan.Name = "prgScan";
            prgScan.Size = new Size(1002, 28);
            prgScan.StatusText = "Ready - select a single-player game above to begin.";
            prgScan.TabIndex = 0;
            prgScan.Value = 0;
            // 
            // btnCancelOp
            // 
            btnCancelOp.BackColor = Color.Transparent;
            btnCancelOp.ChamferSize = 6;
            btnCancelOp.Dock = DockStyle.Right;
            btnCancelOp.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnCancelOp.Icon = BTIcon.Cancel;
            btnCancelOp.Location = new Point(1002, 0);
            btnCancelOp.Name = "btnCancelOp";
            btnCancelOp.Size = new Size(100, 28);
            btnCancelOp.TabIndex = 1;
            btnCancelOp.Text = "Cancel";
            btnCancelOp.Tone = BTButtonTone.Danger;
            btnCancelOp.Visible = false;
            btnCancelOp.Click += btnCancelOp_Click;
            // 
            // pnlAttachBar
            // 
            pnlAttachBar.BackColor = Color.FromArgb(11, 12, 16);
            pnlAttachBar.Controls.Add(bdgAttachState);
            pnlAttachBar.Controls.Add(btnAttach);
            pnlAttachBar.Controls.Add(btnRefreshProcs);
            pnlAttachBar.Controls.Add(cmbProcess);
            pnlAttachBar.Dock = DockStyle.Top;
            pnlAttachBar.Location = new Point(12, 12);
            pnlAttachBar.Name = "pnlAttachBar";
            pnlAttachBar.Size = new Size(1102, 46);
            pnlAttachBar.TabIndex = 2;
            // 
            // bdgAttachState
            // 
            bdgAttachState.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bdgAttachState.BackColor = Color.Transparent;
            bdgAttachState.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            bdgAttachState.Location = new Point(894, 10);
            bdgAttachState.Name = "bdgAttachState";
            bdgAttachState.Size = new Size(208, 26);
            bdgAttachState.TabIndex = 3;
            bdgAttachState.Text = "Not attached";
            bdgAttachState.Tone = BTBadgeTone.Neutral;
            // 
            // btnAttach
            // 
            btnAttach.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnAttach.BackColor = Color.Transparent;
            btnAttach.ChamferSize = 6;
            btnAttach.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnAttach.Location = new Point(756, 6);
            btnAttach.Name = "btnAttach";
            btnAttach.Size = new Size(130, 34);
            btnAttach.TabIndex = 2;
            btnAttach.Text = "Attach Game";
            btnAttach.Tone = BTButtonTone.Primary;
            btnAttach.Click += btnAttach_Click;
            // 
            // btnRefreshProcs
            // 
            btnRefreshProcs.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRefreshProcs.BackColor = Color.Transparent;
            btnRefreshProcs.ChamferSize = 6;
            btnRefreshProcs.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnRefreshProcs.Icon = BTIcon.Refresh;
            btnRefreshProcs.Location = new Point(648, 6);
            btnRefreshProcs.Name = "btnRefreshProcs";
            btnRefreshProcs.Size = new Size(100, 34);
            btnRefreshProcs.TabIndex = 1;
            btnRefreshProcs.Text = "Refresh";
            btnRefreshProcs.Tone = BTButtonTone.Secondary;
            btnRefreshProcs.Click += btnRefreshProcs_Click;
            // 
            // cmbProcess
            // 
            cmbProcess.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            cmbProcess.BackColor = Color.FromArgb(13, 14, 19);
            cmbProcess.DrawMode = DrawMode.OwnerDrawFixed;
            cmbProcess.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbProcess.Font = new Font("Segoe UI", 9F);
            cmbProcess.ForeColor = Color.FromArgb(238, 240, 244);
            cmbProcess.ItemHeight = 26;
            cmbProcess.Location = new Point(0, 7);
            cmbProcess.Name = "cmbProcess";
            cmbProcess.Size = new Size(640, 32);
            cmbProcess.TabIndex = 0;
            // 
            // pnlRail
            // 
            pnlRail.BackColor = Color.FromArgb(15, 16, 21);
            pnlRail.Controls.Add(bmacLink);
            pnlRail.Controls.Add(label2);
            pnlRail.Controls.Add(btDivider1);
            pnlRail.Controls.Add(btnQuickSave);
            pnlRail.Controls.Add(lblRailInfo);
            pnlRail.Controls.Add(bdgEngine);
            pnlRail.Controls.Add(divRail);
            pnlRail.Controls.Add(tglProMode);
            pnlRail.Controls.Add(navSettings);
            pnlRail.Controls.Add(navDumper);
            pnlRail.Controls.Add(navTools);
            pnlRail.Controls.Add(navCodeLab);
            pnlRail.Controls.Add(navDissect);
            pnlRail.Controls.Add(navWatch);
            pnlRail.Controls.Add(navEasy);
            pnlRail.Dock = DockStyle.Left;
            pnlRail.Location = new Point(1, 45);
            pnlRail.Name = "pnlRail";
            pnlRail.Padding = new Padding(10, 12, 10, 12);
            pnlRail.Size = new Size(212, 734);
            pnlRail.TabIndex = 1;
            pnlRail.Paint += pnlRail_Paint;
            // 
            // bmacLink
            // 
            bmacLink.ActiveLinkColor = Color.FromArgb(224, 54, 70);
            bmacLink.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            bmacLink.BackColor = Color.Transparent;
            bmacLink.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold, GraphicsUnit.Point, 0);
            bmacLink.ForeColor = Color.FromArgb(224, 54, 70);
            bmacLink.LinkBehavior = LinkBehavior.HoverUnderline;
            bmacLink.LinkColor = Color.FromArgb(224, 54, 70);
            bmacLink.Location = new Point(10, 502);
            bmacLink.Name = "bmacLink";
            bmacLink.Size = new Size(192, 22);
            bmacLink.TabIndex = 26;
            bmacLink.TabStop = true;
            bmacLink.Text = "Click Here ↗";
            bmacLink.TextAlign = ContentAlignment.MiddleCenter;
            bmacLink.VisitedLinkColor = Color.FromArgb(164, 169, 182);
            bmacLink.LinkClicked += bmacLink_LinkClicked;
            // 
            // label2
            // 
            label2.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            label2.BackColor = Color.Transparent;
            label2.Font = new Font("Consolas", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            label2.ForeColor = Color.White;
            label2.Location = new Point(28, 478);
            label2.Name = "label2";
            label2.Size = new Size(156, 24);
            label2.TabIndex = 29;
            label2.Text = "To Buy Me a Coffee";
            label2.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // btDivider1
            // 
            btDivider1.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            btDivider1.BackColor = Color.Transparent;
            btDivider1.Location = new Point(10, 535);
            btDivider1.Name = "btDivider1";
            btDivider1.Size = new Size(192, 2);
            btDivider1.TabIndex = 27;
            // 
            // btnQuickSave
            // 
            btnQuickSave.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            btnQuickSave.BackColor = Color.Transparent;
            btnQuickSave.ChamferSize = 6;
            btnQuickSave.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnQuickSave.Icon = BTIcon.Save;
            btnQuickSave.Location = new Point(10, 684);
            btnQuickSave.Name = "btnQuickSave";
            btnQuickSave.Size = new Size(192, 34);
            btnQuickSave.TabIndex = 11;
            btnQuickSave.Text = "Save Table";
            btnQuickSave.Tone = BTButtonTone.Secondary;
            btnQuickSave.Click += btnQuickSave_Click;
            // 
            // lblRailInfo
            // 
            lblRailInfo.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            lblRailInfo.Font = new Font("Consolas", 8F);
            lblRailInfo.ForeColor = Color.FromArgb(108, 113, 128);
            lblRailInfo.Location = new Point(10, 622);
            lblRailInfo.Name = "lblRailInfo";
            lblRailInfo.Size = new Size(192, 52);
            lblRailInfo.TabIndex = 10;
            lblRailInfo.Text = "PID: --\r\nArch: --\r\nStats: 0 · Portable: 0";
            // 
            // bdgEngine
            // 
            bdgEngine.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            bdgEngine.BackColor = Color.Transparent;
            bdgEngine.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            bdgEngine.Location = new Point(10, 588);
            bdgEngine.Name = "bdgEngine";
            bdgEngine.Size = new Size(192, 26);
            bdgEngine.TabIndex = 9;
            bdgEngine.Text = "No engine";
            bdgEngine.Tone = BTBadgeTone.Neutral;
            // 
            // divRail
            // 
            divRail.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            divRail.BackColor = Color.Transparent;
            divRail.Location = new Point(10, 578);
            divRail.Name = "divRail";
            divRail.Size = new Size(192, 2);
            divRail.TabIndex = 8;
            // 
            // tglProMode
            // 
            tglProMode.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            tglProMode.BackColor = Color.Transparent;
            tglProMode.Checked = true;
            tglProMode.Font = new Font("Segoe UI", 8.75F);
            tglProMode.Label = "Pro Mode";
            tglProMode.Location = new Point(14, 546);
            tglProMode.Name = "tglProMode";
            tglProMode.Size = new Size(184, 24);
            tglProMode.TabIndex = 7;
            tglProMode.CheckedChanged += tglProMode_CheckedChanged;
            // 
            // navSettings
            // 
            navSettings.BackColor = Color.Transparent;
            navSettings.Code = "07";
            navSettings.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            navSettings.LinkedPanel = pnlPageSettings;
            navSettings.Location = new Point(10, 324);
            navSettings.Name = "navSettings";
            navSettings.Selected = false;
            navSettings.Size = new Size(192, 46);
            navSettings.SubLabel = "Profiles, Perf & VEH";
            navSettings.TabIndex = 6;
            navSettings.Text = "Settings";
            // 
            // navDumper
            // 
            navDumper.BackColor = Color.Transparent;
            navDumper.Code = "06";
            navDumper.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            navDumper.LinkedPanel = pnlPageDumper;
            navDumper.Location = new Point(10, 272);
            navDumper.Name = "navDumper";
            navDumper.Selected = false;
            navDumper.Size = new Size(192, 46);
            navDumper.SubLabel = "PE, Strings & Report";
            navDumper.TabIndex = 5;
            navDumper.Text = "Dumper";
            // 
            // navTools
            // 
            navTools.BackColor = Color.Transparent;
            navTools.Code = "05";
            navTools.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            navTools.LinkedPanel = pnlPageTools;
            navTools.Location = new Point(10, 220);
            navTools.Name = "navTools";
            navTools.Selected = false;
            navTools.Size = new Size(192, 46);
            navTools.SubLabel = "Ptrmaps, Caves & AOB";
            navTools.TabIndex = 4;
            navTools.Text = "Pointers & AOB";
            // 
            // navCodeLab
            // 
            navCodeLab.BackColor = Color.Transparent;
            navCodeLab.Code = "04";
            navCodeLab.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            navCodeLab.LinkedPanel = pnlPageCodeLab;
            navCodeLab.Location = new Point(10, 168);
            navCodeLab.Name = "navCodeLab";
            navCodeLab.Selected = false;
            navCodeLab.Size = new Size(192, 46);
            navCodeLab.SubLabel = "Writes, NOP & .CT ASM";
            navCodeLab.TabIndex = 3;
            navCodeLab.Text = "Code Lab";
            // 
            // navDissect
            // 
            navDissect.BackColor = Color.Transparent;
            navDissect.Code = "03";
            navDissect.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            navDissect.LinkedPanel = pnlPageDissect;
            navDissect.Location = new Point(10, 116);
            navDissect.Name = "navDissect";
            navDissect.Selected = false;
            navDissect.Size = new Size(192, 46);
            navDissect.SubLabel = "Struct Spy & Compare";
            navDissect.TabIndex = 2;
            navDissect.Text = "Dissector";
            // 
            // navWatch
            // 
            navWatch.BackColor = Color.Transparent;
            navWatch.Code = "02";
            navWatch.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            navWatch.LinkedPanel = pnlPageWatch;
            navWatch.Location = new Point(10, 64);
            navWatch.Name = "navWatch";
            navWatch.Selected = false;
            navWatch.Size = new Size(192, 46);
            navWatch.SubLabel = "Tables, Freeze & Keys";
            navWatch.TabIndex = 1;
            navWatch.Text = "Cheat Table";
            // 
            // navEasy
            // 
            navEasy.BackColor = Color.Transparent;
            navEasy.Code = "01";
            navEasy.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            navEasy.LinkedPanel = pnlPageEasy;
            navEasy.Location = new Point(10, 12);
            navEasy.Name = "navEasy";
            navEasy.Selected = false;
            navEasy.Size = new Size(192, 46);
            navEasy.SubLabel = "Guided / Formula / Bisect";
            navEasy.TabIndex = 0;
            navEasy.Text = "Easy Finder";
            // 
            // MainForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(11, 12, 16);
            ClientSize = new Size(1340, 780);
            Controls.Add(frameRoot);
            FormBorderStyle = FormBorderStyle.None;
            Icon = (Icon)resources.GetObject("$this.Icon");
            MinimumSize = new Size(1240, 740);
            Name = "MainForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "ByteTools | Modding Engine";
            FormClosing += MainForm_FormClosing;
            Load += MainForm_Load;
            LocationChanged += MainForm_LocationChanged;
            SizeChanged += MainForm_SizeChanged;
            frameRoot.ResumeLayout(false);
            pnlContent.ResumeLayout(false);
            pnlPages.ResumeLayout(false);
            pnlPageWatch.ResumeLayout(false);
            pnlWatchGridHost.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)gridWatch).EndInit();
            ctxGridWatch.ResumeLayout(false);
            pnlTableBar.ResumeLayout(false);
            pnlWatchTop.ResumeLayout(false);
            pnlPageEasy.ResumeLayout(false);
            pnlEasyResults.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)gridHits).EndInit();
            ctxGridHits.ResumeLayout(false);
            pnlHitActions.ResumeLayout(false);
            pnlBisectBar.ResumeLayout(false);
            pnlEasyControls.ResumeLayout(false);
            pnlPageCodeLab.ResumeLayout(false);
            pnlCodeBottom.ResumeLayout(false);
            pnlAaStudioHost.ResumeLayout(false);
            pnlAaStudioHost.PerformLayout();
            pnlAaBar.ResumeLayout(false);
            pnlCodeTraceHost.ResumeLayout(false);
            pnlCodeTraceHost.PerformLayout();
            pnlCodeHitsHost.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)gridCodeHits).EndInit();
            ctxGridCodeHits.ResumeLayout(false);
            pnlCodeTop.ResumeLayout(false);
            pnlPageDissect.ResumeLayout(false);
            pnlDissectUeContainer.ResumeLayout(false);
            pnlUeTreeHost.ResumeLayout(false);
            pnlUeTreeTop.ResumeLayout(false);
            pnlDissectUnityContainer.ResumeLayout(false);
            pnlUnityTreeHost.ResumeLayout(false);
            pnlUnityTreeTop.ResumeLayout(false);
            pnlDissectRawContainer.ResumeLayout(false);
            pnlDissectGridHost.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)gridDissect).EndInit();
            pnlDissectTop.ResumeLayout(false);
            pnlDissectModeBar.ResumeLayout(false);
            pnlPageSettings.ResumeLayout(false);
            pnlProfilesPanel.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)gridProfiles).EndInit();
            pnlProfileBar.ResumeLayout(false);
            pnlSettingsTabHost.ResumeLayout(false);
            pnlSettingsGeneral.ResumeLayout(false);
            pnlSettingsPerf.ResumeLayout(false);
            pnlSettingsVeh.ResumeLayout(false);
            pnlSettingsHotkeys.ResumeLayout(false);
            pnlSettingsHotkeys.PerformLayout();
            pnlSettingsTabBar.ResumeLayout(false);
            pnlPageTools.ResumeLayout(false);
            pnlAobPanel.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)gridAob).EndInit();
            pnlAobBar.ResumeLayout(false);
            pnlPtrPanel.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)gridPointers).EndInit();
            pnlRootAnchorBar.ResumeLayout(false);
            pnlPtrBar.ResumeLayout(false);
            pnlPageDumper.ResumeLayout(false);
            pnlDumpModulesHost.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)gridDumpModules).EndInit();
            pnlDumpTop.ResumeLayout(false);
            pnlStatusBar.ResumeLayout(false);
            pnlAttachBar.ResumeLayout(false);
            pnlRail.ResumeLayout(false);
            ResumeLayout(false);
        }

        private DataGridViewTextBoxColumn colCodeHitsCount;
        private DataGridViewTextBoxColumn colCodeHitsLocation;
        private DataGridViewTextBoxColumn colCodeHitsInstruction;
        private DataGridViewTextBoxColumn colCodeHitsBytes;
        private DataGridViewTextBoxColumn colCodeHitsBaseReg;
        private DataGridViewTextBoxColumn colCodeHitsOffset;
        private BTDivider btDivider1;
        private Label label2;
        private LinkLabel linkLabel1;
        private BTButton aboutButton;
        private LinkLabel bmacLink;
    }
}
