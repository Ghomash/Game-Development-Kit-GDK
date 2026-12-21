#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Edit Mode checks for role-based asset suggestions. Run from Ghomash/GameKit/Checks/Run Role Suggestion Checks.</summary>
    public static class GameKitRoleSuggestionChecks
    {
        private const string ReportPath = "Assets/GameKit/AI/RoleSuggestionChecksReport.json";
        private const string TempRoot = "Assets/TempRoleCheck";
        private const string ReviewStore = "Assets/GameKit/AI/AssetReviews.json";

        [Serializable]
        public sealed class Report
        {
            public string generatedAtUtc;
            public int passed;
            public int failed;
            public string[] results;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Assets/Run Role Suggestion Checks")]
        public static void RunMenu()
        {
            Report report = Run();
            Debug.Log("[GameKit][RoleSuggestionChecks] passed=" + report.passed + " failed=" + report.failed);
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

            string texPath = TempRoot + "/gem_coin_pickup_icon.png";     // wrong type (Texture2D), perfect words
            string multiPath = TempRoot + "/gems_two.png";               // two Sprites from one Texture
            string wavPath = TempRoot + "/coin_pickup_collect.wav";      // real AudioClip
            string fxHighPath = TempRoot + "/fx_pickup_sparkle.prefab";  // higher ranked effect
            string fxLowPath = TempRoot + "/fx_low.prefab";              // lower ranked effect for manual pick
            string originalReviews = File.Exists(ReviewStore) ? File.ReadAllText(ReviewStore) : null;
            string originalSelections = File.Exists(GameKitAssetRoleSelections.StorePath) ? File.ReadAllText(GameKitAssetRoleSelections.StorePath) : null;
            try
            {
                Cleanup();
                EnsureFolder(TempRoot);
                AssetCatalog existing = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                if (existing == null || existing.entries == null || existing.entries.Count < 1000) GameKitAssetScanner.ScanAssets("Assets");
                CreateTextureAsset(texPath);
                CreateMultiSpriteTexture(multiPath);
                CreateWav(wavPath, 0.4f);
                CreatePrefab(fxHighPath, true);
                CreatePrefab(fxLowPath, true);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                GameKitAssetScanner.ScanAssets(TempRoot);
                AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
                List<AssetMetadata> temp = catalog.entries.Where(e => e != null && e.path != null && e.path.StartsWith(TempRoot + "/", StringComparison.Ordinal)).ToList();

                AssetMetadata texture = temp.FirstOrDefault(e => e.path == texPath && e.assetType == GdkAssetType.Texture);
                AssetMetadata multiTexture = temp.FirstOrDefault(e => e.path == multiPath && e.assetType == GdkAssetType.Texture);
                List<AssetMetadata> sprites = temp.Where(e => e.path == multiPath && e.assetType == GdkAssetType.Sprite).OrderBy(e => e.objectName, StringComparer.Ordinal).ToList();
                AssetMetadata wav = temp.FirstOrDefault(e => e.path == wavPath);
                AssetMetadata fxHigh = temp.FirstOrDefault(e => e.path == fxHighPath);
                AssetMetadata fxLow = temp.FirstOrDefault(e => e.path == fxLowPath);
                check("temp_assets_created", texture != null && sprites.Count == 2 && wav != null && wav.assetType == GdkAssetType.Audio && fxHigh != null && fxLow != null,
                    "texture=" + (texture != null) + " sprites=" + sprites.Count + " wav=" + (wav != null) + " fx=" + (fxHigh != null) + "/" + (fxLow != null));
                if (texture == null || sprites.Count != 2 || wav == null || fxHigh == null || fxLow == null)
                    throw new InvalidOperationException("Temporary test assets were not created correctly.");

                // Manual notes that make the wrong-type texture look perfect by words, and give each Sprite its own or inherited note.
                GameKitAssetReviews reviews = GameKitAssetReviews.Load();
                reviews.SaveManual(texture.objectKey, new List<string> { "gem", "coin", "pickup", "purchase", "sparkle" }, "gem coin pickup purchase icon sparkle");
                // Sprite 0 has its own note. Sprite 1 has no own note and inherits the file-level note of the multi-sprite texture.
                reviews.SaveManual(sprites[0].objectKey, new List<string> { "gem", "crystal" }, "own gem note");
                reviews.SaveManual(wav.objectKey, new List<string> { "coin", "pickup" }, "pickup coin sound");
                reviews.SaveManual(multiTexture.objectKey, new List<string> { "gem", "crystal" }, "file level gem note");

                // ---- 1. Real roles with real project assets ----
                string[] realRoles = { "pickup/pickup.visual", "pickup/pickup.sound", "pickup/pickup.effect", "gemrush/gemrush.gem", "gemrush/gemrush.collect_sound", "shoptrial/shoptrial.icon", "shoptrial/shoptrial.purchase_sound", "shoptrial/shoptrial.purchase_effect" };
                var realReport = new List<string>();
                bool allRealOk = true;
                for (int i = 0; i < realRoles.Length; i++)
                {
                    string[] ids = realRoles[i].Split('/');
                    AssetRoleSuggestionResult result = GameKitAssetRoleRecommender.Suggest(ids[0], ids[1], 5);
                    AssetRoleSuggestion top = result.suggestions.Count > 0 ? result.suggestions[0] : null;
                    AssetRoleSpec role = GameKitAssetRoleRecommender.FindRole(ids[0], ids[1]);
                    bool ok = result.status == "ok" && top != null && !string.IsNullOrEmpty(top.reason) && !string.IsNullOrEmpty(top.objectKey);
                    AssetMetadata asset;
                    string error;
                    ok = ok && GameKitAssetRoleRecommender.TryValidateSelection(ids[0], ids[1], top.objectKey, out asset, out error);
                    allRealOk &= ok;
                    realReport.Add(ids[1] + "=" + (top == null ? "none" : top.assetName + "(" + top.score.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ")"));
                }
                check("real_roles_have_suggestions", allRealOk, string.Join("; ", realReport.ToArray()));

                // ---- 2. High score wrong type is excluded ----
                AssetRoleSuggestionResult spriteWithFilter = GameKitAssetRoleRecommender.Suggest("gemrush", "gemrush.gem", 20, "TempRoleCheck");
                check("wrong_type_texture_excluded",
                    spriteWithFilter.suggestions.Count == 2 && spriteWithFilter.suggestions.All(s => s.objectKey != texture.objectKey && s.assetType == "Sprite"),
                    "count=" + spriteWithFilter.suggestions.Count + " names=" + string.Join(",", spriteWithFilter.suggestions.Select(s => s.assetName).ToArray()));
                AssetRoleSuggestionResult audioWithFilter = GameKitAssetRoleRecommender.Suggest("pickup", "pickup.sound", 20, "TempRoleCheck");
                check("audio_role_only_audio",
                    audioWithFilter.suggestions.Count == 1 && audioWithFilter.suggestions[0].path == wavPath,
                    "paths=" + string.Join(",", audioWithFilter.suggestions.Select(s => s.path).ToArray()));
                AssetRoleSuggestionResult effectWithFilter = GameKitAssetRoleRecommender.Suggest("pickup", "pickup.effect", 20, "TempRoleCheck");
                check("effect_role_only_particle_prefabs",
                    effectWithFilter.suggestions.Count == 2 && effectWithFilter.suggestions.All(s => s.assetType == "Prefab" || s.assetType == "PrefabVariant"),
                    "count=" + effectWithFilter.suggestions.Count);

                // ---- 3. Two Sprites from one Texture are independent ----
                AssetRoleSuggestion red = spriteWithFilter.suggestions.FirstOrDefault(s => s.assetName == sprites[0].objectName);
                AssetRoleSuggestion blue = spriteWithFilter.suggestions.FirstOrDefault(s => s.assetName == sprites[1].objectName);
                check("own_note_preferred_over_inherited",
                    red != null && blue != null && red.hasOwnNote && !red.inheritedNote && blue.inheritedNote && !blue.hasOwnNote
                    && spriteWithFilter.suggestions.IndexOf(red) < spriteWithFilter.suggestions.IndexOf(blue) && blue.reason.Contains("inherited"),
                    red == null || blue == null ? "missing suggestion" : "redScore=" + red.score + " blueScore=" + blue.score + " blueReason=" + blue.reason);
                check("two_sprites_same_guid_different_keys",
                    red != null && blue != null && sprites[0].guid == sprites[1].guid && sprites[0].localFileId != sprites[1].localFileId && red.objectKey != blue.objectKey,
                    red == null || blue == null ? "missing suggestion" : sprites[0].objectKey + " vs " + sprites[1].objectKey);
                string manualError;
                bool selectRed = GameKitAssetRoleSelections.Select("gemrush", "gemrush.gem", sprites[0].objectKey, out manualError);
                string resolveRed;
                AssetMetadata resolvedRed = GameKitAssetRoleSelections.Resolve("gemrush", "gemrush.gem", out resolveRed);
                bool selectBlue = GameKitAssetRoleSelections.Select("gemrush", "gemrush.gem", sprites[1].objectKey, out manualError);
                string resolveBlue;
                AssetMetadata resolvedBlue = GameKitAssetRoleSelections.Resolve("gemrush", "gemrush.gem", out resolveBlue);
                check("sprite_selection_returns_exact_subasset",
                    selectRed && selectBlue && resolvedRed != null && resolvedBlue != null
                    && resolvedRed.objectKey == sprites[0].objectKey && resolvedRed.objectName == sprites[0].objectName
                    && resolvedBlue.objectKey == sprites[1].objectKey && resolvedBlue.objectName == sprites[1].objectName,
                    "red=" + (resolvedRed == null ? "null" : resolvedRed.objectName) + " blue=" + (resolvedBlue == null ? "null" : resolvedBlue.objectName));

                // ---- 4. Manual selection obeys the same conditions ----
                bool rejectTexture = !GameKitAssetRoleSelections.Select("gemrush", "gemrush.gem", texture.objectKey, out manualError);
                bool textureNotStored = GameKitAssetRoleSelections.Get("gemrush", "gemrush.gem") == null
                    || GameKitAssetRoleSelections.Get("gemrush", "gemrush.gem").objectKey != texture.objectKey;
                check("manual_incompatible_rejected", rejectTexture && textureNotStored && !string.IsNullOrEmpty(manualError), manualError);
                bool rejectSpriteAsEffect = !GameKitAssetRoleSelections.Select("shoptrial", "shoptrial.purchase_effect", sprites[0].objectKey, out manualError);
                check("sprite_rejected_for_effect_role", rejectSpriteAsEffect && manualError.Contains("Prefab"), manualError);

                // Lower ranked compatible option can be chosen manually.
                AssetRoleSuggestionResult effects = GameKitAssetRoleRecommender.Suggest("shoptrial", "shoptrial.purchase_effect", 20, "TempRoleCheck");
                AssetRoleSuggestion lower = effects.suggestions.FirstOrDefault(s => s.objectKey == fxLow.objectKey);
                int lowerRank = effects.suggestions.IndexOf(lower);
                bool selectLower = GameKitAssetRoleSelections.Select("shoptrial", "shoptrial.purchase_effect", fxLow.objectKey, out manualError);
                AssetMetadata resolvedLower = GameKitAssetRoleSelections.Resolve("shoptrial", "shoptrial.purchase_effect", out manualError);
                check("manual_lower_rank_selection_saved",
                    lower != null && lowerRank > 0 && selectLower && resolvedLower != null && resolvedLower.objectKey == fxLow.objectKey,
                    "rank=" + (lowerRank + 1) + " of " + effects.suggestions.Count + " key=" + (resolvedLower == null ? "null" : resolvedLower.objectKey));

                // ---- 5. Role without a valid option ----
                AssetRoleSuggestionResult none = GameKitAssetRoleRecommender.Suggest("shoptrial", "shoptrial.purchase_effect", 10, "no_such_asset_zzz_987");
                check("no_valid_option_message",
                    none.status == "no_match" && none.suggestions.Count == 0 && none.message.Contains("Purchase effect") && none.message.Contains("ParticleSystem"),
                    none.message);
                GameKitAssetRoleSelections.Clear("pickup", "pickup.visual");
                bool rejectUnknown = !GameKitAssetRoleSelections.Select("pickup", "pickup.visual", "deadbeef:12345", out manualError);
                check("unknown_key_not_stored", rejectUnknown && GameKitAssetRoleSelections.Get("pickup", "pickup.visual") == null, manualError);

                // ---- 6. Offline and repeatable, no scan on suggest ----
                DateTime scanStamp = File.GetLastWriteTimeUtc("Assets/GameKit/AI/AssetScanReport.json");
                AssetRoleSuggestionResult run1 = GameKitAssetRoleRecommender.Suggest("gemrush", "gemrush.gem", 10);
                AssetRoleSuggestionResult run2 = GameKitAssetRoleRecommender.Suggest("gemrush", "gemrush.gem", 10);
                DateTime scanStampAfter = File.GetLastWriteTimeUtc("Assets/GameKit/AI/AssetScanReport.json");
                bool sameOrder = run1.suggestions.Count == run2.suggestions.Count && run1.suggestions.Count > 0;
                for (int i = 0; sameOrder && i < run1.suggestions.Count; i++)
                    sameOrder = run1.suggestions[i].objectKey == run2.suggestions[i].objectKey && Mathf.Approximately(run1.suggestions[i].score, run2.suggestions[i].score);
                check("repeatable_and_no_scan", sameOrder && scanStamp == scanStampAfter,
                    "count=" + run1.suggestions.Count + " sameOrder=" + sameOrder + " scanUntouched=" + (scanStamp == scanStampAfter));

                // ---- 7. Gateway gives only real compatible keys ----
                AiGatewayResult gateway = GameKitAiGateway.SuggestForRole("shoptrial", "shoptrial.purchase_sound", 5);
                bool gatewayOk = gateway.status == "success" && gateway.boundAssetKeys.Count > 0;
                for (int i = 0; gatewayOk && i < gateway.boundAssetKeys.Count; i++)
                {
                    AssetMetadata asset;
                    string error;
                    gatewayOk = GameKitAssetRoleRecommender.TryValidateSelection("shoptrial", "shoptrial.purchase_sound", gateway.boundAssetKeys[i], out asset, out error);
                }
                check("gateway_only_compatible_real_keys", gatewayOk, "status=" + gateway.status + " keys=" + gateway.boundAssetKeys.Count);
                AiGatewayResult gatewayNone = GameKitAiGateway.SuggestForRole("shoptrial", "shoptrial.purchase_effect", 5, "no_such_asset_zzz_987");
                check("gateway_reports_no_option", gatewayNone.status == "error" && gatewayNone.boundAssetKeys.Count == 0 && gatewayNone.message.Contains("Purchase effect"), gatewayNone.message);

                // ---- 8. Move and delete after catalog update ----
                bool selectFx = GameKitAssetRoleSelections.Select("shoptrial", "shoptrial.purchase_effect", fxHigh.objectKey, out manualError);
                EnsureFolder(TempRoot + "/Moved");
                string movedPath = TempRoot + "/Moved/fx_moved.prefab";
                string moveError = AssetDatabase.MoveAsset(fxHighPath, movedPath);
                AssetDatabase.Refresh();
                GameKitAssetScanner.ScanAssets(TempRoot);
                string resolveMoved;
                AssetMetadata moved = GameKitAssetRoleSelections.Resolve("shoptrial", "shoptrial.purchase_effect", out resolveMoved);
                check("moved_asset_recoverable",
                    selectFx && string.IsNullOrEmpty(moveError) && moved != null && moved.path == movedPath && moved.objectKey == fxHigh.objectKey,
                    "moveError=" + moveError + " resolved=" + (moved == null ? resolveMoved : moved.path));
                AssetDatabase.DeleteAsset(movedPath);
                AssetDatabase.Refresh();
                GameKitAssetScanner.ScanAssets(TempRoot);
                string resolveDeleted;
                AssetMetadata deleted = GameKitAssetRoleSelections.Resolve("shoptrial", "shoptrial.purchase_effect", out resolveDeleted);
                string validateDeletedError;
                AssetMetadata validateDeleted;
                bool validateDeletedOk = !GameKitAssetRoleRecommender.TryValidateSelection("shoptrial", "shoptrial.purchase_effect", fxHigh.objectKey, out validateDeleted, out validateDeletedError);
                check("deleted_asset_not_valid", deleted == null && validateDeletedOk && !string.IsNullOrEmpty(resolveDeleted),
                    "resolve=" + resolveDeleted + " | validate=" + validateDeletedError);

                // Cleanup and restore the real project catalog.
                Cleanup();
                GameKitAssetScanner.ScanAssets("Assets");
                GameKitAssetLibraryWindow.Open();
                check("window_open", Resources.FindObjectsOfTypeAll<GameKitAssetLibraryWindow>().Length > 0, "instances=" + Resources.FindObjectsOfTypeAll<GameKitAssetLibraryWindow>().Length);
            }
            catch (Exception exception)
            {
                check("unexpected_exception", false, exception.Message);
                Debug.LogException(exception);
            }
            finally
            {
                try { Cleanup(); } catch (Exception) { }
                try { Restore(ReviewStore, originalReviews); Restore(GameKitAssetRoleSelections.StorePath, originalSelections); } catch (Exception) { }
            }

            Report report = new Report { generatedAtUtc = DateTime.UtcNow.ToString("O"), passed = passed, failed = failed, results = results.ToArray() };
            try
            {
                if (!AssetDatabase.IsValidFolder("Assets/GameKit")) AssetDatabase.CreateFolder("Assets", "GameKit");
                if (!AssetDatabase.IsValidFolder("Assets/GameKit/AI")) AssetDatabase.CreateFolder("Assets/GameKit", "AI");
                File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true), Encoding.UTF8);
                AssetDatabase.ImportAsset(ReportPath);
            }
            catch (Exception exception) { Debug.LogWarning("[GameKit][RoleSuggestionChecks] Could not write report: " + exception.Message); }
            return report;
        }

        private static void Restore(string path, string original)
        {
            if (original == null)
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".meta")) File.Delete(path + ".meta");
            }
            else File.WriteAllText(path, original);
        }

        private static void CreateTextureAsset(string path)
        {
            Texture2D source = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[16 * 16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 200, 40, 255);
            source.SetPixels32(pixels);
            source.Apply();
            File.WriteAllBytes(path, source.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(source);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            importer.textureType = TextureImporterType.Default;
            importer.spriteImportMode = SpriteImportMode.None;
            importer.SaveAndReimport();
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
            File.WriteAllBytes(path, source.EncodeToPNG());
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
            using (FileStream stream = new FileStream(path, FileMode.Create))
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
