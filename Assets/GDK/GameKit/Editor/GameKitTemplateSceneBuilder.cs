#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class TemplateSceneSettings
    {
        public int pickupCount = GameKitPickupTemplateBuilder.DefaultPickupCount;
        public float roundSeconds = GameKitGemRushBuilder.DefaultRoundSeconds;
        public float gemLifetime = GameKitGemRushBuilder.DefaultGemLifetime;
        public float spawnInterval = GameKitGemRushBuilder.DefaultSpawnInterval;
        public int maxLives = GameKitGemRushBuilder.DefaultMaxLives;

        public TemplateSceneSettings Clone()
        {
            return new TemplateSceneSettings
            {
                pickupCount = pickupCount,
                roundSeconds = roundSeconds,
                gemLifetime = gemLifetime,
                spawnInterval = spawnInterval,
                maxLives = maxLives
            };
        }

        public void Validate(string templateId, List<string> errors)
        {
            if (templateId == "pickup" && pickupCount != 1 && pickupCount != 3)
                errors.Add("Pickup count must be 1 or 3.");
            if (templateId != "gemrush") return;
            if (float.IsNaN(roundSeconds) || float.IsInfinity(roundSeconds) || roundSeconds <= 0f || roundSeconds > 3600f)
                errors.Add("Round seconds must be above 0 and at most 3600.");
            if (float.IsNaN(gemLifetime) || float.IsInfinity(gemLifetime) || gemLifetime < 0.3f || gemLifetime > 60f)
                errors.Add("Gem lifetime must be between 0.3 and 60 seconds.");
            if (float.IsNaN(spawnInterval) || float.IsInfinity(spawnInterval) || spawnInterval < 0.2f || spawnInterval > 60f)
                errors.Add("Spawn interval must be between 0.2 and 60 seconds.");
            if (maxLives < 1 || maxLives > 99)
                errors.Add("Max lives must be between 1 and 99.");
        }
    }

    public sealed class TemplateSceneSpec
    {
        public string templateId;
        public string displayName;
        public string component;
        public string description;
        public string baseReference;
        public string baseScenePath;
        public string defaultOutputPath;
    }

    public sealed class TemplateRolePlan
    {
        public AssetRoleSpec role;
        public bool required;
        public string status;
        public AssetMetadata asset;
        public string objectKey;
        public string assetPath;
        public string assetName;
        public string storedKey;
        public bool hasStoredSelection;
        public bool usedDefault;
        public string message;
    }

    public sealed class TemplateScenePlan
    {
        public string templateId;
        public string displayName;
        public string outputPath;
        public string suggestedPath;
        public List<TemplateRolePlan> roles = new List<TemplateRolePlan>();
        public List<string> errors = new List<string>();
        public List<string> warnings = new List<string>();
        public bool IsValid { get { return errors.Count == 0; } }
    }

    public sealed class TemplateRoleApplication
    {
        public string roleId;
        public string displayName;
        public string sourceField;
        public string objectKey;
        public string assetPath;
        public bool usedDefault;
    }

    public sealed class TemplateSceneBuildResult
    {
        public bool success;
        public string templateId;
        public string outputPath;
        public string message;
        public string suggestedPath;
        public List<string> errors = new List<string>();
        public List<string> warnings = new List<string>();
        public List<TemplateRoleApplication> applied = new List<TemplateRoleApplication>();
        public List<string> removedOutputs = new List<string>();
    }

    /// <summary>
    /// Shared scene builder for the three playable templates. It reads role selections from
    /// GameKitAssetRoleSelections, validates with GameKitAssetRoleRecommender rules, and writes
    /// only the new scene. Base scenes and prefabs are never modified.
    /// </summary>
    public static class GameKitTemplateSceneBuilder
    {
        public const string PickupOutputPath = "Assets/GameKit/Templates/Pickup.unity";
        public const string GemRushOutputPath = "Assets/GameKit/Templates/GemRush.unity";
        public const string ShopTrialOutputPath = "Assets/GameKit/Templates/ShopTrial.unity";

        private static List<TemplateSceneSpec> specs;

        /// <summary>Test hook. Runs after the new scene file is saved and before success is reported.</summary>
        internal static Action<string> TestFailureAfterSave;

        public static IReadOnlyList<TemplateSceneSpec> Specs
        {
            get
            {
                if (specs == null) specs = BuildSpecs();
                return specs;
            }
        }

        private static List<TemplateSceneSpec> BuildSpecs()
        {
            return new List<TemplateSceneSpec>
            {
                new TemplateSceneSpec
                {
                    templateId = "pickup",
                    displayName = "Pickup",
                    component = "PickupDemo",
                    description = "Collect a pickup (or three crystals). The counter changes, the pickup hides and the selected sound and effect play.",
                    baseReference = "GameKitAiGateway.BuildPickupVariant / GameKitPickupTemplateBuilder",
                    baseScenePath = GameKitAssetScanner.Root + "/PickupDemo.unity",
                    defaultOutputPath = PickupOutputPath
                },
                new TemplateSceneSpec
                {
                    templateId = "gemrush",
                    displayName = "Gem Rush",
                    component = "GemRushGame",
                    description = "Tap gems before they fade. Three misses or the round timer end the round; Play again starts a new round.",
                    baseReference = "GameKitGemRushBuilder",
                    baseScenePath = GameKitGemRushBuilder.ScenePath,
                    defaultOutputPath = GemRushOutputPath
                },
                new TemplateSceneSpec
                {
                    templateId = "shoptrial",
                    displayName = "Shop Trial",
                    component = "ShopTrial",
                    description = "Buy the starter gem, see coins and inventory change, and hear and see the selected purchase feedback.",
                    baseReference = "GameKitShopTrialBuilder",
                    baseScenePath = GameKitShopTrialBuilder.ScenePath,
                    defaultOutputPath = ShopTrialOutputPath
                }
            };
        }

        public static TemplateSceneSpec FindSpec(string templateId)
        {
            IReadOnlyList<TemplateSceneSpec> list = Specs;
            for (int i = 0; i < list.Count; i++) if (list[i].templateId == templateId) return list[i];
            return null;
        }

        /// <summary>New settings with the template defaults.</summary>
        public static TemplateSceneSettings DefaultSettings()
        {
            return new TemplateSceneSettings();
        }

        /// <summary>Resolves a role from the stored selection, or from the template default for an optional role.</summary>
        public static AssetMetadata ResolveRoleAsset(string templateId, string roleId, out bool usedDefault, out string message)
        {
            usedDefault = false;
            message = string.Empty;
            AssetRoleSpec role = GameKitAssetRoleRecommender.FindRole(templateId, roleId);
            if (role == null) { message = "Unknown template role: " + templateId + "/" + roleId + "."; return null; }
            AssetRoleSelectionRecord record = GameKitAssetRoleSelections.Get(templateId, roleId);
            if (record != null)
            {
                AssetMetadata asset;
                string error;
                if (GameKitAssetRoleRecommender.TryValidateSelection(templateId, roleId, record.objectKey, out asset, out error)) return asset;
                message = error;
                return null;
            }
            if (!role.required)
            {
                if (string.IsNullOrEmpty(role.defaultPath)) { message = "Optional role has no selection and no template default."; return null; }
                AssetMetadata fallback;
                string defaultError;
                if (GameKitAssetRoleRecommender.TryResolveDefault(role, out fallback, out defaultError))
                {
                    usedDefault = true;
                    return fallback;
                }
                message = defaultError;
                return null;
            }
            message = "No asset is selected for this required role.";
            return null;
        }

        public static TemplateScenePlan Validate(string templateId, string outputPath, TemplateSceneSettings settings)
        {
            var plan = new TemplateScenePlan { templateId = templateId, outputPath = outputPath };
            TemplateSceneSpec spec = FindSpec(templateId);
            if (spec == null)
            {
                plan.errors.Add("Unknown template: " + templateId);
                return plan;
            }
            plan.displayName = spec.displayName;
            AssetRoleTemplate definition = GameKitAssetRoleRecommender.FindTemplate(templateId);
            if (definition == null || definition.roles.Count == 0)
                plan.errors.Add("No asset roles are defined for " + spec.displayName + ".");
            else
            {
                for (int i = 0; i < definition.roles.Count; i++)
                {
                    AssetRoleSpec role = definition.roles[i];
                    var rolePlan = new TemplateRolePlan { role = role, required = role.required };
                    AssetRoleSelectionRecord record = GameKitAssetRoleSelections.Get(templateId, role.roleId);
                    rolePlan.hasStoredSelection = record != null;
                    rolePlan.storedKey = record == null ? string.Empty : record.objectKey;
                    if (record != null)
                    {
                        AssetMetadata asset;
                        string error;
                        if (GameKitAssetRoleRecommender.TryValidateSelection(templateId, role.roleId, record.objectKey, out asset, out error))
                        {
                            rolePlan.status = "selected";
                            SetAsset(rolePlan, asset);
                            rolePlan.message = "Selected asset is valid.";
                        }
                        else
                        {
                            rolePlan.status = "invalid";
                            rolePlan.message = error;
                            plan.errors.Add(role.displayName + " (" + role.sourceField + "): " + error);
                        }
                    }
                    else if (!role.required)
                    {
                        if (!string.IsNullOrEmpty(role.defaultPath))
                        {
                            AssetMetadata asset;
                            string error;
                            if (GameKitAssetRoleRecommender.TryResolveDefault(role, out asset, out error))
                            {
                                rolePlan.status = "default";
                                rolePlan.usedDefault = true;
                                SetAsset(rolePlan, asset);
                                rolePlan.message = "Using template default: " + asset.objectName;
                            }
                            else
                            {
                                rolePlan.status = "optional_missing";
                                rolePlan.message = error;
                                plan.warnings.Add(role.displayName + " is optional and has no selection. " + error);
                            }
                        }
                        else
                        {
                            rolePlan.status = "optional_missing";
                            rolePlan.message = "Optional role has no selection and no template default. It stays empty.";
                        }
                    }
                    else
                    {
                        rolePlan.status = "missing";
                        rolePlan.message = "No asset is selected for this required role.";
                        plan.errors.Add(role.displayName + " (" + role.sourceField + ") is required: " + rolePlan.message);
                    }
                    plan.roles.Add(rolePlan);
                }
            }

            if (settings == null) settings = new TemplateSceneSettings();
            settings.Validate(templateId, plan.errors);
            ValidateOutputPath(outputPath, plan);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                plan.errors.Add("Build template scenes in Edit Mode.");
            return plan;
        }

        public static string SuggestAlternativePath(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) return string.Empty;
            string stem = path.Substring(0, path.Length - ".unity".Length);
            for (int index = 2; index < 1000; index++)
            {
                string candidate = stem + "_" + index + ".unity";
                if (!File.Exists(ToAbsolute(candidate)) && AssetDatabase.LoadAssetAtPath<SceneAsset>(candidate) == null)
                    return candidate;
            }
            return string.Empty;
        }

        public static TemplateSceneBuildResult Build(string templateId, string outputPath, TemplateSceneSettings settings)
        {
            if (settings == null) settings = new TemplateSceneSettings();
            var result = new TemplateSceneBuildResult { templateId = templateId, outputPath = outputPath };
            TemplateScenePlan plan = Validate(templateId, outputPath, settings);
            result.warnings.AddRange(plan.warnings);
            result.suggestedPath = plan.suggestedPath;
            if (!plan.IsValid)
            {
                result.errors.AddRange(plan.errors);
                result.message = "Build blocked: " + string.Join(" ", plan.errors.ToArray());
                return result;
            }

            string path = outputPath.Trim();
            string directory = Path.GetDirectoryName(path)?.Replace('\\', '/');
            var createdFolders = new List<string>();
            bool existedBefore = File.Exists(ToAbsolute(path)) || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
            Scene previous = SceneManager.GetActiveScene();
            Scene created = default;
            string failure = null;
            try
            {
                EnsureFolderTracked(directory, createdFolders);
                created = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(created);
                BuildSceneContent(templateId, plan, settings);
                if (!EditorSceneManager.SaveScene(created, path))
                    throw new InvalidOperationException("Unity could not save the scene at " + path + ".");
                if (TestFailureAfterSave != null) TestFailureAfterSave(path);
            }
            catch (Exception exception)
            {
                failure = exception.Message;
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                if (created.IsValid() && created.isLoaded) EditorSceneManager.CloseScene(created, true);
            }

            if (!string.IsNullOrEmpty(failure))
            {
                // Clean up only outputs created by this failed run.
                if (!existedBefore)
                {
                    if (File.Exists(ToAbsolute(path)) || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                    {
                        AssetDatabase.DeleteAsset(path);
                        result.removedOutputs.Add(path);
                    }
                }
                AssetDatabase.Refresh();
                for (int i = createdFolders.Count - 1; i >= 0; i--)
                {
                    string folder = createdFolders[i];
                    string absolute = ToAbsolute(folder);
                    if (Directory.Exists(absolute) && Directory.GetFileSystemEntries(absolute).Length == 0)
                    {
                        AssetDatabase.DeleteAsset(folder);
                        result.removedOutputs.Add(folder);
                    }
                }
                result.success = false;
                result.errors.Add(failure);
                result.message = "Build failed: " + failure
                    + (result.removedOutputs.Count > 0
                        ? " Removed outputs created by this run: " + string.Join(", ", result.removedOutputs.ToArray()) + "."
                        : " No output was created.");
                return result;
            }

            AssetDatabase.SaveAssets();
            result.success = true;
            result.outputPath = path;
            int appliedCount = 0;
            for (int i = 0; i < plan.roles.Count; i++)
            {
                TemplateRolePlan rolePlan = plan.roles[i];
                if (rolePlan.asset == null || string.IsNullOrEmpty(rolePlan.objectKey)) continue;
                result.applied.Add(new TemplateRoleApplication
                {
                    roleId = rolePlan.role.roleId,
                    displayName = rolePlan.role.displayName,
                    sourceField = rolePlan.role.sourceField,
                    objectKey = rolePlan.objectKey,
                    assetPath = rolePlan.assetPath,
                    usedDefault = rolePlan.usedDefault
                });
                appliedCount++;
            }
            result.message = "Created " + plan.displayName + " scene at " + path + " with " + appliedCount + " asset role(s).";
            return result;
        }

        private static void SetAsset(TemplateRolePlan rolePlan, AssetMetadata asset)
        {
            rolePlan.asset = asset;
            rolePlan.objectKey = asset.objectKey;
            rolePlan.assetPath = asset.path;
            rolePlan.assetName = asset.objectName;
        }

        private static void ValidateOutputPath(string outputPath, TemplateScenePlan plan)
        {
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                plan.errors.Add("Output scene path is empty.");
                return;
            }
            string path = outputPath.Trim();
            if (path.IndexOf('\\') >= 0 || path.IndexOf(':') >= 0)
            {
                plan.errors.Add("Output path must use forward slashes and stay inside Assets/: " + path);
                return;
            }
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)
                || path.Contains("..") || path.Contains("//") || path.Length <= "Assets/.unity".Length)
            {
                plan.errors.Add("Output path must be a .unity file inside Assets/: " + path);
                return;
            }
            string directory = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(directory))
            {
                plan.errors.Add("Output path needs a folder inside Assets/.");
                return;
            }
            if (File.Exists(ToAbsolute(path)) || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
            {
                plan.suggestedPath = SuggestAlternativePath(path);
                plan.errors.Add("Output path already exists: " + path + ". Use another path: " + plan.suggestedPath + ".");
            }
        }

        private static void BuildSceneContent(string templateId, TemplateScenePlan plan, TemplateSceneSettings settings)
        {
            switch (templateId)
            {
                case "pickup":
                {
                    Sprite visual = RequireAsset<Sprite>(plan, "pickup.visual");
                    AudioClip sound = RequireAsset<AudioClip>(plan, "pickup.sound");
                    GameObject effect = RequireAsset<GameObject>(plan, "pickup.effect");
                    GameKitPickupTemplateBuilder.BuildContent(visual, sound, effect, settings.pickupCount);
                    break;
                }
                case "gemrush":
                {
                    Sprite gem = RequireAsset<Sprite>(plan, "gemrush.gem");
                    Sprite[] defaults = GameKitGemRushBuilder.LoadDefaultGemSprites();
                    var sprites = new List<Sprite> { gem };
                    int targetCount = Mathf.Max(1, defaults.Length);
                    for (int i = 0; i < defaults.Length && sprites.Count < targetCount; i++)
                    {
                        if (defaults[i] == null) continue;
                        bool duplicate = false;
                        for (int j = 0; j < sprites.Count; j++)
                            if (sprites[j] == defaults[i]) { duplicate = true; break; }
                        if (!duplicate) sprites.Add(defaults[i]);
                    }
                    AudioClip clip = null;
                    TemplateRolePlan soundRole = plan.roles.Find(item => item.role.roleId == "gemrush.collect_sound");
                    if (soundRole != null && soundRole.asset != null) clip = soundRole.asset.asset as AudioClip;
                    GameKitGemRushBuilder.BuildContent(sprites.ToArray(), clip, settings.roundSeconds, settings.gemLifetime,
                        settings.spawnInterval, settings.maxLives);
                    break;
                }
                case "shoptrial":
                {
                    Sprite icon = RequireAsset<Sprite>(plan, "shoptrial.icon");
                    AudioClip sound = RequireAsset<AudioClip>(plan, "shoptrial.purchase_sound");
                    GameObject effect = RequireAsset<GameObject>(plan, "shoptrial.purchase_effect");
                    GameKitShopTrialBuilder.BuildContent(icon, sound, effect);
                    break;
                }
                default:
                    throw new InvalidOperationException("Unknown template: " + templateId);
            }
        }

        private static T RequireAsset<T>(TemplateScenePlan plan, string roleId) where T : UnityEngine.Object
        {
            TemplateRolePlan rolePlan = plan.roles.Find(item => item.role.roleId == roleId);
            T asset = rolePlan == null || rolePlan.asset == null ? null : rolePlan.asset.asset as T;
            if (asset == null) throw new InvalidOperationException("Role " + roleId + " has no valid " + typeof(T).Name + " asset.");
            return asset;
        }

        private static void EnsureFolderTracked(string folder, List<string> created)
        {
            if (string.IsNullOrEmpty(folder) || folder == "Assets" || AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolderTracked(parent, created);
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
                created.Add(folder);
            }
        }

        internal static string ToAbsolute(string assetPath)
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            return Path.Combine(root ?? string.Empty, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        internal static string KeyOf(UnityEngine.Object asset)
        {
            return GameKitAssetScanner.ObjectKeyOf(asset);
        }
    }
}
#endif
