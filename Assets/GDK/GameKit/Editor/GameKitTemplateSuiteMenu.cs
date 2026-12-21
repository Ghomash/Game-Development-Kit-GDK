#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    internal static class GameKitTemplateSuiteMenu
    {
        private const string ManifestPath = "Assets/GDK/GameKit/Templates/AssetRecognitionTemplates.json";
        private const string ScenesFolder = GameKitAssetScanner.Root + "/Templates";
        private const string ReportPath = GameKitAssetScanner.Root + "/TemplateVerificationReport.json";

        [Serializable]
        private sealed class Manifest
        {
            public int schemaVersion;
            public TemplateSpec[] templates;
        }

        [Serializable]
        private sealed class TemplateSpec
        {
            public string id;
            public int count;
            public AssetSpecs assets;
        }

        [Serializable]
        private sealed class AssetSpecs
        {
            public AssetSpec pickupKey;
            public AssetSpec soundKey;
            public AssetSpec effectKey;
        }

        [Serializable]
        private sealed class AssetSpec
        {
            public string path;
            public string guid;
            public string name;
        }

        [Serializable]
        private sealed class TemplateCheck
        {
            public string id;
            public string scenePath;
            public string status = "failed";
            public string message;
            public string[] expectedKeys;
            public string[] savedKeys;
        }

        [Serializable]
        private sealed class Report
        {
            public string status = "failed";
            public string message;
            public int scannedRecords;
            public List<TemplateCheck> templates = new List<TemplateCheck>();
        }

        [MenuItem("Ghomash/GDK/Templates/Build and Verify Asset Templates")]
        public static void BuildAndVerify() => Run(true);

        [MenuItem("Ghomash/GDK/QA & Validation/Templates/Verify Saved Asset Templates")]
        public static void VerifySaved() => Run(false);

        private static void Run(bool build)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("Run asset template verification in Edit Mode.");
                return;
            }

            var report = new Report();
            try
            {
                var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
                if (manifest == null || manifest.schemaVersion != 1 || manifest.templates == null || manifest.templates.Length == 0)
                    throw new InvalidDataException("Invalid asset recognition template manifest.");

                AiGatewayResult scan = GameKitAiGateway.ScanProject("Assets");
                if (scan.status != "partial") RequireResult(scan, "success");
                else Debug.LogWarning(scan.message);
                var catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                if (catalog == null) throw new InvalidOperationException("Asset catalog was not created.");
                report.scannedRecords = catalog.entries.Count;

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (TemplateSpec spec in manifest.templates)
                {
                    var check = new TemplateCheck { id = spec?.id };
                    report.templates.Add(check);
                    try
                    {
                        if (string.IsNullOrEmpty(spec?.id) || !spec.id.All(c => char.IsLetterOrDigit(c) || c == '_')
                            || !seen.Add(spec.id))
                            throw new InvalidDataException("Template has an invalid or duplicate ID.");
                        Verify(spec, catalog, check, build);
                        check.status = "passed";
                    }
                    catch (Exception exception) { check.message = exception.Message; }
                }

                bool passed = report.templates.All(check => check.status == "passed");
                report.status = passed ? "passed_edit_mode" : "failed";
                report.message = $"{report.templates.Count(check => check.status == "passed")} of {report.templates.Count} templates passed.";
            }
            catch (Exception exception) { report.message = exception.Message; }

            Directory.CreateDirectory(GameKitAssetScanner.Root);
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            AssetDatabase.ImportAsset(ReportPath);
            TextAsset reportAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(ReportPath);
            if (report.status == "passed_edit_mode") Debug.Log(report.message, reportAsset);
            else Debug.LogError(report.message, reportAsset);
            EditorGUIUtility.PingObject(reportAsset);
        }

        private static void Verify(TemplateSpec spec, AssetCatalog catalog, TemplateCheck check, bool build)
        {
            if ((spec.count != 1 && spec.count != 3) || spec.assets == null)
                throw new InvalidDataException("A template must define one or three pickups and three asset selections.");

            AssetMetadata sprite = Resolve(catalog, spec.assets.pickupKey, GdkAssetType.Sprite);
            AssetMetadata sound = Resolve(catalog, spec.assets.soundKey, GdkAssetType.Audio);
            AssetMetadata effect = Resolve(catalog, spec.assets.effectKey, GdkAssetType.Prefab);
            if (!effect.vfxSystems.Contains("ParticleSystem"))
                throw new InvalidOperationException("The selected effect has no catalogued ParticleSystem.");

            check.scenePath = $"{ScenesFolder}/{spec.id}.unity";
            string[] requested = { sprite.objectKey, sound.objectKey, effect.objectKey };
            AiGatewayResult preview = GameKitAiGateway.BuildPickupVariant(check.scenePath, false,
                requested[0], requested[1], requested[2], spec.count);
            RequireResult(preview, "planned");
            if (!requested.SequenceEqual(preview.assets.Select(asset => asset.objectKey)))
                throw new InvalidOperationException("Gateway preview picked different asset IDs.");

            if (build && AssetDatabase.LoadAssetAtPath<SceneAsset>(check.scenePath) == null)
                RequireResult(GameKitAiGateway.BuildPickupVariant(check.scenePath, true,
                    requested[0], requested[1], requested[2], spec.count), "applied");

            var openScene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(check.scenePath);
            if (openScene.IsValid() && openScene.isDirty)
                throw new InvalidOperationException("Save edits to this scene before verifying its stored bindings.");
            AiGatewayResult saved = GameKitAiGateway.ValidatePickupScene(check.scenePath);
            check.expectedKeys = Enumerable.Repeat(requested[0], spec.count).Concat(requested.Skip(1)).ToArray();
            check.savedKeys = saved.boundAssetKeys.ToArray();
            RequireResult(saved, "success");
            if (saved.pickupCount != spec.count || !check.expectedKeys.SequenceEqual(check.savedKeys))
                throw new InvalidOperationException("Saved scene bindings do not match the template.");
            if (!preview.assets.All(asset => saved.dependencies.Contains(asset.path)))
                throw new InvalidOperationException("The saved scene is missing one or more previewed dependencies.");
            check.message = "Saved asset IDs, count and dependencies verified in Edit Mode.";
        }

        private static AssetMetadata Resolve(AssetCatalog catalog, AssetSpec spec, GdkAssetType type)
        {
            if (spec == null || string.IsNullOrEmpty(spec.guid) || string.IsNullOrEmpty(spec.path))
                throw new InvalidDataException($"Missing manifest reference for {type}.");
            AssetMetadata[] matches = catalog.entries.Where(asset =>
                asset.asset != null && asset.assetType == type && asset.guid == spec.guid
                && asset.path == spec.path && (string.IsNullOrEmpty(spec.name) || asset.objectName == spec.name)
                && !string.IsNullOrEmpty(asset.objectKey) && string.IsNullOrEmpty(asset.inspectionError)).ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException($"Expected one {type} at {spec.path}, found {matches.Length}.");
            return matches[0];
        }

        private static void RequireResult(AiGatewayResult result, string expected)
        {
            if (result.status == expected) return;
            throw new InvalidOperationException(
                $"{result.tool} returned {result.status}: {result.message} {string.Join(" ", result.validation.errors)}");
        }
    }
}
#endif
