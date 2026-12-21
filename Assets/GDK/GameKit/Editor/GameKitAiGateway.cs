#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class AiGatewayResult
    {
        public string status = "success";
        public int pickupCount;
        public List<string> boundAssetKeys = new List<string>();
        public string tool;
        public string message;
        public string template;
        public int scannedRecords;
        public int reusedRecords;
        public int skippedFiles;
        public long scanElapsedMilliseconds;
        public string asset;
        public List<AssetMetadata> assets = new List<AssetMetadata>();
        public List<TemplateDefinition> templates = new List<TemplateDefinition>();
        public List<string> dependencies = new List<string>();
        public ValidationResult validation = new ValidationResult();
        public List<string> warnings = new List<string>();
        public List<string> nextActions = new List<string>();
    }

    public static class GameKitAiGateway
    {
        private const string OutputPath = GameKitAssetScanner.Root + "/LastAiGatewayResult.json";

        [MenuItem("Ghomash/GDK/AI & Automation/Gateway/Scan Project", priority = 40)]
        public static void ScanProject() => ScanProject("Assets");

        public static AiGatewayResult ScanProject(string scope)
        {
            AiGatewayResult result = Result("ScanProject", "");
            try
            {
                AssetScanReport report = GameKitAssetScanner.ScanAssets(scope);
                result.scannedRecords = report.assets.Count;
                result.reusedRecords = report.reusedRecordCount;
                result.skippedFiles = report.skippedFileCount;
                result.scanElapsedMilliseconds = report.scanElapsedMilliseconds;
                int errors = report.assets.Count(item => !string.IsNullOrEmpty(item.inspectionError));
                result.status = errors == 0 ? "success" : "partial";
                result.message = $"Scanned {report.assets.Count} records. Skipped {report.skippedFileCount} files. {errors} inspection errors.";
            }
            catch (Exception exception)
            {
                result.status = "error";
                result.message = exception.Message;
                result.validation.errors.Add(exception.Message);
            }
            Write(result);
            return result;
        }

        [MenuItem("Ghomash/GDK/Assets/Search/Search Assets via Gateway", priority = 41)]
        public static void SearchAssetsMenu() { SearchAssets("ui vfx feedback", 12); }

        [MenuItem("Ghomash/GDK/Templates/Search Templates via Gateway", priority = 42)]
        public static void SearchTemplatesMenu() { SearchTemplates("ui", 12); }

        [MenuItem("Ghomash/GDK/Assets/Inspect Packages", priority = 43)]
        public static void InspectPackageMenu() { ScanProject(); }

        [MenuItem("Ghomash/GDK/QA & Validation/Assets/Validate Dependencies", priority = 44)]
        public static void ValidateDependenciesMenu() { Write(ValidateDependencies()); }

        [MenuItem("Ghomash/GDK/QA & Validation/Project/Validate Active Scene", priority = 45)]
        public static void ValidateSceneMenu() { Write(ValidateScene()); }

        [MenuItem("Ghomash/GDK/AI & Automation/Gateway/Build AI Manifest", priority = 46)]
        public static void BuildManifestMenu() { GameKitAssetScanner.BuildManifest(); Write(Result("BuildManifest", "AI asset manifest rebuilt.")); }

        public static AiGatewayResult SearchAssets(string query, int limit = 20) =>
            SearchAssets(query, limit, null, null);

        public static AiGatewayResult SearchAssets(string query, int limit, string scope, string kind)
        {
            AiGatewayResult result = Result("SearchAssets", "Asset search completed.");
            AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
            if (catalog == null)
            {
                result.status = "error";
                result.message = "AssetCatalog is missing. Run ScanProject first.";
                result.validation.errors.Add(result.message);
                Write(result);
                return result;
            }

            string folder = ResolveScope(scope);
            GdkAssetType type = ResolveKind(kind);
            GameKitAssetReviews reviews = GameKitAssetReviews.Load();
            IEnumerable<AssetMetadata> candidates = FilterAssets(catalog.entries, folder, type);
            result.assets = Rank(candidates, query, reviews).Take(Mathf.Max(0, limit)).Select(reviews.Describe).ToList();
            if (result.assets.Count == 0) result.warnings.Add("No matching assets were found for the requested intent.");
            Write(result);
            return result;
        }

        /// <summary>
        /// Returns compatible assets for one template role. It uses only the current catalog, with no project scan.
        /// Every returned key is checked against the catalog and the role conditions again.
        /// </summary>
        public static AiGatewayResult SuggestForRole(string templateId, string roleId, int limit = 10, string query = null)
        {
            AssetRoleSuggestionResult suggestion = GameKitAssetRoleRecommender.Suggest(templateId, roleId, limit, query);
            AiGatewayResult result = Result("SuggestForRole", suggestion.message);
            result.template = templateId;
            result.status = suggestion.status == "ok" ? "success" : "error";
            if (suggestion.status != "ok") result.validation.errors.Add(suggestion.message);
            AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
            GameKitAssetReviews reviews = GameKitAssetReviews.Load();
            for (int i = 0; i < suggestion.suggestions.Count; i++)
            {
                AssetRoleSuggestion option = suggestion.suggestions[i];
                AssetMetadata entry = catalog == null || catalog.entries == null ? null
                    : catalog.entries.FirstOrDefault(item => item != null && item.objectKey == option.objectKey);
                AssetMetadata validated;
                string error;
                if (entry == null || entry.asset == null
                    || !GameKitAssetRoleRecommender.TryValidateSelection(templateId, roleId, option.objectKey, out validated, out error))
                {
                    result.warnings.Add("Skipped asset key that is no longer valid: " + option.objectKey);
                    continue;
                }
                result.assets.Add(reviews.Describe(entry));
                result.boundAssetKeys.Add(entry.objectKey);
            }
            if (result.boundAssetKeys.Count == 0 && result.status == "success")
            {
                result.status = "error";
                result.message = "No suggestion passed the catalog check for " + templateId + "/" + roleId + ".";
                result.validation.errors.Add(result.message);
            }
            Write(result);
            return result;
        }

        [MenuItem("Ghomash/GDK/Assets/Search/Suggest Assets for Role")]
        public static void SuggestForRoleMenu()
        {
            AiGatewayResult result = SuggestForRole("shoptrial", "shoptrial.icon", 5);
            Debug.Log("[GameKit][Gateway] " + result.message);
        }

        public static AiGatewayResult ValidateRoleSelection(string templateId, string roleId, string objectKey)
        {
            AiGatewayResult result = Result("ValidateRoleSelection", "Checked the role selection.");
            result.template = templateId;
            AssetMetadata asset;
            string error;
            if (GameKitAssetRoleRecommender.TryValidateSelection(templateId, roleId, objectKey, out asset, out error))
            {
                result.asset = asset.path;
                result.boundAssetKeys.Add(asset.objectKey);
                result.assets.Add(GameKitAssetReviews.Load().Describe(asset));
                result.message = "Asset is valid for role " + roleId + ".";
            }
            else
            {
                result.status = "error";
                result.message = error;
                result.validation.errors.Add(error);
            }
            Write(result);
            return result;
        }

        public static AiGatewayResult InspectAsset(string path)
        {
            AiGatewayResult result = Result("InspectAsset", "Asset inspection completed.");
            AssetMetadata item = GameKitAssetScanner.InspectAsset(path);
            if (item == null) { result.status = "error"; result.message = "Asset could not be loaded at " + path; result.validation.errors.Add(result.message); }
            else { result.asset = path; result.assets.Add(GameKitAssetReviews.Load().Describe(item)); }
            Write(result);
            return result;
        }

        public static AiGatewayResult FindReviewCandidates(string scope, string kind, int limit)
        {
            AiGatewayResult result = Result("FindReviewCandidates", "Returned assets awaiting review.");
            AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
            if (catalog == null)
            {
                result.status = "error";
                result.message = "Run ScanProject first.";
                return result;
            }

            string folder = ResolveScope(scope);
            GdkAssetType type = ResolveKind(kind);
            GameKitAssetReviews reviews = GameKitAssetReviews.Load();
            result.assets = FilterAssets(catalog.entries, folder, type)
                .Where(item => !string.IsNullOrEmpty(item.objectKey) && AcceptsReview(item.assetType)
                    && reviews.Current(item) == null)
                .OrderBy(item => item.path, StringComparer.Ordinal).ThenBy(item => item.localFileId)
                .Take(Mathf.Clamp(limit, 1, 100)).Select(reviews.Describe).ToList();
            return result;
        }

        public static AiGatewayResult RecordAssetReviews(List<AssetReview> annotations)
        {
            GameKitAssetReviews.Load().SaveBatch(annotations);
            return Result("RecordAssetReviews", $"Saved {annotations.Count} asset reviews.");
        }

        private static string ResolveScope(string scope)
        {
            string folder = string.IsNullOrEmpty(scope) ? "Assets" : scope.TrimEnd('/');
            if ((folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal))
                || !AssetDatabase.IsValidFolder(folder))
                throw new ArgumentException("Expected an existing folder under Assets.");
            return folder;
        }

        private static GdkAssetType ResolveKind(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return GdkAssetType.Unknown;
            if (Enum.TryParse(kind, true, out GdkAssetType type) && Enum.IsDefined(typeof(GdkAssetType), type))
                return type;
            throw new ArgumentException("Unrecognized asset kind: " + kind);
        }

        private static IEnumerable<AssetMetadata> FilterAssets(IEnumerable<AssetMetadata> source, string folder, GdkAssetType type)
        {
            return source.Where(item => item.asset != null
                && (type == GdkAssetType.Unknown || item.assetType == type)
                && AssetDatabase.GetAssetPath(item.asset).StartsWith(folder + "/", StringComparison.Ordinal));
        }

        private static bool AcceptsReview(GdkAssetType type)
        {
            return type == GdkAssetType.Sprite || type == GdkAssetType.Texture || type == GdkAssetType.Audio
                || type == GdkAssetType.Prefab || type == GdkAssetType.PrefabVariant || type == GdkAssetType.Model;
        }

        public static AiGatewayResult SearchTemplates(string query, int limit = 20)
        {
            AiGatewayResult result = Result("SearchTemplates", "Template search completed.");
            TemplateLibrary library = AssetDatabase.FindAssets("t:TemplateLibrary").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<TemplateLibrary>).FirstOrDefault(x => x != null);
            if (library == null) { result.status = "error"; result.message = "TemplateLibrary is missing."; result.validation.errors.Add(result.message); Write(result); return result; }
            result.templates = library.Search(query, limit);
            Write(result);
            return result;
        }

        public static AiGatewayResult ValidateDependencies()
        {
            AiGatewayResult result = Result("ValidateDependencies", "Dependency validation completed.");
            string[] required = { "FeedbackManager", "FeelService" };
            for (int i = 0; i < required.Length; i++) if (AssetDatabase.FindAssets(required[i] + " t:MonoScript").Length == 0) result.validation.warnings.Add("No script asset was found for " + required[i] + ". Runtime presence requires scene validation.");
            if (AssetDatabase.FindAssets("t:AssetCatalog").Length == 0) result.validation.missing.Add("AssetCatalog");
            if (AssetDatabase.FindAssets("t:TemplateLibrary").Length == 0) result.validation.missing.Add("TemplateLibrary");
            if (result.validation.missing.Count > 0) { result.status = "warning"; result.message = "Required content catalogs are missing."; }
            return result;
        }

        public static AiGatewayResult ValidateScene()
        {
            AiGatewayResult result = Result("ValidateScene", "Active scene validation completed.");
            if (!EditorSceneManager.GetActiveScene().IsValid()) { result.status = "error"; result.validation.errors.Add("Active scene is invalid."); return result; }
            GameObject[] roots = EditorSceneManager.GetActiveScene().GetRootGameObjects();
            if (roots.Length == 0) result.validation.warnings.Add("Active scene has no root objects.");
            bool hasFeedback = GameObject.FindObjectOfType<FeedbackManager>() != null;
            bool hasFeel = GameObject.FindObjectOfType<FeelService>() != null;
            if (!hasFeedback) result.validation.warnings.Add("FeedbackManager is missing from the active scene.");
            if (!hasFeel) result.validation.warnings.Add("FeelService is missing from the active scene.");
            return result;
        }

        public static AiGatewayResult ApplyFeedbackRecipe(string recipeId, string targetPath)
        {
            AiGatewayResult result = Result("ApplyFeedbackRecipe", "Feedback recipe resolved.");
            result.status = "planned";
            result.asset = targetPath;
            result.dependencies.Add("FeedbackManager");
            result.dependencies.Add("FeelService");
            result.dependencies.Add("DOTween");
            result.message = "Recipe " + recipeId + " is ready for template composition.";
            result.nextActions.Add("Attach the recipe to the target Template or FeedbackRelay.");
            Write(result);
            return result;
        }

        private const string PickupScenePath = GameKitAssetScanner.Root + "/PickupDemo.unity";

        [MenuItem("Ghomash/GDK/Samples & Demos/Pickup/Preview Pickup Demo")]
        public static void PreviewPickupDemoMenu() => BuildPickupDemo(false);

        [MenuItem("Ghomash/GDK/Samples & Demos/Pickup/Build Pickup Demo")]
        public static void BuildPickupDemoMenu() => BuildPickupDemo(true);

        public static AiGatewayResult BuildPickupDemo(bool apply, string pickupKey = null,
            string soundKey = null, string effectKey = null)
        {
            return BuildPickupVariant(PickupScenePath, apply, pickupKey, soundKey, effectKey);
        }

        [MenuItem("Ghomash/GDK/Samples & Demos/Pickup/Build Second Pickup Demo")]
        public static void BuildSecondPickupDemoMenu()
        {
            BuildPickupVariant(GameKitAssetScanner.Root + "/PickupDemoVariant.unity", true,
                "Assets/GDK/Assets/GUI Kit Casual Game/ResourcesData/Sprite/Pass/pass_btn_collect.png",
                "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/Objects/Coins2.wav",
                "Assets/GDK/Assets/Epic Toon FX/Prefabs/Interactive/Loot/ItemSparkle/ItemSparkleBlue.prefab");
        }

        [MenuItem("Ghomash/GDK/Samples & Demos/Pickup/Compare Dependencies")]
        public static void ComparePickupDemoDependencies() =>
            CompareSceneDependencies(PickupScenePath, GameKitAssetScanner.Root + "/PickupDemoVariant.unity");

        public static AiGatewayResult CompareSceneDependencies(string firstPath, string secondPath)
        {
            AiGatewayResult result = Result("ComparePickupDemoDependencies", "");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(firstPath) == null
                || AssetDatabase.LoadAssetAtPath<SceneAsset>(secondPath) == null)
            {
                result.status = "error";
                result.message = "Build both scenes before comparing dependencies.";
                result.validation.errors.Add(result.message);
            }
            else
            {
                string[] first = AssetDatabase.GetDependencies(firstPath, true).Where(path => path != firstPath).ToArray();
                string[] second = AssetDatabase.GetDependencies(secondPath, true).Where(path => path != secondPath).ToArray();
                var shared = first.Intersect(second).OrderBy(path => path, StringComparer.Ordinal).ToArray();
                result.dependencies.AddRange(shared.Select(path => "shared | " + path));
                result.dependencies.AddRange(first.Except(shared).OrderBy(path => path, StringComparer.Ordinal).Select(path => "first | " + path));
                result.dependencies.AddRange(second.Except(shared).OrderBy(path => path, StringComparer.Ordinal).Select(path => "second | " + path));
                result.message = "Compared static Unity dependencies for both scenes.";
            }
            Write(result);
            return result;
        }

        public static AiGatewayResult BuildPickupVariant(string scenePath, bool apply,
            string pickupKey, string soundKey, string effectKey, int count = 1)
        {
            AiGatewayResult result = Result("BuildPickupDemo", "");
            result.asset = scenePath;
            UnityEngine.SceneManagement.Scene created = default;
            UnityEngine.SceneManagement.Scene previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            try
            {
                if (count != 1 && count != 3)
                    throw new ArgumentException("Supported pickup counts are 1 and 3.");
                string directory = string.IsNullOrEmpty(scenePath) ? "" : Path.GetDirectoryName(scenePath)?.Replace('\\', '/');
                if ((directory != GameKitAssetScanner.Root && directory != GameKitAssetScanner.Root + "/Templates")
                    || !scenePath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || scenePath.IndexOf('\\') >= 0)
                    throw new ArgumentException("Expected a .unity file in the AI output or Templates folder.");
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Run the pickup builder in Edit Mode.");

                AssetMetadata visual = ResolvePickupAsset(pickupKey, "EmojiOne_0", item => item.asset is Sprite);
                AssetMetadata sound = ResolvePickupAsset(soundKey, "Coin1", item => item.asset is AudioClip);
                AssetMetadata effect = ResolvePickupAsset(effectKey, "TinySparkle",
                    item => item.asset is GameObject && item.vfxSystems.Contains("ParticleSystem")
                        && (item.assetType == GdkAssetType.Prefab || item.assetType == GdkAssetType.PrefabVariant));

                result.assets.AddRange(new[] { visual, sound, effect });
                if (!apply)
                {
                    result.status = "planned";
                    result.message = "Resolved Sprite, AudioClip and particle prefab for the pickup demo.";
                }
                else if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null)
                {
                    result.status = "already_exists";
                    result.message = "The generated scene path is occupied. Inspect that scene before building again.";
                }
                else
                {
                    EnsureFolder(directory);
                    created = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                    UnityEngine.SceneManagement.SceneManager.SetActiveScene(created);
                    GameObject root = GameKitPickupTemplateBuilder.BuildContent((Sprite)visual.asset,
                        (AudioClip)sound.asset, (GameObject)effect.asset, count);
                    PickupDemo demo = root.GetComponent<PickupDemo>();
                    if (!demo.IsConfigured || !EditorSceneManager.SaveScene(created, scenePath))
                        throw new InvalidOperationException("The generated demo could not be configured and saved.");
                    result.dependencies.AddRange(AssetDatabase.GetDependencies(scenePath, true)
                        .Where(path => path != scenePath).OrderBy(path => path, StringComparer.Ordinal));
                    result.status = "applied";
                    result.message = "Saved the pickup demo. Open it by itself and run Play Mode.";
                }
            }
            catch (Exception exception)
            {
                if (created.IsValid() && created.isLoaded)
                    EditorSceneManager.CloseScene(created, true);
                result.status = "error";
                result.message = exception.Message;
                result.validation.errors.Add(result.message);
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded)
                    UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
                if (created.IsValid() && created.isLoaded)
                    EditorSceneManager.CloseScene(created, true);
            }
            Write(result);
            return result;
        }

        private static void RecordSceneReference(UnityEngine.Object asset, AiGatewayResult result)
        {
            if (asset == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long localId))
            {
                result.validation.errors.Add("The scene contains a missing or unresolved pickup asset.");
                return;
            }
            result.boundAssetKeys.Add(guid + ":" + localId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        public static AiGatewayResult ValidatePickupScene(string scenePath)
        {
            AiGatewayResult result = Result("ValidatePickupScene", "Validated the saved scene in Edit Mode.");
            result.asset = scenePath;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            {
                result.status = "error";
                result.validation.errors.Add("Scene asset could not be loaded.");
                return result;
            }

            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
            bool alreadyLoaded = scene.IsValid() && scene.isLoaded;
            var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                var demo = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<PickupDemo>(true)).ToArray();
                if (demo.Length != 1)
                    result.validation.errors.Add($"Expected one PickupDemo, found {demo.Length}.");
                else
                {
                    if (!demo[0].IsConfigured) result.validation.errors.Add("Missing pickup, sound or effect reference.");
                    result.pickupCount = demo[0].Goal;
                    var serialized = new SerializedObject(demo[0]);
                    var visualObjects = new List<GameObject>();
                    if (demo[0].Goal == 1)
                        visualObjects.Add(serialized.FindProperty("pickup").objectReferenceValue as GameObject);
                    else
                    {
                        SerializedProperty crystals = serialized.FindProperty("crystals");
                        for (int i = 0; i < crystals.arraySize; i++)
                            visualObjects.Add(crystals.GetArrayElementAtIndex(i).objectReferenceValue as GameObject);
                    }
                    foreach (GameObject visual in visualObjects)
                        RecordSceneReference(visual == null ? null : visual.GetComponent<SpriteRenderer>()?.sprite, result);
                    RecordSceneReference(demo[0].PickupSound, result);
                    RecordSceneReference(demo[0].PickupEffect, result);
                    GameObject host = demo[0].gameObject;
                    if (host.GetComponent<GameKitRuntime>() == null || host.GetComponent<CurrencySystem>() == null
                        || host.GetComponent<AudioManager>() == null || host.GetComponent<FeedbackManager>() == null)
                        result.validation.errors.Add("Required GDK runtime services are missing.");
                    if (host.GetComponentsInChildren<Camera>(true).Length != 1
                        || host.GetComponentsInChildren<AudioListener>(true).Length != 1)
                        result.validation.errors.Add("Expected one camera and one audio listener.");
                }
                result.dependencies.AddRange(AssetDatabase.GetDependencies(scenePath, true)
                    .Where(path => path != scenePath).OrderBy(path => path, StringComparer.Ordinal));
                if (!result.validation.IsValid)
                {
                    result.status = "error";
                    result.message = "Saved scene validation failed.";
                }
                return result;
            }
            finally
            {
                if (!alreadyLoaded)
                {
                    if (previous.IsValid() && previous.isLoaded)
                        UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static AssetMetadata ResolvePickupAsset(string key, string defaultName, Predicate<AssetMetadata> accepts)
        {
            AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
            AssetMetadata candidate = string.IsNullOrEmpty(key)
                ? catalog?.entries.Find(item => item.objectName == defaultName && accepts(item))
                : GameKitAssetScanner.InspectAsset(key);
            if (string.IsNullOrEmpty(key) && (candidate == null || !string.IsNullOrEmpty(candidate.inspectionError)))
            {
                switch (defaultName)
                {
                    case "EmojiOne_0":
                        const string spritePath = "Assets/GDK/Assets/GUI Kit Casual Game/ResourcesData/Sprite/Pass/pass_btn_collect.png";
                        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                        if (sprite != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long localId))
                            candidate = GameKitAssetScanner.InspectAsset(guid + ":" + localId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        break;
                    case "Coin1":
                        candidate = GameKitAssetScanner.InspectAsset("Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/Objects/Coin1.wav");
                        break;
                    case "TinySparkle":
                        candidate = GameKitAssetScanner.InspectAsset("Assets/GDK/Assets/Epic Toon FX/Prefabs/Interactive/Sparkle/TinySparkle.prefab");
                        break;
                }
            }

            if (candidate == null || !accepts(candidate) || !string.IsNullOrEmpty(candidate.inspectionError))
                throw new InvalidOperationException("Could not resolve a usable pickup asset: " + (key ?? defaultName)
                    + ". Check the asset import and rebuild the catalog.");
            return candidate;
        }

        private static IEnumerable<AssetMetadata> Rank(IEnumerable<AssetMetadata> source, string query, GameKitAssetReviews reviews)
        {
            string[] tokens = NormalizeSearch(query).Split(new[] { ' ', ',', '،', ';', '؛', '.', '/', '-', '؟' },
                StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).ToArray();
            return source.Where(item => item.asset != null && item.assetType != GdkAssetType.PackageArchive)
                .Select(item => new { Item = item, Review = tokens.Length == 0 ? null : reviews.Current(item) })
                .Select(match => new
                {
                    match.Item,
                    Scores = tokens.Select(token => ScoreToken(match.Item, match.Review, token)).ToArray()
                })
                .Select(match => new { match.Item, Score = match.Scores.Sum(), MatchedTerms = match.Scores.Count(score => score > 0) })
                .Where(result => tokens.Length == 0 || result.MatchedTerms > 0)
                .OrderByDescending(result => result.Score)
                .ThenByDescending(result => result.MatchedTerms)
                .ThenBy(result => result.Item.path, StringComparer.Ordinal)
                .ThenBy(result => result.Item.localFileId)
                .Select(result => result.Item);
        }

        private static string NormalizeSearch(string value)
        {
            string normalized = (value ?? string.Empty).ToLowerInvariant()
                .Replace('ي', 'ی').Replace('ى', 'ی').Replace('ك', 'ک').Replace('‌', ' ').Replace("ـ", "");
            return new string(normalized.Where(character =>
                System.Globalization.CharUnicodeInfo.GetUnicodeCategory(character) != System.Globalization.UnicodeCategory.NonSpacingMark)
                .ToArray());
        }

        private static int ScoreToken(AssetMetadata item, AssetReview review, string token)
        {
            if (review != null)
            {
                bool label = review.labels?.Any(value => NormalizeSearch(value).Contains(token)) == true;
                bool description = NormalizeSearch(review.description).Contains(token);
                bool observedUse = NormalizeSearch(review.observedUse).Contains(token);
                if (label || description || observedUse) return review.evidenceKind == "filename" ? 6 : 12;
                if (NormalizeSearch(review.suggestedUse).Contains(token)) return 4;
            }
            switch (token)
            {
                case "آیکن": return item.assetType == GdkAssetType.Sprite ? 4 : 0;
                case "افکت": return item.vfxSystems.Count > 0 || item.domain == "vfx" ? 5 : 0;
                case "صدا": case "صوت": return item.assetType == GdkAssetType.Audio ? 5 : 0;
                case "سکه": token = "coin"; break;
                case "انفجار": token = "explosion"; break;
                case "درخشش": token = "sparkle"; break;
                case "دکمه": token = "button"; break;
            }
            if (NormalizeSearch(item.objectName).Contains(token)) return 8;
            if (NormalizeSearch(item.visualDescription).Contains(token)) return 8;
            if (NormalizeSearch(item.path).Contains(token)) return 5;
            if (NormalizeSearch(item.domain).Contains(token)) return 4;
            if (item.tags.Any(tag => NormalizeSearch(tag).Contains(token))) return 3;
            return item.recommendedUse.Any(use => NormalizeSearch(use).Contains(token)) ? 2 : 0;
        }

        private static AiGatewayResult Result(string tool, string message) { return new AiGatewayResult { tool = tool, message = message }; }
        private static void Write(AiGatewayResult result)
        {
            EnsureFolder(GameKitAssetScanner.Root);
            File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), OutputPath), JsonUtility.ToJson(result, true), Encoding.UTF8);
            AssetDatabase.ImportAsset(OutputPath);
            Debug.Log("[GameKit][AI Gateway] " + result.tool + " -> " + result.status);
        }
        private static void EnsureFolder(string folder) { if (AssetDatabase.IsValidFolder(folder)) return; string parent = Path.GetDirectoryName(folder).Replace("\\", "/"); EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(folder)); }
    }
}
#endif
