#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class Stage10ValidationItem
    {
        public string assetPath;
        public string assetType;
        public string code;
        public string message;
    }

    [Serializable]
    public sealed class Stage10ValidationReport
    {
        public string generatedUtc;
        public int tutorialCount;
        public int dialogCount;
        public int localizationTableCount;
        public int issueCount;
        public List<Stage10ValidationItem> issues = new List<Stage10ValidationItem>();
    }

    /// <summary>
    /// Stage 10 editor tooling: asset discovery, aggregate validation (including missing localization keys)
    /// and reusable sample graph builders. It never rewrites existing assets or translations.
    /// </summary>
    public static class Stage10AuthoringTools
    {
        public const string DataRoot = "Assets/GameKit/Project/Data";
        public const string ValidationReportPath = "Assets/GameKit/AI/Stage10_AuthoringValidationReport.json";

        public static List<T> FindAssets<T>() where T : UnityEngine.Object
        {
            var result = new List<T>();
            string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets" });
            var paths = new List<string>();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!string.IsNullOrWhiteSpace(path) && !paths.Contains(path)) paths.Add(path);
            }
            paths.Sort(StringComparer.Ordinal);
            for (int i = 0; i < paths.Count; i++)
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(paths[i]);
                if (asset != null) result.Add(asset);
            }
            return result;
        }

        public static List<string> CollectRequiredKeys()
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            List<TutorialDefinition> tutorials = FindAssets<TutorialDefinition>();
            for (int i = 0; i < tutorials.Count; i++)
            {
                TutorialDefinition tutorial = tutorials[i];
                if (tutorial == null || tutorial.steps == null) continue;
                for (int j = 0; j < tutorial.steps.Count; j++)
                {
                    TutorialStep step = tutorial.steps[j];
                    if (step == null) continue;
                    if (!string.IsNullOrWhiteSpace(step.titleKey)) keys.Add(step.titleKey);
                    if (!string.IsNullOrWhiteSpace(step.bodyKey)) keys.Add(step.bodyKey);
                }
            }
            List<DialogDefinition> dialogs = FindAssets<DialogDefinition>();
            for (int i = 0; i < dialogs.Count; i++)
            {
                DialogDefinition dialog = dialogs[i];
                if (dialog == null) continue;
                if (dialog.lines != null)
                {
                    for (int j = 0; j < dialog.lines.Count; j++)
                    {
                        DialogLine line = dialog.lines[j];
                        if (line != null && !string.IsNullOrWhiteSpace(line.textKey)) keys.Add(line.textKey);
                    }
                }
                if (dialog.nodes == null) continue;
                for (int n = 0; n < dialog.nodes.Count; n++)
                {
                    DialogNode node = dialog.nodes[n];
                    if (node == null) continue;
                    if (!string.IsNullOrWhiteSpace(node.textKey)) keys.Add(node.textKey);
                    if (node.choices == null) continue;
                    for (int c = 0; c < node.choices.Count; c++)
                    {
                        DialogChoice choice = node.choices[c];
                        if (choice != null && !string.IsNullOrWhiteSpace(choice.textKey)) keys.Add(choice.textKey);
                    }
                }
            }
            var sorted = new List<string>(keys);
            sorted.Sort(StringComparer.Ordinal);
            return sorted;
        }

        public static Stage10ValidationReport ValidateAll()
        {
            var report = new Stage10ValidationReport { generatedUtc = DateTime.UtcNow.ToString("O") };
            List<TutorialDefinition> tutorials = FindAssets<TutorialDefinition>();
            List<DialogDefinition> dialogs = FindAssets<DialogDefinition>();
            List<LocalizationTable> tables = FindAssets<LocalizationTable>();
            report.tutorialCount = tutorials.Count;
            report.dialogCount = dialogs.Count;
            report.localizationTableCount = tables.Count;

            for (int i = 0; i < tutorials.Count; i++)
            {
                TutorialDefinition tutorial = tutorials[i];
                AddIssues(report, AssetDatabase.GetAssetPath(tutorial), "TutorialDefinition", TutorialValidator.Validate(tutorial));
            }

            var dialogIds = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < dialogs.Count; i++)
            {
                DialogDefinition dialog = dialogs[i];
                string path = AssetDatabase.GetAssetPath(dialog);
                AddIssues(report, path, "DialogDefinition", DialogValidator.Validate(new[] { dialog }));
                if (dialog != null && !string.IsNullOrWhiteSpace(dialog.id))
                {
                    string firstPath;
                    if (dialogIds.TryGetValue(dialog.id, out firstPath))
                        report.issues.Add(new Stage10ValidationItem { assetPath = path, assetType = "DialogDefinition", code = "duplicate_dialog_id", message = "Dialog id '" + dialog.id + "' is also used by " + firstPath + "." });
                    else dialogIds[dialog.id] = path;
                }
            }

            List<string> requiredKeys = CollectRequiredKeys();
            for (int i = 0; i < tables.Count; i++)
            {
                LocalizationTable table = tables[i];
                AddIssues(report, AssetDatabase.GetAssetPath(table), "LocalizationTable", LocalizationValidator.Validate(table, requiredKeys));
            }
            report.issueCount = report.issues.Count;
            return report;
        }

        private static void AddIssues(Stage10ValidationReport report, string path, string type, List<ValidationIssue> issues)
        {
            if (issues == null) return;
            for (int i = 0; i < issues.Count; i++)
            {
                ValidationIssue issue = issues[i];
                if (issue == null) continue;
                report.issues.Add(new Stage10ValidationItem
                {
                    assetPath = path,
                    assetType = type,
                    code = issue.code,
                    message = issue.message
                });
            }
        }

        public static Stage10ValidationReport ValidateAllAndLog()
        {
            Stage10ValidationReport report = ValidateAll();
            string folder = Path.GetDirectoryName(ValidationReportPath);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder)) Directory.CreateDirectory(folder);
            File.WriteAllText(ValidationReportPath, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(ValidationReportPath);
            if (report.issueCount == 0)
                Debug.Log("[GameKit][Stage10] Authoring validation passed: tutorials=" + report.tutorialCount + " dialogs=" + report.dialogCount + " localizationTables=" + report.localizationTableCount);
            else
                Debug.LogWarning("[GameKit][Stage10] Authoring validation found " + report.issueCount + " issue(s). See " + ValidationReportPath);
            return report;
        }

        public static TutorialDefinition BuildSampleTutorialGraph()
        {
            TutorialDefinition definition = ScriptableObject.CreateInstance<TutorialDefinition>();
            definition.id = "sample.tutorial.graph";
            definition.startStepId = "welcome";
            definition.allowSkip = true;
            definition.showOnce = true;
            definition.steps = new List<TutorialStep>
            {
                new TutorialStep
                {
                    id = "welcome", titleKey = "tutorial.welcome.title", bodyKey = "tutorial.welcome.body",
                    stepType = TutorialStepType.Message, nextStepId = "highlight_play"
                },
                new TutorialStep
                {
                    id = "highlight_play", titleKey = "tutorial.highlight.title", bodyKey = "tutorial.highlight.body",
                    stepType = TutorialStepType.Highlight, targetId = "play_button", nextStepId = "wait_ready"
                },
                new TutorialStep
                {
                    id = "wait_ready", titleKey = "tutorial.welcome.title", bodyKey = "tutorial.welcome.body",
                    stepType = TutorialStepType.WaitForEvent, eventId = "play_selected", skippable = false, nextStepId = "branch_gate"
                },
                new TutorialStep
                {
                    id = "branch_gate", titleKey = "tutorial.welcome.title", bodyKey = "tutorial.welcome.body",
                    stepType = TutorialStepType.Message, nextStepId = "bonus_step",
                    branches = new List<TutorialBranch>
                    {
                        new TutorialBranch { conditionId = "has_bonus", nextStepId = "bonus_step" },
                        new TutorialBranch { conditionId = "returning_player", nextStepId = "execute_start" }
                    }
                },
                new TutorialStep
                {
                    id = "bonus_step", titleKey = "tutorial.highlight.title", bodyKey = "tutorial.highlight.body",
                    stepType = TutorialStepType.Highlight, targetId = "bonus_button", optional = true, conditionId = "has_bonus", nextStepId = "execute_start"
                },
                new TutorialStep
                {
                    id = "execute_start", titleKey = "tutorial.welcome.title", bodyKey = "tutorial.welcome.body",
                    stepType = TutorialStepType.ExecuteAction, actionId = "start_level", nextStepId = "complete"
                },
                new TutorialStep
                {
                    id = "complete", titleKey = "tutorial.welcome.title", bodyKey = "tutorial.welcome.body",
                    stepType = TutorialStepType.Complete
                }
            };
            return definition;
        }

        public static DialogDefinition BuildSampleBranchingDialog()
        {
            DialogDefinition definition = ScriptableObject.CreateInstance<DialogDefinition>();
            definition.id = "sample.branching.dialog";
            definition.startNodeId = "start";
            definition.nodes = new List<DialogNode>
            {
                new DialogNode
                {
                    id = "start", speakerKey = "guide", textKey = "dialog.intro.line1",
                    choices = new List<DialogChoice>
                    {
                        new DialogChoice { id = "accept", textKey = "dialog.intro.choice_yes", nextId = "accepted", commandId = "dialog.yes" },
                        new DialogChoice { id = "decline", textKey = "dialog.intro.choice_no", nextId = "declined" }
                    }
                },
                new DialogNode { id = "accepted", textKey = "dialog.intro.yes", nextId = "end" },
                new DialogNode { id = "declined", textKey = "dialog.intro.no", nextId = "end" },
                new DialogNode { id = "end", textKey = "dialog.intro.line1" }
            };
            return definition;
        }

        [MenuItem("Assets/Create/Ghomash/GameKit/Stage 10/Sample Tutorial Graph", false, 120)]
        public static void CreateSampleTutorialAsset()
        {
            TutorialDefinition definition = BuildSampleTutorialGraph();
            SaveNewAsset(definition, "SampleTutorialGraph.asset");
        }

        [MenuItem("Assets/Create/Ghomash/GameKit/Stage 10/Sample Branching Dialogue", false, 121)]
        public static void CreateSampleDialogAsset()
        {
            DialogDefinition definition = BuildSampleBranchingDialog();
            SaveNewAsset(definition, "SampleBranchingDialog.asset");
        }

        private static void SaveNewAsset(UnityEngine.Object asset, string fileName)
        {
            if (!AssetDatabase.IsValidFolder(DataRoot))
            {
                string parent = Path.GetDirectoryName(DataRoot).Replace("\\", "/");
                if (!AssetDatabase.IsValidFolder(parent)) AssetDatabase.CreateFolder("Assets", "GameKit");
                AssetDatabase.CreateFolder(parent, Path.GetFileName(DataRoot));
            }
            string path = AssetDatabase.GenerateUniqueAssetPath(DataRoot + "/" + fileName);
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Gameplay/Validate Tutorial, Dialogue & Localization")]
        public static void ValidateAllMenu()
        {
            Stage10ValidationReport report = ValidateAllAndLog();
            Stage10AuthoringWindow.Open();
            Stage10AuthoringWindow.ShowReport(report);
        }
    }

    /// <summary>
    /// Native EditorWindow authoring workflow for tutorial graphs, dialogue graphs and localization
    /// tables. Lists are readable and the normal Inspector remains available for explicit edits/saves.
    /// </summary>
    public sealed class Stage10AuthoringWindow : EditorWindow
    {
        private enum Tab { Tutorials, Dialogues, Localization }

        private Tab tab;
        private List<TutorialDefinition> tutorials = new List<TutorialDefinition>();
        private List<DialogDefinition> dialogs = new List<DialogDefinition>();
        private List<LocalizationTable> tables = new List<LocalizationTable>();
        private int tutorialIndex;
        private int dialogIndex;
        private int tableIndex;
        private Vector2 listScroll;
        private Vector2 detailScroll;
        private UnityEditor.Editor selectedEditor;
        private UnityEngine.Object selectedObject;
        private Stage10ValidationReport report;
        private string status = string.Empty;

        [MenuItem("Ghomash/GDK/Gameplay Systems/Tutorial, Dialogue & Localization")]
        public static void Open()
        {
            Stage10AuthoringWindow window = GetWindow<Stage10AuthoringWindow>();
            window.titleContent = new GUIContent("GDK Stage 10");
            window.minSize = new Vector2(820f, 520f);
            window.RefreshAssets();
            window.Show();
        }

        public static void ShowReport(Stage10ValidationReport value)
        {
            Stage10AuthoringWindow window = GetWindow<Stage10AuthoringWindow>();
            window.report = value;
            window.Repaint();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("GDK Stage 10");
            minSize = new Vector2(820f, 520f);
            RefreshAssets();
        }

        private void OnFocus() { RefreshAssets(); }

        private void OnDisable() { DestroySelectedEditor(); }

        private void RefreshAssets()
        {
            tutorials = Stage10AuthoringTools.FindAssets<TutorialDefinition>();
            dialogs = Stage10AuthoringTools.FindAssets<DialogDefinition>();
            tables = Stage10AuthoringTools.FindAssets<LocalizationTable>();
            tutorialIndex = Mathf.Clamp(tutorialIndex, 0, Mathf.Max(0, tutorials.Count - 1));
            dialogIndex = Mathf.Clamp(dialogIndex, 0, Mathf.Max(0, dialogs.Count - 1));
            tableIndex = Mathf.Clamp(tableIndex, 0, Mathf.Max(0, tables.Count - 1));
            DestroySelectedEditor();
        }

        private void DestroySelectedEditor()
        {
            if (selectedEditor != null) DestroyImmediate(selectedEditor);
            selectedEditor = null;
            selectedObject = null;
        }

        private void OnGUI()
        {
            DrawToolbar();
            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            DrawAssetList();
            EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
            DrawSelectedAsset();
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            DrawReport();
        }

        private void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Toggle(tab == Tab.Tutorials, "Tutorials", EditorStyles.toolbarButton)) { tab = Tab.Tutorials; DestroySelectedEditor(); }
            if (GUILayout.Toggle(tab == Tab.Dialogues, "Dialogues", EditorStyles.toolbarButton)) { tab = Tab.Dialogues; DestroySelectedEditor(); }
            if (GUILayout.Toggle(tab == Tab.Localization, "Localization", EditorStyles.toolbarButton)) { tab = Tab.Localization; DestroySelectedEditor(); }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton)) { RefreshAssets(); status = "Refreshed asset lists."; }
            if (GUILayout.Button("Validate All", EditorStyles.toolbarButton))
            {
                report = Stage10AuthoringTools.ValidateAll();
                status = report.issueCount == 0 ? "Validation passed." : "Validation found " + report.issueCount + " issue(s).";
            }
            if (GUILayout.Button("Save Validation Report", EditorStyles.toolbarButton))
            {
                report = Stage10AuthoringTools.ValidateAllAndLog();
                status = "Validation report written to " + Stage10AuthoringTools.ValidationReportPath;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Create Sample Tutorial Graph"))
            {
                Stage10AuthoringTools.CreateSampleTutorialAsset();
                RefreshAssets();
                tab = Tab.Tutorials;
                tutorialIndex = Mathf.Max(0, tutorials.Count - 1);
                status = "Created sample tutorial graph.";
            }
            if (GUILayout.Button("Create Sample Branching Dialogue"))
            {
                Stage10AuthoringTools.CreateSampleDialogAsset();
                RefreshAssets();
                tab = Tab.Dialogues;
                dialogIndex = Mathf.Max(0, dialogs.Count - 1);
                status = "Created sample branching dialogue.";
            }
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.LabelField(status, GUILayout.ExpandWidth(true));
            EditorGUILayout.EndHorizontal();
        }

        private void DrawAssetList()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(250f), GUILayout.ExpandHeight(true));
            int count = tab == Tab.Tutorials ? tutorials.Count : tab == Tab.Dialogues ? dialogs.Count : tables.Count;
            EditorGUILayout.LabelField(tab + " (" + count + ")", EditorStyles.boldLabel);
            listScroll = EditorGUILayout.BeginScrollView(listScroll, GUILayout.ExpandHeight(true));
            if (tab == Tab.Tutorials)
            {
                for (int i = 0; i < tutorials.Count; i++)
                    if (GUILayout.Toggle(tutorialIndex == i, AssetLabel(tutorials[i] == null ? "<null>" : tutorials[i].name), EditorStyles.miniButton) && tutorialIndex != i) { tutorialIndex = i; DestroySelectedEditor(); }
            }
            else if (tab == Tab.Dialogues)
            {
                for (int i = 0; i < dialogs.Count; i++)
                    if (GUILayout.Toggle(dialogIndex == i, AssetLabel(dialogs[i] == null ? "<null>" : dialogs[i].name), EditorStyles.miniButton) && dialogIndex != i) { dialogIndex = i; DestroySelectedEditor(); }
            }
            else
            {
                for (int i = 0; i < tables.Count; i++)
                    if (GUILayout.Toggle(tableIndex == i, AssetLabel(tables[i] == null ? "<null>" : tables[i].name), EditorStyles.miniButton) && tableIndex != i) { tableIndex = i; DestroySelectedEditor(); }
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private static string AssetLabel(string value) { return value; }

        private void DrawSelectedAsset()
        {
            if (tab == Tab.Tutorials)
            {
                TutorialDefinition tutorial = tutorials.Count > 0 && tutorialIndex < tutorials.Count ? tutorials[tutorialIndex] : null;
                if (tutorial == null) { EditorGUILayout.HelpBox("No tutorial definition assets found. Create one from the toolbar or Assets/Create/Ghomash/GameKit/Tutorial Definition.", MessageType.Info); return; }
                DrawTutorialFlow(tutorial);
                EnsureEditor(tutorial);
                if (selectedEditor != null) selectedEditor.OnInspectorGUI();
            }
            else if (tab == Tab.Dialogues)
            {
                DialogDefinition dialog = dialogs.Count > 0 && dialogIndex < dialogs.Count ? dialogs[dialogIndex] : null;
                if (dialog == null) { EditorGUILayout.HelpBox("No dialog definition assets found. Create one from Assets/Create/Ghomash/GameKit/Dialog Definition.", MessageType.Info); return; }
                DrawDialogGraph(dialog);
                EnsureEditor(dialog);
                if (selectedEditor != null) selectedEditor.OnInspectorGUI();
            }
            else
            {
                LocalizationTable table = tables.Count > 0 && tableIndex < tables.Count ? tables[tableIndex] : null;
                if (table == null) { EditorGUILayout.HelpBox("No localization table assets found. Create one from Assets/Create/Ghomash/GameKit/Localization Table.", MessageType.Info); return; }
                DrawLocalizationSummary(table);
                EnsureEditor(table);
                if (selectedEditor != null) selectedEditor.OnInspectorGUI();
            }
        }

        private void EnsureEditor(UnityEngine.Object target)
        {
            if (selectedObject == target && selectedEditor != null) return;
            DestroySelectedEditor();
            selectedObject = target;
            selectedEditor = UnityEditor.Editor.CreateEditor(target);
        }

        private static void DrawTutorialFlow(TutorialDefinition tutorial)
        {
            EditorGUILayout.LabelField("Readable tutorial graph", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("id=" + tutorial.id + "  start=" + tutorial.startStepId + "  steps=" + (tutorial.steps == null ? 0 : tutorial.steps.Count) + "  allowSkip=" + tutorial.allowSkip + "  showOnce=" + tutorial.showOnce);
            if (tutorial.steps == null) return;
            for (int i = 0; i < tutorial.steps.Count; i++)
            {
                TutorialStep step = tutorial.steps[i];
                if (step == null) { EditorGUILayout.HelpBox("#" + (i + 1) + " is null", MessageType.Error); continue; }
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("#" + (i + 1) + "  " + step.id + "  [" + step.stepType + "]", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("keys: " + NullText(step.titleKey) + " / " + NullText(step.bodyKey)
                    + " | target: " + NullText(step.targetId) + " | event: " + NullText(step.eventId) + " | action: " + NullText(step.actionId));
                EditorGUILayout.LabelField("condition: " + NullText(step.conditionId) + (step.optional ? " (optional)" : string.Empty)
                    + " | skippable=" + step.skippable + " | blocksInput=" + step.blocksInput
                    + " | next: " + NullText(step.nextStepId));
                if (step.branches != null && step.branches.Count > 0)
                {
                    StringBuilder builder = new StringBuilder("branches: ");
                    for (int b = 0; b < step.branches.Count; b++)
                    {
                        TutorialBranch branch = step.branches[b];
                        if (b > 0) builder.Append("; ");
                        builder.Append(branch == null ? "<null>" : NullText(branch.conditionId) + " -> " + NullText(branch.nextStepId));
                    }
                    EditorGUILayout.LabelField(builder.ToString());
                }
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.Space(6f);
        }

        private static void DrawDialogGraph(DialogDefinition dialog)
        {
            EditorGUILayout.LabelField("Readable dialogue graph", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("id=" + dialog.id + "  start=" + dialog.startNodeId + "  nodes=" + (dialog.nodes == null ? 0 : dialog.nodes.Count) + "  legacyLines=" + (dialog.lines == null ? 0 : dialog.lines.Count));
            if (dialog.nodes == null) return;
            for (int i = 0; i < dialog.nodes.Count; i++)
            {
                DialogNode node = dialog.nodes[i];
                if (node == null) { EditorGUILayout.HelpBox("#" + (i + 1) + " is null", MessageType.Error); continue; }
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("#" + (i + 1) + "  " + node.id, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("speaker: " + NullText(node.speakerKey) + " | text: " + NullText(node.textKey)
                    + " | condition: " + NullText(node.conditionId) + " | command: " + NullText(node.commandId)
                    + " | next: " + NullText(node.nextId) + (node.allowRevisit ? " | allowRevisit" : string.Empty));
                if (node.choices != null && node.choices.Count > 0)
                {
                    for (int c = 0; c < node.choices.Count; c++)
                    {
                        DialogChoice choice = node.choices[c];
                        if (choice == null) { EditorGUILayout.LabelField("  choice " + c + ": <null>"); continue; }
                        EditorGUILayout.LabelField("  choice '" + NullText(choice.id) + "' text=" + NullText(choice.textKey)
                            + " next=" + NullText(choice.nextId) + " condition=" + NullText(choice.conditionId) + " command=" + NullText(choice.commandId));
                    }
                }
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.Space(6f);
        }

        private static void DrawLocalizationSummary(LocalizationTable table)
        {
            EditorGUILayout.LabelField("Localization table overview", EditorStyles.boldLabel);
            int entries = table.entries == null ? 0 : table.entries.Count;
            List<string> languages = table.GetLanguages();
            EditorGUILayout.LabelField("name=" + table.name + "  entries=" + entries + "  languages=" + (languages == null || languages.Count == 0 ? "<none>" : string.Join(", ", languages.ToArray())));
            if (table.entries == null) return;
            int shown = 0;
            for (int i = 0; i < table.entries.Count && shown < 60; i++)
            {
                LocalizationEntry entry = table.entries[i];
                if (entry == null) { EditorGUILayout.LabelField("#" + i + ": <null>"); shown++; continue; }
                string preview = entry.value == null ? string.Empty : entry.value.Replace("\n", " ");
                if (preview.Length > 70) preview = preview.Substring(0, 67) + "...";
                EditorGUILayout.LabelField(entry.language + " | " + entry.key + " | " + preview);
                shown++;
            }
            if (table.entries.Count > shown) EditorGUILayout.LabelField("... " + (table.entries.Count - shown) + " more entries; edit explicitly in the Inspector below.");
            EditorGUILayout.Space(6f);
        }

        private static string NullText(string value) { return string.IsNullOrWhiteSpace(value) ? "-" : value; }

        private void DrawReport()
        {
            if (report == null) return;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Validation: tutorials=" + report.tutorialCount + " dialogs=" + report.dialogCount + " tables=" + report.localizationTableCount + " issues=" + report.issueCount, EditorStyles.boldLabel);
            if (report.issueCount > 0)
            {
                int shown = Mathf.Min(report.issueCount, 12);
                for (int i = 0; i < shown; i++)
                {
                    Stage10ValidationItem issue = report.issues[i];
                    EditorGUILayout.LabelField((issue.code ?? "issue") + ": " + issue.message + "  [" + issue.assetPath + "]");
                }
                if (report.issueCount > shown) EditorGUILayout.LabelField("... " + (report.issueCount - shown) + " more issue(s). Save Validation Report for the full list.");
            }
            EditorGUILayout.EndVertical();
        }
    }
}
#endif
