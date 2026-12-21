#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Edit Mode checks for the Asset Smart Library. Run from Ghomash/GameKit/Checks/Run Asset Library Checks.</summary>
    public static class GameKitAssetLibraryChecks
    {
        private const string ReportPath = "Assets/GameKit/AI/AssetLibraryChecksReport.json";
        private const string TempRoot = "Assets/TempSmartLibrary";

        [Serializable]
        public sealed class Report
        {
            public string generatedAtUtc;
            public int passed;
            public int failed;
            public string[] results;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Assets/Run Asset Library Checks")]
        public static void RunMenu()
        {
            Report report = Run();
            Debug.Log("[GameKit][AssetLibraryChecks] passed=" + report.passed + " failed=" + report.failed);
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

            string texturePath = TempRoot + "/gem_temp.png";
            string fxPath = TempRoot + "/fx_temp.prefab";
            string propPath = TempRoot + "/prop_temp.prefab";
            string animPath = TempRoot + "/anim_temp.anim";
            string movedFolder = TempRoot + "/Moved";
            // Keep the real review store unchanged after the temporary-asset checks.
            string storeFile = "Assets/GameKit/AI/AssetReviews.json";
            string originalStore = File.Exists(storeFile) ? File.ReadAllText(storeFile) : null;
            try
            {
                Cleanup();
                EnsureFolder(TempRoot);
                AssetCatalog existingCatalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                if (existingCatalog == null || existingCatalog.entries == null || existingCatalog.entries.Count < 1000)
                {
                    // The project catalog is empty or partial. Rebuild it before the scoped checks.
                    GameKitAssetScanner.ScanAssets("Assets");
                }
                CreateTestTexture(texturePath);
                CreatePrefabs(fxPath, propPath);
                AnimationClip clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, animPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                // ---- Add: first scan picks up the new assets ----
                AssetScanReport scan = GameKitAssetScanner.ScanAssets(TempRoot);
                AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                check("scan_created_catalog", catalog != null && scan.assets.Count > 0, "entries=" + scan.assets.Count);
                List<AssetMetadata> tempEntries = catalog.entries.Where(e => e != null && e.path != null && e.path.StartsWith(TempRoot + "/", StringComparison.Ordinal)).ToList();
                List<AssetMetadata> sprites = tempEntries.Where(e => e.assetType == GdkAssetType.Sprite && e.path == texturePath).ToList();
                check("multi_sprite_entries", sprites.Count == 2, "count=" + sprites.Count);
                check("sprite_guid_plus_local_id",
                    sprites.Count == 2 && sprites[0].guid == sprites[1].guid && sprites[0].localFileId != sprites[1].localFileId
                    && sprites.All(s => s.objectKey == s.guid + ":" + s.localFileId),
                    sprites.Count == 2 ? "key1=" + sprites[0].objectKey + " key2=" + sprites[1].objectKey : "missing");
                AssetMetadata textureEntry = tempEntries.FirstOrDefault(e => e.path == texturePath && e.assetType == GdkAssetType.Texture);
                AssetMetadata fxEntry = tempEntries.FirstOrDefault(e => e.path == fxPath);
                AssetMetadata propEntry = tempEntries.FirstOrDefault(e => e.path == propPath);
                AssetMetadata animEntry = tempEntries.FirstOrDefault(e => e.path == animPath);
                check("prefab_effect_detected", fxEntry != null && fxEntry.vfxSystems.Contains("ParticleSystem"), fxEntry == null ? "missing" : "vfx=" + string.Join(",", fxEntry.vfxSystems.ToArray()));
                check("plain_prefab_detected", propEntry != null && propEntry.assetType == GdkAssetType.Prefab, propEntry == null ? "missing" : propEntry.assetType.ToString());
                check("animation_detected", animEntry != null && animEntry.assetType == GdkAssetType.Animation, animEntry == null ? "missing" : animEntry.assetType.ToString());
                check("file_identity_on_sprites", sprites.Count == 2 && textureEntry != null && sprites.All(s => s.fileObjectKey == textureEntry.objectKey && s.fileGuid == textureEntry.guid),
                    textureEntry == null ? "no texture entry" : "fileKey=" + textureEntry.objectKey);
                check("scan_keeps_other_entries", catalog.entries.Count(e => e != null && e.path != null && !e.path.StartsWith(TempRoot + "/", StringComparison.Ordinal)) > 1000,
                    "total=" + catalog.entries.Count);

                // ---- Manual notes ----
                GameKitAssetReviews reviews = GameKitAssetReviews.Load();
                string spriteAKey = sprites[0].objectKey;
                string spriteBKey = sprites[1].objectKey;
                reviews.SaveManual(spriteAKey, new List<string> { "gem", "pickup" }, "Sprite A manual note");
                reviews.SaveManual(fxEntry.objectKey, new List<string> { "impact" }, "Effect manual note");
                reviews.SaveManual(textureEntry.objectKey, new List<string> { "filetag" }, "File level manual note");
                reviews = GameKitAssetReviews.Load();
                AssetMetadata describedA = reviews.Describe(sprites[0]);
                check("manual_note_saved", describedA.reviewStatus == "current" && describedA.review != null
                    && describedA.review.labels.Contains("gem") && describedA.review.description == "Sprite A manual note",
                    "status=" + describedA.reviewStatus);
                AssetMetadata describedB = reviews.Describe(sprites[1]);
                check("file_level_note_inherited",
                    describedB.reviewStatus == "inherited" && describedB.review != null && describedB.review.labels.Contains("filetag"),
                    "status=" + describedB.reviewStatus + " labels=" + (describedB.review == null ? "none" : string.Join(",", describedB.review.labels.ToArray())));

                // ---- Rescan: manual notes survive ----
                AssetScanReport rescan = GameKitAssetScanner.ScanAssets(TempRoot);
                AssetCatalog catalogAfter = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                GameKitAssetReviews reviewsAfter = GameKitAssetReviews.Load();
                AssetMetadata spriteAAfter = catalogAfter.entries.FirstOrDefault(e => e != null && e.objectKey == spriteAKey);
                AssetMetadata spriteBAfter = catalogAfter.entries.FirstOrDefault(e => e != null && e.objectKey == spriteBKey);
                AssetMetadata fxAfter = catalogAfter.entries.FirstOrDefault(e => e != null && e.objectKey == fxEntry.objectKey);
                AssetMetadata describedAAfter = spriteAAfter == null ? null : reviewsAfter.Describe(spriteAAfter);
                AssetMetadata describedBAfter = spriteBAfter == null ? null : reviewsAfter.Describe(spriteBAfter);
                AssetMetadata describedFxAfter = fxAfter == null ? null : reviewsAfter.Describe(fxAfter);
                check("notes_survive_rescan",
                    describedAAfter != null && describedAAfter.reviewStatus == "current" && describedAAfter.review.description == "Sprite A manual note"
                    && describedAAfter.review.labels.Contains("pickup"),
                    describedAAfter == null ? "entry missing" : "status=" + describedAAfter.reviewStatus + " reused=" + rescan.reusedRecordCount);
                check("effect_note_survives_rescan", describedFxAfter != null && describedFxAfter.reviewStatus == "current" && describedFxAfter.review.labels.Contains("impact"),
                    describedFxAfter == null ? "entry missing" : describedFxAfter.reviewStatus);
                check("file_note_survives_rescan", describedBAfter != null && describedBAfter.reviewStatus == "inherited" && describedBAfter.review.labels.Contains("filetag"),
                    describedBAfter == null ? "entry missing" : describedBAfter.reviewStatus);

                // ---- Rename and move: same GUID, same records, same notes ----
                EnsureFolder(movedFolder);
                string movedFxPath = movedFolder + "/fx_moved.prefab";
                string movedTexturePath = movedFolder + "/gem_renamed.png";
                string fxGuidBefore = fxEntry.guid;
                string texGuidBefore = textureEntry.guid;
                string moveFxError = AssetDatabase.MoveAsset(fxPath, movedFxPath);
                string moveTexError = AssetDatabase.MoveAsset(texturePath, movedTexturePath);
                AssetDatabase.Refresh();
                check("move_operations", string.IsNullOrEmpty(moveFxError) && string.IsNullOrEmpty(moveTexError), "fx=" + moveFxError + " tex=" + moveTexError);
                GameKitAssetScanner.ScanAssets(TempRoot);
                AssetCatalog catalogMoved = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                GameKitAssetReviews reviewsMoved = GameKitAssetReviews.Load();
                AssetMetadata fxMoved = catalogMoved.entries.FirstOrDefault(e => e != null && e.path == movedFxPath);
                List<AssetMetadata> movedSprites = catalogMoved.entries.Where(e => e != null && e.path == movedTexturePath && e.assetType == GdkAssetType.Sprite).ToList();
                AssetMetadata fxMovedDescribed = fxMoved == null ? null : reviewsMoved.Describe(fxMoved);
                AssetMetadata spriteAMoved = movedSprites.FirstOrDefault(s => s.objectKey == spriteAKey);
                check("moved_prefab_keeps_guid_and_note",
                    fxMoved != null && fxMoved.guid == fxGuidBefore && fxMovedDescribed.reviewStatus == "current" && fxMovedDescribed.review.labels.Contains("impact"),
                    fxMoved == null ? "not found at new path" : "guidSame=" + (fxMoved.guid == fxGuidBefore) + " status=" + fxMovedDescribed.reviewStatus
                        + " assetNull=" + (fxMoved.asset == null) + " stored=" + reviewsMoved.StoredFingerprint(fxMoved.objectKey)
                        + " current=" + GameKitAssetScanner.ContentFingerprint(fxMoved.path) + " path=" + fxMoved.path);
                check("renamed_texture_keeps_guid_and_sprites",
                    movedSprites.Count == 2 && movedSprites.All(s => s.guid == texGuidBefore) && spriteAMoved != null
                    && reviewsMoved.Describe(spriteAMoved).reviewStatus == "current",
                    "sprites=" + movedSprites.Count + " guidSame=" + movedSprites.All(s => s.guid == texGuidBefore));
                check("old_paths_removed", catalogMoved.entries.All(e => e == null || (e.path != fxPath && e.path != texturePath)),
                    "old entries=" + catalogMoved.entries.Count(e => e != null && (e.path == fxPath || e.path == texturePath)));

                // ---- Delete + rescan: stale records do not appear ----
                AssetDatabase.DeleteAsset(movedTexturePath);
                AssetDatabase.DeleteAsset(animPath);
                AssetDatabase.Refresh();
                GameKitAssetScanner.ScanAssets(TempRoot);
                AssetCatalog catalogDeleted = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                check("deleted_assets_removed",
                    catalogDeleted.entries.All(e => e == null || (e.path != movedTexturePath && e.path != animPath && e.objectKey != spriteAKey && e.objectKey != spriteBKey)),
                    "remaining=" + catalogDeleted.entries.Count(e => e != null && (e.path == movedTexturePath || e.objectKey == spriteAKey)));
                // ---- Cleanup and full project scan ----
                Cleanup();
                AssetScanReport full = GameKitAssetScanner.ScanAssets("Assets");
                AssetCatalog fullCatalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                List<AssetMetadata> all = fullCatalog.entries.Where(e => e != null).ToList();
                int spriteCount = all.Count(e => e.assetType == GdkAssetType.Sprite);
                int audioCount = all.Count(e => e.assetType == GdkAssetType.Audio);
                int prefabCount = all.Count(e => e.assetType == GdkAssetType.Prefab || e.assetType == GdkAssetType.PrefabVariant);
                int animCount = all.Count(e => e.assetType == GdkAssetType.Animation);
                int effectCount = all.Count(e => (e.vfxSystems != null && e.vfxSystems.Count > 0) || string.Equals(e.domain, "vfx", StringComparison.OrdinalIgnoreCase));
                check("full_scan_has_all_types", spriteCount > 0 && audioCount > 0 && prefabCount > 0 && animCount > 0 && effectCount > 0,
                    "sprite=" + spriteCount + " audio=" + audioCount + " prefab=" + prefabCount + " anim=" + animCount + " effect=" + effectCount + " total=" + all.Count);
                check("full_scan_drops_temp_entries", all.All(e => e.path == null || !e.path.StartsWith(TempRoot + "/", StringComparison.Ordinal)),
                    "tempEntries=" + all.Count(e => e.path != null && e.path.StartsWith(TempRoot + "/", StringComparison.Ordinal)));
                int gemMatches = all.Count(e => e.Matches("gem"));
                check("query_matches_name_path_tags", gemMatches > 0, "matches(gem)=" + gemMatches);
                check("query_is_case_insensitive", all.Count(e => e.Matches("GEM")) == gemMatches, "matches(GEM)=" + all.Count(e => e.Matches("GEM")));
                check("every_entry_has_object_key", all.All(e => !string.IsNullOrEmpty(e.objectKey)), "missingKeys=" + all.Count(e => string.IsNullOrEmpty(e.objectKey)));
                GameKitAssetLibraryWindow.Open();
                check("window_opens", Resources.FindObjectsOfTypeAll<GameKitAssetLibraryWindow>().Length > 0, "instances=" + Resources.FindObjectsOfTypeAll<GameKitAssetLibraryWindow>().Length + " scanMs=" + full.scanElapsedMilliseconds);
            }
            catch (Exception exception)
            {
                check("unexpected_exception", false, exception.Message);
                Debug.LogException(exception);
            }
            finally
            {
                try { Cleanup(); } catch (Exception) { }
                try
                {
                    if (originalStore == null)
                    {
                        if (File.Exists(storeFile)) File.Delete(storeFile);
                        if (File.Exists(storeFile + ".meta")) File.Delete(storeFile + ".meta");
                    }
                    else File.WriteAllText(storeFile, originalStore);
                }
                catch (Exception) { }
            }

            Report report = new Report { generatedAtUtc = DateTime.UtcNow.ToString("O"), passed = passed, failed = failed, results = results.ToArray() };
            try
            {
                if (!AssetDatabase.IsValidFolder("Assets/GameKit")) AssetDatabase.CreateFolder("Assets", "GameKit");
                if (!AssetDatabase.IsValidFolder("Assets/GameKit/AI")) AssetDatabase.CreateFolder("Assets/GameKit", "AI");
                File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
                AssetDatabase.ImportAsset(ReportPath);
            }
            catch (Exception exception) { Debug.LogWarning("[GameKit][AssetLibraryChecks] Could not write report: " + exception.Message); }
            return report;
        }

        private static void CreateTestTexture(string path)
        {
            Texture2D source = new Texture2D(64, 32, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[64 * 32];
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    pixels[y * 64 + x] = x < 32 ? new Color32(255, 80, 80, 255) : new Color32(80, 160, 255, 255);
                }
            }
            source.SetPixels32(pixels);
            source.Apply();
            File.WriteAllBytes(path, source.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(source);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Could not load TextureImporter for " + path);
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
                new SpriteRect { name = "gem_a", rect = new Rect(0f, 0f, 32f, 32f), alignment = SpriteAlignment.Center, spriteID = GUID.Generate() },
                new SpriteRect { name = "gem_b", rect = new Rect(32f, 0f, 32f, 32f), alignment = SpriteAlignment.Center, spriteID = GUID.Generate() }
            });
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static void CreatePrefabs(string fxPath, string propPath)
        {
            GameObject fx = new GameObject("GDKLibFxTemp");
            fx.AddComponent<ParticleSystem>();
            PrefabUtility.SaveAsPrefabAsset(fx, fxPath);
            UnityEngine.Object.DestroyImmediate(fx);

            GameObject prop = new GameObject("GDKLibPropTemp");
            prop.AddComponent<BoxCollider>();
            PrefabUtility.SaveAsPrefabAsset(prop, propPath);
            UnityEngine.Object.DestroyImmediate(prop);
        }

        private static void Cleanup()
        {
            if (AssetDatabase.IsValidFolder(TempRoot)) AssetDatabase.DeleteAsset(TempRoot);
            else if (Directory.Exists(TempRoot)) Directory.Delete(TempRoot, true);
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace("\\", "/");
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
#endif
