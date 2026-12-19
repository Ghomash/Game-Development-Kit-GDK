#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Required output kind of a template role.</summary>
    public enum AssetRoleKind { Sprite, Audio, Effect }

    /// <summary>One asset slot of a real template. Field names match the components used by the templates.</summary>
    [Serializable]
    public sealed class AssetRoleSpec
    {
        public string templateId;
        public string roleId;
        public string displayName;
        public AssetRoleKind kind;
        public string sourceField;
        public string conditionText;
        public bool required = true;
        public string defaultPath;
        public string applyTarget;
        public List<string> keywords = new List<string>();
        public List<string> preferredDomains = new List<string>();
    }

    [Serializable]
    public sealed class AssetRoleTemplate
    {
        public string id;
        public string displayName;
        public string component;
        public string scenePath;
        public List<AssetRoleSpec> roles = new List<AssetRoleSpec>();
        public AssetRoleSpec FindRole(string roleId)
        {
            for (int i = 0; i < roles.Count; i++) if (roles[i].roleId == roleId) return roles[i];
            return null;
        }
    }

    /// <summary>All ranking weights live here. Change one value to retune all role suggestions.</summary>
    public static class GameKitRoleWeights
    {
        public const float TagMatch = 3f;
        public const float NameContains = 2f;
        public const float DescriptionContains = 1.5f;
        public const float PreferredDomain = 1f;
        public const float SmallSprite = 0.5f;
        public const float ShortAudio = 0.5f;
        public const float CleanEffect = 0.5f;
        public const float OwnManualNote = 0.25f;
        public const float InheritedNotePenalty = -0.1f;
        public const int SmallSpriteMaxSide = 256;
        public const float ShortAudioSeconds = 3f;
        public const int CleanEffectMaxSystems = 3;
    }

    [Serializable]
    public sealed class AssetRoleSuggestion
    {
        public string templateId;
        public string roleId;
        public string displayName;
        public string objectKey;
        public string path;
        public string assetName;
        public string assetType;
        public float score;
        public string reason;
        public string reviewStatus;
        public bool hasOwnNote;
        public bool inheritedNote;
    }

    [Serializable]
    public sealed class AssetRoleSuggestionResult
    {
        public string templateId;
        public string roleId;
        public string displayName;
        public string requiredType;
        public string status = "ok";
        public string message;
        public int consideredCount;
        public int compatibleCount;
        public List<AssetRoleSuggestion> suggestions = new List<AssetRoleSuggestion>();
    }

    public static class GameKitAssetRoleRecommender
    {
        private static List<AssetRoleTemplate> templates;

        public static IReadOnlyList<AssetRoleTemplate> Templates
        {
            get
            {
                if (templates == null) templates = BuildTemplates();
                return templates;
            }
        }

        public static AssetRoleTemplate FindTemplate(string templateId)
        {
            IReadOnlyList<AssetRoleTemplate> list = Templates;
            for (int i = 0; i < list.Count; i++) if (list[i].id == templateId) return list[i];
            return null;
        }

        public static AssetRoleSpec FindRole(string templateId, string roleId)
        {
            AssetRoleTemplate template = FindTemplate(templateId);
            return template == null ? null : template.FindRole(roleId);
        }

        private static List<AssetRoleTemplate> BuildTemplates()
        {
            var pickup = new AssetRoleTemplate
            {
                id = "pickup",
                displayName = "Pickup",
                component = "PickupDemo",
                scenePath = GameKitAssetScanner.Root + "/PickupDemo.unity"
            };
            pickup.roles.Add(Role(pickup.id, "pickup.visual", "Pickup visual", AssetRoleKind.Sprite, "PickupDemo.pickup",
                new[] { "coin", "gem", "pickup", "collect", "crystal" }, new[] { "ui", "content" }, true, null,
                "PickupDemo.pickup (or every PickupDemo.crystals item) -> SpriteRenderer.sprite"));
            pickup.roles.Add(Role(pickup.id, "pickup.sound", "Pickup sound", AssetRoleKind.Audio, "PickupDemo.sound",
                new[] { "coin", "collect", "pickup", "pop", "click" }, new[] { "audio" }, true, null,
                "PickupDemo.sound -> FeedbackManager.Play -> AudioManager.PlaySfx"));
            pickup.roles.Add(Role(pickup.id, "pickup.effect", "Pickup effect", AssetRoleKind.Effect, "PickupDemo.effect",
                new[] { "sparkle", "coin", "pickup", "collect", "glow" }, new[] { "vfx" }, true, null,
                "PickupDemo.effect -> FeedbackManager.Play -> effectPrefab instance"));

            var gemRush = new AssetRoleTemplate
            {
                id = "gemrush",
                displayName = "Gem Rush",
                component = "GemRushGame",
                scenePath = "Assets/GameKit/Scenes/GemRush.unity"
            };
            gemRush.roles.Add(Role(gemRush.id, "gemrush.gem", "Gem sprite", AssetRoleKind.Sprite, "GemRushGame.gemSprites",
                new[] { "gem", "crystal", "jewel", "diamond" }, new[] { "ui", "content" }, true, null,
                "GemRushGame.gemSprites[0] (first array member); the other members keep the template default gems"));
            gemRush.roles.Add(Role(gemRush.id, "gemrush.collect_sound", "Collect sound", AssetRoleKind.Audio, "GemRushGame.collectClip",
                new[] { "coin", "gem", "collect", "pop" }, new[] { "audio" }, false,
                "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/Objects/Coins4.wav",
                "GemRushGame.collectClip -> AudioManager.PlaySfx on every collected gem"));

            var shop = new AssetRoleTemplate
            {
                id = "shoptrial",
                displayName = "Shop Trial",
                component = "ShopTrial",
                scenePath = GameKitAssetScanner.Root + "/ShopTemplates/GemShopTrial.unity"
            };
            shop.roles.Add(Role(shop.id, "shoptrial.icon", "Shop icon", AssetRoleKind.Sprite, "ShopTrial.icon",
                new[] { "gem", "shop", "icon" }, new[] { "ui" }, true, null,
                "ShopTrial.icon (both offers) and the 'Gem display' SpriteRenderer.sprite"));
            shop.roles.Add(Role(shop.id, "shoptrial.purchase_sound", "Purchase sound", AssetRoleKind.Audio, "ShopTrial.purchaseSound",
                new[] { "coin", "purchase", "buy", "cash" }, new[] { "audio" }, true, null,
                "ShopTrial.purchaseSound -> FeedbackManager.Play -> AudioManager.PlaySfx on a successful purchase"));
            shop.roles.Add(Role(shop.id, "shoptrial.purchase_effect", "Purchase effect", AssetRoleKind.Effect, "ShopTrial.purchaseEffect",
                new[] { "sparkle", "coin", "purchase", "glow" }, new[] { "vfx" }, true, null,
                "ShopTrial.purchaseEffect -> FeedbackManager.Play -> effectPrefab instance on a successful purchase"));

            return new List<AssetRoleTemplate> { pickup, gemRush, shop };
        }

        private static AssetRoleSpec Role(string templateId, string roleId, string displayName, AssetRoleKind kind, string sourceField, string[] keywords, string[] domains,
            bool required = true, string defaultPath = null, string applyTarget = null)
        {
            return new AssetRoleSpec
            {
                templateId = templateId,
                roleId = roleId,
                displayName = displayName,
                kind = kind,
                sourceField = sourceField,
                conditionText = ConditionText(kind),
                required = required,
                defaultPath = defaultPath,
                applyTarget = applyTarget,
                keywords = new List<string>(keywords),
                preferredDomains = new List<string>(domains)
            };
        }

        /// <summary>Resolves the template default asset for an optional role with the same compatibility rules.</summary>
        public static bool TryResolveDefault(AssetRoleSpec role, out AssetMetadata asset, out string error)
        {
            asset = null;
            error = string.Empty;
            if (role == null) { error = "Unknown template role."; return false; }
            if (string.IsNullOrEmpty(role.defaultPath)) { error = "This role has no template default asset."; return false; }
            AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
            if (catalog == null || catalog.entries == null)
            {
                error = "Asset catalog is missing. Run Rescan in the Asset Library first.";
                return false;
            }
            AssetMetadata item = catalog.entries.FirstOrDefault(entry => entry != null && entry.path == role.defaultPath);
            if (item == null || string.IsNullOrEmpty(item.objectKey))
            {
                error = "Default asset for role '" + role.displayName + "' is not in the current catalog: " + role.defaultPath;
                return false;
            }
            return TryValidateSelection(role.templateId, role.roleId, item.objectKey, out asset, out error);
        }

        public static string ConditionText(AssetRoleKind kind)
        {
            switch (kind)
            {
                case AssetRoleKind.Sprite: return "Sprite (a Texture2D is not accepted)";
                case AssetRoleKind.Audio: return "AudioClip with a length above zero";
                case AssetRoleKind.Effect: return "Prefab with a ParticleSystem component";
                default: return kind.ToString();
            }
        }

        /// <summary>Cheap catalog-only check. No asset is loaded here.</summary>
        public static bool PassesCatalogConditions(AssetMetadata item, AssetRoleSpec role, out string failedCondition)
        {
            failedCondition = string.Empty;
            if (item == null || string.IsNullOrEmpty(item.objectKey)) { failedCondition = "Asset has no object key (GUID:LocalFileID)."; return false; }
            switch (role.kind)
            {
                case AssetRoleKind.Sprite:
                    if (item.assetType != GdkAssetType.Sprite) { failedCondition = "Required Sprite. This asset is " + item.assetType + "."; return false; }
                    return true;
                case AssetRoleKind.Audio:
                    if (item.assetType != GdkAssetType.Audio) { failedCondition = "Required AudioClip. This asset is " + item.assetType + "."; return false; }
                    return true;
                case AssetRoleKind.Effect:
                    if (item.assetType != GdkAssetType.Prefab && item.assetType != GdkAssetType.PrefabVariant)
                    { failedCondition = "Required Prefab with ParticleSystem. This asset is " + item.assetType + "."; return false; }
                    if (item.vfxSystems == null || !item.vfxSystems.Contains("ParticleSystem"))
                    { failedCondition = "Required Prefab with ParticleSystem. This prefab has no catalogued ParticleSystem."; return false; }
                    return true;
                default:
                    failedCondition = "Unknown role kind.";
                    return false;
            }
        }

        /// <summary>Load-dependent check. Run only on candidates that passed the catalog conditions.</summary>
        public static bool PassesLoadCheck(AssetMetadata item, AssetRoleSpec role, out string failedCondition)
        {
            failedCondition = string.Empty;
            if (item == null || item.asset == null) { failedCondition = "The asset reference is missing or deleted."; return false; }
            switch (role.kind)
            {
                case AssetRoleKind.Sprite:
                    if (!(item.asset is Sprite)) { failedCondition = "Loaded asset is not a Sprite."; return false; }
                    return true;
                case AssetRoleKind.Audio:
                    AudioClip clip = item.asset as AudioClip;
                    if (clip == null || clip.length <= 0f) { failedCondition = "Loaded AudioClip is empty."; return false; }
                    return true;
                case AssetRoleKind.Effect:
                    GameObject prefab = item.asset as GameObject;
                    if (prefab == null || prefab.GetComponentInChildren<ParticleSystem>(true) == null)
                    { failedCondition = "Loaded prefab has no ParticleSystem."; return false; }
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Ranks compatible assets from the current catalog. It never scans the project.</summary>
        public static AssetRoleSuggestionResult Suggest(string templateId, string roleId, int limit = 10, string query = null)
        {
            AssetRoleSpec role = FindRole(templateId, roleId);
            var result = new AssetRoleSuggestionResult
            {
                templateId = templateId,
                roleId = roleId,
                displayName = role == null ? roleId : role.displayName,
                requiredType = role == null ? string.Empty : ConditionText(role.kind)
            };
            if (role == null)
            {
                result.status = "no_match";
                result.message = "Unknown template role: " + templateId + "/" + roleId + ".";
                return result;
            }

            AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
            if (catalog == null || catalog.entries == null || catalog.entries.Count == 0)
            {
                result.status = "no_match";
                result.message = "Asset catalog is empty. Run Rescan in the Asset Library first.";
                return result;
            }

            GameKitAssetReviews reviews = GameKitAssetReviews.Load();
            string filter = string.IsNullOrWhiteSpace(query) ? string.Empty : query.Trim().ToLowerInvariant();
            var ranked = new List<AssetRoleSuggestion>();
            int considered = 0;
            for (int i = 0; i < catalog.entries.Count; i++)
            {
                AssetMetadata item = catalog.entries[i];
                if (item == null || item.asset == null) continue;
                if (filter.Length > 0 && !MatchesFilter(item, filter)) continue;
                considered++;
                string failed;
                if (!PassesCatalogConditions(item, role, out failed)) continue;
                if (!PassesLoadCheck(item, role, out failed)) continue;

                AssetMetadata described = reviews.Describe(item);
                AssetRoleSuggestion suggestion = Score(described, role, out string reason);
                suggestion.templateId = templateId;
                suggestion.roleId = roleId;
                suggestion.displayName = role.displayName;
                suggestion.reason = reason;
                ranked.Add(suggestion);
            }

            ranked.Sort(CompareSuggestions);
            result.consideredCount = considered;
            result.compatibleCount = ranked.Count;
            result.suggestions = ranked.Take(Mathf.Max(0, limit)).ToList();
            if (ranked.Count == 0)
            {
                result.status = "no_match";
                result.message = "No compatible asset for role '" + role.displayName + "' (" + role.sourceField + "). Required: "
                    + ConditionText(role.kind) + ". " + considered + " catalog asset(s) were checked"
                    + (filter.Length > 0 ? " with filter '" + query + "'" : string.Empty) + ".";
            }
            else
            {
                result.status = "ok";
                result.message = ranked.Count + " compatible asset(s) for role '" + role.displayName + "'.";
            }
            return result;
        }

        private static int CompareSuggestions(AssetRoleSuggestion left, AssetRoleSuggestion right)
        {
            int byScore = right.score.CompareTo(left.score);
            if (byScore != 0) return byScore;
            int byName = string.CompareOrdinal(left.assetName ?? string.Empty, right.assetName ?? string.Empty);
            if (byName != 0) return byName;
            int byPath = string.CompareOrdinal(left.path ?? string.Empty, right.path ?? string.Empty);
            if (byPath != 0) return byPath;
            return string.CompareOrdinal(left.objectKey ?? string.Empty, right.objectKey ?? string.Empty);
        }

        private static bool MatchesFilter(AssetMetadata item, string filter)
        {
            if (item.Matches(filter)) return true;
            if (item.review != null)
            {
                if (!string.IsNullOrEmpty(item.review.description) && item.review.description.ToLowerInvariant().Contains(filter)) return true;
                if (item.review.labels != null)
                    for (int i = 0; i < item.review.labels.Count; i++)
                        if (!string.IsNullOrEmpty(item.review.labels[i]) && item.review.labels[i].ToLowerInvariant().Contains(filter)) return true;
            }
            return false;
        }

        private static AssetRoleSuggestion Score(AssetMetadata item, AssetRoleSpec role, out string reason)
        {
            float score = 0f;
            var parts = new List<string>();
            parts.Add(role.kind == AssetRoleKind.Sprite ? "Sprite type" : role.kind == AssetRoleKind.Audio ? "AudioClip type" : "Prefab with ParticleSystem");

            bool own = item.reviewStatus == "current" && item.review != null;
            bool inherited = item.reviewStatus == "inherited" && item.review != null;
            if (own) { score += GameKitRoleWeights.OwnManualNote; parts.Add("own manual note"); }
            else if (inherited) { score += GameKitRoleWeights.InheritedNotePenalty; parts.Add("file-level note (inherited)"); }

            var tags = new List<string>();
            if (item.tags != null) tags.AddRange(item.tags);
            if (item.review != null && item.review.labels != null) tags.AddRange(item.review.labels);
            string name = (item.objectName ?? string.Empty).ToLowerInvariant();
            string path = (item.path ?? string.Empty).ToLowerInvariant();
            string description = item.review == null || item.review.description == null ? string.Empty : item.review.description.ToLowerInvariant();

            var matchedTags = new List<string>();
            var matchedNames = new List<string>();
            var matchedDescriptions = new List<string>();
            for (int i = 0; i < role.keywords.Count; i++)
            {
                string keyword = role.keywords[i];
                if (tags.Any(tag => !string.IsNullOrEmpty(tag) && tag.ToLowerInvariant().Contains(keyword)))
                {
                    score += GameKitRoleWeights.TagMatch;
                    matchedTags.Add(keyword);
                    continue;
                }
                if (name.Contains(keyword) || path.Contains(keyword))
                {
                    score += GameKitRoleWeights.NameContains;
                    matchedNames.Add(keyword);
                    continue;
                }
                if (description.Contains(keyword))
                {
                    score += GameKitRoleWeights.DescriptionContains;
                    matchedDescriptions.Add(keyword);
                }
            }
            if (matchedTags.Count > 0) parts.Add("tag '" + string.Join("/", matchedTags.ToArray()) + "'");
            if (matchedNames.Count > 0) parts.Add("name/path contains '" + string.Join("/", matchedNames.ToArray()) + "'");
            if (matchedDescriptions.Count > 0) parts.Add("description mentions '" + string.Join("/", matchedDescriptions.ToArray()) + "'");

            if (!string.IsNullOrEmpty(item.domain) && role.preferredDomains.Contains(item.domain.ToLowerInvariant()))
            {
                score += GameKitRoleWeights.PreferredDomain;
                parts.Add("domain '" + item.domain + "'");
            }

            if (role.kind == AssetRoleKind.Sprite && item.spriteRect.width > 0f && item.spriteRect.height > 0f
                && Mathf.Max(item.spriteRect.width, item.spriteRect.height) <= GameKitRoleWeights.SmallSpriteMaxSide)
            {
                score += GameKitRoleWeights.SmallSprite;
                parts.Add("small sprite " + Mathf.RoundToInt(item.spriteRect.width) + "x" + Mathf.RoundToInt(item.spriteRect.height));
            }
            else if (role.kind == AssetRoleKind.Audio && item.audioSeconds > 0f && item.audioSeconds <= GameKitRoleWeights.ShortAudioSeconds)
            {
                score += GameKitRoleWeights.ShortAudio;
                parts.Add("short clip " + item.audioSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s");
            }
            else if (role.kind == AssetRoleKind.Effect && item.vfxSystems != null && item.vfxSystems.Count > 0
                && item.vfxSystems.Count <= GameKitRoleWeights.CleanEffectMaxSystems)
            {
                score += GameKitRoleWeights.CleanEffect;
                parts.Add(item.vfxSystems.Count + " particle system(s)");
            }

            reason = string.Join("; ", parts.ToArray());
            return new AssetRoleSuggestion
            {
                objectKey = item.objectKey,
                path = item.path,
                assetName = item.objectName,
                assetType = item.assetType.ToString(),
                score = score,
                reviewStatus = item.reviewStatus,
                hasOwnNote = own,
                inheritedNote = inherited
            };
        }

        /// <summary>Manual selection must obey the same technical conditions as suggestions.</summary>
        public static bool TryValidateSelection(string templateId, string roleId, string objectKey, out AssetMetadata asset, out string error)
        {
            asset = null;
            error = string.Empty;
            AssetRoleSpec role = FindRole(templateId, roleId);
            if (role == null) { error = "Unknown template role: " + templateId + "/" + roleId + "."; return false; }
            if (string.IsNullOrEmpty(objectKey)) { error = "No asset key was given."; return false; }
            AssetCatalog catalog = AssetDatabase.LoadAssetAtPath<AssetCatalog>(GameKitAssetScanner.CatalogPath);
            if (catalog == null || catalog.entries == null) { error = "Asset catalog is missing. Run Rescan in the Asset Library first."; return false; }
            AssetMetadata item = catalog.entries.FirstOrDefault(entry => entry != null && entry.objectKey == objectKey);
            if (item == null || item.asset == null)
            {
                error = "Asset key " + objectKey + " is not in the current catalog. It may be deleted. Run Rescan.";
                return false;
            }
            string failed;
            if (!PassesCatalogConditions(item, role, out failed) || !PassesLoadCheck(item, role, out failed))
            {
                error = "Not compatible with role '" + role.displayName + "'. " + failed;
                return false;
            }
            asset = item;
            return true;
        }
    }

    [Serializable]
    public sealed class AssetRoleSelectionRecord
    {
        public string templateId;
        public string roleId;
        public string objectKey;
        public string assetPath;
        public string savedAtUtc;
    }

    [Serializable]
    public sealed class AssetRoleSelectionStore
    {
        public int schemaVersion = 1;
        public List<AssetRoleSelectionRecord> selections = new List<AssetRoleSelectionRecord>();
    }

    /// <summary>Stores the chosen role + exact asset key for the scene builder. It does not touch any scene or prefab.</summary>
    public static class GameKitAssetRoleSelections
    {
        public const string StorePath = GameKitAssetScanner.Root + "/AssetRoleSelections.json";

        public static AssetRoleSelectionStore Load()
        {
            if (!File.Exists(StorePath)) return new AssetRoleSelectionStore();
            try
            {
                AssetRoleSelectionStore store = JsonUtility.FromJson<AssetRoleSelectionStore>(File.ReadAllText(StorePath, Encoding.UTF8));
                if (store != null && store.schemaVersion == 1 && store.selections != null) return store;
            }
            catch (Exception exception) { Debug.LogWarning("[GameKit][RoleSelection] Selection store is unreadable and was ignored: " + exception.Message); }
            return new AssetRoleSelectionStore();
        }

        public static bool Select(string templateId, string roleId, string objectKey, out string error)
        {
            error = string.Empty;
            AssetMetadata asset;
            if (!GameKitAssetRoleRecommender.TryValidateSelection(templateId, roleId, objectKey, out asset, out error)) return false;
            AssetRoleSelectionStore store = Load();
            store.selections.RemoveAll(record => record == null || (record.templateId == templateId && record.roleId == roleId));
            store.selections.Add(new AssetRoleSelectionRecord
            {
                templateId = templateId,
                roleId = roleId,
                objectKey = objectKey,
                assetPath = asset.path,
                savedAtUtc = DateTime.UtcNow.ToString("O")
            });
            store.selections.Sort((left, right) =>
            {
                int byTemplate = string.CompareOrdinal(left.templateId, right.templateId);
                return byTemplate != 0 ? byTemplate : string.CompareOrdinal(left.roleId, right.roleId);
            });
            Save(store);
            return true;
        }

        public static AssetRoleSelectionRecord Get(string templateId, string roleId)
        {
            return Load().selections.FirstOrDefault(record => record != null && record.templateId == templateId && record.roleId == roleId);
        }

        /// <summary>Resolves a stored selection against the current catalog. Deleted assets return null; moved assets use the new path.</summary>
        public static AssetMetadata Resolve(string templateId, string roleId, out string message)
        {
            message = string.Empty;
            AssetRoleSelectionRecord record = Get(templateId, roleId);
            if (record == null) { message = "No asset selected for role '" + roleId + "' yet."; return null; }
            AssetMetadata asset;
            if (!GameKitAssetRoleRecommender.TryValidateSelection(templateId, roleId, record.objectKey, out asset, out message)) return null;
            message = "Role '" + roleId + "' = " + record.objectKey + " at " + asset.path;
            return asset;
        }

        public static void Clear(string templateId, string roleId)
        {
            AssetRoleSelectionStore store = Load();
            int removed = store.selections.RemoveAll(record => record == null || (record.templateId == templateId && record.roleId == roleId));
            if (removed > 0) Save(store);
        }

        private static void Save(AssetRoleSelectionStore store)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StorePath).Replace("\\", "/"));
            string temporary = StorePath + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(store, true), new UTF8Encoding(false));
            if (File.Exists(StorePath)) File.Delete(StorePath);
            File.Move(temporary, StorePath);
            AssetDatabase.ImportAsset(StorePath);
        }
    }
}
#endif
