#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class GameModuleDefinition
    {
        public string id;
        public string displayName;
        public string category;
        public string description;
        public List<string> dependencies = new List<string>();
        public List<string> templates = new List<string>();
        public List<string> serviceTypes = new List<string>();
        public string version = "1.0.0";
    }

    [Serializable]
    public sealed class PlanValidationResult
    {
        public bool valid;
        public List<string> errors = new List<string>();
    }

    /// <summary>Read-only registry of existing GDK systems. It lists systems; it does not install or change them.</summary>
    public static class GameModuleRegistry
    {
        private static List<GameModuleDefinition> modules;

        public static IReadOnlyList<GameModuleDefinition> All
        {
            get
            {
                if (modules == null) modules = Build();
                return modules;
            }
        }

        public static GameModuleDefinition Find(string id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].id == id) return All[i];
            return null;
        }

        private static GameModuleDefinition Module(string id, string name, string category, string description, string[] dependencies, string[] templates, string[] services)
        {
            return new GameModuleDefinition
            {
                id = id,
                displayName = name,
                category = category,
                description = description,
                dependencies = new List<string>(dependencies ?? new string[0]),
                templates = new List<string>(templates ?? new string[0]),
                serviceTypes = new List<string>(services ?? new string[0])
            };
        }

        private static List<GameModuleDefinition> Build()
        {
            var list = new List<GameModuleDefinition>
            {
                Module("core", "Core", "Foundation", "Runtime registry, event bus, save system and service base.",
                    new string[0], new string[0], new[] { "GameKitRuntime", "SaveSystem", "GameKitEventBus" }),
                Module("currency", "Currency", "Economy", "Currency balances and reward grant.",
                    new[] { "core" }, new string[0], new[] { "CurrencySystem", "RewardGrantService" }),
                Module("inventory", "Inventory", "Economy", "Item stacks and item definitions.",
                    new[] { "core" }, new[] { "inventory" }, new[] { "InventorySystem" }),
                Module("shop", "Shop", "Economy", "Offers, purchase flow and failure reasons.",
                    new[] { "core", "currency", "inventory" }, new[] { "shop" }, new[] { "ShopSystem" }),
                Module("progression", "Progression", "Progression", "XP, levels, energy and daily streak.",
                    new[] { "core" }, new string[0], new[] { "XpSystem", "LevelProgressionSystem", "EnergySystem", "DailyStreakSystem" }),
                Module("missions", "Missions", "Progression", "Mission definitions, progress and rewards.",
                    new[] { "progression" }, new string[0], new[] { "MissionSystem" }),
                Module("achievements", "Achievements", "Progression", "Achievements with tiers and rewards.",
                    new[] { "progression" }, new string[0], new[] { "AchievementSystem" }),
                Module("tutorial", "Tutorial & Dialog", "Player Flow", "Onboarding steps and dialog lines.",
                    new[] { "core" }, new[] { "tutorial" }, new[] { "TutorialSystem", "DialogSystem" }),
                Module("localization", "Localization", "Player Flow", "Localization tables and RTL support.",
                    new[] { "core" }, new string[0], new[] { "LocalizationManager" }),
                Module("ui-flow", "UI Flow", "Presentation", "Screens, navigation, game state and scene registry.",
                    new[] { "core" }, new[] { "main-menu", "hud" }, new[] { "UIFlowManager", "GameStateManager", "GameSceneManager" }),
                Module("audio-feedback", "Audio & Feedback", "Presentation", "Audio cues, feedback cues, haptics and pooling.",
                    new[] { "core" }, new string[0], new[] { "AudioManager", "FeedbackManager", "HapticService", "ObjectPoolService" }),
                Module("analytics-liveops", "Analytics & LiveOps", "Services", "Analytics events, remote config, flags and consent.",
                    new[] { "core" }, new string[0], new[] { "AnalyticsService", "RemoteConfigService", "FeatureFlagSystem", "ConsentSystem" }),
                Module("monetization", "Monetization", "Services", "Ads flow, IAP store and rewarded offers.",
                    new[] { "core", "currency" }, new string[0], new[] { "AdsFlowService", "IapStoreService", "MonetizationFlow" })
            };
            return list;
        }

        public static PlanValidationResult Validate()
        {
            var result = new PlanValidationResult();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < All.Count; i++)
            {
                GameModuleDefinition module = All[i];
                if (string.IsNullOrEmpty(module.id)) { result.errors.Add("Module at index " + i + " has no id."); continue; }
                if (!ids.Add(module.id)) result.errors.Add("Duplicate module id: " + module.id);
                if (string.IsNullOrEmpty(module.displayName)) result.errors.Add("Module " + module.id + " has no display name.");
                for (int d = 0; d < module.dependencies.Count; d++)
                    if (Find(module.dependencies[d]) == null) result.errors.Add("Module " + module.id + " depends on unknown module " + module.dependencies[d]);
                for (int s = 0; s < module.serviceTypes.Count; s++)
                    if (!GameKitTypeResolver.Exists(module.serviceTypes[s])) result.errors.Add("Module " + module.id + " references unknown type " + module.serviceTypes[s]);
                for (int t = 0; t < module.templates.Count; t++)
                    if (string.IsNullOrEmpty(module.templates[t])) result.errors.Add("Module " + module.id + " has an empty template id.");
                if (HasDependencyCycle(module.id, new HashSet<string>(StringComparer.Ordinal)))
                    result.errors.Add("Module " + module.id + " is part of a dependency cycle.");
            }
            result.valid = result.errors.Count == 0;
            return result;
        }

        private static bool HasDependencyCycle(string id, HashSet<string> visiting)
        {
            if (!visiting.Add(id)) return true;
            GameModuleDefinition module = Find(id);
            if (module != null)
                for (int i = 0; i < module.dependencies.Count; i++)
                    if (HasDependencyCycle(module.dependencies[i], visiting)) return true;
            visiting.Remove(id);
            return false;
        }

        /// <summary>Returns the module and all modules it depends on, in registry order.</summary>
        public static List<GameModuleDefinition> ResolveWithDependencies(IEnumerable<string> moduleIds)
        {
            var needed = new HashSet<string>(StringComparer.Ordinal);
            if (moduleIds != null)
                foreach (string id in moduleIds) Collect(id, needed);
            return All.Where(m => needed.Contains(m.id)).ToList();
        }

        private static void Collect(string id, HashSet<string> needed)
        {
            if (string.IsNullOrEmpty(id) || !needed.Add(id)) return;
            GameModuleDefinition module = Find(id);
            if (module == null) return;
            for (int i = 0; i < module.dependencies.Count; i++) Collect(module.dependencies[i], needed);
        }
    }

    /// <summary>Resolves GDK runtime type names without a compile-time dependency on each class.</summary>
    public static class GameKitTypeResolver
    {
        public static bool Exists(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return false;
            Type type = typeof(GameKitRuntime).Assembly.GetType("Ghomash.GameKit." + typeName);
            if (type != null) return true;
            Type[] all;
            try { all = typeof(GameKitRuntime).Assembly.GetTypes(); }
            catch (Exception) { return false; }
            for (int i = 0; i < all.Length; i++) if (all[i].Name == typeName) return true;
            return false;
        }
    }

    [Serializable]
    public sealed class GameBuilderPreset
    {
        public string id;
        public string title;
        public string description;
        public string request;
        public List<string> modules = new List<string>();
        public List<string> tags = new List<string>();
    }

    public static class GameBuilderPresets
    {
        private static List<GameBuilderPreset> presets;

        public static IReadOnlyList<GameBuilderPreset> All
        {
            get
            {
                if (presets == null) presets = Build();
                return presets;
            }
        }

        public static GameBuilderPreset Find(string id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].id == id) return All[i];
            return null;
        }

        private static GameBuilderPreset Preset(string id, string title, string description, string request, string[] modules, string[] tags)
        {
            return new GameBuilderPreset
            {
                id = id,
                title = title,
                description = description,
                request = request,
                modules = new List<string>(modules),
                tags = new List<string>(tags ?? new string[0])
            };
        }

        private static List<GameBuilderPreset> Build()
        {
            return new List<GameBuilderPreset>
            {
                Preset("casual_core", "Casual Core", "Save, currency, inventory, progression, UI flow and feedback.",
                    "Make a casual core loop with save, UI flow and feedback",
                    new[] { "currency", "inventory", "progression", "ui-flow", "audio-feedback" },
                    new[] { "core", "casual", "default" }),
                Preset("shop_pack", "Shop Pack", "Shop with currency, inventory, progression, UI flow, feedback and analytics.",
                    "Build a gem shop with offers, purchase feedback and analytics",
                    new[] { "shop", "progression", "ui-flow", "audio-feedback", "analytics-liveops" },
                    new[] { "shop", "store", "economy", "فروشگاه" }),
                Preset("onboarding_pack", "Onboarding Pack", "Tutorial, dialog, localization and UI flow.",
                    "Add tutorial, dialog and localization to the player flow",
                    new[] { "tutorial", "localization", "ui-flow", "audio-feedback" },
                    new[] { "tutorial", "onboarding", "localization", "آموزش" }),
                Preset("monetization_pack", "Monetization Pack", "Ads, IAP, consent, analytics and shop.",
                    "Add rewarded ads, IAP and consent with analytics",
                    new[] { "monetization", "shop", "analytics-liveops" },
                    new[] { "ads", "iap", "monetization", "تبلیغات" }),
                Preset("missions_pack", "Missions & Achievements", "Missions, achievements, progression and UI flow.",
                    "Add daily missions and achievements with rewards",
                    new[] { "missions", "achievements", "progression", "ui-flow" },
                    new[] { "mission", "achievement", "quest", "مأموریت", "دستاورد" })
            };
        }
    }

    /// <summary>Plan provider contract. The implementation must be deterministic and must not need a network or a secret.</summary>
    public interface IAiPlanProvider
    {
        string ProviderId { get; }
        GameFeatureRecipe CreatePlan(string request);
    }

    /// <summary>Local keyword based planner. It only builds a plan from registered modules; it writes nothing.</summary>
    public sealed class OfflineAiPlanProvider : IAiPlanProvider
    {
        public string ProviderId { get { return "offline-keyword-v1"; } }

        public GameFeatureRecipe CreatePlan(string request)
        {
            if (string.IsNullOrWhiteSpace(request)) throw new ArgumentException("Request text is empty.", nameof(request));
            string normalized = request.ToLowerInvariant();
            var selected = new List<string>();
            var matchedKeywords = new List<string>();
            var rules = new[]
            {
                new KeyValuePair<string, string[]>("shop", new[] { "shop", "store", "offer", "فروشگاه", "خرید" }),
                new KeyValuePair<string, string[]>("inventory", new[] { "inventory", "item", "انبار", "موجودی", "آیتم" }),
                new KeyValuePair<string, string[]>("missions", new[] { "mission", "quest", "مأموریت", "ماموریت" }),
                new KeyValuePair<string, string[]>("achievements", new[] { "achievement", "دستاورد" }),
                new KeyValuePair<string, string[]>("tutorial", new[] { "tutorial", "onboarding", "dialog", "آموزش", "دیالوگ" }),
                new KeyValuePair<string, string[]>("localization", new[] { "localization", "localize", "زبان", "ترجمه" }),
                new KeyValuePair<string, string[]>("audio-feedback", new[] { "sound", "audio", "feedback", "vfx", "صدا", "افکت", "بازخورد" }),
                new KeyValuePair<string, string[]>("analytics-liveops", new[] { "analytics", "liveops", "remote", "consent", "آنالیتیکس", "تحلیل" }),
                new KeyValuePair<string, string[]>("monetization", new[] { "ads", "iap", "monetization", "rewarded", "تبلیغات", "درون‌برنامه" }),
                new KeyValuePair<string, string[]>("ui-flow", new[] { "ui", "menu", "screen", "flow", "منو", "رابط" }),
                new KeyValuePair<string, string[]>("progression", new[] { "level", "xp", "progression", "energy", "مرحله", "سطح" }),
                new KeyValuePair<string, string[]>("currency", new[] { "currency", "coin", "gem", "ارز", "سکه", "جواهر" })
            };
            for (int r = 0; r < rules.Length; r++)
            {
                for (int k = 0; k < rules[r].Value.Length; k++)
                {
                    if (!normalized.Contains(rules[r].Value[k])) continue;
                    if (!selected.Contains(rules[r].Key)) selected.Add(rules[r].Key);
                    matchedKeywords.Add(rules[r].Key + ":" + rules[r].Value[k]);
                    break;
                }
            }
            if (selected.Count == 0) selected.AddRange(GameBuilderPresets.Find("casual_core").modules);

            List<GameModuleDefinition> modules = GameModuleRegistry.ResolveWithDependencies(selected);
            var recipe = ScriptableObject.CreateInstance<GameFeatureRecipe>();
            recipe.name = "OfflinePlan";
            recipe.id = "plan.offline";
            recipe.version = "1.0.0";
            recipe.description = "Offline plan for: " + request.Trim();
            recipe.supportsDryRun = true;
            recipe.supportsRollback = true;
            var addedServices = new HashSet<string>(StringComparer.Ordinal);
            var addedTemplates = new HashSet<string>(StringComparer.Ordinal);
            int order = 0;
            for (int m = 0; m < modules.Count; m++)
            {
                GameModuleDefinition module = modules[m];
                for (int s = 0; s < module.serviceTypes.Count; s++)
                {
                    string type = module.serviceTypes[s];
                    if (!addedServices.Add(type)) continue;
                    if (!recipe.requiredServices.Contains(type)) recipe.requiredServices.Add(type);
                    recipe.steps.Add(new GameFeatureStep { id = "step." + (order++).ToString("00") + ".service." + type, type = GameFeatureStepType.EnableService, referenceId = type, configurationJson = "{}" });
                }
                for (int t = 0; t < module.templates.Count; t++)
                {
                    string template = module.templates[t];
                    if (!addedTemplates.Add(template)) continue;
                    recipe.steps.Add(new GameFeatureStep { id = "step." + (order++).ToString("00") + ".template." + template, type = GameFeatureStepType.InstallTemplate, referenceId = template, configurationJson = "{\"module\":\"" + module.id + "\"}" });
                    string output = "Templates/" + template + ".installplan.json";
                    if (!recipe.generatedPaths.Contains(output)) recipe.generatedPaths.Add(output);
                }
            }
            recipe.steps.Add(new GameFeatureStep { id = "step." + (order++).ToString("00") + ".configure", type = GameFeatureStepType.Configure, referenceId = "plan.offline", configurationJson = "{\"modules\":\"" + string.Join(",", modules.Select(x => x.id).ToArray()) + "\"}" });
            recipe.steps.Add(new GameFeatureStep { id = "step." + (order++).ToString("00") + ".validate", type = GameFeatureStepType.Validate, referenceId = "GameKitProjectValidator", configurationJson = "{}" });
            recipe.generatedPaths.Add("plan.md");
            recipe.generatedPaths.Add("recipe.json");
            return recipe;
        }
    }

    public static class GameBuilderPlanValidator
    {
        public static PlanValidationResult Validate(GameFeatureRecipe recipe)
        {
            var result = new PlanValidationResult();
            if (recipe == null) { result.errors.Add("Plan is null."); return result; }
            if (string.IsNullOrWhiteSpace(recipe.id)) result.errors.Add("Plan id is empty.");
            if (recipe.steps == null || recipe.steps.Count == 0) result.errors.Add("Plan has no steps.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; recipe.steps != null && i < recipe.steps.Count; i++)
            {
                GameFeatureStep step = recipe.steps[i];
                if (step == null) { result.errors.Add("Step at index " + i + " is null."); continue; }
                if (string.IsNullOrWhiteSpace(step.id)) result.errors.Add("Step at index " + i + " has no id.");
                else if (!ids.Add(step.id)) result.errors.Add("Duplicate step id: " + step.id);
                if (string.IsNullOrWhiteSpace(step.referenceId)) result.errors.Add("Step " + step.id + " has no reference.");
                if (!Enum.IsDefined(typeof(GameFeatureStepType), step.type)) result.errors.Add("Step " + step.id + " has an unknown type.");
                if (step.type == GameFeatureStepType.EnableService && !GameKitTypeResolver.Exists(step.referenceId))
                    result.errors.Add("Step " + step.id + " names an unknown service type: " + step.referenceId);
                if (!string.IsNullOrEmpty(step.referenceId) && (step.referenceId.Contains("..") || step.referenceId.Contains("/") || step.referenceId.Contains("\\")))
                    result.errors.Add("Step " + step.id + " has an unsafe reference: " + step.referenceId);
            }
            if (recipe.supportsRollback == false) result.errors.Add("Plan must support rollback.");
            result.valid = result.errors.Count == 0;
            return result;
        }
    }
}
#endif
