#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    public sealed partial class DiscoveryWindow : EditorWindow
    {
        DiscoveryState state;
        DiscoveryScanner scanner;
        readonly Dictionary<string, string[]> folderChildren = new Dictionary<string, string[]>();
        int folderRevision = -1;
        readonly HashSet<string> expanded = new HashSet<string> { "Assets" };
        Vector2 foldersScroll, listScroll, detailScroll;
        string search = "", folderSearch = "", category = "All", role = "All", message = "", focusedKey = "";
        string newScope = "";
        int tab, page;
        const int PageSize = 60;
        bool grid, includeHistory, selectedOnly, force, dirty, loadFailed;
        int observedRevision;
        ScanScope Scope => state.scopes[state.activeScope];
        bool ScopeMatches => state.lastScopeSignature == DiscoveryScopePolicy.Signature(Scope);
        bool Fresh => ScopeMatches && observedRevision == GdkLocalAssetImportNotice.Revision &&
            !string.IsNullOrEmpty(state.lastScanUtc);
        bool IsActive(DiscoveryRecord r) => Fresh && r.active && DiscoveryScopePolicy.Allows(Scope, r.path);
        readonly GUIContent[] tabs = { new GUIContent("Scope"), new GUIContent("Explorer"), new GUIContent("Previews"), new GUIContent("Selection / Issues"), new GUIContent("AI Analysis"), new GUIContent("Human Review"), new GUIContent("Retrieval"), new GUIContent("Agent Gateway") };

        [MenuItem("Ghomash/GDK/Assets/Knowledge/Asset Intelligence Studio")]
        static void Open()
        {
            var window = GetWindow<DiscoveryWindow>();
            window.titleContent = new GUIContent("Asset Intelligence");
            window.minSize = new Vector2(1000, 550);
        }
        void OnEnable()
        {
            try { state = DiscoveryStore.Load(); }
            catch (Exception ex) { loadFailed = true; message = ex.Message; state = new DiscoveryState(); }
            // A persisted snapshot is useful for browsing but must be scanned again after reload before operational selection.
            observedRevision = unchecked(GdkLocalAssetImportNotice.Revision - 1);
            InitPreviews();
            InitAi();
            EditorApplication.update += Tick;
        }
        void OnDisable()
        {
            EditorApplication.update -= Tick;
            scanner = null;
            ClosePreviews();
            CloseAi();
            CloseReview();
            CloseRetrieval();
            if (dirty && !loadFailed) TrySave();
        }
        bool TrySave()
        {
            if (loadFailed) return false;
            try { DiscoveryStore.Save(state); dirty = false; return true; }
            catch (Exception ex) { message = "Save failed: " + ex.Message; dirty = true; return false; }
        }
        void Changed()
        {
            dirty = true; page = 0; TrySave();
        }
        void StartScan()
        {
            if (loadFailed || scanner != null || previewJob != null || !TrySave()) return;
            try { scanner = new DiscoveryScanner(state, force); message = "Scanning selected folders…"; }
            catch (Exception ex) { message = ex.Message; }
        }
        void Tick()
        {
            if (scanner == null) { TickPreviews(); TickAi(); TickRetrieval(); TickAgentGateway(); return; }
            try {
                double deadline = EditorApplication.timeSinceStartup + 0.015;
                do {
                    if (scanner.Step()) {
                        var result = scanner.Result;
                        DiscoveryStore.Save(result);
                        state = result; dirty = false;
                        observedRevision = GdkLocalAssetImportNotice.Revision;
                        message = "Scan complete: " + state.records.Count(r => r.active) + " objects, " +
                            state.scannedPaths + " inspected paths, " + state.reusedPaths + " reused, " + state.issues.Count + " issues.";
                        scanner = null; tab = 1; page = 0; break;
                    }
                } while (EditorApplication.timeSinceStartup < deadline);
            } catch (Exception ex) { scanner = null; message = "Scan not committed: " + ex.Message; }
            Repaint();
        }

        void OnGUI()
        {
            if (state == null) return;
            EditorGUILayout.LabelField("GDK · Asset Intelligence", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Release 6  /  Discovery, Previews, Local AI, Review, Retrieval & Agent Gateway", EditorStyles.miniLabel);
            if (loadFailed)
            {
                EditorGUILayout.HelpBox(message + "\nClose the window and recover the original catalog or its .bak file before continuing.", MessageType.Error);
                return;
            }
            if (scanner != null)
            {
                var rect = GUILayoutUtility.GetRect(0, 20, GUILayout.ExpandWidth(true));
                EditorGUI.ProgressBar(rect, scanner.Total == 0 ? 1f : (float)scanner.Processed / scanner.Total,
                    scanner.Processed + " / " + scanner.Total + " paths");
                if (GUILayout.Button("Cancel scan")) { scanner = null; message = "Cancelled. Previous complete snapshot retained."; }
            }
            PreviewProgressGUI();
            AiProgressGUI();
            RetrievalProgressGUI();
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, dirty ? MessageType.Warning : MessageType.Info);
            if (dirty && scanner == null && previewJob == null && GUILayout.Button("Retry save")) TrySave();
            using (new EditorGUI.DisabledScope(scanner != null || previewJob != null || aiJob != null || RetrievalBusy))
            {
                int nextTab = GUILayout.Toolbar(tab, tabs);
                if (nextTab != tab && (tab != 5 || CanDiscardReview())) {
                    if (tab == 5) reviewDirty = false;
                    tab = nextTab;
                    if (tab == 5) EnterReview();
                    if (tab == 6) EnterRetrieval();
                }
                if (tab == 0) ScopeGUI();
                else if (tab == 1) ExplorerGUI();
                else if (tab == 2) PreviewGUI();
                else if (tab == 3) SelectionGUI();
                else if (tab == 4) AiAnalysisGUI();
                else if (tab == 5) HumanReviewGUI();
                else if (tab == 6) RetrievalGUI();
                else AgentGatewayGUI();
            }
        }

        void ScopeGUI()
        {
            if (folderRevision != GdkLocalAssetImportNotice.Revision) { folderChildren.Clear(); folderRevision = GdkLocalAssetImportNotice.Revision; }
            EditorGUILayout.BeginHorizontal();
            var index = EditorGUILayout.Popup("Scope profile", state.activeScope, state.scopes.Select(s => s.name).ToArray());
            if (index != state.activeScope) { state.activeScope = index; Changed(); }
            newScope = EditorGUILayout.TextField(newScope, GUILayout.Width(150));
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newScope) || state.scopes.Any(s => s.name == newScope.Trim())))
                if (GUILayout.Button("New profile", GUILayout.Width(100))) {
                    state.scopes.Add(new ScanScope { name = newScope.Trim() });
                    state.activeScope = state.scopes.Count - 1; newScope = ""; Changed();
                }
            using (new EditorGUI.DisabledScope(state.scopes.Count == 1))
                if (GUILayout.Button("Remove profile", GUILayout.Width(110)) &&
                    EditorUtility.DisplayDialog("Remove scope?", "Only the folder profile is removed. Discovery history remains.", "Remove", "Cancel"))
                { state.scopes.RemoveAt(state.activeScope); state.activeScope = 0; Changed(); }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox("Include folders explicitly. Exclusions override includes. Only Assets/ is allowed; generated output is excluded. No previews or AI calls are made.", MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Include selected Project folders")) AddProjectFolders(true);
            if (GUILayout.Button("Exclude selected Project folders")) AddProjectFolders(false);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width * .55f));
            folderSearch = EditorGUILayout.TextField("Folder filter", folderSearch);
            foldersScroll = EditorGUILayout.BeginScrollView(foldersScroll);
            if (string.IsNullOrWhiteSpace(folderSearch)) DrawFolder("Assets", 0);
            else foreach (string path in AllFolders("Assets").Where(p =>
                p.IndexOf(folderSearch, StringComparison.OrdinalIgnoreCase) >= 0).Take(300))
                FolderRow(path, 0, false);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField("Included roots", EditorStyles.boldLabel);
            DrawRoots(Scope.includes);
            EditorGUILayout.LabelField("Excluded roots", EditorStyles.boldLabel);
            DrawRoots(Scope.excludes);
            EditorGUILayout.LabelField("Reserved exclusions", EditorStyles.boldLabel);
            foreach (var path in DiscoveryScopePolicy.Reserved) EditorGUILayout.LabelField(path, EditorStyles.wordWrappedMiniLabel);
            GUILayout.FlexibleSpace();
            force = EditorGUILayout.ToggleLeft("Force full inspection (ignore cache)", force);
            using (new EditorGUI.DisabledScope(Scope.includes.Count == 0))
                if (GUILayout.Button("Scan selected folders", GUILayout.Height(32))) StartScan();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }
        void DrawRoots(List<string> roots)
        {
            foreach (var path in roots.ToArray())
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(path, EditorStyles.wordWrappedMiniLabel);
                if (GUILayout.Button("Remove", GUILayout.Width(60))) { roots.Remove(path); Changed(); }
                EditorGUILayout.EndHorizontal();
            }
        }
        void AddProjectFolders(bool include)
        {
            foreach (var obj in Selection.objects)
            {
                var p = AssetDatabase.GetAssetPath(obj);
                if (DiscoveryScopePolicy.ValidSyntax(p) && AssetDatabase.IsValidFolder(p)) SetFolder(p, include);
            }
        }
        void SetFolder(string path, bool include)
        {
            if (include && DiscoveryScopePolicy.Reserved.Any(x => DiscoveryScopePolicy.Within(path, x))) return;
            var target = include ? Scope.includes : Scope.excludes;
            var other = include ? Scope.excludes : Scope.includes;
            if (!target.Contains(path)) { target.Add(path); other.Remove(path); Changed(); }
        }
        void DrawFolder(string path, int level)
        {
            FolderRow(path, level, true);
            if (expanded.Contains(path))
                foreach (var child in Children(path))
                    DrawFolder(child, level + 1);
        }
        string[] Children(string path)
        {
            if (!folderChildren.TryGetValue(path, out var children))
                folderChildren[path] = children = AssetDatabase.GetSubFolders(path).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            return children;
        }
        IEnumerable<string> AllFolders(string root)
        {
            yield return root;
            foreach (var child in Children(root))
                foreach (var path in AllFolders(child)) yield return path;
        }
        void FolderRow(string path, int level, bool foldout)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(level * 12);
            if (foldout)
            {
                bool was = expanded.Contains(path);
                bool now = EditorGUILayout.Foldout(was, Path.GetFileName(path), true);
                if (now != was) { if (now) expanded.Add(path); else expanded.Remove(path); }
            }
            else EditorGUILayout.LabelField(path, EditorStyles.miniLabel);
            bool excluded = DiscoveryScopePolicy.Reserved.Any(x => DiscoveryScopePolicy.Within(path, x));
            using (new EditorGUI.DisabledScope(excluded || Scope.includes.Contains(path)))
                if (GUILayout.Button(Scope.includes.Contains(path) ? "Included" : "+ Include", GUILayout.Width(75))) SetFolder(path, true);
            using (new EditorGUI.DisabledScope(excluded || Scope.excludes.Contains(path)))
                if (GUILayout.Button(Scope.excludes.Contains(path) ? "Excluded" : "− Exclude", GUILayout.Width(75))) SetFolder(path, false);
            EditorGUILayout.EndHorizontal();
        }

        void ExplorerGUI()
        {
            if (!Fresh)
                EditorGUILayout.HelpBox("Snapshot is not current for this editor session or scope. Scan again before making processing selections. History can still be browsed.", MessageType.Warning);
            var baseline = state.records.Where(r => includeHistory || (r.active && DiscoveryScopePolicy.Allows(Scope, r.path))).ToList();
            var categories = new[] { "All" }.Concat(baseline.Select(r => r.category).Distinct().OrderBy(x => x)).ToArray();
            var roles = new[] { "All" }.Concat(baseline.SelectMany(r => r.roles).Distinct().OrderBy(x => x)).ToArray();
            EditorGUI.BeginChangeCheck();
            search = EditorGUILayout.TextField("Search name / path / type", search);
            EditorGUILayout.BeginHorizontal();
            category = categories[EditorGUILayout.Popup(Math.Max(0, Array.IndexOf(categories, category)), categories)];
            role = roles[EditorGUILayout.Popup(Math.Max(0, Array.IndexOf(roles, role)), roles)];
            grid = GUILayout.Toggle(grid, "Grid", "Button", GUILayout.Width(64));
            includeHistory = GUILayout.Toggle(includeHistory, "History", "Button", GUILayout.Width(78));
            selectedOnly = GUILayout.Toggle(selectedOnly, "Selected", "Button", GUILayout.Width(78));
            EditorGUILayout.EndHorizontal();
            if (EditorGUI.EndChangeCheck()) { page = 0; listScroll = Vector2.zero; }
            var selected = new HashSet<string>(state.selectedKeys);
            var rows = baseline.Where(r => (category == "All" || r.category == category) && (role == "All" || r.roles.Contains(role)) &&
                (!selectedOnly || selected.Contains(r.objectKey)) &&
                (string.IsNullOrWhiteSpace(search) || (r.name + " " + r.path + " " + r.unityType + " " + r.objectKey).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(rows.Count + " results · " + selected.Count + " selected");
            using (new EditorGUI.DisabledScope(!Fresh))
            {
                if (GUILayout.Button("Select filtered", GUILayout.Width(115))) { state.selectedKeys = selected.Union(rows.Where(IsActive).Select(r => r.objectKey)).ToList(); Changed(); }
                if (GUILayout.Button("Clear selection", GUILayout.Width(110))) { state.selectedKeys.Clear(); Changed(); }
            }
            EditorGUILayout.EndHorizontal();
            int pages = Math.Max(1, (rows.Count + PageSize - 1) / PageSize);
            page = Mathf.Clamp(page, 0, pages - 1);
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(page == 0)) if (GUILayout.Button("Previous", GUILayout.Width(80))) page--;
            GUILayout.Label((page + 1) + " / " + pages);
            using (new EditorGUI.DisabledScope(page + 1 >= pages)) if (GUILayout.Button("Next", GUILayout.Width(80))) page++;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width * .57f));
            listScroll = EditorGUILayout.BeginScrollView(listScroll);
            var visible = rows.Skip(page * PageSize).Take(PageSize).ToArray();
            if (!grid) foreach (var r in visible) Row(r, false);
            else
            {
                int columns = Mathf.Max(1, Mathf.FloorToInt(position.width * .55f / 150));
                for (int i = 0; i < visible.Length; i += columns)
                {
                    EditorGUILayout.BeginHorizontal();
                    foreach (var r in visible.Skip(i).Take(columns)) Row(r, true);
                    EditorGUILayout.EndHorizontal();
                }
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            var focus = state.records.FirstOrDefault(r => r.objectKey == focusedKey);
            EditorGUILayout.BeginVertical();
            detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
            if (focus == null) EditorGUILayout.HelpBox("Select a record to inspect technical metadata.", MessageType.Info);
            else Details(focus);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }

        void Row(DiscoveryRecord r, bool tile)
        {
            if (tile) EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(145));
            else EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            var chosen = state.selectedKeys.Contains(r.objectKey);
            using (new EditorGUI.DisabledScope(!IsActive(r)))
            {
                bool next = GUILayout.Toggle(chosen, "", GUILayout.Width(20));
                if (next != chosen) { if (next) state.selectedKeys.Add(r.objectKey); else state.selectedKeys.Remove(r.objectKey); Changed(); }
            }
            // Type-only icon, not an AssetPreview request.
            string iconName;
            switch (r.category)
            {
                case "Sprite": iconName = "Sprite Icon"; break;
                case "Texture": iconName = "Texture2D Icon"; break;
                case "Audio": iconName = "AudioClip Icon"; break;
                case "Prefab": case "Prefab Variant": case "3D Model": iconName = "Prefab Icon"; break;
                case "Material": iconName = "Material Icon"; break;
                case "Animation": iconName = "AnimationClip Icon"; break;
                default: iconName = "DefaultAsset Icon"; break;
            }
            var typeIcon = EditorGUIUtility.IconContent(iconName).image ?? EditorGUIUtility.IconContent("DefaultAsset Icon").image;
            if (tile) GUILayout.Label(typeIcon, GUILayout.Width(36), GUILayout.Height(36));
            if (GUILayout.Button(new GUIContent(r.name + (tile ? "\n" : "  ·  ") + r.category, r.path),
                tile ? EditorStyles.miniButton : EditorStyles.label, GUILayout.ExpandWidth(true))) { focusedKey = r.objectKey; detailScroll = Vector2.zero; }
            if (!tile) GUILayout.Label(r.active ? "Discovered" : r.availability, EditorStyles.miniLabel, GUILayout.Width(85));
            if (tile) EditorGUILayout.EndVertical(); else EditorGUILayout.EndHorizontal();
        }
        void Details(DiscoveryRecord r)
        {
            EditorGUILayout.LabelField(r.name, EditorStyles.boldLabel);
            Field("Path", r.path); Field("Identity", r.objectKey); Field("Unity type", r.unityType);
            Field("Category", r.category); Field("Roles", string.Join(", ", r.roles));
            Field("File size", r.fileBytes.ToString("N0") + " bytes (shared source file)");
            Field("Sub-asset", r.subAsset ? "Yes" : "No"); Field("Status", IsActive(r) ? "Current discovery" : "Historical / inactive");
            if (r.width > 0) Field("Dimensions", r.width + " × " + r.height);
            if (r.audioChannels > 0) Field("Audio", r.audioSeconds.ToString("0.00") + " s, " + r.audioChannels + " channels, " + r.audioFrequency + " Hz");
            if (r.category == "Animation") Field("Duration", r.animationSeconds.ToString("0.00") + " s");
            Field("Dependency hash", r.dependencyHash);
            Field("Components", string.Join("\n", r.components));
            Field("Direct dependency references", string.Join("\n", r.dependencies));
            using (new EditorGUI.DisabledScope(!IsActive(r)))
                if (GUILayout.Button("Ping in Project")) {
                    var obj = DiscoveryScanner.Resolve(r);
                    if (obj != null) { Selection.activeObject = obj; EditorGUIUtility.PingObject(obj); }
                    else message = "Object no longer resolves. Rescan.";
                }
        }
        static void Field(string title, string val)
        {
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(val) ? "—" : val, EditorStyles.wordWrappedLabel,
                GUILayout.Height(Mathf.Clamp(20 + (val ?? "").Length / 35f * 15, 20, 200)));
        }

        void SelectionGUI()
        {
            EditorGUILayout.LabelField("Selection for Preview pipeline", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Exact selected object keys are the only Preview job inputs. Ollama analysis is not enabled in this release.", MessageType.Info);
            EditorGUILayout.LabelField("Last complete scan: " + (string.IsNullOrEmpty(state.lastScanUtc) ? "Never" : state.lastScanUtc));
            EditorGUILayout.LabelField("Selected: " + state.selectedKeys.Count + "  |  Scan issues: " + state.issues.Count);
            if (GUILayout.Button("Open Previews")) tab = 2;
            if (GUILayout.Button("Reveal catalog folder"))
            {
                var folder = Path.GetDirectoryName(DiscoveryStore.FilePath);
                if (Directory.Exists(folder)) EditorUtility.RevealInFinder(folder);
                else message = "Save a scope or run a scan first.";
            }
            detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
            foreach (var r in state.records.Where(r => state.selectedKeys.Contains(r.objectKey)))
                EditorGUILayout.LabelField(r.name + " · " + r.objectKey, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField("Scan issues", EditorStyles.boldLabel);
            foreach (var issue in state.issues) EditorGUILayout.HelpBox(issue.path + "\n" + issue.message, MessageType.Warning);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
