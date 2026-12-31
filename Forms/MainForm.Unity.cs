#nullable enable

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ByteTools_Modding_Engine.Core;
using ByteTools_Modding_Engine.Engine;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.Models;
using ByteTools_Modding_Engine.UI;

namespace ByteTools_Modding_Engine
{
    public partial class MainForm
    {
        private sealed class UnitySearchComboItem
        {
            public UnityLiveInstanceHit? LiveInstance { get; init; }
            public UnityLiveFieldHit? LiveField { get; init; }
            public UnitySingletonHit? Singleton { get; init; }
            public UnityClassInfo? ClassInfo { get; init; }
            public UnityGameObjectHit? GameObject { get; init; }
            public ulong ManagedAddress { get; init; }
            public ulong ClassAddress { get; init; }
            public string ComponentClassName { get; init; } = string.Empty;
            public string Display { get; init; } = string.Empty;

            public override string ToString() => Display;
        }

        private string _lastUnityPropQuery = string.Empty;
        private int _lastUnityPropMatchIdx = -1;

        private void SwitchDissectorToUnity()
        {
            btnModeUnityTree.Selected = true;
        }

        private void btnModeUnityTree_Click(object? sender, EventArgs e)
        {
            SwitchDissectorToUnity();
        }

        private async void btnUnityInitReflect_Click(object? sender, EventArgs e)
        {
            await InitializeUnityReflectionManualAsync();
        }

        private async void btnUnityInspectRoot_Click(object? sender, EventArgs e)
        {
            await OpenUnityTreeFromExpressionAsync(txtUnityRootExpr.Text);
        }

        private async void btnUnityLoadSingletons_Click(object? sender, EventArgs e)
        {
            await SearchUnityObjectsAsync(forceScopePrefix: "Singleton");
        }

        private async void btnUnityLoadScene_Click(object? sender, EventArgs e)
        {
            await SearchUnityObjectsAsync(forceScopePrefix: "Live Objects");
        }

        private void btnUnityRefreshTree_Click(object? sender, EventArgs e)
        {
            RefreshUnityTreeVisibleNodes(forceAllLoaded: true);
        }

        private void btnUnityOpenRaw_Click(object? sender, EventArgs e)
        {
            OpenSelectedUnityNodeInRawDissector();
        }

        private void btnUnityFindProp_Click(object? sender, EventArgs e)
        {
            FindNextUnityProperty();
        }

        private void btnUnityWriteVal_Click(object? sender, EventArgs e)
        {
            WriteSelectedUnityNodeValue();
        }

        private void btnUnityAddChain_Click(object? sender, EventArgs e)
        {
            AddSelectedUnityNodeToWatchTable();
        }

        private void btnUnityDumpClass_Click(object? sender, EventArgs e)
        {
            DumpSelectedUnityClassSource();
        }

        private async void btnUnityObjSearch_Click(object? sender, EventArgs e)
        {
            await SearchUnityObjectsAsync();
        }

        private async void btnUnityOpenSelectedObj_Click(object? sender, EventArgs e)
        {
            await OpenSelectedComboUnityObjectAsync();
        }

