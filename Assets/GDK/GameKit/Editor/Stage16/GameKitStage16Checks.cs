#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Stage 16 Edit Mode checks: module registry, planner, safe generator, rollback and dashboard.</summary>
    public static class GameKitStage16Checks
    {
        public const string ReportPath = "Assets/GameKit/AI/Stage16_GameBuilderReport.json";
        private const string TestRoot = "Assets/GameKit/Generated/Stage16Check";

        [MenuItem("Ghomash/GDK/QA & Validation/Project/Run Game Builder Checks")]
        public static void RunMenu()
        {
            StageReportData report = RunAll();
            Debug.Log("[GameKit][Stage16] passed=" + report.passed + " failed=" + report.failed);
        }

        internal static StageReportData RunAll()
        {
            var createdManifests = new List<string>();
            using (var harness = new StageCheckHarness("16", "GameBuilder"))
            {
                try
                {
                    Cleanup();

                    PlanValidationResult registry = GameModuleRegistry.Validate();
                    harness.Check("module_registry_valid", registry.valid && GameModuleRegistry.All.Count >= 10,
                        "modules=" + GameModuleRegistry.All.Count + " errors=" + string.Join("; ", registry.errors.ToArray()));
                    harness.Check("module_ids_unique", GameModuleRegistry.All.Select(m => m.id).Distinct().Count() == GameModuleRegistry.All.Count, "count=" + GameModuleRegistry.All.Count);
                    harness.Check("module_dependencies_resolve", GameModuleRegistry.Find("shop").dependencies.Contains("currency") && GameModuleRegistry.Find("currency").dependencies.Contains("core"),
                        "shopDeps=" + string.Join(",", GameModuleRegistry.Find("shop").dependencies.ToArray()));
                    List<GameModuleDefinition> resolved = GameModuleRegistry.ResolveWithDependencies(new[] { "shop" });
                    harness.Check("dependency_closure_includes_core", resolved.Any(m => m.id == "core") && resolved.Any(m => m.id == "shop") && resolved.Any(m => m.id == "inventory"),
                        "resolved=" + string.Join(",", resolved.Select(m => m.id).ToArray()));
                    harness.Check("type_resolver_finds_services", GameKitTypeResolver.Exists("ShopSystem") && GameKitTypeResolver.Exists("SaveSystem") && !GameKitTypeResolver.Exists("NoSuchGdkType_zzz"),
                        "ShopSystem=" + GameKitTypeResolver.Exists("ShopSystem"));

                    harness.Check("presets_defined", GameBuilderPresets.All.Count >= 4 && GameBuilderPresets.Find("shop_pack") != null, "presets=" + GameBuilderPresets.All.Count);
                    bool presetsValid = true;
                    string presetError = "";
                    for (int i = 0; i < GameBuilderPresets.All.Count; i++)
                    {
                        GameBuilderPreset preset = GameBuilderPresets.All[i];
                        if (string.IsNullOrEmpty(preset.id) || string.IsNullOrEmpty(preset.request) || preset.modules.Count == 0) { presetsValid = false; presetError = preset.id + " is incomplete"; }
                        for (int m = 0; m < preset.modules.Count; m++)
                            if (GameModuleRegistry.Find(preset.modules[m]) == null) { presetsValid = false; presetError = preset.id + " uses unknown module " + preset.modules[m]; }
                    }
                    harness.Check("presets_reference_known_modules", presetsValid, presetError);

                    var provider = new OfflineAiPlanProvider();
                    harness.Check("offline_provider_id", provider.ProviderId == "offline-keyword-v1", "provider=" + provider.ProviderId);
                    GameFeatureRecipe recipe = provider.CreatePlan("Build a gem shop with offers and purchase feedback");
                    PlanValidationResult validation = GameBuilderPlanValidator.Validate(recipe);
                    harness.Check("shop_plan_valid", validation.valid, "errors=" + string.Join("; ", validation.errors.ToArray()));
                    harness.Check("shop_plan_has_shop_steps",
                        recipe.steps.Any(s => s.type == GameFeatureStepType.EnableService && s.referenceId == "ShopSystem")
                        && recipe.steps.Any(s => s.type == GameFeatureStepType.InstallTemplate && s.referenceId == "shop")
                        && recipe.steps.Any(s => s.type == GameFeatureStepType.Validate),
                        "steps=" + recipe.steps.Count);
                    harness.Check("plan_deterministic", provider.CreatePlan("Build a gem shop with offers and purchase feedback").steps.Count == recipe.steps.Count
                        && provider.CreatePlan("Build a gem shop with offers and purchase feedback").steps[0].id == recipe.steps[0].id, "steps=" + recipe.steps.Count);
                    GameFeatureRecipe fallback = provider.CreatePlan("something unrelated 123");
                    harness.Check("fallback_plan_is_valid", GameBuilderPlanValidator.Validate(fallback).valid && fallback.steps.Any(s => s.referenceId == "InventorySystem"),
                        "steps=" + fallback.steps.Count);
                    bool emptyRejected = false;
                    try { provider.CreatePlan("   "); } catch (ArgumentException) { emptyRejected = true; }
                    harness.Check("empty_request_rejected", emptyRejected, "rejected=" + emptyRejected);
                    GameFeatureRecipe badRecipe = provider.CreatePlan("shop");
                    badRecipe.steps.Add(badRecipe.steps[0]);
                    harness.Check("validator_rejects_duplicate_steps", !GameBuilderPlanValidator.Validate(badRecipe).valid, "duplicate step detected");
                    harness.Check("validator_rejects_null_plan", !GameBuilderPlanValidator.Validate(null).valid, "null rejected");

                    string outputFolder = TestRoot + "/ShopPlan";
                    GenerationPlan dryRun = GameKitSafeGenerator.DryRun(recipe, outputFolder);
                    harness.Check("dry_run_allowed", dryRun.allowed && dryRun.entries.Count >= 3, "entries=" + dryRun.entries.Count + " errors=" + string.Join("; ", dryRun.errors.ToArray()));
                    harness.Check("dry_run_writes_nothing", !Directory.Exists(outputFolder) && !File.Exists(outputFolder + "/plan.md"), "folderExists=" + Directory.Exists(outputFolder));

                    harness.Check("unsafe_folder_parent_rejected", !GameKitSafeGenerator.IsSafeOutputFolder("Assets/GameKit/Generated/../Outside"), "traversal");
                    harness.Check("unsafe_folder_outside_rejected", !GameKitSafeGenerator.IsSafeOutputFolder("Assets/Other/Folder"), "outside");
                    harness.Check("unsafe_folder_root_rejected", !GameKitSafeGenerator.IsSafeOutputFolder("Assets/GameKit/Generated"), "root");
                    GenerationPlan unsafePlan = GameKitSafeGenerator.DryRun(recipe, "Assets/GameKit/Generated/../Outside");
                    harness.Check("dry_run_blocks_unsafe_folder", !unsafePlan.allowed && unsafePlan.errors.Count > 0, "errors=" + unsafePlan.errors.Count);

                    GenerationResult unapproved = GameKitSafeGenerator.Apply(recipe, outputFolder, false);
                    harness.Check("apply_requires_approval", !unapproved.ok && !Directory.Exists(outputFolder) && unapproved.errors.Count > 0,
                        "ok=" + unapproved.ok + " exists=" + Directory.Exists(outputFolder));

                    GenerationResult applied = GameKitSafeGenerator.Apply(recipe, outputFolder, true, provider.ProviderId);
                    if (!string.IsNullOrEmpty(applied.manifestId)) createdManifests.Add(applied.manifestId);
                    harness.Check("apply_creates_files_and_manifest", applied.ok && File.Exists(outputFolder + "/plan.md") && File.Exists(outputFolder + "/recipe.json")
                        && !string.IsNullOrEmpty(applied.manifestPath) && File.Exists(applied.manifestPath), "files=" + applied.createdFiles.Count + " errors=" + string.Join("; ", applied.errors.ToArray()));
                    string manifestText = File.Exists(applied.manifestPath) ? File.ReadAllText(applied.manifestPath) : string.Empty;
                    harness.Check("manifest_records_approval_and_status", manifestText.Contains("\"status\": \"applied\"") && manifestText.Contains("\"approved\": true")
                        && manifestText.Contains("\"outputFolder\": \"") && manifestText.Contains("\"sha256\": \""), "manifest=" + applied.manifestPath);
                    harness.Check("template_install_plan_written", File.Exists(outputFolder + "/Templates/shop.installplan.json") && Directory.Exists(outputFolder + "/Config")
                        && Directory.GetFiles(outputFolder, "*.json", SearchOption.AllDirectories).Length >= 3,
                        "jsonFiles=" + (Directory.Exists(outputFolder) ? Directory.GetFiles(outputFolder, "*.json", SearchOption.AllDirectories).Length : 0));

                    GenerationPlan secondRun = GameKitSafeGenerator.DryRun(recipe, outputFolder);
                    harness.Check("existing_files_block_new_apply", !secondRun.allowed && secondRun.errors.Any(e => e.Contains("already exists")), "errors=" + secondRun.errors.Count);

                    string independentPlan = outputFolder + "/Existing/plan.md";
                    Directory.CreateDirectory(Path.GetDirectoryName(independentPlan));
                    File.WriteAllText(independentPlan, "user content");
                    GenerationPlan collision = GameKitSafeGenerator.DryRun(recipe, outputFolder + "/Existing");
                    harness.Check("existing_target_file_not_overwritten", !collision.allowed && File.ReadAllText(independentPlan) == "user content", "allowed=" + collision.allowed);

                    GenerationResult rollback = GameKitSafeGenerator.Rollback(applied.manifestId);
                    harness.Check("rollback_removes_created_files", rollback.ok && !File.Exists(outputFolder + "/plan.md") && !File.Exists(outputFolder + "/recipe.json"),
                        "ok=" + rollback.ok + " removed=" + rollback.removedFiles.Count + " errors=" + string.Join("; ", rollback.errors.ToArray()));
                    harness.Check("rollback_keeps_user_file", File.Exists(independentPlan) && File.ReadAllText(independentPlan) == "user content", "userFile=" + File.Exists(independentPlan));
                    string afterRollback = File.Exists(applied.manifestPath) ? File.ReadAllText(applied.manifestPath) : string.Empty;
                    harness.Check("manifest_status_rolled_back", afterRollback.Contains("\"status\": \"rolledBack\""), "manifest=" + applied.manifestPath);
                    GenerationResult secondRollback = GameKitSafeGenerator.Rollback(applied.manifestId);
                    harness.Check("double_rollback_is_rejected", !secondRollback.ok && secondRollback.errors.Count > 0, "errors=" + secondRollback.errors.Count);
                    harness.Check("rollback_rejects_bad_id", !GameKitSafeGenerator.Rollback("../Evil").ok && !GameKitSafeGenerator.Rollback("missing_id").ok, "bad ids rejected");

                    GameBuilderDashboardWindow.Open();
                    harness.Check("dashboard_window_opens", Resources.FindObjectsOfTypeAll<GameBuilderDashboardWindow>().Length > 0,
                        "instances=" + Resources.FindObjectsOfTypeAll<GameBuilderDashboardWindow>().Length);

                    harness.Note("modules=" + GameModuleRegistry.All.Count + " presets=" + GameBuilderPresets.All.Count + " provider=" + provider.ProviderId);
                    harness.Note("Safe generator writes only inside " + GameKitSafeGenerator.OutputRoot + "/. Check outputs were removed.");
                    harness.Note("No scene, prefab or template was installed by this check. Apply creates plan, recipe and config files only.");
                }
                catch (Exception exception)
                {
                    harness.Check("unexpected_exception", false, exception.Message);
                    Debug.LogException(exception);
                }
                finally
                {
                    try { Cleanup(); } catch (Exception) { }
                    for (int i = 0; i < createdManifests.Count; i++)
                    {
                        try
                        {
                            string path = GameKitSafeGenerator.ManifestPath(createdManifests[i]);
                            if (File.Exists(path)) File.Delete(path);
                            if (File.Exists(path + ".meta")) File.Delete(path + ".meta");
                        }
                        catch (Exception) { }
                    }
                    try { AssetDatabase.Refresh(); } catch (Exception) { }
                }
                return harness.WriteReport("Stage16_GameBuilderReport.json", "Stage 16 - Intelligent Editor & Game Builder");
            }
        }

        private static void Cleanup()
        {
            if (AssetDatabase.IsValidFolder(TestRoot)) AssetDatabase.DeleteAsset(TestRoot);
            else if (Directory.Exists(TestRoot)) Directory.Delete(TestRoot, true);
        }
    }
}
#endif
