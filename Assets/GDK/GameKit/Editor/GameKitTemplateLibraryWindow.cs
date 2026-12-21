#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Template Library: pick a template, review settings and role assets, validate and build a new scene.</summary>
    internal sealed class GameKitTemplateLibraryWindow : EditorWindow
    {
        private string selectedTemplateId = string.Empty;
        private TemplateSceneSettings settings = new TemplateSceneSettings();
        private string outputPath = string.Empty;
        private readonly Dictionary<string, UnityEngine.Object> pickObjects = new Dictionary<string, UnityEngine.Object>();
        private readonly Dictionary<string, Texture> previewCache = new Dictionary<string, Texture>();
        private TemplateScenePlan plan;
        private string planSignature = string.Empty;
        private Vector2 scroll;
        private string status = string.Empty;
        private MessageType statusType = MessageType.Info;
        private string lastBuildMessage = string.Empty;
        private bool lastBuildSuccess;
        private string lastOutputPath = string.Empty;
        private TemplateSceneBuildResult lastBuildResult;

        [MenuItem("Ghomash/GDK/Templates/Browse Template Library", priority = 16)]
        public static void Open()
        {
            var window = GetWindow<GameKitTemplateLibraryWindow>("Template Library");
            window.minSize = new Vector2(760f, 620f);
            window.Show();
        }

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(selectedTemplateId) && GameKitTemplateSceneBuilder.Specs.Count > 0)
            {
                TemplateSceneSpec first = GameKitTemplateSceneBuilder.Specs[0];
                selectedTemplateId = first.templateId;
                outputPath = first.defaultOutputPath;
                settings = GameKitTemplateSceneBuilder.DefaultSettings();
            }
            RebuildPlan(true);
        }

        private void SwitchTemplate(string templateId)
        {
            TemplateSceneSpec spec = GameKitTemplateSceneBuilder.FindSpec(templateId);
            if (spec == null) return;
            selectedTemplateId = templateId;
            settings = GameKitTemplateSceneBuilder.DefaultSettings();
            outputPath = spec.defaultOutputPath;
            pickObjects.Clear();
            previewCache.Clear();
            lastBuildMessage = string.Empty;
            lastBuildSuccess = false;
            lastOutputPath = string.Empty;
            status = string.Empty;
            RebuildPlan(true);
            Repaint();
        }

        private string ComputeSignature()
        {
            string storeStamp = File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(GameKitAssetRoleSelections.StorePath))
                ? File.GetLastWriteTimeUtc(GameKitTemplateSceneBuilder.ToAbsolute(GameKitAssetRoleSelections.StorePath)).Ticks.ToString(CultureInfo.InvariantCulture)
                : "none";
            string catalogStamp = File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(GameKitAssetScanner.CatalogPath))
                ? File.GetLastWriteTimeUtc(GameKitTemplateSceneBuilder.ToAbsolute(GameKitAssetScanner.CatalogPath)).Ticks.ToString(CultureInfo.InvariantCulture)
                : "none";
            return selectedTemplateId + "|" + outputPath + "|" + settings.pickupCount + "|"
                + settings.roundSeconds.ToString("R", CultureInfo.InvariantCulture) + "|"
                + settings.gemLifetime.ToString("R", CultureInfo.InvariantCulture) + "|"
                + settings.spawnInterval.ToString("R", CultureInfo.InvariantCulture) + "|"
                + settings.maxLives + "|" + storeStamp + "|" + catalogStamp;
        }

        private void RebuildPlan(bool force)
        {
            string signature = ComputeSignature();
            if (!force && plan != null && signature == planSignature) return;
            planSignature = signature;
            plan = GameKitTemplateSceneBuilder.Validate(selectedTemplateId, outputPath, settings);
        }

        private void EnsurePlan()
        {
            if (plan == null || ComputeSignature() != planSignature) RebuildPlan(true);
        }

        private void OnGUI()
        {
            EnsurePlan();
            IReadOnlyList<TemplateSceneSpec> specs = GameKitTemplateSceneBuilder.Specs;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Template Library — Scene Builder", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Pick a template, check the role assets (the same rules as Suggestions), then build a new scene.");

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Template");
            int index = Mathf.Max(0, IndexOfSpec(specs, selectedTemplateId));
            int next = EditorGUILayout.Popup(index, specs.Select(spec => spec.displayName).ToArray(), GUILayout.Width(240f));
            if (next != index && next >= 0 && next < specs.Count) SwitchTemplate(specs[next].templateId);
            TemplateSceneSpec current = GameKitTemplateSceneBuilder.FindSpec(selectedTemplateId);
            if (current != null) EditorGUILayout.LabelField(current.component + "  |  " + current.baseReference, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
            if (current != null)
                EditorGUILayout.HelpBox(current.description + "\nBase scene (not modified): " + current.baseScenePath, MessageType.None);

            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, statusType);
            scroll = EditorGUILayout.BeginScrollView(scroll);

            DrawSettings();
            RebuildPlan(false);
            DrawRoles();
            DrawOutputPath();
            RebuildPlan(false);
            DrawValidation();
            DrawBuildResult();
            EditorGUILayout.EndScrollView();
        }

        private void DrawSettings()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Editable settings", EditorStyles.boldLabel);
            if (selectedTemplateId == "pickup")
            {
                int countIndex = settings.pickupCount == 3 ? 1 : 0;
                int nextCount = EditorGUILayout.Popup("Pickup count", countIndex, new[] { "1 (single pickup)", "3 (crystal goal)" });
                if (nextCount != countIndex) settings.pickupCount = nextCount == 1 ? 3 : 1;
            }
            else if (selectedTemplateId == "gemrush")
            {
                settings.roundSeconds = EditorGUILayout.FloatField("Round seconds", settings.roundSeconds);
                settings.gemLifetime = EditorGUILayout.FloatField("Gem lifetime (s)", settings.gemLifetime);
                settings.spawnInterval = EditorGUILayout.FloatField("Spawn interval (s)", settings.spawnInterval);
                settings.maxLives = EditorGUILayout.IntField("Max lives", settings.maxLives);
            }
            else if (selectedTemplateId == "shoptrial")
            {
                EditorGUILayout.LabelField("This template has no tunable settings. Offers and starting coins are fixed in ShopTrial.");
            }
        }

        private void DrawRoles()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Asset roles", EditorStyles.boldLabel);
            if (plan == null) return;
            for (int i = 0; i < plan.roles.Count; i++)
            {
                TemplateRolePlan rolePlan = plan.roles[i];
                AssetRoleSpec role = rolePlan.role;
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(role.displayName, EditorStyles.boldLabel, GUILayout.Width(180f));
                EditorGUILayout.LabelField(role.required ? "Required" : "Optional", GUILayout.Width(70f));
                EditorGUILayout.LabelField(role.sourceField, GUILayout.ExpandWidth(true));
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.LabelField("Apply", role.applyTarget ?? role.sourceField);
                EditorGUILayout.LabelField("Condition", role.conditionText);

                if (!string.IsNullOrEmpty(rolePlan.objectKey) && rolePlan.asset != null && rolePlan.asset.asset != null)
                {
                    EditorGUILayout.LabelField("Asset", rolePlan.assetName + "  [" + rolePlan.asset.assetType + "]"
                        + (rolePlan.usedDefault ? "  (template default — no saved selection)" : "  (saved selection)"));
                    EditorGUILayout.LabelField("Path", rolePlan.assetPath);
                    EditorGUILayout.LabelField("Object key", rolePlan.objectKey);
                    DrawAssetPreview(rolePlan.asset.asset, role.roleId + "|" + rolePlan.objectKey);
                }
                else if (rolePlan.status == "invalid")
                {
                    EditorGUILayout.HelpBox(role.displayName + ": " + rolePlan.message
                        + (rolePlan.hasStoredSelection ? "\nStored selection: " + rolePlan.storedKey : string.Empty), MessageType.Error);
                }
                else if (rolePlan.status == "missing")
                {
                    EditorGUILayout.HelpBox(role.displayName + ": " + rolePlan.message, MessageType.Error);
                }
                else
                {
                    EditorGUILayout.HelpBox(role.displayName + ": " + rolePlan.message, MessageType.Warning);
                }

                EditorGUILayout.BeginHorizontal();
                UnityEngine.Object picked;
                pickObjects.TryGetValue(role.roleId, out picked);
                picked = EditorGUILayout.ObjectField("Replace with", picked, ExpectedType(role.kind), false, GUILayout.Width(300f));
                pickObjects[role.roleId] = picked;
                if (GUILayout.Button("Use Asset", GUILayout.Width(90f))) ApplyPickedAsset(role, picked);
                if (GUILayout.Button("Open Suggestions", GUILayout.Width(130f)))
                    GameKitAssetLibraryWindow.OpenSuggestions(selectedTemplateId, role.roleId);
                if (GUILayout.Button(role.required ? "Clear Selection" : "Use Template Default", GUILayout.Width(160f)))
                {
                    GameKitAssetRoleSelections.Clear(selectedTemplateId, role.roleId);
                    status = "Cleared saved selection for " + role.displayName + ".";
                    statusType = MessageType.Info;
                    RebuildPlan(true);
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
            }
        }

        private void ApplyPickedAsset(AssetRoleSpec role, UnityEngine.Object picked)
        {
            string key = GameKitAssetScanner.ObjectKeyOf(picked);
            if (string.IsNullOrEmpty(key))
            {
                status = role.displayName + ": choose an asset first.";
                statusType = MessageType.Warning;
                return;
            }
            string error;
            if (GameKitAssetRoleSelections.Select(selectedTemplateId, role.roleId, key, out error))
            {
                pickObjects.Remove(role.roleId);
                status = role.displayName + " = " + key + " (saved for the scene builder).";
                statusType = MessageType.Info;
                RebuildPlan(true);
            }
            else
            {
                status = role.displayName + ": " + error;
                statusType = MessageType.Error;
                RebuildPlan(true);
            }
        }

        private void DrawOutputPath()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Output scene", EditorStyles.boldLabel);
            outputPath = EditorGUILayout.TextField("Scene path", outputPath);
            if (plan != null && !string.IsNullOrEmpty(plan.suggestedPath))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.HelpBox("That path is already used. Suggested path: " + plan.suggestedPath, MessageType.Warning);
                if (GUILayout.Button("Use Suggested Path", GUILayout.Width(150f)))
                {
                    outputPath = plan.suggestedPath;
                    RebuildPlan(true);
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        private void DrawValidation()
        {
            EditorGUILayout.Space();
            if (plan == null) return;
            if (plan.errors.Count > 0)
                EditorGUILayout.HelpBox("Build is blocked:\n" + string.Join("\n", plan.errors.ToArray()), MessageType.Error);
            else
                EditorGUILayout.HelpBox("Validation passed. Ready to build " + plan.displayName + ".", MessageType.Info);
            if (plan.warnings.Count > 0)
                EditorGUILayout.HelpBox(string.Join("\n", plan.warnings.ToArray()), MessageType.Warning);

            using (new EditorGUI.DisabledScope(plan == null || !plan.IsValid || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Build Scene", GUILayout.Height(34f))) BuildFromWindow();
            }
        }

        private void DrawBuildResult()
        {
            if (string.IsNullOrEmpty(lastBuildMessage)) return;
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(lastBuildMessage, lastBuildSuccess ? MessageType.Info : MessageType.Error);
            if (!string.IsNullOrEmpty(lastOutputPath) && AssetDatabase.LoadAssetAtPath<SceneAsset>(lastOutputPath) != null)
            {
                EditorGUILayout.LabelField("Built scene", lastOutputPath);
                if (GUILayout.Button("Open Scene", GUILayout.Width(160f))) OpenBuiltScene();
            }
        }

        internal TemplateSceneBuildResult BuildFromWindow()
        {
            RebuildPlan(true);
            if (plan == null || !plan.IsValid)
            {
                lastBuildSuccess = false;
                lastOutputPath = string.Empty;
                lastBuildMessage = "Build blocked: " + (plan == null ? "validation is missing." : string.Join(" ", plan.errors.ToArray()));
                lastBuildResult = new TemplateSceneBuildResult
                {
                    success = false,
                    templateId = selectedTemplateId,
                    outputPath = outputPath,
                    message = lastBuildMessage
                };
                if (plan != null) lastBuildResult.errors.AddRange(plan.errors);
                return lastBuildResult;
            }
            TemplateSceneBuildResult result = GameKitTemplateSceneBuilder.Build(selectedTemplateId, outputPath, settings);
            lastBuildResult = result;
            lastBuildSuccess = result.success;
            lastBuildMessage = result.message;
            lastOutputPath = result.success ? result.outputPath : string.Empty;
            status = result.success ? "Scene built. Choose a new path to build again." : "Build failed. Check the message below.";
            statusType = result.success ? MessageType.Info : MessageType.Error;
            RebuildPlan(true);
            return result;
        }

        internal void OpenBuiltScene()
        {
            if (string.IsNullOrEmpty(lastOutputPath) || AssetDatabase.LoadAssetAtPath<SceneAsset>(lastOutputPath) == null) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(lastOutputPath, OpenSceneMode.Single);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(lastOutputPath);
            EditorGUIUtility.PingObject(Selection.activeObject);
            status = "Opened " + lastOutputPath;
            statusType = MessageType.Info;
        }

        private static Type ExpectedType(AssetRoleKind kind)
        {
            switch (kind)
            {
                case AssetRoleKind.Sprite: return typeof(Sprite);
                case AssetRoleKind.Audio: return typeof(AudioClip);
                default: return typeof(GameObject);
            }
        }

        private static int IndexOfSpec(IReadOnlyList<TemplateSceneSpec> specs, string templateId)
        {
            for (int i = 0; i < specs.Count; i++) if (specs[i].templateId == templateId) return i;
            return 0;
        }

        private void DrawAssetPreview(UnityEngine.Object asset, string cacheKey)
        {
            if (asset == null) return;
            if (asset is AudioClip clip)
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Play", GUILayout.Width(60f))) PlayClip(clip);
                if (GUILayout.Button("Stop", GUILayout.Width(60f))) StopClip();
                GUILayout.Label(Mathf.RoundToInt(clip.length * 1000f) + " ms | " + clip.frequency + " Hz | " + clip.channels + " ch", EditorStyles.miniLabel);
                EditorGUILayout.EndHorizontal();
                return;
            }
            Texture preview;
            previewCache.TryGetValue(cacheKey, out preview);
            if (preview == null)
            {
                preview = AssetPreview.GetAssetPreview(asset);
                if (preview == null && asset is Sprite sprite) preview = sprite.texture;
                if (preview == null) preview = AssetPreview.GetMiniThumbnail(asset);
                if (preview != null) previewCache[cacheKey] = preview;
                else Repaint();
            }
            if (preview != null)
            {
                Rect area = GUILayoutUtility.GetRect(84f, 84f, GUILayout.ExpandWidth(false));
                EditorGUI.DrawPreviewTexture(area, preview, null, ScaleMode.ScaleToFit);
            }
            else
            {
                EditorGUILayout.LabelField("Preview is loading...", EditorStyles.miniLabel);
            }
        }

        private void PlayClip(AudioClip clip)
        {
            try
            {
                Type audioUtil = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AudioUtil");
                MethodInfo play = audioUtil == null ? null : audioUtil.GetMethod("PlayPreviewClip",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                    new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
                if (play == null)
                {
                    MethodInfo legacy = audioUtil == null ? null : audioUtil.GetMethod("PlayClip",
                        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(AudioClip), typeof(bool), typeof(long) }, null);
                    if (legacy == null) { status = "Audio preview is not available in this Unity version."; statusType = MessageType.Warning; return; }
                    StopClip();
                    legacy.Invoke(null, new object[] { clip, false, 0L });
                    return;
                }
                StopClip();
                play.Invoke(null, new object[] { clip, 0, false });
            }
            catch (Exception exception)
            {
                status = "Audio preview failed: " + exception.Message;
                statusType = MessageType.Warning;
            }
        }

        private void StopClip()
        {
            try
            {
                Type audioUtil = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AudioUtil");
                MethodInfo stop = audioUtil == null ? null : audioUtil.GetMethod("StopPreviewClip", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (stop != null) { stop.Invoke(null, null); return; }
                MethodInfo legacy = audioUtil == null ? null : audioUtil.GetMethod("StopAllClips", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (legacy != null) legacy.Invoke(null, null);
            }
            catch (Exception) { }
        }

        private void OnDisable()
        {
            StopClip();
        }

        // Helpers used by the Edit Mode checks. They exercise the same state and methods as the window controls.
        internal static GameKitTemplateLibraryWindow OpenForTests()
        {
            Open();
            GameKitTemplateLibraryWindow[] windows = Resources.FindObjectsOfTypeAll<GameKitTemplateLibraryWindow>();
            return windows.Length > 0 ? windows[0] : null;
        }

        internal void SelectTemplateForTests(string templateId)
        {
            SwitchTemplate(templateId);
        }

        internal void SetOutputPathForTests(string path)
        {
            outputPath = path;
            RebuildPlan(true);
        }

        internal TemplateScenePlan PlanForTests
        {
            get
            {
                RebuildPlan(true);
                return plan;
            }
        }

        internal string OutputPathForTests { get { return outputPath; } }
        internal string LastOutputPathForTests { get { return lastOutputPath; } }
    }
}
#endif