        private async void txtUnityRootExpr_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await OpenUnityTreeFromExpressionAsync(txtUnityRootExpr.Text);
            }
        }

        private void txtUnityPropFilter_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                FindNextUnityProperty();
            }
        }

        private void txtUnityEditVal_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                WriteSelectedUnityNodeValue();
            }
        }

        private async void txtUnityObjSearch_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SearchUnityObjectsAsync();
            }
        }

        private void treeUnityObjects_AfterSelect(object? sender, TreeViewEventArgs e)
        {
            if (!_uiReady) return;
            SyncUnityNodeEditor();
        }

        private async void btnDumpUnitySdk_Click(object? sender, EventArgs e)
        {
            await DumpUnitySdkFilesAsync();
        }

        private async void btnDumpUnityJson_Click(object? sender, EventArgs e)
        {
            await DumpUnityMappingsJsonAsync();
        }

        private async Task InitializeUnityReflectionManualAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            CancellationTokenSource cts = BeginOperation();
            try
            {
                SetStatus("PROBING UNITY MONO / IL2CPP METADATA & LIVE GC HEAP...", 20);

                bool ok = await _session.UnityAnchor.DiscoverAsync(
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
                    SetStatus(_session.UnityReflection.Layout.StatusMessage, 100);
                    SwitchDissectorToUnity();
                    PopulateUnitySingletonResults(string.Empty);

                    if (_session.ActiveProfile is not null && _session.ActiveProfile.Entries.Count > 0)
                    {
                        _session.HealActiveProfile();
                        RefreshWatchGrid();
                    }
                }
                else
                {
                    SetStatus($"UNITY REFLECTION FAILED: {_session.UnityReflection.Layout.StatusMessage}", 0);
                }
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"UNITY REFLECTION ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task OpenUnityObjectFromAddressAsync(ulong targetAddress)
        {
            if (!EnsureAttached() || targetAddress < 0x10000UL) return;

            if (!_session.UnityReflection.IsReady)
            {
                await InitializeUnityReflectionManualAsync();
                if (!_session.UnityReflection.IsReady) return;
            }

            SetStatus($"IDENTIFYING OWNING UNITY OBJECT FOR 0x{targetAddress:X}...", 35);

            UnityOwnerHit? owner = await Task.Run(() => _session.UnityReflection.FindOwningObject(targetAddress));
            if (owner is null)
            {
                SetStatus($"0x{targetAddress:X} DOES NOT LIE INSIDE A REFLECTED MANAGED UNITY OBJECT (TRY RAW STRUCT SPY / HEX VIEWER)", 0);
                return;
            }

            if (!tglProMode.Checked) tglProMode.Checked = true;
            navDissect.Selected = true;
            SwitchDissectorToUnity();

            string label = !string.IsNullOrWhiteSpace(owner.GameObjectName)
                ? $"{owner.GameObjectName} -> {owner.ClassFullName}"
                : owner.ClassFullName;

            txtUnityRootExpr.Text = !string.IsNullOrWhiteSpace(owner.AnchorKey)
                ? $"[{owner.AnchorKey}]"
                : $"0x{owner.InstanceAddress:X}";

            UnityTreeNode? root = _session.UnityReflection.BuildInstanceRootNode(
                owner.InstanceAddress,
                label,
                owner.AnchorKey,
                explicitClassAddress: owner.ClassAddress);

            if (root is null)
            {
                SetStatus($"COULD NOT BUILD UNITY TREE FOR OWNER 0x{owner.InstanceAddress:X}", 0);
                return;
            }

            DisplayUnityRootNode(root, $"FOUND OWNER: {owner.Summary}");
            SelectUnityFieldByAddress(targetAddress);
        }

        private void SelectUnityFieldByAddress(ulong targetAddress)
        {
            if (treeUnityObjects.Nodes.Count == 0) return;

            TreeNode? FindNode(TreeNodeCollection nodes, int depth)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    TreeNode tn = nodes[i];
                    if (tn.Tag is not UnityTreeNode m || m.VirtualKind != UnityVirtualNodeKind.None)
                        continue;

                    if (m.Address == targetAddress)
                        return tn;

                    if (depth < 3 && m.Kind == UnityFieldKind.Struct && m.CanExpand &&
                        targetAddress >= m.Address && targetAddress < m.Address + 0x400UL)
                    {
                        tn.Expand();
                        TreeNode? sub = FindNode(tn.Nodes, depth + 1);
                        if (sub is not null) return sub;
                    }
                }
                return null;
            }

            TreeNode rootTv = treeUnityObjects.Nodes[0];
            TreeNode? match = FindNode(rootTv.Nodes, 0);
            if (match is not null)
            {
                treeUnityObjects.SelectedNode = match;
                match.EnsureVisible();
                treeUnityObjects.Focus();
                SyncUnityNodeEditor();
            }
        }

        private async Task OpenUnityTreeFromExpressionAsync(string expr)
        {
            if (!EnsureAttached()) return;

            if (!_session.UnityReflection.IsReady)
            {
                await InitializeUnityReflectionManualAsync();
                if (!_session.UnityReflection.IsReady) return;
            }

            string clean = (expr ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(clean))
            {
                SetStatus("ENTER A UNITY ANCHOR ([UNITY:Singleton:...], [UNITY:GO:...]) OR LIVE OBJECT HEX ADDRESS", 0);
                return;
            }

            if (clean.Trim('[', ']').StartsWith("UNITY:Static:", StringComparison.OrdinalIgnoreCase))
            {
                string clsName = clean.Trim('[', ']').Substring("UNITY:Static:".Length).Trim();
                UnityClassInfo? staticCls = _session.UnityReflection.Metadata.FindClass(clsName);
                if (staticCls is null)
                {
                    SetStatus($"UNITY CLASS '{clsName}' NOT FOUND", 0);
                    return;
                }

                UnityTreeNode? staticRoot = _session.UnityReflection.BuildStaticClassRootNode(staticCls);
                if (staticRoot is null)
                {
                    SetStatus($"STATIC FIELD BLOCK FOR '{clsName}' IS NOT INITIALIZED YET", 0);
                    return;
                }

                DisplayUnityRootNode(staticRoot, $"OPENED STATIC CLASS {staticCls.FullName} @ 0x{staticRoot.Address:X}");
                return;
            }

            if (!_session.ResolveAddressExpression(
                clean,
                out ulong addr,
                out string anchorKey,
                out string modName,
                out ulong modOff,
                out bool reqDeref))
            {
                SetStatus($"COULD NOT RESOLVE '{clean}' (TRY [UNITY:Singleton:...], [UNITY:Heap:Class], OR HEX)", 0);
                return;
            }

            UnityTreeNode? rootModel = _session.UnityReflection.BuildInstanceRootNode(
                addr, clean, anchorKey, modName, modOff, reqDeref);

            if (rootModel is null)
            {
                await OpenUnityObjectFromAddressAsync(addr);
                return;
            }

            DisplayUnityRootNode(rootModel, $"OPENED UNITY TREE AT {clean} -> 0x{addr:X} ({rootModel.OwnerClassName})");
        }

        private void DisplayUnityRootNode(UnityTreeNode rootModel, string statusMsg)
        {
            SwitchDissectorToUnity();
            treeUnityObjects.BeginUpdate();
            try
            {
                treeUnityObjects.Nodes.Clear();
                TreeNode rootTv = CreateUnityWinFormsTreeNode(rootModel);
                treeUnityObjects.Nodes.Add(rootTv);
                rootTv.Expand();
                treeUnityObjects.SelectedNode = rootTv;
            }
            finally
            {
                treeUnityObjects.EndUpdate();
            }

            _lastUnityPropQuery = string.Empty;
            _lastUnityPropMatchIdx = -1;
            SyncUnityNodeEditor();
            SetStatus(statusMsg, 100);
        }

        private void DisplayUnityNodeCollection(List<UnityTreeNode> roots, string statusMsg)
        {
            SwitchDissectorToUnity();
            treeUnityObjects.BeginUpdate();
            try
            {
                treeUnityObjects.Nodes.Clear();
                for (int i = 0; i < roots.Count; i++)
                    treeUnityObjects.Nodes.Add(CreateUnityWinFormsTreeNode(roots[i]));

                if (treeUnityObjects.Nodes.Count == 1)
                {
                    treeUnityObjects.Nodes[0].Expand();
                    treeUnityObjects.SelectedNode = treeUnityObjects.Nodes[0];
                }
                else if (treeUnityObjects.Nodes.Count > 0)
                {
                    treeUnityObjects.SelectedNode = treeUnityObjects.Nodes[0];
                }
            }
            finally
            {
                treeUnityObjects.EndUpdate();
            }

            _lastUnityPropQuery = string.Empty;
            _lastUnityPropMatchIdx = -1;
            SyncUnityNodeEditor();
            SetStatus(statusMsg, roots.Count > 0 ? 100 : 0);
        }

        private TreeNode CreateUnityWinFormsTreeNode(UnityTreeNode model)
        {
            var tn = new TreeNode(model.FormatTreeText()) { Tag = model };
            ApplyUnityTreeNodeColor(tn, model);

            if (model.CanExpand)
                tn.Nodes.Add(new TreeNode("Loading...") { Tag = null });

            return tn;
        }

        private static void ApplyUnityTreeNodeColor(TreeNode tn, UnityTreeNode model)
        {
            if (model.VirtualKind != UnityVirtualNodeKind.None)
            {
                tn.ForeColor = Color.FromArgb(120, 220, 255);
                return;
            }

            if (model.IsDestroyedUnityObject)
            {
                tn.ForeColor = BTPalette.TextDim;
                return;
            }

            if (model.Kind == UnityFieldKind.Bool)
            {
                tn.ForeColor = model.ValueText.StartsWith("1", StringComparison.Ordinal)
                    ? BTPalette.Emerald
                    : BTPalette.Amber;
            }
            else if (model.Kind is UnityFieldKind.Class or UnityFieldKind.Array or UnityFieldKind.List or UnityFieldKind.Dictionary)
            {
                tn.ForeColor = model.CanExpand ? BTPalette.ScarletRed : BTPalette.TextDim;
            }
            else if (model.Kind == UnityFieldKind.Struct)
            {
                tn.ForeColor = Color.FromArgb(196, 174, 255);
            }
            else if (model.Kind == UnityFieldKind.String)
            {
                tn.ForeColor = Color.FromArgb(180, 224, 188);
            }
            else
            {
                tn.ForeColor = BTPalette.Text;
            }
        }

        private void OnUnityTreeBeforeExpand(object? sender, TreeViewCancelEventArgs e)
        {
            if (e.Node?.Tag is not UnityTreeNode uNode || uNode.ChildrenLoaded)
                return;

            List<UnityTreeNode> children = _session.UnityReflection.ExpandNode(uNode, maxArrayElements: 128);

            treeUnityObjects.BeginUpdate();
            try
            {
                e.Node.Text = uNode.FormatTreeText();
                e.Node.Nodes.Clear();
                if (children.Count == 0)
                {
                    e.Node.Nodes.Add(new TreeNode("(No reflected fields / empty)")
                    {
                        ForeColor = BTPalette.TextDim,
                        Tag = null
                    });
                }
                else
                {
                    for (int i = 0; i < children.Count; i++)
                        e.Node.Nodes.Add(CreateUnityWinFormsTreeNode(children[i]));
                }
            }
            finally
            {
                treeUnityObjects.EndUpdate();
            }
        }

        private void OnUnityTreeNodeDoubleClick(object? sender, TreeNodeMouseClickEventArgs e)
        {
            if (e.Node?.Tag is not UnityTreeNode uNode || uNode.VirtualKind != UnityVirtualNodeKind.None)
                return;

            if (uNode.Kind == UnityFieldKind.Bool && uNode.IsEditable)
            {
                treeUnityObjects.SelectedNode = e.Node;
                WriteSelectedUnityNodeValue("flip");
                return;
            }

            if (uNode.IsEditable)
            {
                txtUnityEditVal.Inner.Focus();
                txtUnityEditVal.Inner.SelectAll();
            }
        }

        private void SyncUnityNodeEditor()
        {
            if (treeUnityObjects.SelectedNode?.Tag is not UnityTreeNode node)
            {
                txtUnityEditVal.Enabled = false;
                btnUnityWriteVal.Enabled = false;
                lblUnityNodeInfo.Text = "SELECT A NODE";
                return;
            }

            _session.UnityReflection.RefreshNodeValue(node);
            treeUnityObjects.SelectedNode.Text = node.FormatTreeText();
            ApplyUnityTreeNodeColor(treeUnityObjects.SelectedNode, node);

            bool canEdit = node.IsEditable && node.VirtualKind == UnityVirtualNodeKind.None;
            txtUnityEditVal.Enabled = canEdit;
            btnUnityWriteVal.Enabled = canEdit;

            if (canEdit && node.Kind == UnityFieldKind.Bool)
                txtUnityEditVal.Text = node.ValueText.StartsWith("1", StringComparison.Ordinal) ? "1" : "0";
            else if (canEdit)
                txtUnityEditVal.Text = node.ValueText;
            else
                txtUnityEditVal.Text = string.Empty;

            string tag = node.IsDestroyedUnityObject
                ? "DESTROYED "
                : (node.IsStaticField ? "STATIC " : string.Empty);
            lblUnityNodeInfo.Text = $"{tag}0x{node.Address:X} | {node.OwnerClassName}";
        }

        private void WriteSelectedUnityNodeValue(string? overrideText = null)
        {
            if (!EnsureAttached() || treeUnityObjects.SelectedNode?.Tag is not UnityTreeNode node)
                return;

            string val = overrideText ?? txtUnityEditVal.Text;
            bool ok = _session.UnityReflection.WriteNodeValue(node, val, _session.EditHistory, out string msg);

            treeUnityObjects.SelectedNode.Text = node.FormatTreeText();
            ApplyUnityTreeNodeColor(treeUnityObjects.SelectedNode, node);
            SyncUnityNodeEditor();
            UpdateUndoButtons();
            SetStatus(msg, ok ? 100 : 0);
        }

        private void RefreshUnityTreeVisibleNodes(bool forceAllLoaded)
        {
            if (!_session.UnityReflection.IsReady || treeUnityObjects.Nodes.Count == 0) return;

            bool anyChanged = false;
            void Walk(TreeNodeCollection nodes)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    TreeNode tn = nodes[i];
                    if (tn.Tag is UnityTreeNode model &&
                        model.VirtualKind == UnityVirtualNodeKind.None &&
                        (forceAllLoaded || tn.IsVisible))
                    {
                        bool couldExpandBefore = model.CanExpand;
                        _session.UnityReflection.RefreshNodeValue(model);
                        string nextText = model.FormatTreeText();

                        if (tn.Text != nextText)
                        {
                            if (!anyChanged)
                            {
                                treeUnityObjects.BeginUpdate();
                                anyChanged = true;
                            }
                            tn.Text = nextText;
                            ApplyUnityTreeNodeColor(tn, model);
                        }

                        if (!couldExpandBefore && model.CanExpand && !model.ChildrenLoaded && tn.Nodes.Count == 0)
                        {
                            if (!anyChanged)
                            {
                                treeUnityObjects.BeginUpdate();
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
                Walk(treeUnityObjects.Nodes);
            }
            finally
            {
                if (anyChanged) treeUnityObjects.EndUpdate();
            }
        }

        private void FindNextUnityProperty()
        {
            string query = txtUnityPropFilter.Text.Trim();
            if (string.IsNullOrEmpty(query) || treeUnityObjects.Nodes.Count == 0)
            {
                SetStatus("EXPAND A UNITY OBJECT AND TYPE A FIELD NAME (E.G. godMode, health)", 0);
                return;
            }

            var matches = new List<TreeNode>();
            void Collect(TreeNodeCollection nodes)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    TreeNode tn = nodes[i];
                    if (tn.Tag is UnityTreeNode m &&
                        (m.Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                         m.DisplayLabel.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                         m.TypeLabel.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                         m.OwnerClassName.Contains(query, StringComparison.OrdinalIgnoreCase)))
                    {
                        matches.Add(tn);
                    }
                    if (tn.Nodes.Count > 0) Collect(tn.Nodes);
                }
            }

            Collect(treeUnityObjects.Nodes);

            if (matches.Count == 0)
            {
                SetStatus($"NO LOADED FIELD MATCHED '{query}' (EXPAND PARENT OBJECTS FIRST OR USE 'LIVE FIELDS' SCOPE)", 0);
                return;
            }

            if (!query.Equals(_lastUnityPropQuery, StringComparison.OrdinalIgnoreCase))
            {
                _lastUnityPropQuery = query;
                _lastUnityPropMatchIdx = 0;
            }
            else
            {
                _lastUnityPropMatchIdx = (_lastUnityPropMatchIdx + 1) % matches.Count;
            }

            TreeNode hit = matches[_lastUnityPropMatchIdx];
            treeUnityObjects.SelectedNode = hit;
            hit.EnsureVisible();
            treeUnityObjects.Focus();
            SetStatus($"MATCH {_lastUnityPropMatchIdx + 1}/{matches.Count}: {hit.Text}", 100);
        }

        private async Task SearchUnityObjectsAsync(string? forceScopePrefix = null)
        {
            if (!EnsureAttached() || _opRunning) return;

            if (!_session.UnityReflection.IsReady)
            {
                await InitializeUnityReflectionManualAsync();
                if (!_session.UnityReflection.IsReady) return;
            }

            if (!string.IsNullOrWhiteSpace(forceScopePrefix))
            {
                for (int i = 0; i < cmbUnitySearchScope.Items.Count; i++)
                {
                    string itemTxt = cmbUnitySearchScope.Items[i]?.ToString() ?? string.Empty;
                    if (itemTxt.StartsWith(forceScopePrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        cmbUnitySearchScope.SelectedIndex = i;
                        break;
                    }
                }
            }

            string scopeText = cmbUnitySearchScope.SelectedItem?.ToString() ?? "Live Objects";
            string query = txtUnityObjSearch.Text.Trim();

            CancellationTokenSource cts = BeginOperation();
            try
            {
                if (scopeText.StartsWith("Live Field", StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus(
                        string.IsNullOrEmpty(query)
                            ? "SCANNING LIVE UNITY OBJECTS FOR STAT & CHEAT FIELDS..."
                            : $"SEARCHING LIVE UNITY FIELDS FOR '{query}'...",
                        35);

                    List<UnityLiveFieldHit> hits = await Task.Run(
                        () => _session.UnityReflection.SearchLiveFields(query, maxResults: 300, cts.Token),
                        cts.Token);

                    cmbUnityObjResults.Items.Clear();
                    var fieldNodes = new List<UnityTreeNode>(hits.Count);

                    for (int i = 0; i < hits.Count; i++)
                    {
                        UnityLiveFieldHit h = hits[i];
                        cmbUnityObjResults.Items.Add(new UnitySearchComboItem
                        {
                            LiveField = h,
                            Display = h.DisplayText
                        });
                        fieldNodes.Add(_session.UnityReflection.BuildLiveFieldLeafNode(h));
                    }

                    if (cmbUnityObjResults.Items.Count > 0) cmbUnityObjResults.SelectedIndex = 0;
                    DisplayUnityNodeCollection(
                        fieldNodes,
                        fieldNodes.Count > 0
                            ? $"FOUND {fieldNodes.Count} LIVE FIELD(S) - EDIT DIRECTLY, OR CLICK 'OPEN OBJECT' FOR FULL CLASS"
                            : $"NO LIVE FIELDS MATCHED '{(string.IsNullOrEmpty(query) ? "CHEAT/STAT KEYWORDS" : query)}'");
                }
                else if (scopeText.StartsWith("Live", StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus(
                        string.IsNullOrEmpty(query)
                            ? "SCANNING LIVE UNITY GC HEAP INSTANCES..."
                            : $"SCANNING LIVE UNITY OBJECTS FOR '{query}'...",
                        35);

                    List<UnityLiveInstanceHit> hits = await Task.Run(
                        () => _session.UnityReflection.ScanLiveInstances(query, maxInstances: 2500, includeDestroyed: false, cts.Token),
                        cts.Token);

                    cmbUnityObjResults.Items.Clear();
                    var treeRoots = new List<UnityTreeNode>(Math.Min(hits.Count, 400));

                    for (int i = 0; i < hits.Count; i++)
                    {
                        UnityLiveInstanceHit h = hits[i];
                        if (i < 500)
                        {
                            cmbUnityObjResults.Items.Add(new UnitySearchComboItem
                            {
                                LiveInstance = h,
                                Display = h.DisplayText
                            });
                        }

                        if (treeRoots.Count < 400)
                        {
                            string label = !string.IsNullOrWhiteSpace(h.GameObjectName)
                                ? $"{h.GameObjectName} -> {h.ClassName}"
                                : h.ClassFullName;

                            UnityTreeNode? root = _session.UnityReflection.BuildInstanceRootNode(
                                h.InstanceAddress,
                                label,
                                h.AnchorKey,
                                explicitClassAddress: h.ClassAddress);

                            if (root is not null) treeRoots.Add(root);
                        }
                    }

                    if (cmbUnityObjResults.Items.Count > 0) cmbUnityObjResults.SelectedIndex = 0;
                    UpdateAnchorStatusMeta();
                    UpdateUeReflectionStatusBadge();
                    DisplayUnityNodeCollection(
                        treeRoots,
                        hits.Count > treeRoots.Count
                            ? $"SHOWING TOP {treeRoots.Count} OF {hits.Count:N0} LIVE UNITY OBJECT(S) (FILTER TO NARROW)"
                            : $"LOADED {treeRoots.Count:N0} LIVE UNITY OBJECT(S) FROM GC HEAP");
                }
                else if (scopeText.StartsWith("Singleton", StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus("SCANNING LIVE UNITY SINGLETONS...", 40);
                    List<UnitySingletonHit> hits = await Task.Run(() =>
                    {
                        _session.UnityReflection.DiscoverSingletons(2000, includeStaticOnly: false, cts.Token);
                        return _session.UnityReflection.SearchSingletons(query, 500);
                    }, cts.Token);

                    cmbUnityObjResults.Items.Clear();
                    var treeRoots = new List<UnityTreeNode>(hits.Count);

                    foreach (UnitySingletonHit s in hits)
                    {
                        cmbUnityObjResults.Items.Add(new UnitySearchComboItem
                        {
                            Singleton = s,
                            Display = s.DisplayText
                        });

                        UnityTreeNode? root = _session.UnityReflection.BuildInstanceRootNode(
                            s.InstanceAddress,
                            $"{s.ClassFullName}.{s.FieldName}",
                            s.AnchorKey,
                            explicitClassAddress: s.ClassAddress);

                        if (root is not null) treeRoots.Add(root);
                    }

                    if (cmbUnityObjResults.Items.Count > 0) cmbUnityObjResults.SelectedIndex = 0;
                    UpdateAnchorStatusMeta();
                    DisplayUnityNodeCollection(
                        treeRoots,
                        treeRoots.Count > 0
                            ? $"LOADED {treeRoots.Count} LIVE UNITY SINGLETON(S)"
                            : "NO LIVE STATIC SINGLETONS FOUND (SWITCH TO 'LIVE OBJECTS' OR 'LIVE FIELDS')");
                }
                else if (scopeText.StartsWith("Scene", StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus("WALKING UNITY SCENE GAMEOBJECTMANAGER...", 40);
                    List<UnityGameObjectHit> gos = await Task.Run(() =>
                    {
                        if (_session.UnityReflection.Layout.GameObjectManagerAddress < 0x10000UL)
                            _session.UnityReflection.ProbeGameObjectManager(cts.Token);
                        return _session.UnityReflection.SearchGameObjects(query, 250, cts.Token);
                    }, cts.Token);

                    cmbUnityObjResults.Items.Clear();
                    var treeRoots = new List<UnityTreeNode>();

                    foreach (UnityGameObjectHit go in gos)
                    {
                        foreach (var (mAddr, cAddr, cName) in go.Components)
                        {
                            cmbUnityObjResults.Items.Add(new UnitySearchComboItem
                            {
                                GameObject = go,
                                ManagedAddress = mAddr,
                                ClassAddress = cAddr,
                                ComponentClassName = cName,
                                Display = $"0x{mAddr:X}  |  {go.Name} -> {cName}"
                            });

                            string anchorKey = $"UNITY:GO:{go.Name}.{cName}";
                            UnityTreeNode? root = _session.UnityReflection.BuildInstanceRootNode(
                                mAddr, $"{go.Name} -> {cName}", anchorKey, explicitClassAddress: cAddr);
                            if (root is not null) treeRoots.Add(root);
                        }
                    }

                    if (cmbUnityObjResults.Items.Count > 0) cmbUnityObjResults.SelectedIndex = 0;
                    if (treeRoots.Count > 0)
                        DisplayUnityNodeCollection(treeRoots, $"LOADED {treeRoots.Count} SCENE SCRIPT(S) ACROSS {gos.Count} GAMEOBJECT(S)");
                    else
                        SetStatus("NO SCENE GOM SCRIPTS FOUND ON THIS BUILD - USE 'LIVE OBJECTS' (ZERO-AOB GC HEAP SCAN)", 0);
                }
                else
                {
                    SetStatus($"SEARCHING UNITY CLASSES FOR '{(string.IsNullOrEmpty(query) ? "*" : query)}'...", 40);
                    List<UnityClassInfo> classes = await Task.Run(
                        () => _session.UnityReflection.Metadata.SearchClasses(query, 250, gameScriptsFirst: true),
                        cts.Token);

                    cmbUnityObjResults.Items.Clear();
                    var treeRoots = new List<UnityTreeNode>();

                    foreach (UnityClassInfo c in classes)
                    {
                        string tag = c.ClassAddress >= 0x10000UL ? $"0x{c.ClassAddress:X}" : "META";
                        cmbUnityObjResults.Items.Add(new UnitySearchComboItem
                        {
                            ClassInfo = c,
                            Display = $"{tag}  |  {c.AssemblyName}  |  {c.FullName}"
                        });

                        if (treeRoots.Count < 100 && c.ClassAddress >= 0x10000UL)
                        {
                            UnityTreeNode? staticRoot = _session.UnityReflection.BuildStaticClassRootNode(c);
                            if (staticRoot is not null) treeRoots.Add(staticRoot);
                        }
                    }

                    if (cmbUnityObjResults.Items.Count > 0) cmbUnityObjResults.SelectedIndex = 0;
                    if (treeRoots.Count > 0)
                        DisplayUnityNodeCollection(treeRoots, $"FOUND {classes.Count} CLASS(ES) ({treeRoots.Count} WITH LIVE STATIC BLOCKS)");
                    else
                        SetStatus($"FOUND {classes.Count} CLASS(ES) IN DROPDOWN (USE DUMP CLASS .CS OR SWITCH TO LIVE OBJECTS)", classes.Count > 0 ? 100 : 0);
                }
            }
            catch (OperationCanceledException)
            {
                SetStatus("UNITY SEARCH CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"UNITY SEARCH ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private void PopulateUnitySingletonResults(string query)
        {
            List<UnityLiveInstanceHit> liveHits = _session.UnityReflection.GetCachedLiveInstances(query, maxResults: 400);
            cmbUnityObjResults.Items.Clear();
            var roots = new List<UnityTreeNode>();

            if (liveHits.Count > 0)
            {
                if (cmbUnitySearchScope.Items.Count > 0)
                    cmbUnitySearchScope.SelectedIndex = 0;

                for (int i = 0; i < liveHits.Count; i++)
                {
                    UnityLiveInstanceHit h = liveHits[i];
                    cmbUnityObjResults.Items.Add(new UnitySearchComboItem
                    {
                        LiveInstance = h,
                        Display = h.DisplayText
                    });

                    string label = !string.IsNullOrWhiteSpace(h.GameObjectName)
                        ? $"{h.GameObjectName} -> {h.ClassName}"
                        : h.ClassFullName;

                    UnityTreeNode? root = _session.UnityReflection.BuildInstanceRootNode(
                        h.InstanceAddress, label, h.AnchorKey, explicitClassAddress: h.ClassAddress);
                    if (root is not null) roots.Add(root);
                }
            }
            else
            {
                List<UnitySingletonHit> singHits = _session.UnityReflection.SearchSingletons(query, 300);
                foreach (UnitySingletonHit s in singHits)
                {
                    cmbUnityObjResults.Items.Add(new UnitySearchComboItem
                    {
                        Singleton = s,
                        Display = s.DisplayText
                    });

                    UnityTreeNode? root = _session.UnityReflection.BuildInstanceRootNode(
                        s.InstanceAddress, $"{s.ClassFullName}.{s.FieldName}", s.AnchorKey, explicitClassAddress: s.ClassAddress);
                    if (root is not null) roots.Add(root);
                }
            }

            if (cmbUnityObjResults.Items.Count > 0) cmbUnityObjResults.SelectedIndex = 0;

            treeUnityObjects.BeginUpdate();
            try
            {
                treeUnityObjects.Nodes.Clear();
                for (int i = 0; i < roots.Count; i++)
                    treeUnityObjects.Nodes.Add(CreateUnityWinFormsTreeNode(roots[i]));
            }
            finally
            {
                treeUnityObjects.EndUpdate();
            }
        }

        private Task OpenSelectedComboUnityObjectAsync()
        {
            if (cmbUnityObjResults.SelectedItem is not UnitySearchComboItem item)
            {
                SetStatus("SEARCH AND SELECT A UNITY OBJECT FIRST", 0);
                return Task.CompletedTask;
            }

            OpenUnityItemFromCombo(item);
            return Task.CompletedTask;
        }

        private void OpenUnityItemFromCombo(UnitySearchComboItem? item)
        {
            if (item is null) return;

            if (item.LiveField is not null)
            {
                UnityLiveFieldHit f = item.LiveField;
                string label = !string.IsNullOrWhiteSpace(f.GameObjectName)
                    ? $"{f.GameObjectName} -> {f.ClassFullName}"
                    : f.ClassFullName;

                txtUnityRootExpr.Text = !string.IsNullOrWhiteSpace(f.AnchorKey)
                    ? $"[{f.AnchorKey}]"
                    : $"0x{f.InstanceAddress:X}";

                UnityTreeNode? root = _session.UnityReflection.BuildInstanceRootNode(
                    f.InstanceAddress, label, f.AnchorKey, explicitClassAddress: f.ClassAddress);

                if (root is not null)
                {
                    DisplayUnityRootNode(root, $"OPENED OWNER {label} -> .{f.FieldDisplayName}");
                    SelectUnityFieldByAddress(f.FieldAddress);
                }
                else
                {
                    SetStatus("OWNING INSTANCE IS NO LONGER READABLE", 0);
                }
                return;
            }

            if (item.LiveInstance is not null)
            {
                UnityLiveInstanceHit h = item.LiveInstance;
                string label = !string.IsNullOrWhiteSpace(h.GameObjectName)
                    ? $"{h.GameObjectName} -> {h.ClassName}"
                    : h.ClassFullName;
                txtUnityRootExpr.Text = !string.IsNullOrWhiteSpace(h.AnchorKey)
                    ? $"[{h.AnchorKey}]"
                    : $"0x{h.InstanceAddress:X}";

                UnityTreeNode? root = _session.UnityReflection.BuildInstanceRootNode(
                    h.InstanceAddress, label, h.AnchorKey, explicitClassAddress: h.ClassAddress);

                if (root is not null)
                    DisplayUnityRootNode(root, $"OPENED LIVE OBJECT {label} @ 0x{h.InstanceAddress:X}");
                else
                    SetStatus("SELECTED LIVE OBJECT IS NO LONGER READABLE", 0);
                return;
            }

            if (item.Singleton is not null)
            {
                UnitySingletonHit s = item.Singleton;
                txtUnityRootExpr.Text = $"[{s.AnchorKey}]";

                if (s.IsStaticClass)
                {
                    UnityClassInfo? cls = _session.UnityReflection.Metadata.GetClassByAddress(s.ClassAddress);
                    UnityTreeNode? root = cls is not null ? _session.UnityReflection.BuildStaticClassRootNode(cls) : null;
                    if (root is not null)
                        DisplayUnityRootNode(root, $"OPENED STATIC CLASS {s.ClassFullName} @ 0x{root.Address:X}");
                    else
                        SetStatus($"STATIC BLOCK FOR '{s.ClassFullName}' IS UNAVAILABLE", 0);
                    return;
                }

                ulong liveAddr = _session.UnityReflection.TryResolveAnchor(s.AnchorKey, out ulong resolved)
                    ? resolved
                    : s.InstanceAddress;

                UnityTreeNode? instRoot = _session.UnityReflection.BuildInstanceRootNode(
                    liveAddr, $"{s.ClassFullName}.{s.FieldName}", s.AnchorKey, explicitClassAddress: s.ClassAddress);

                if (instRoot is not null)
                    DisplayUnityRootNode(instRoot, $"OPENED SINGLETON [{s.AnchorKey}] -> 0x{liveAddr:X}");
                else
                    SetStatus($"SINGLETON '{s.AnchorKey}' IS NULL OR UNREADABLE", 0);
                return;
            }

            if (item.GameObject is not null && item.ManagedAddress >= 0x10000UL)
            {
                string anchorKey = $"UNITY:GO:{item.GameObject.Name}.{item.ComponentClassName}";
                txtUnityRootExpr.Text = $"[{anchorKey}]";

                UnityTreeNode? goRoot = _session.UnityReflection.BuildInstanceRootNode(
                    item.ManagedAddress,
                    $"{item.GameObject.Name} -> {item.ComponentClassName}",
                    anchorKey,
                    explicitClassAddress: item.ClassAddress);

                if (goRoot is not null)
                    DisplayUnityRootNode(goRoot, $"OPENED SCENE SCRIPT {item.GameObject.Name} -> {item.ComponentClassName} @ 0x{item.ManagedAddress:X}");
                else
                    SetStatus("SELECTED SCENE SCRIPT INSTANCE IS NO LONGER VALID", 0);
                return;
            }

            if (item.ClassInfo is not null)
            {
                UnityClassInfo cls = item.ClassInfo;
                UnityTreeNode? staticRoot = _session.UnityReflection.BuildStaticClassRootNode(cls);
                if (staticRoot is not null)
                {
                    txtUnityRootExpr.Text = $"[UNITY:Static:{cls.FullName}]";
                    DisplayUnityRootNode(staticRoot, $"OPENED STATIC FIELDS OF {cls.FullName} @ 0x{staticRoot.Address:X}");
                }
                else
                {
                    SetStatus($"'{cls.FullName}' HAS NO LIVE STATIC BLOCK - SWITCH TO LIVE OBJECTS OR DUMP CLASS .CS", 0);
                }
            }
        }

        private void AddSelectedUnityNodeToWatchTable()
        {
            if (!EnsureAttached() || treeUnityObjects.SelectedNode?.Tag is not UnityTreeNode node)
            {
                SetStatus("SELECT A FIELD NODE IN THE UNITY TREE FIRST", 0);
                return;
            }

            if (node.VirtualKind != UnityVirtualNodeKind.None || node.Address < 0x10000UL)
            {
                SetStatus("SELECT A REAL FIELD NODE (NOT A VIRTUAL GROUP)", 0);
                return;
            }

            _session.EnsureProfileCreated();
            _session.UnityReflection.RefreshNodeValue(node);

            ScanValueType vt = node.FieldMeta?.ToScanValueType() ?? ScanValueType.Int32;
            string curVal = node.Kind == UnityFieldKind.Bool
                ? (node.ValueText.StartsWith("1", StringComparison.Ordinal) ? "1" : "0")
                : node.ValueText;

            PointerChain? chain = node.BuildPointerChain();
            string cleanLabel = !string.IsNullOrWhiteSpace(node.DisplayLabel)
                ? node.DisplayLabel.Replace(" [prop]", string.Empty, StringComparison.Ordinal)
                : UnityFieldMeta.FormatBackingFieldName(node.Label);

            var entry = new WatchEntry
            {
                Group = string.IsNullOrWhiteSpace(node.OwnerClassName) ? "Unity" : node.OwnerClassName,
                Label = cleanLabel,
                ValueType = vt,
                CurrentAddress = node.Address,
                CurrentValue = curVal,
                FrozenValue = curVal,
                ReflectionPath = BuildFullUnityTreePath(treeUnityObjects.SelectedNode),
                Verified = true,
                MinSanity = node.Kind == UnityFieldKind.Bool ? 0 : -1000000,
                MaxSanity = node.Kind == UnityFieldKind.Bool ? 1 : 100000000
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

            string chainNote = entry.HasAnchoredReflectionPath ? $"  |  SELF-HEALING REFLECTION: {entry.ReflectionPath}" : (chain is not null ? $"  |  CHAIN: {chain.FormatChain()}" : "  |  RAW ADDRESS (RUN AUTO PERSIST)");
            SetStatus($"ADDED '{entry.Label}' TO CHEAT TABLE{chainNote}", 100);
        }

        private static string BuildFullUnityTreePath(TreeNode node)
        {
            var parts = new List<string>();
            TreeNode? cur = node;
            string rootAnchor = string.Empty;

            while (cur is not null)
            {
                if (cur.Tag is UnityTreeNode m)
                {
                    if (m.VirtualKind == UnityVirtualNodeKind.StaticFields)
                    {
                        if (!string.IsNullOrWhiteSpace(m.RootAnchorKey))
                            rootAnchor = m.RootAnchorKey;
                        break;
                    }

                    if (m.VirtualKind == UnityVirtualNodeKind.GameObjectComponents)
                        break;

                    bool isInstanceRoot = m.FieldMeta is null && !m.IsArrayElement;
                    if (isInstanceRoot)
                    {
                        if (!string.IsNullOrWhiteSpace(m.RootAnchorKey))
                            rootAnchor = m.RootAnchorKey;
                        else
                            parts.Add(string.IsNullOrWhiteSpace(m.DisplayLabel) ? m.Label : m.DisplayLabel);
                        break;
                    }

                    parts.Add(m.Label);

                    if (cur.Parent is null && !string.IsNullOrWhiteSpace(m.RootAnchorKey))
                        rootAnchor = m.RootAnchorKey;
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

        private void OpenSelectedUnityNodeInRawDissector()
        {
            if (!EnsureAttached() || treeUnityObjects.SelectedNode?.Tag is not UnityTreeNode node)
            {
                SetStatus("SELECT A NODE IN THE UNITY TREE FIRST", 0);
                return;
            }

            ulong target = node.DerefObjectAddress >= 0x10000UL ? node.DerefObjectAddress : node.Address;
            if (target < 0x10000UL) return;

            JumpToDissector(target);
        }

        private void DumpSelectedUnityClassSource()
        {
            if (!EnsureAttached() || !_session.UnityReflection.IsReady)
            {
                SetStatus("INITIALIZE UNITY REFLECTION FIRST", 0);
                return;
            }

            UnityClassInfo? cls = null;

            if (treeUnityObjects.SelectedNode?.Tag is UnityTreeNode node)
            {
                ulong clsAddr = node.ClassMetaAddress;
                if (clsAddr < 0x10000UL && node.DerefObjectAddress >= 0x10000UL)
                    clsAddr = _session.UnityReflection.Metadata.ReadObjectClassAddress(node.DerefObjectAddress);
                if (clsAddr < 0x10000UL && node.Address >= 0x10000UL)
                    clsAddr = _session.UnityReflection.Metadata.ReadObjectClassAddress(node.Address);

                if (clsAddr >= 0x10000UL)
                    cls = _session.UnityReflection.Metadata.GetClassByAddress(clsAddr);
                cls ??= _session.UnityReflection.Metadata.GetClassByTypeDefIndex(node.TypeDefIndex);
                cls ??= _session.UnityReflection.Metadata.FindClass(node.OwnerClassName);
            }
            else if (cmbUnityObjResults.SelectedItem is UnitySearchComboItem item)
            {
                cls = item.ClassInfo
                    ?? (item.LiveField is not null ? _session.UnityReflection.Metadata.GetClassByAddress(item.LiveField.ClassAddress) : null)
                    ?? (item.LiveInstance is not null ? _session.UnityReflection.Metadata.GetClassByAddress(item.LiveInstance.ClassAddress) : null)
                    ?? (item.Singleton is not null ? _session.UnityReflection.Metadata.GetClassByAddress(item.Singleton.ClassAddress) : null)
                    ?? (item.ClassAddress >= 0x10000UL ? _session.UnityReflection.Metadata.GetClassByAddress(item.ClassAddress) : null);
            }

            if (cls is null)
            {
                SetStatus("SELECT A UNITY CLASS OR OBJECT NODE FIRST", 0);
                return;
            }

            string code = _session.UnitySdkDumper.GenerateSingleClassDump(cls, asCppHeader: false);
            Clipboard.SetText(code);

            string fileName = $"{cls.Name}.cs";
            using var sfd = new SaveFileDialog
            {
                Title = $"Save Unity Class Dump ({fileName})",
                Filter = "C# Source (*.cs)|*.cs|C++ Header (*.h)|*.h|All Files (*.*)|*.*",
                InitialDirectory = AppSettings.DumpsDirectory,
                FileName = fileName
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                bool asCpp = Path.GetExtension(sfd.FileName).Equals(".h", StringComparison.OrdinalIgnoreCase);
                string finalCode = asCpp
                    ? _session.UnitySdkDumper.GenerateSingleClassDump(cls, asCppHeader: true)
                    : code;
                File.WriteAllText(sfd.FileName, finalCode, Encoding.UTF8);
                SetStatus($"SAVED {Path.GetFileName(sfd.FileName)} (ALSO COPIED TO CLIPBOARD)", 100);
            }
            else
            {
                SetStatus($"COPIED {fileName} TO CLIPBOARD", 100);
            }
        }

        private async Task DumpUnitySdkFilesAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            if (!_session.UnityReflection.IsReady)
            {
                await InitializeUnityReflectionManualAsync();
                if (!_session.UnityReflection.IsReady) return;
            }

            string defaultDir = Path.Combine(AppSettings.DumpsDirectory, $"{_session.Process.ProcessName}_UnitySDK");
            using var fbd = new FolderBrowserDialog
            {
                Description = "Select output folder for external Unity SDK dump (.cs / .h / overview)",
                UseDescriptionForTitle = true,
                SelectedPath = AppSettings.DumpsDirectory
            };

            string targetDir = fbd.ShowDialog(this) == DialogResult.OK
                ? Path.Combine(fbd.SelectedPath, $"{_session.Process.ProcessName}_UnitySDK")
                : defaultDir;

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                DumpResult res = await _session.UnitySdkDumper.DumpFullSdkAsync(
                    targetDir, gameScriptsOnly: false, progress, cts.Token);
                SetStatus(res.Message, res.Success ? 100 : 0);
            }
            catch (OperationCanceledException)
            {
                SetStatus("UNITY SDK DUMP CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"UNITY SDK DUMP ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }

        private async Task DumpUnityMappingsJsonAsync()
        {
            if (!EnsureAttached() || _opRunning) return;

            if (!_session.UnityReflection.IsReady)
            {
                await InitializeUnityReflectionManualAsync();
                if (!_session.UnityReflection.IsReady) return;
            }

            using var sfd = new SaveFileDialog
            {
                Title = "Save Unity Offsets & Singletons JSON",
                Filter = "Unity Mappings JSON (*.json)|*.json",
                InitialDirectory = AppSettings.DumpsDirectory,
                FileName = $"{_session.Process.ProcessName}_unity_mappings.json"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            var progress = CreateProgress();
            CancellationTokenSource cts = BeginOperation();
            try
            {
                DumpResult res = await _session.UnitySdkDumper.DumpMappingsJsonAsync(
                    sfd.FileName, gameScriptsOnly: true, progress, cts.Token);
                SetStatus(res.Message, res.Success ? 100 : 0);
            }
            catch (OperationCanceledException)
            {
                SetStatus("UNITY JSON DUMP CANCELED", 0);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                SetStatus($"UNITY JSON DUMP ERROR: {ex.Message}", 0);
            }
            finally
            {
                EndOperation();
            }
        }
    }
}