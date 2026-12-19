#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Single dashboard for modules, presets, plan preview, safe dry-run/apply and rollback.</summary>
    public sealed class GameBuilderDashboardWindow : EditorWindow
    {
        private string requestText = "Build a gem shop with offers, purchase feedback and analytics";
        private GameFeatureRecipe previewRecipe;
        private GenerationPlan previewPlan;
        private string lastManifestId = "";
        private string statusMessage = "Ready.";
        private bool approved;
        private int selectedPresetIndex;
        private Vector2 scroll;

        [MenuItem("Ghomash/GameKit/Stage 16/Open Game Builder Dashboard", priority = 40)]
        public static void Open()
        {
            GameBuilderDashboardWindow window = GetWindow<GameBuilderDashboardWindow>(false, "Game Builder", true);
            window.minSize = new Vector2(520f, 420f);
            window.Show();
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("GDK Game Builder", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Plans and generated files are local. Apply needs the approval box. All output stays inside " + GameKitSafeGenerator.OutputRoot + "/.", MessageType.Info);

            EditorGUILayout.LabelField("Modules (" + GameModuleRegistry.All.Count + ")", EditorStyles.boldLabel);
            for (int i = 0; i < GameModuleRegistry.All.Count; i++)
            {
                GameModuleDefinition module = GameModuleRegistry.All[i];
                EditorGUILayout.LabelField("  " + module.id + " - " + module.displayName + " [" + module.category + "]");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Presets", EditorStyles.boldLabel);
            IReadOnlyList<GameBuilderPreset> presets = GameBuilderPresets.All;
            string[] presetNames = new string[presets.Count];
            for (int i = 0; i < presets.Count; i++) presetNames[i] = presets[i].title;
            selectedPresetIndex = EditorGUILayout.Popup("Preset", Mathf.Clamp(selectedPresetIndex, 0, presets.Count - 1), presetNames);
            if (GUILayout.Button("Use Selected Preset"))
            {
                requestText = presets[Mathf.Clamp(selectedPresetIndex, 0, presets.Count - 1)].request;
                statusMessage = "Preset loaded into the request box.";
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Request", EditorStyles.boldLabel);
            requestText = EditorGUILayout.TextArea(requestText, GUILayout.MinHeight(48f));
            if (GUILayout.Button("Preview Plan")) BuildPreview();
            if (GUILayout.Button("Dry Run (no file is written)"))
            {
                BuildPreview();
                if (previewRecipe != null)
                {
                    previewPlan = GameKitSafeGenerator.DryRun(previewRecipe, GameKitSafeGenerator.OutputRoot + "/GameBuilder/Plan");
                    statusMessage = previewPlan.allowed
                        ? "Dry run allowed. " + previewPlan.entries.Count + " file(s) would be created."
                        : "Dry run blocked: " + string.Join("; ", previewPlan.errors.ToArray());
                }
            }

            if (previewPlan != null)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Plan Preview", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Steps", (previewRecipe == null ? 0 : previewRecipe.steps.Count).ToString());
                for (int i = 0; i < previewPlan.entries.Count; i++) EditorGUILayout.LabelField("  " + previewPlan.entries[i].path);
                for (int i = 0; i < previewPlan.errors.Count; i++) EditorGUILayout.HelpBox(previewPlan.errors[i], MessageType.Error);
                approved = EditorGUILayout.Toggle("I reviewed this plan and approve Apply", approved);
                GUI.enabled = approved && previewPlan.allowed && previewRecipe != null;
                if (GUILayout.Button("Apply Approved Plan"))
                {
                    GenerationResult result = GameKitSafeGenerator.Apply(previewRecipe, previewPlan.outputFolder, approved);
                    if (result.ok) { lastManifestId = result.manifestId; statusMessage = "Applied. Manifest: " + result.manifestPath; }
                    else statusMessage = "Apply failed: " + string.Join("; ", result.errors.ToArray());
                    approved = false;
                }
                GUI.enabled = true;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Rollback", EditorStyles.boldLabel);
            lastManifestId = EditorGUILayout.TextField("Manifest Id", lastManifestId);
            if (GUILayout.Button("Rollback Last Applied Plan") && !string.IsNullOrEmpty(lastManifestId))
            {
                GenerationResult rollback = GameKitSafeGenerator.Rollback(lastManifestId);
                statusMessage = rollback.ok ? "Rolled back " + rollback.removedFiles.Count + " file(s)." : "Rollback failed: " + string.Join("; ", rollback.errors.ToArray());
            }
            EditorGUILayout.HelpBox(statusMessage, MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        private void BuildPreview()
        {
            try
            {
                var provider = new OfflineAiPlanProvider();
                if (previewRecipe != null) DestroyImmediate(previewRecipe);
                previewRecipe = provider.CreatePlan(requestText);
                previewPlan = GameKitSafeGenerator.DryRun(previewRecipe, GameKitSafeGenerator.OutputRoot + "/GameBuilder/Plan");
                PlanValidationResult validation = GameBuilderPlanValidator.Validate(previewRecipe);
                statusMessage = validation.valid
                    ? "Plan is valid. Provider: " + provider.ProviderId + ". Steps: " + previewRecipe.steps.Count + "."
                    : "Plan is not valid: " + string.Join("; ", validation.errors.ToArray());
            }
            catch (System.Exception exception)
            {
                statusMessage = "Preview failed: " + exception.Message;
            }
        }

        private void OnDestroy()
        {
            if (previewRecipe != null) DestroyImmediate(previewRecipe);
        }
    }
}
#endif
