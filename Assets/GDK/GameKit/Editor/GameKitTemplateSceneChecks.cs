#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Edit Mode checks for the Template Library scene builder.
    /// Run from Ghomash/GameKit/Checks/Run Template Scene Checks.
    /// </summary>
    public static class GameKitTemplateSceneChecks
    {
        private const string ReportPath = "Assets/GameKit/AI/TemplateSceneChecksReport.json";
        private const string TempRoot = "Assets/TempTemplateSceneChecks";
        private const string RealMultiSpritePath = "Assets/GDK/Plugins/Feel v5/MMTools/Accessories/MMDebugMenu/Sprites/MMDebugMenuSpritesheet.png";
        private static readonly Dictionary<string, string> deliverableKeys = new Dictionary<string, string>();

        [Serializable]
        public sealed class Report
        {
            public string generatedAtUtc;
            public int passed;
            public int failed;
            public string[] results;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Templates/Run Template Scene Checks")]
        public static void RunMenu()
        {
            Report report = Run();
            Debug.Log("[GameKit][TemplateSceneChecks] passed=" + report.passed + " failed=" + report.failed);
        }

        public static Report Run()
        {
            var results = new List<string>();
            int passed = 0;
            int failed = 0;
            Action<string, bool, string> check = delegate(string name, bool ok, string detail)
            {
                if (ok) passed++; else failed++;
                results.Add((ok ? "PASS " : "FAIL ") + name + " | " + detail);
            };

            string originalSelections = File.Exists(GameKitAssetRoleSelections.StorePath) ? File.ReadAllText(GameKitAssetRoleSelections.StorePath) : null;
            string deliverableSelections = null;
            bool tempAssetsCreated = false;
            var baseHashes = new Dictionary<string, string>();
            string[] baseFiles =
            {
                "Assets/GameKit/AI/PickupDemo.unity",
                "Assets/GameKit/Scenes/GemRush.unity",
                "Assets/GameKit/Prefabs/GameKitRoot.prefab"
            };
            try
            {
                CleanupTemp();
                AssetDatabase.SaveAssets();
                AssetCatalog existing = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                if (existing == null || existing.entries == null || existing.entries.Count < 1000) GameKitAssetScanner.ScanAssets("Assets");
                for (int i = 0; i < baseFiles.Length; i++)
                    if (File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(baseFiles[i])))
                        baseHashes[baseFiles[i]] = Sha1(baseFiles[i]);

                // ---- 1. Role definitions stay the single source for role rules ----
                AssetRoleSpec gemRole = GameKitAssetRoleRecommender.FindRole("gemrush", "gemrush.gem");
                AssetRoleSpec gemSound = GameKitAssetRoleRecommender.FindRole("gemrush", "gemrush.collect_sound");
                AssetRoleSpec pickupVisual = GameKitAssetRoleRecommender.FindRole("pickup", "pickup.visual");
                AssetRoleSpec shopIcon = GameKitAssetRoleRecommender.FindRole("shoptrial", "shoptrial.icon");
                AssetMetadata defaultClip;
                string defaultError;
                bool defaultClipOk = GameKitAssetRoleRecommender.TryResolveDefault(gemSound, out defaultClip, out defaultError);
                check("role_required_optional_and_targets",
                    pickupVisual != null && pickupVisual.required && gemRole != null && gemRole.required
                    && gemRole != null && !string.IsNullOrEmpty(gemRole.applyTarget) && gemRole.applyTarget.Contains("gemSprites[0]")
                    && gemSound != null && !gemSound.required && !string.IsNullOrEmpty(gemSound.defaultPath)
                    && shopIcon != null && shopIcon.required && !string.IsNullOrEmpty(shopIcon.applyTarget)
                    && GameKitAssetRoleRecommender.FindRole("pickup", "pickup.sound").required
                    && GameKitAssetRoleRecommender.FindRole("pickup", "pickup.effect").required
                    && GameKitAssetRoleRecommender.FindRole("shoptrial", "shoptrial.purchase_sound").required
                    && GameKitAssetRoleRecommender.FindRole("shoptrial", "shoptrial.purchase_effect").required,
                    "gemrush.gem required=" + (gemRole != null && gemRole.required) + " apply=" + (gemRole == null ? "" : gemRole.applyTarget)
                    + " | gemrush.collect_sound required=" + (gemSound != null && gemSound.required) + " default=" + (gemSound == null ? "" : gemSound.defaultPath));
                check("optional_default_resolves_with_same_rules",
                    defaultClipOk && defaultClip != null && defaultClip.objectKey == GameKitAssetScanner.ObjectKeyOf(defaultClip.asset),
                    defaultClipOk ? defaultClip.objectName + " @ " + defaultClip.path + " key=" + defaultClip.objectKey : defaultError);
                check("three_template_specs",
                    GameKitTemplateSceneBuilder.Specs.Count == 3
                    && GameKitTemplateSceneBuilder.FindSpec("pickup") != null && GameKitTemplateSceneBuilder.FindSpec("gemrush") != null
                    && GameKitTemplateSceneBuilder.FindSpec("shoptrial") != null
                    && GameKitTemplateSceneBuilder.FindSpec("pickup").defaultOutputPath == GameKitTemplateSceneBuilder.PickupOutputPath
                    && GameKitTemplateSceneBuilder.FindSpec("gemrush").defaultOutputPath == GameKitTemplateSceneBuilder.GemRushOutputPath
                    && GameKitTemplateSceneBuilder.FindSpec("shoptrial").defaultOutputPath == GameKitTemplateSceneBuilder.ShopTrialOutputPath,
                    string.Join("; ", GameKitTemplateSceneBuilder.Specs.Select(s => s.templateId + "->" + s.defaultOutputPath + " base=" + s.baseScenePath).ToArray()));

                // ---- 2. Ensure selections and build the three deliverable scenes ----
                string[] order = { "pickup", "gemrush", "shoptrial" };
                for (int i = 0; i < order.Length; i++)
                {
                    string templateId = order[i];
                    string selectionDetail;
                    bool selectionsOk = EnsureSelections(templateId, out selectionDetail);
                    check("selections_" + templateId, selectionsOk, selectionDetail);
                    TemplateSceneSpec spec = GameKitTemplateSceneBuilder.FindSpec(templateId);
                    string path = spec.defaultOutputPath;
                    bool existed = File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(path));
                    TemplateSceneBuildResult result = new TemplateSceneBuildResult { success = existed };
                    if (!existed) result = GameKitTemplateSceneBuilder.Build(templateId, path, GameKitTemplateSceneBuilder.DefaultSettings());
                    bool savedOk;
                    string savedDetail = ValidateSavedScene(templateId, path, out savedOk);
                    check("deliverable_" + templateId + (existed ? "_present" : "_built"),
                        result.success && File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(path)),
                        (existed ? "existing scene reused; " : result.message + " applied=" + string.Join(",", result.applied.Select(a => a.roleId + ":" + a.objectKey).ToArray()) + "; ")
                        + "saved validation=" + savedOk + " " + savedDetail);
                    check("deliverable_" + templateId + "_reopened_references", savedOk, savedDetail);
                }
                deliverableSelections = File.Exists(GameKitAssetRoleSelections.StorePath) ? File.ReadAllText(GameKitAssetRoleSelections.StorePath) : null;
                deliverableKeys.Clear();
                for (int i = 0; i < order.Length; i++)
                {
                    AssetRoleTemplate template = GameKitAssetRoleRecommender.FindTemplate(order[i]);
                    for (int roleIndex = 0; roleIndex < template.roles.Count; roleIndex++)
                    {
                        string roleId = template.roles[roleIndex].roleId;
                        AssetRoleSelectionRecord record = GameKitAssetRoleSelections.Get(order[i], roleId);
                        if (record != null) deliverableKeys[order[i] + "/" + roleId] = record.objectKey;
                    }
                }

                bool baseUnchanged = true;
                foreach (KeyValuePair<string, string> pair in baseHashes)
                    if (Sha1(pair.Key) != pair.Value) baseUnchanged = false;
                check("base_scenes_and_prefabs_unchanged", baseUnchanged,
                    "checked " + baseHashes.Count + " base file(s): " + string.Join(", ", baseHashes.Keys.ToArray()));

                // ---- 3. Temp assets for isolated checks ----
                CleanupTemp();
                EnsureFolder(TempRoot);
                string multiPath = TempRoot + "/gems_two.png";
                string wavPath = TempRoot + "/pickup_coin.wav";
                string prefabPath = TempRoot + "/fx_sparkle.prefab";
                CreateMultiSpriteTexture(multiPath);
                CreateWav(wavPath, 0.3f);
                CreatePrefab(prefabPath, true);
                tempAssetsCreated = true;
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                GameKitAssetScanner.ScanAssets(TempRoot);
                AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                List<AssetMetadata> tempEntries = catalog.entries.Where(e => e != null && e.path != null && e.path.StartsWith(TempRoot + "/", StringComparison.Ordinal)).ToList();
                List<AssetMetadata> tempSprites = tempEntries.Where(e => e.path == multiPath && e.assetType == GdkAssetType.Sprite).OrderBy(e => e.objectName, StringComparer.Ordinal).ToList();
                AssetMetadata tempWav = tempEntries.FirstOrDefault(e => e.path == wavPath);
                AssetMetadata tempPrefab = tempEntries.FirstOrDefault(e => e.path == prefabPath);
                check("temp_assets_created", tempSprites.Count == 2 && tempWav != null && tempPrefab != null,
                    "sprites=" + tempSprites.Count + " wav=" + (tempWav != null) + " prefab=" + (tempPrefab != null));
                if (tempSprites.Count != 2 || tempWav == null || tempPrefab == null)
                    throw new InvalidOperationException("Temporary check assets were not created correctly.");

                // ---- 4. Multi-sprite Texture: selected sub-sprite keeps its exact Local File ID after save and reopen ----
                string selectError;
                AssetMetadata chosenSubSprite = tempSprites[1];
                bool selectedSub = GameKitAssetRoleSelections.Select("pickup", "pickup.visual", chosenSubSprite.objectKey, out selectError);
                string multiScenePath = TempRoot + "/PickupMultiSprite.unity";
                TemplateSceneBuildResult multiBuild = GameKitTemplateSceneBuilder.Build("pickup", multiScenePath, GameKitTemplateSceneBuilder.DefaultSettings());
                string multiDetail;
                bool multiOk = ReopenAndCheckPickupSprite(multiScenePath, chosenSubSprite, out multiDetail);
                check("multi_sprite_selection_build_and_reopen",
                    selectedSub && multiBuild.success && multiOk && chosenSubSprite.isSubAsset && chosenSubSprite.localFileId != tempSprites[0].localFileId,
                    "selected=" + chosenSubSprite.objectName + " key=" + chosenSubSprite.objectKey + " guid=" + chosenSubSprite.guid
                    + " localId=" + chosenSubSprite.localFileId + " | " + multiBuild.message + " | " + multiDetail);
                File.WriteAllText(TempRoot + "/multi_yaml_probe.txt", "localId=" + chosenSubSprite.localFileId + " guid=" + chosenSubSprite.guid);

                // Same test with a real multi-sprite Texture that already exists in the project.
                string realMultiDetail = "not run";
                bool realMultiOk = false;
                if (File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(RealMultiSpritePath)))
                {
                    UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(RealMultiSpritePath);
                    Sprite realSprite = all.OfType<Sprite>().FirstOrDefault(s => s.name != null && s.name.Contains("Check")) ?? all.OfType<Sprite>().FirstOrDefault();
                    if (realSprite != null)
                    {
                        string realKey = GameKitAssetScanner.ObjectKeyOf(realSprite);
                        bool realSelected = GameKitAssetRoleSelections.Select("pickup", "pickup.visual", realKey, out selectError);
                        AssetMetadata realMeta;
                        string realError;
                        bool realValid = GameKitAssetRoleRecommender.TryValidateSelection("pickup", "pickup.visual", realKey, out realMeta, out realError);
                        string realScenePath = TempRoot + "/PickupRealMultiSprite.unity";
                        TemplateSceneBuildResult realBuild = GameKitTemplateSceneBuilder.Build("pickup", realScenePath, GameKitTemplateSceneBuilder.DefaultSettings());
                        realMultiOk = realSelected && realValid && realBuild.success
                            && ReopenAndCheckPickupSprite(realScenePath, realMeta, out realMultiDetail);
                        if (realSelected && realValid && realBuild.success && !realMultiOk) realMultiDetail = "verification failed: " + realMultiDetail;
                        if (realMeta != null) realMultiDetail = "real texture=" + RealMultiSpritePath + " sprite=" + realMeta.objectName + " key=" + realKey + " | " + realMultiDetail;
                        else realMultiDetail = "real sprite not valid: " + realError;
                    }
                }
                check("real_multi_sprite_asset_reopen", realMultiOk, realMultiDetail);

                // Restore pickup.visual to the deliverable selection.
                GameKitAssetRoleSelections.Select("pickup", "pickup.visual", DeliverableKey("pickup", "pickup.visual"), out selectError);

                // ---- 5. Optional role without selection shows and applies the template default ----
                GameKitAssetRoleSelections.Clear("gemrush", "gemrush.collect_sound");
                string optionalPath = TempRoot + "/GemRushOptionalDefault.unity";
                TemplateScenePlan optionalPlan = GameKitTemplateSceneBuilder.Validate("gemrush", optionalPath, GameKitTemplateSceneBuilder.DefaultSettings());
                TemplateRolePlan optionalRole = optionalPlan.roles.FirstOrDefault(r => r.role.roleId == "gemrush.collect_sound");
                TemplateSceneBuildResult optionalBuild = GameKitTemplateSceneBuilder.Build("gemrush", optionalPath, GameKitTemplateSceneBuilder.DefaultSettings());
                string optionalSavedDetail;
                bool optionalSavedOk;
                ValidateSavedScene("gemrush", optionalPath, out optionalSavedOk, out optionalSavedDetail);
                check("optional_role_default_shown_and_applied",
                    optionalRole != null && optionalRole.status == "default" && optionalRole.usedDefault && optionalRole.objectKey == defaultClip.objectKey
                    && optionalPlan.IsValid && optionalBuild.success && optionalSavedOk
                    && optionalBuild.applied.Any(a => a.roleId == "gemrush.collect_sound" && a.usedDefault && a.objectKey == defaultClip.objectKey),
                    "plan=" + (optionalRole == null ? "missing" : optionalRole.status + "/" + optionalRole.message + " key=" + optionalRole.objectKey)
                    + " build=" + optionalBuild.success + " applied=" + string.Join(",", optionalBuild.applied.Select(a => a.roleId + ":" + a.objectKey + (a.usedDefault ? "(default)" : "")).ToArray())
                    + " | " + optionalSavedDetail);
                GameKitAssetRoleSelections.Select("gemrush", "gemrush.collect_sound", DeliverableKey("gemrush", "gemrush.collect_sound"), out selectError);

                // ---- 6. Invalid settings block build; valid settings are applied to the saved scene ----
                TemplateSceneSettings badSettings = GameKitTemplateSceneBuilder.DefaultSettings();
                badSettings.roundSeconds = 0f;
                badSettings.gemLifetime = 0.1f;
                badSettings.spawnInterval = 0.05f;
                badSettings.maxLives = 0;
                string badSettingsPath = TempRoot + "/GemRushBadSettings.unity";
                TemplateScenePlan badPlan = GameKitTemplateSceneBuilder.Validate("gemrush", badSettingsPath, badSettings);
                TemplateSceneBuildResult badBuild = GameKitTemplateSceneBuilder.Build("gemrush", badSettingsPath, badSettings);
                check("invalid_settings_block_build",
                    !badPlan.IsValid && badPlan.errors.Count >= 4 && !badBuild.success && !File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(badSettingsPath)),
                    "errors=" + badPlan.errors.Count + " [" + string.Join(" / ", badPlan.errors.Take(4).ToArray()) + "] outputExists=" + File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(badSettingsPath)));
                TemplateSceneSettings goodSettings = GameKitTemplateSceneBuilder.DefaultSettings();
                goodSettings.roundSeconds = 12f;
                goodSettings.gemLifetime = 0.8f;
                goodSettings.spawnInterval = 0.4f;
                goodSettings.maxLives = 2;
                string goodSettingsPath = TempRoot + "/GemRushCustomSettings.unity";
                TemplateSceneBuildResult goodBuild = GameKitTemplateSceneBuilder.Build("gemrush", goodSettingsPath, goodSettings);
                string settingsDetail;
                bool settingsOk = ReopenAndCheckGemRushSettings(goodSettingsPath, goodSettings, out settingsDetail);
                check("valid_settings_applied", goodBuild.success && settingsOk, goodBuild.message + " | " + settingsDetail);

                // ---- 7. Missing required role blocks build and creates no output ----
                GameKitAssetRoleSelections.Clear("pickup", "pickup.effect");
                string missingPath = TempRoot + "/PickupMissingRequired.unity";
                TemplateScenePlan missingPlan = GameKitTemplateSceneBuilder.Validate("pickup", missingPath, GameKitTemplateSceneBuilder.DefaultSettings());
                TemplateSceneBuildResult missingBuild = GameKitTemplateSceneBuilder.Build("pickup", missingPath, GameKitTemplateSceneBuilder.DefaultSettings());
                check("missing_required_role_blocked",
                    !missingPlan.IsValid && missingPlan.errors.Any(e => e.Contains("Pickup effect") && e.Contains("required"))
                    && !missingBuild.success && missingBuild.errors.Any(e => e.Contains("Pickup effect"))
                    && !File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(missingPath)),
                    "planErrors=[" + string.Join(" / ", missingPlan.errors.ToArray()) + "] outputExists=" + File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(missingPath)));
                GameKitAssetRoleSelections.Select("pickup", "pickup.effect", DeliverableKey("pickup", "pickup.effect"), out selectError);

                // ---- 8. Deleted required entry: real operation result, window plan and output files ----
                GameKitAssetRoleSelections.Select("pickup", "pickup.sound", tempWav.objectKey, out selectError);
                AssetDatabase.DeleteAsset(wavPath);
                AssetDatabase.Refresh();
                GameKitAssetScanner.ScanAssets(TempRoot);
                string deletedPath = TempRoot + "/PickupDeletedRequired.unity";
                TemplateScenePlan deletedPlan = GameKitTemplateSceneBuilder.Validate("pickup", deletedPath, GameKitTemplateSceneBuilder.DefaultSettings());
                TemplateSceneBuildResult deletedBuild = GameKitTemplateSceneBuilder.Build("pickup", deletedPath, GameKitTemplateSceneBuilder.DefaultSettings());
                GameKitTemplateLibraryWindow window = GameKitTemplateLibraryWindow.OpenForTests();
                window.SelectTemplateForTests("pickup");
                window.SetOutputPathForTests(deletedPath);
                TemplateScenePlan windowStalePlan = window.PlanForTests;
                TemplateSceneBuildResult windowStaleBuild = window.BuildFromWindow();
                check("deleted_required_entry_blocked",
                    !deletedPlan.IsValid && deletedPlan.errors.Any(e => e.Contains("Pickup sound") && e.Contains("not in the current catalog"))
                    && !deletedBuild.success && !File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(deletedPath))
                    && !File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(deletedPath + ".meta")),
                    "planErrors=[" + string.Join(" / ", deletedPlan.errors.ToArray()) + "] buildSuccess=" + deletedBuild.success
                    + " outputExists=" + File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(deletedPath)));
                check("window_shows_deleted_role_name_and_reason",
                    windowStalePlan.errors.Any(e => e.Contains("Pickup sound") && e.Contains("not in the current catalog"))
                    && !windowStaleBuild.success && !File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(deletedPath)),
                    "windowErrors=[" + string.Join(" / ", windowStalePlan.errors.ToArray()) + "] windowBuildSuccess=" + windowStaleBuild.success);
                GameKitAssetRoleSelections.Select("pickup", "pickup.sound", DeliverableKey("pickup", "pickup.sound"), out selectError);

                // ---- 9. Duplicate output path: suggested alternative, existing file untouched, no extra output ----
                string duplicatePath = multiScenePath;
                string duplicateHashBefore = Sha1(duplicatePath);
                string[] filesBefore = Directory.GetFiles(GameKitTemplateSceneBuilder.ToAbsolute(TempRoot)).OrderBy(p => p, StringComparer.Ordinal).ToArray();
                TemplateScenePlan duplicatePlan = GameKitTemplateSceneBuilder.Validate("pickup", duplicatePath, GameKitTemplateSceneBuilder.DefaultSettings());
                TemplateSceneBuildResult duplicateBuild = GameKitTemplateSceneBuilder.Build("pickup", duplicatePath, GameKitTemplateSceneBuilder.DefaultSettings());
                string duplicateHashAfter = Sha1(duplicatePath);
                string[] filesAfter = Directory.GetFiles(GameKitTemplateSceneBuilder.ToAbsolute(TempRoot)).OrderBy(p => p, StringComparer.Ordinal).ToArray();
                bool suggestedOk = !string.IsNullOrEmpty(duplicatePlan.suggestedPath) && duplicatePlan.suggestedPath != duplicatePath
                    && !File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(duplicatePlan.suggestedPath));
                TemplateScenePlan suggestedPlan = suggestedOk ? GameKitTemplateSceneBuilder.Validate("pickup", duplicatePlan.suggestedPath, GameKitTemplateSceneBuilder.DefaultSettings()) : null;
                check("duplicate_output_path_blocked_and_suggested",
                    !duplicatePlan.IsValid && duplicatePlan.errors.Any(e => e.Contains("already exists"))
                    && suggestedOk && duplicateBuild.success == false && duplicateHashBefore == duplicateHashAfter
                    && filesBefore.SequenceEqual(filesAfter)
                    && suggestedPlan != null && suggestedPlan.IsValid,
                    "error=" + string.Join(" / ", duplicatePlan.errors.ToArray()) + " suggested=" + duplicatePlan.suggestedPath
                    + " suggestedPlanValid=" + (suggestedPlan != null && suggestedPlan.IsValid)
                    + " fileUnchanged=" + (duplicateHashBefore == duplicateHashAfter) + " noNewFiles=" + filesBefore.SequenceEqual(filesAfter));

                // ---- 10. Failed build after initial output removes only outputs created by that run ----
                string keepPath = TempRoot + "/KeepUnrelated/keep.txt";
                EnsureFolder(TempRoot + "/KeepUnrelated");
                File.WriteAllText(GameKitTemplateSceneBuilder.ToAbsolute(keepPath), "keep me");
                string keepHashBefore = Sha1(keepPath);
                string failureScene = TempRoot + "/FailureCleanup/Sub/Scene.unity";
                TemplateSceneBuildResult failureBuild;
                GameKitTemplateSceneBuilder.TestFailureAfterSave = delegate(string path) { throw new InvalidOperationException("Injected failure after save"); };
                try { failureBuild = GameKitTemplateSceneBuilder.Build("pickup", failureScene, GameKitTemplateSceneBuilder.DefaultSettings()); }
                finally { GameKitTemplateSceneBuilder.TestFailureAfterSave = null; }
                bool failureCleaned = !File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(failureScene))
                    && !Directory.Exists(GameKitTemplateSceneBuilder.ToAbsolute(TempRoot + "/FailureCleanup"))
                    && failureBuild.removedOutputs.Contains(failureScene)
                    && failureBuild.removedOutputs.Contains(TempRoot + "/FailureCleanup/Sub")
                    && failureBuild.removedOutputs.Contains(TempRoot + "/FailureCleanup");
                check("failed_build_cleanup_limited_to_own_outputs",
                    !failureBuild.success && failureCleaned && File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(keepPath)) && Sha1(keepPath) == keepHashBefore,
                    "success=" + failureBuild.success + " message=" + failureBuild.message + " removed=[" + string.Join(",", failureBuild.removedOutputs.ToArray())
                    + "] unrelatedKept=" + File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(keepPath)));

                // ---- 11. Template Library window workflow through its real state and build methods ----
                window = GameKitTemplateLibraryWindow.OpenForTests();
                var windowParts = new List<string>();
                bool windowSelectionsOk = window != null;
                for (int i = 0; i < order.Length; i++)
                {
                    string templateId = order[i];
                    window.SelectTemplateForTests(templateId);
                    TemplateScenePlan plan = window.PlanForTests;
                    AssetRoleTemplate definition = GameKitAssetRoleRecommender.FindTemplate(templateId);
                    bool keysMatch = plan.roles.Count == definition.roles.Count;
                    foreach (TemplateRolePlan rolePlan in plan.roles)
                    {
                        AssetRoleSelectionRecord record = GameKitAssetRoleSelections.Get(templateId, rolePlan.role.roleId);
                        if (record == null || rolePlan.objectKey != record.objectKey) keysMatch = false;
                    }
                    bool dupSuggested = !string.IsNullOrEmpty(plan.suggestedPath) && plan.errors.Any(e => e.Contains("already exists"));
                    windowSelectionsOk &= keysMatch && dupSuggested;
                    windowParts.Add(templateId + ":roles=" + plan.roles.Count + " keysMatch=" + keysMatch + " defaultExists=true suggested=" + plan.suggestedPath);
                }
                string windowPickupPath = TempRoot + "/WindowBuiltPickup.unity";
                window.SelectTemplateForTests("pickup");
                window.SetOutputPathForTests(windowPickupPath);
                TemplateScenePlan windowPlan = window.PlanForTests;
                TemplateSceneBuildResult windowBuild = window.BuildFromWindow();
                bool windowBuilt = windowPlan.IsValid && windowBuild.success && window.LastOutputPathForTests == windowPickupPath
                    && File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(windowPickupPath));
                string savedPickupCheck;
                bool windowVisualDefault;
                AssetMetadata windowVisual = ResolveExpected("pickup", "pickup.visual", out windowVisualDefault);
                bool windowSavedOk = windowBuild.success && ReopenAndCheckPickupSprite(windowPickupPath, windowVisual, out savedPickupCheck);
                window.SetOutputPathForTests(windowPickupPath);
                TemplateScenePlan windowDuplicatePlan = window.PlanForTests;
                bool windowDuplicate = !windowDuplicatePlan.IsValid && !string.IsNullOrEmpty(windowDuplicatePlan.suggestedPath);
                check("window_opens_and_reads_saved_object_keys", window != null && windowSelectionsOk, string.Join("; ", windowParts.ToArray()));
                check("window_build_and_duplicate_suggestion",
                    windowBuilt && windowSavedOk && windowDuplicate,
                    "build=" + windowBuild.message + " lastPath=" + window.LastOutputPathForTests + " duplicateSuggested=" + windowDuplicatePlan.suggestedPath);
                window.Close();

                // ---- 12. Base files still unchanged after all temp builds ----
                baseUnchanged = true;
                foreach (KeyValuePair<string, string> pair in baseHashes)
                    if (Sha1(pair.Key) != pair.Value) baseUnchanged = false;
                check("base_files_unchanged_after_all_builds", baseUnchanged,
                    "checked " + baseHashes.Count + " base file(s)");
            }
            catch (Exception exception)
            {
                check("unexpected_exception", false, exception.ToString());
                Debug.LogException(exception);
            }
            finally
            {
                GameKitTemplateSceneBuilder.TestFailureAfterSave = null;
                try { CleanupTemp(); } catch (Exception) { }
                try
                {
                    RestoreStore(deliverableSelections ?? originalSelections);
                    if (tempAssetsCreated) GameKitAssetScanner.ScanAssets("Assets");
                }
                catch (Exception exception) { Debug.LogWarning("[GameKit][TemplateSceneChecks] Cleanup warning: " + exception.Message); }
            }

            Report report = new Report
            {
                generatedAtUtc = DateTime.UtcNow.ToString("O"),
                passed = passed,
                failed = failed,
                results = results.ToArray()
            };
            try
            {
                if (!AssetDatabase.IsValidFolder("Assets/GameKit")) AssetDatabase.CreateFolder("Assets", "GameKit");
                if (!AssetDatabase.IsValidFolder("Assets/GameKit/AI")) AssetDatabase.CreateFolder("Assets/GameKit", "AI");
                File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true), Encoding.UTF8);
                AssetDatabase.ImportAsset(ReportPath);
            }
            catch (Exception exception) { Debug.LogWarning("[GameKit][TemplateSceneChecks] Could not write report: " + exception.Message); }
            return report;
        }

        private static bool EnsureSelections(string templateId, out string detail)
        {
            var parts = new List<string>();
            bool ok = true;
            AssetRoleTemplate definition = GameKitAssetRoleRecommender.FindTemplate(templateId);
            for (int i = 0; i < definition.roles.Count; i++)
            {
                AssetRoleSpec role = definition.roles[i];
                AssetMetadata asset;
                string error = string.Empty;
                bool valid = false;
                AssetRoleSelectionRecord record = GameKitAssetRoleSelections.Get(templateId, role.roleId);
                if (record != null)
                {
                    valid = GameKitAssetRoleRecommender.TryValidateSelection(templateId, role.roleId, record.objectKey, out asset, out error);
                    if (!valid) asset = null;
                }
                else asset = null;
                if (!valid)
                {
                    AssetRoleSuggestionResult suggestion = GameKitAssetRoleRecommender.Suggest(templateId, role.roleId, 5);
                    AssetRoleSuggestion top = suggestion.suggestions.FirstOrDefault();
                    if (top == null)
                    {
                        ok = false;
                        parts.Add(role.roleId + "=NO_SUGGESTION(" + suggestion.message + ")");
                        continue;
                    }
                    string selectError;
                    bool selected = GameKitAssetRoleSelections.Select(templateId, role.roleId, top.objectKey, out selectError);
                    if (!selected || !GameKitAssetRoleRecommender.TryValidateSelection(templateId, role.roleId, top.objectKey, out asset, out error))
                    {
                        ok = false;
                        parts.Add(role.roleId + "=SELECT_FAILED(" + (selected ? error : selectError) + ")");
                        continue;
                    }
                }
                parts.Add(role.roleId + "=" + asset.objectName + "@" + asset.path + " key=" + asset.objectKey);
            }
            detail = string.Join("; ", parts.ToArray());
            return ok;
        }

        private static string DeliverableKey(string templateId, string roleId)
        {
            string key;
            return deliverableKeys.TryGetValue(templateId + "/" + roleId, out key) ? key : string.Empty;
        }

        private static AssetMetadata ResolveExpected(string templateId, string roleId, out bool usedDefault)
        {
            string message;
            AssetMetadata asset = GameKitTemplateSceneBuilder.ResolveRoleAsset(templateId, roleId, out usedDefault, out message);
            if (asset == null) throw new InvalidOperationException("Role " + templateId + "/" + roleId + " cannot resolve: " + message);
            return asset;
        }

        private static string ValidateSavedScene(string templateId, string path, out bool ok)
        {
            string unused;
            return ValidateSavedScene(templateId, path, out ok, out unused);
        }

        private static string ValidateSavedScene(string templateId, string path, out bool ok, out string _unused)
        {
            _unused = string.Empty;
            ok = false;
            try
            {
                if (!File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(path)))
                {
                    return "scene file is missing: " + path;
                }
                Scene previous = SceneManager.GetActiveScene();
                Scene scene = OpenOrGet(path, out bool opened);
                try
                {
                    string detail;
                    switch (templateId)
                    {
                        case "pickup": ok = ValidatePickupScene(scene, path, out detail); break;
                        case "gemrush": ok = ValidateGemRushScene(scene, path, out detail); break;
                        case "shoptrial": ok = ValidateShopTrialScene(scene, path, out detail); break;
                        default: detail = "unknown template"; break;
                    }
                    if (ok) ok = true;
                    else return detail;
                    return detail;
                }
                finally { CloseIfOpened(scene, opened, previous); }
            }
            catch (Exception exception)
            {
                ok = false;
                return "scene validation error: " + exception.Message;
            }
        }

        private static bool ValidatePickupScene(Scene scene, string path, out string detail)
        {
            detail = string.Empty;
            PickupDemo[] demos = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PickupDemo>(true)).ToArray();
            if (demos.Length != 1) { detail = "Expected one PickupDemo, found " + demos.Length; return false; }
            PickupDemo demo = demos[0];
            if (!demo.IsConfigured) { detail = "PickupDemo is not configured."; return false; }
            bool usedDefault;
            AssetMetadata visual = ResolveExpected("pickup", "pickup.visual", out usedDefault);
            AssetMetadata sound = ResolveExpected("pickup", "pickup.sound", out usedDefault);
            AssetMetadata effect = ResolveExpected("pickup", "pickup.effect", out usedDefault);
            var serialized = new SerializedObject(demo);
            var visuals = new List<GameObject>();
            if (demo.Goal == 1) visuals.Add(serialized.FindProperty("pickup").objectReferenceValue as GameObject);
            else
            {
                SerializedProperty crystals = serialized.FindProperty("crystals");
                for (int i = 0; i < crystals.arraySize; i++)
                    visuals.Add(crystals.GetArrayElementAtIndex(i).objectReferenceValue as GameObject);
            }
            if (visuals.Count == 0 || visuals.Any(v => v == null)) { detail = "Pickup visual object is missing."; return false; }
            for (int i = 0; i < visuals.Count; i++)
            {
                SpriteRenderer renderer = visuals[i].GetComponent<SpriteRenderer>();
                if (renderer == null || renderer.sprite == null) { detail = "Pickup SpriteRenderer has no Sprite."; return false; }
                string key = GameKitTemplateSceneBuilder.KeyOf(renderer.sprite);
                if (key != visual.objectKey) { detail = "Pickup Sprite key mismatch: " + key + " expected " + visual.objectKey; return false; }
            }
            if (demo.PickupSound == null || GameKitTemplateSceneBuilder.KeyOf(demo.PickupSound) != sound.objectKey)
            { detail = "Pickup sound key mismatch."; return false; }
            if (demo.PickupEffect == null || GameKitTemplateSceneBuilder.KeyOf(demo.PickupEffect) != effect.objectKey)
            { detail = "Pickup effect key mismatch."; return false; }
            bool yamlSprite = YamlHasReference(path, visual.localFileId, visual.guid);
            bool yamlSound = YamlHasReference(path, sound.localFileId, sound.guid);
            bool yamlEffect = YamlHasReference(path, effect.localFileId, effect.guid);
            detail = "PickupDemo goal=" + demo.Goal + "; visual=" + visual.objectName + " key=" + visual.objectKey + " localId=" + visual.localFileId
                + "; sound=" + sound.objectName + " key=" + sound.objectKey + "; effect=" + effect.objectName + " key=" + effect.objectKey
                + "; YAML refs sprite/sound/effect=" + yamlSprite + "/" + yamlSound + "/" + yamlEffect;
            return yamlSprite && yamlSound && yamlEffect;
        }

        private static bool ValidateGemRushScene(Scene scene, string path, out string detail)
        {
            detail = string.Empty;
            GemRushGame[] games = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GemRushGame>(true)).ToArray();
            if (games.Length != 1) { detail = "Expected one GemRushGame, found " + games.Length; return false; }
            var serialized = new SerializedObject(games[0]);
            SerializedProperty sprites = serialized.FindProperty("gemSprites");
            if (sprites.arraySize < 1) { detail = "gemSprites is empty."; return false; }
            bool usedDefault;
            AssetMetadata gem = ResolveExpected("gemrush", "gemrush.gem", out usedDefault);
            Sprite first = sprites.GetArrayElementAtIndex(0).objectReferenceValue as Sprite;
            if (first == null) { detail = "gemSprites[0] is null."; return false; }
            string firstKey = GameKitTemplateSceneBuilder.KeyOf(first);
            if (firstKey != gem.objectKey) { detail = "gemSprites[0] key mismatch: " + firstKey + " expected " + gem.objectKey; return false; }
            bool allSprites = true;
            for (int i = 0; i < sprites.arraySize; i++)
                if (sprites.GetArrayElementAtIndex(i).objectReferenceValue as Sprite == null) allSprites = false;
            string message;
            bool soundUsedDefault;
            AssetMetadata sound = GameKitTemplateSceneBuilder.ResolveRoleAsset("gemrush", "gemrush.collect_sound", out soundUsedDefault, out message);
            AudioClip clip = serialized.FindProperty("collectClip").objectReferenceValue as AudioClip;
            bool soundOk = sound == null ? clip == null : clip != null && GameKitTemplateSceneBuilder.KeyOf(clip) == sound.objectKey;
            float round = serialized.FindProperty("roundSeconds").floatValue;
            float lifetime = serialized.FindProperty("gemLifetime").floatValue;
            float interval = serialized.FindProperty("spawnInterval").floatValue;
            int lives = serialized.FindProperty("maxLives").intValue;
            bool settingsOk = Mathf.Approximately(round, GameKitGemRushBuilder.DefaultRoundSeconds)
                && Mathf.Approximately(lifetime, GameKitGemRushBuilder.DefaultGemLifetime)
                && Mathf.Approximately(interval, GameKitGemRushBuilder.DefaultSpawnInterval) && lives == GameKitGemRushBuilder.DefaultMaxLives;
            bool yamlGem = YamlHasReference(path, gem.localFileId, gem.guid);
            detail = "gemSprites[0]=" + gem.objectName + " key=" + gem.objectKey + " localId=" + gem.localFileId + " length=" + sprites.arraySize
                + " allNonEmpty=" + allSprites + "; collectClip=" + (clip == null ? "null" : clip.name + " key=" + GameKitTemplateSceneBuilder.KeyOf(clip))
                + " soundOk=" + soundOk + "; settings=" + round + "/" + lifetime + "/" + interval + "/" + lives
                + "; YAML gem ref=" + yamlGem;
            return allSprites && soundOk && settingsOk && yamlGem;
        }

        private static bool ValidateShopTrialScene(Scene scene, string path, out string detail)
        {
            detail = string.Empty;
            ShopTrial[] shops = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ShopTrial>(true)).ToArray();
            if (shops.Length != 1) { detail = "Expected one ShopTrial, found " + shops.Length; return false; }
            var serialized = new SerializedObject(shops[0]);
            bool usedDefault;
            AssetMetadata icon = ResolveExpected("shoptrial", "shoptrial.icon", out usedDefault);
            AssetMetadata sound = ResolveExpected("shoptrial", "shoptrial.purchase_sound", out usedDefault);
            AssetMetadata effect = ResolveExpected("shoptrial", "shoptrial.purchase_effect", out usedDefault);
            Sprite iconValue = serialized.FindProperty("icon").objectReferenceValue as Sprite;
            AudioClip soundValue = serialized.FindProperty("purchaseSound").objectReferenceValue as AudioClip;
            GameObject effectValue = serialized.FindProperty("purchaseEffect").objectReferenceValue as GameObject;
            bool fieldsOk = iconValue != null && GameKitTemplateSceneBuilder.KeyOf(iconValue) == icon.objectKey
                && soundValue != null && GameKitTemplateSceneBuilder.KeyOf(soundValue) == sound.objectKey
                && effectValue != null && GameKitTemplateSceneBuilder.KeyOf(effectValue) == effect.objectKey;
            if (!fieldsOk) { detail = "ShopTrial serialized icon/sound/effect keys do not match the selected assets."; return false; }
            SpriteRenderer display = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SpriteRenderer>(true))
                .FirstOrDefault(item => item.gameObject.name == "Gem display");
            if (display == null || display.sprite == null || GameKitTemplateSceneBuilder.KeyOf(display.sprite) != icon.objectKey)
            { detail = "Gem display SpriteRenderer does not show the selected icon."; return false; }
            bool yamlIcon = YamlHasReference(path, icon.localFileId, icon.guid);
            detail = "icon=" + icon.objectName + " key=" + icon.objectKey + " localId=" + icon.localFileId
                + "; sound=" + sound.objectName + " key=" + sound.objectKey + "; effect=" + effect.objectName + " key=" + effect.objectKey
                + "; Gem display visible=" + (display.enabled && display.gameObject.activeInHierarchy) + "; YAML icon ref=" + yamlIcon;
            return YamlHasReference(path, sound.localFileId, sound.guid) && YamlHasReference(path, effect.localFileId, effect.guid) && yamlIcon;
        }

        private static bool ReopenAndCheckPickupSprite(string scenePath, AssetMetadata expected, out string detail)
        {
            detail = string.Empty;
            if (!File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(scenePath))) { detail = "scene file is missing"; return false; }
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = OpenOrGet(scenePath, out bool opened);
            try
            {
                PickupDemo[] demos = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PickupDemo>(true)).ToArray();
                if (demos.Length != 1) { detail = "Expected one PickupDemo in reopened scene, found " + demos.Length; return false; }
                var serialized = new SerializedObject(demos[0]);
                GameObject visualObject = null;
                if (demos[0].Goal == 1) visualObject = serialized.FindProperty("pickup").objectReferenceValue as GameObject;
                else
                {
                    SerializedProperty crystals = serialized.FindProperty("crystals");
                    if (crystals.arraySize > 0) visualObject = crystals.GetArrayElementAtIndex(0).objectReferenceValue as GameObject;
                }
                if (visualObject == null) { detail = "pickup object is missing"; return false; }
                SpriteRenderer renderer = visualObject.GetComponent<SpriteRenderer>();
                Sprite sprite = renderer == null ? null : renderer.sprite;
                if (sprite == null) { detail = "sprite reference is null after reopen"; return false; }
                string key = GameKitTemplateSceneBuilder.KeyOf(sprite);
                bool keyOk = key == expected.objectKey;
                bool guidOk = AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long localId)
                    && guid == expected.guid && localId == expected.localFileId;
                bool subAsset = AssetDatabase.IsSubAsset(sprite);
                bool yamlOk = YamlHasReference(scenePath, expected.localFileId, expected.guid);
                detail = "reopened sprite=" + sprite.name + " key=" + key + " guid=" + guid + " localId=" + localId
                    + " expectedKey=" + expected.objectKey + " expectedLocalId=" + expected.localFileId
                    + " subAsset=" + subAsset + " YAML={fileID:" + expected.localFileId + "}:" + yamlOk;
                return keyOk && guidOk && subAsset && yamlOk;
            }
            catch (Exception exception) { detail = exception.Message; return false; }
            finally { CloseIfOpened(scene, opened, previous); }
        }

        private static bool ReopenAndCheckGemRushSettings(string scenePath, TemplateSceneSettings expected, out string detail)
        {
            detail = string.Empty;
            if (!File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(scenePath))) { detail = "scene file is missing"; return false; }
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = OpenOrGet(scenePath, out bool opened);
            try
            {
                GemRushGame[] games = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GemRushGame>(true)).ToArray();
                if (games.Length != 1) { detail = "Expected one GemRushGame, found " + games.Length; return false; }
                var serialized = new SerializedObject(games[0]);
                float round = serialized.FindProperty("roundSeconds").floatValue;
                float lifetime = serialized.FindProperty("gemLifetime").floatValue;
                float interval = serialized.FindProperty("spawnInterval").floatValue;
                int lives = serialized.FindProperty("maxLives").intValue;
                bool ok = Mathf.Approximately(round, expected.roundSeconds) && Mathf.Approximately(lifetime, expected.gemLifetime)
                    && Mathf.Approximately(interval, expected.spawnInterval) && lives == expected.maxLives;
                detail = "roundSeconds=" + round + " gemLifetime=" + lifetime + " spawnInterval=" + interval + " maxLives=" + lives;
                return ok;
            }
            catch (Exception exception) { detail = exception.Message; return false; }
            finally { CloseIfOpened(scene, opened, previous); }
        }

        private static bool YamlHasReference(string scenePath, long localFileId, string guid)
        {
            if (string.IsNullOrEmpty(guid)) return false;
            string text = File.ReadAllText(GameKitTemplateSceneBuilder.ToAbsolute(scenePath));
            return text.Contains("{fileID: " + localFileId + ", guid: " + guid + ",");
        }

        private static Scene OpenOrGet(string path, out bool opened)
        {
            Scene loaded = SceneManager.GetSceneByPath(path);
            if (loaded.IsValid() && loaded.isLoaded) { opened = false; return loaded; }
            opened = true;
            return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        private static void CloseIfOpened(Scene scene, bool opened, Scene previous)
        {
            if (!opened) return;
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }

        private static void RestoreStore(string json)
        {
            string path = GameKitAssetRoleSelections.StorePath;
            if (json == null)
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".meta")) File.Delete(path + ".meta");
            }
            else File.WriteAllText(path, json, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(path);
        }

        private static string Sha1(string assetPath)
        {
            string absolute = GameKitTemplateSceneBuilder.ToAbsolute(assetPath);
            if (!File.Exists(absolute)) return "missing";
            using (SHA1 sha = SHA1.Create())
            using (FileStream stream = File.OpenRead(absolute))
                return Convert.ToBase64String(sha.ComputeHash(stream));
        }

        private static void CreateMultiSpriteTexture(string path)
        {
            Texture2D source = new Texture2D(64, 32, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[64 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                    pixels[y * 64 + x] = x < 32 ? new Color32(220, 60, 60, 255) : new Color32(60, 120, 230, 255);
            source.SetPixels32(pixels);
            source.Apply();
            File.WriteAllBytes(GameKitTemplateSceneBuilder.ToAbsolute(path), source.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(source);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            provider.SetSpriteRects(new[]
            {
                new SpriteRect { name = "gem_red", rect = new Rect(0f, 0f, 32f, 32f), alignment = SpriteAlignment.Center, spriteID = GUID.Generate() },
                new SpriteRect { name = "gem_blue", rect = new Rect(32f, 0f, 32f, 32f), alignment = SpriteAlignment.Center, spriteID = GUID.Generate() }
            });
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static void CreateWav(string path, float seconds)
        {
            int sampleRate = 8000;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * seconds));
            using (FileStream stream = new FileStream(GameKitTemplateSceneBuilder.ToAbsolute(path), FileMode.Create))
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + samples * 2);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(sampleRate);
                writer.Write(sampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(samples * 2);
                for (int i = 0; i < samples; i++)
                    writer.Write((short)(10000.0 * Math.Sin(2.0 * Math.PI * 440.0 * i / sampleRate)));
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        private static void CreatePrefab(string path, bool withParticles)
        {
            GameObject go = new GameObject(Path.GetFileNameWithoutExtension(path));
            if (withParticles) go.AddComponent<ParticleSystem>();
            PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
        }

        private static void CleanupTemp()
        {
            if (AssetDatabase.IsValidFolder(TempRoot)) AssetDatabase.DeleteAsset(TempRoot);
            else if (Directory.Exists(GameKitTemplateSceneBuilder.ToAbsolute(TempRoot))) Directory.Delete(GameKitTemplateSceneBuilder.ToAbsolute(TempRoot), true);
            AssetDatabase.Refresh();
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
#endif
