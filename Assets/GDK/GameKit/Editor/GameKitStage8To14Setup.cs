#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Ghomash.GameKit;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Creates/repairs Stage 8-14 authored assets and keeps GameProject references valid.</summary>
    public static class GameKitStage8To14Setup
    {
        private const string Data = "Assets/GameKit/Project/Data";
        private const string StageData = "Assets/GameKit/Project/Data/Stages8_14";

        [MenuItem("Ghomash/GDK/Gameplay Systems/Setup Core System Assets")]
        public static void Setup()
        {
            EnsureFolders();
            ProgressionConfig progression = CreateOrLoad<ProgressionConfig>(Data + "/ProgressionConfig.asset");
            ConfigureProgression(progression);
            LocalizationTable localization = CreateOrReplace<LocalizationTable>(Data + "/LocalizationTable.asset");
            ConfigureLocalization(localization);
            TutorialDefinition tutorial = CreateOrReplace<TutorialDefinition>(Data + "/Tutorial.asset");
            ConfigureTutorial(tutorial);
            FeatureFlagSet flags = CreateOrReplace<FeatureFlagSet>(Data + "/FeatureFlags.asset");
            ConfigureFlags(flags);
            MissionCatalog catalog = CreateOrLoad<MissionCatalog>(StageData + "/MissionCatalog.asset");
            ConfigureMissionCatalog(catalog);
            DialogDefinition dialog = CreateOrLoad<DialogDefinition>(StageData + "/DemoDialog.asset");
            ConfigureDialog(dialog);
            RemoteConfigSchema remote = CreateOrLoad<RemoteConfigSchema>(StageData + "/RemoteConfig.asset");
            ConfigureRemoteConfig(remote);
            LiveOpsScheduleDefinition liveOps = CreateOrLoad<LiveOpsScheduleDefinition>(StageData + "/LiveOps.asset");
            ConfigureLiveOps(liveOps);
            UIScreenRegistry uiRegistry = CreateOrLoad<UIScreenRegistry>(StageData + "/UIScreenRegistry.asset");
            ConfigureUIScreens(uiRegistry);
            SceneRegistry sceneRegistry = CreateOrLoad<SceneRegistry>(StageData + "/SceneRegistry.asset");
            ConfigureSceneRegistry(sceneRegistry);
            AdProviderConfig adTest = CreateOrLoad<AdProviderConfig>(StageData + "/AdConfig_Test.asset");
            ConfigureAdConfig(adTest, AdProviderKind.Mock, AdEnvironment.Test, "test");
            AdProviderConfig adProd = CreateOrLoad<AdProviderConfig>(StageData + "/AdConfig_Production.asset");
            ConfigureAdConfig(adProd, AdProviderKind.Adivery, AdEnvironment.Production, string.Empty);
            ConfigureAudioFeedback();

            GameKitProjectDefinition project = AssetDatabase.LoadAssetAtPath<GameKitProjectDefinition>(Data + "/GameProject.asset");
            if (project != null)
            {
                SerializedObject so = new SerializedObject(project);
                SetRef(so, "progressionConfig", progression);
                SetRef(so, "localization", localization);
                SetRef(so, "tutorial", tutorial);
                SetRef(so, "featureFlags", flags);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(project);
            }
            UpdateRuntimePrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GameKit] Stage 8-14 assets are ready.");
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/GameKit/Project/Data/Stages8_14"))
                AssetDatabase.CreateFolder("Assets/GameKit/Project/Data", "Stages8_14");
            if (!AssetDatabase.IsValidFolder("Assets/GameKit/Prefabs/UI"))
                AssetDatabase.CreateFolder("Assets/GameKit/Prefabs", "UI");
        }

        private static T CreateOrLoad<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static T CreateOrReplace<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static void SetRef(SerializedObject so, string property, Object value)
        {
            SerializedProperty p = so.FindProperty(property);
            if (p != null) p.objectReferenceValue = value;
        }

        private static void ConfigureProgression(ProgressionConfig config)
        {
            config.levels = new List<ProgressionLevelDefinition>
            {
                new ProgressionLevelDefinition { level = 1, totalXpRequired = 0 },
                new ProgressionLevelDefinition { level = 2, totalXpRequired = 100 },
                new ProgressionLevelDefinition { level = 3, totalXpRequired = 250 },
                new ProgressionLevelDefinition { level = 4, totalXpRequired = 450 },
                new ProgressionLevelDefinition { level = 5, totalXpRequired = 700 },
                new ProgressionLevelDefinition { level = 6, totalXpRequired = 1000 },
                new ProgressionLevelDefinition { level = 7, totalXpRequired = 1400 },
                new ProgressionLevelDefinition { level = 8, totalXpRequired = 1900 },
                new ProgressionLevelDefinition { level = 9, totalXpRequired = 2500 },
                new ProgressionLevelDefinition { level = 10, totalXpRequired = 3200 }
            };
            config.starCompletionXp = new List<long> { 0, 25, 50, 100 };
            config.unlocks = new List<UnlockDefinition>
            {
                new UnlockDefinition { id = "stage8.level2_bonus", type = UnlockType.Level, displayNameKey = "unlock.level2", requiredLevel = 2, reward = new Reward { type = RewardType.Currency, id = "coin", amount = 25 } },
                new UnlockDefinition { id = "stage8.mission_demo", type = UnlockType.Mission, displayNameKey = "unlock.mission_demo", missionId = "stage9.daily_match", prerequisites = new List<string> { "stage8.level2_bonus" }, reward = null },
                new UnlockDefinition { id = "stage8.condition_demo", type = UnlockType.Condition, displayNameKey = "unlock.condition_demo", requiredLevel = 3, requiredTotalXp = 250, requiredStars = 1, reward = null }
            };
            EditorUtility.SetDirty(config);
        }

        private static void ConfigureLocalization(LocalizationTable table)
        {
            table.defaultLanguage = "fa";
            table.entries = new List<LocalizationEntry>();
            Add(table, "demo_item", "آیتم نمونه", "Demo item");
            Add(table, "demo_item_description", "توضیح آیتم نمونه", "Demo item description");
            Add(table, "demo_offer", "پیشنهاد نمونه", "Demo offer");
            Add(table, "ui_click", "کلیک", "Click");
            Add(table, "ui_error", "خطا", "Error");
            Add(table, "success", "موفق", "Success");
            Add(table, "unlock.level2", "جایزه سطح ۲", "Level 2 reward");
            Add(table, "unlock.mission_demo", "مأموریت آزمایشی", "Demo mission");
            Add(table, "unlock.condition_demo", "قابلیت آزمایشی", "Demo feature");
            Add(table, "tutorial.welcome.title", "خوش آمدید", "Welcome");
            Add(table, "tutorial.welcome.body", "برای شروع بازی آماده شوید.", "Get ready to start the game.");
            Add(table, "tutorial.highlight.title", "دکمه بازی", "Play button");
            Add(table, "tutorial.highlight.body", "روی دکمه بازی بزنید.", "Tap the play button.");
            Add(table, "dialog.intro.line1", "سلام! آماده‌ای؟", "Hello! Ready?");
            Add(table, "dialog.intro.choice_yes", "بله", "Yes");
            Add(table, "dialog.intro.choice_no", "نه", "No");
            Add(table, "dialog.intro.yes", "عالی! شروع کنیم.", "Great! Let's start.");
            Add(table, "dialog.intro.no", "باشه، بعداً.", "Okay, later.");
            table.entries.Add(new LocalizationEntry { key = "stage10.coins.zero", language = "fa", value = "هیچ سکه‌ای" });
            table.entries.Add(new LocalizationEntry { key = "stage10.coins.one", language = "fa", value = "۱ سکه" });
            table.entries.Add(new LocalizationEntry { key = "stage10.coins.two", language = "fa", value = "۲ سکه" });
            table.entries.Add(new LocalizationEntry { key = "stage10.coins.other", language = "fa", value = "{0} سکه" });
            table.entries.Add(new LocalizationEntry { key = "stage10.coins.zero", language = "en", value = "No coins" });
            table.entries.Add(new LocalizationEntry { key = "stage10.coins.one", language = "en", value = "1 coin" });
            table.entries.Add(new LocalizationEntry { key = "stage10.coins.two", language = "en", value = "2 coins" });
            table.entries.Add(new LocalizationEntry { key = "stage10.coins.other", language = "en", value = "{0} coins" });
            EditorUtility.SetDirty(table);
        }

        private static void Add(LocalizationTable table, string key, string fa, string en)
        {
            table.entries.Add(new LocalizationEntry { key = key, language = "fa", value = fa });
            table.entries.Add(new LocalizationEntry { key = key, language = "en", value = en });
        }

        private static void ConfigureTutorial(TutorialDefinition tutorial)
        {
            tutorial.id = "main_tutorial";
            tutorial.startStepId = "welcome";
            tutorial.allowSkip = true;
            tutorial.showOnce = true;
            tutorial.version = 1;
            tutorial.steps = new List<TutorialStep>
            {
                new TutorialStep { id = "welcome", titleKey = "tutorial.welcome.title", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Message, skippable = true, nextStepId = "highlight" },
                new TutorialStep { id = "highlight", titleKey = "tutorial.highlight.title", bodyKey = "tutorial.highlight.body", targetId = "play_button", stepType = TutorialStepType.Highlight, skippable = true, nextStepId = "done" },
                new TutorialStep { id = "done", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Complete, skippable = true }
            };
            EditorUtility.SetDirty(tutorial);
        }

        private static void ConfigureFlags(FeatureFlagSet flags)
        {
            flags.flags = new List<FeatureFlag>
            {
                new FeatureFlag { id = "new_shop", enabled = true, rolloutPercent = 100 },
                new FeatureFlag { id = "beta_mode", enabled = true, rolloutPercent = 50 }
            };
            EditorUtility.SetDirty(flags);
        }

        private static void ConfigureMissionCatalog(MissionCatalog catalog)
        {
            MissionDefinition daily = CreateOrLoad<MissionDefinition>(StageData + "/Mission_DailyMatch.asset");
            daily.id = "stage9.daily_match";
            daily.titleKey = "mission.daily.title";
            daily.missionType = MissionType.Daily;
            daily.target = 3f;
            daily.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "pairs", type = ObjectiveType.Event, eventId = "match.pair", target = 3, aggregation = ObjectiveAggregation.Sum } };
            daily.reward = new Reward { type = RewardType.Currency, id = "coin", amount = 50 };
            EditorUtility.SetDirty(daily);

            MissionDefinition chain = CreateOrLoad<MissionDefinition>(StageData + "/Mission_ChainLevel.asset");
            chain.id = "stage9.chain_level";
            chain.titleKey = "mission.chain.title";
            chain.missionType = MissionType.Permanent;
            chain.target = 2f;
            chain.prerequisites = new List<string> { "stage9.daily_match" };
            chain.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "level2", type = ObjectiveType.ReachLevel, requiredLevel = 2, target = 2 } };
            chain.reward = new Reward { type = RewardType.Xp, amount = 20 };
            EditorUtility.SetDirty(chain);

            MissionDefinition limited = CreateOrLoad<MissionDefinition>(StageData + "/Mission_Limited.asset");
            limited.id = "stage9.limited_event";
            limited.titleKey = "mission.limited.title";
            limited.missionType = MissionType.LimitedTime;
            limited.startUtc = "2026-01-01T00:00:00Z";
            limited.endUtc = "2027-01-01T00:00:00Z";
            limited.target = 1f;
            limited.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "boss", type = ObjectiveType.Event, eventId = "boss.kill", target = 1 } };
            limited.reward = new Reward { type = RewardType.Currency, id = "coin", amount = 100 };
            EditorUtility.SetDirty(limited);

            AchievementDefinition achievement = CreateOrLoad<AchievementDefinition>(StageData + "/Achievement_FirstSteps.asset");
            achievement.id = "stage9.first_steps";
            achievement.titleKey = "achievement.first.title";
            achievement.hasLegacyUnlock = false;
            achievement.grantRewardOnUnlock = false;
            achievement.objectives = new List<ObjectiveDefinition> { new ObjectiveDefinition { id = "pairs", type = ObjectiveType.Event, eventId = "match.pair", target = 5, aggregation = ObjectiveAggregation.Sum } };
            achievement.reward = new Reward { type = RewardType.Currency, id = "coin", amount = 30 };
            achievement.tiers = new List<AchievementTier>
            {
                new AchievementTier { threshold = 2, reward = new Reward { type = RewardType.Currency, id = "coin", amount = 10 } },
                new AchievementTier { threshold = 5, reward = new Reward { type = RewardType.Currency, id = "coin", amount = 25 } }
            };
            EditorUtility.SetDirty(achievement);

            catalog.missions = new List<MissionDefinition> { daily, chain, limited };
            catalog.achievements = new List<AchievementDefinition> { achievement };
            EditorUtility.SetDirty(catalog);
        }

        private static void ConfigureDialog(DialogDefinition dialog)
        {
            dialog.id = "stage10.intro";
            dialog.startNodeId = "start";
            dialog.lines = new List<DialogLine>();
            dialog.nodes = new List<DialogNode>
            {
                new DialogNode
                {
                    id = "start",
                    speakerKey = "guide",
                    textKey = "dialog.intro.line1",
                    choices = new List<DialogChoice>
                    {
                        new DialogChoice { id = "yes", textKey = "dialog.intro.choice_yes", nextId = "yes", commandId = "dialog.yes" },
                        new DialogChoice { id = "no", textKey = "dialog.intro.choice_no", nextId = "end" }
                    }
                },
                new DialogNode { id = "yes", textKey = "dialog.intro.yes", nextId = "end" },
                new DialogNode { id = "end", textKey = "dialog.intro.no" }
            };
            EditorUtility.SetDirty(dialog);
        }

        private static void ConfigureRemoteConfig(RemoteConfigSchema schema)
        {
            schema.schemaVersion = 1;
            schema.entries = new List<RemoteConfigEntry>
            {
                new RemoteConfigEntry { key = "shop_enabled", type = RemoteConfigValueType.Bool, defaultValue = "true", activation = RemoteConfigActivation.Immediate, ttlSeconds = 3600 },
                new RemoteConfigEntry { key = "daily_gift_coins", type = RemoteConfigValueType.Int, defaultValue = "50", minValue = 0, maxValue = 1000, activation = RemoteConfigActivation.Immediate, ttlSeconds = 3600 },
                new RemoteConfigEntry { key = "welcome_bonus", type = RemoteConfigValueType.Float, defaultValue = "1.5", minValue = 0, maxValue = 10, activation = RemoteConfigActivation.NextSession, ttlSeconds = 3600 },
                new RemoteConfigEntry { key = "welcome_message", type = RemoteConfigValueType.String, defaultValue = "hi", activation = RemoteConfigActivation.Immediate, ttlSeconds = 3600, allowedValues = new List<string> { "hi", "welcome", "hello" } }
            };
            EditorUtility.SetDirty(schema);
        }

        private static void ConfigureLiveOps(LiveOpsScheduleDefinition schedule)
        {
            schedule.events = new List<LiveOpsEventDefinition>
            {
                new LiveOpsEventDefinition { id = "winter_event", titleKey = "event.winter", startUtc = "2026-12-01T00:00:00Z", endUtc = "2027-01-31T23:59:59Z", enabled = true, contentIds = new List<string> { "winter_theme" } }
            };
            EditorUtility.SetDirty(schedule);
        }

        private static void ConfigureUIScreens(UIScreenRegistry registry)
        {
            string prefabPath = "Assets/GameKit/Prefabs/UI/Stage11Screen.prefab";
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            UIScreen prefab = prefabAsset == null ? null : prefabAsset.GetComponent<UIScreen>();
            if (prefab == null)
            {
                if (prefabAsset != null) AssetDatabase.DeleteAsset(prefabPath);
                GameObject go = new GameObject("Stage11Screen", typeof(RectTransform), typeof(CanvasGroup), typeof(UIScreen));
                prefabAsset = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                Object.DestroyImmediate(go);
                prefab = prefabAsset == null ? null : prefabAsset.GetComponent<UIScreen>();
            }
            UIScreenDefinition home = CreateOrLoad<UIScreenDefinition>(StageData + "/UIScreen_Home.asset");
            ConfigureScreen(home, "stage11.home", prefab, UIScreenKind.FullScreen, true, 0, false, 0.05f);
            UIScreenDefinition popup = CreateOrLoad<UIScreenDefinition>(StageData + "/UIScreen_Popup.asset");
            ConfigureScreen(popup, "stage11.popup", prefab, UIScreenKind.Popup, false, 10, true, 0.05f);
            UIScreenDefinition modal = CreateOrLoad<UIScreenDefinition>(StageData + "/UIScreen_Modal.asset");
            ConfigureScreen(modal, "stage11.modal", prefab, UIScreenKind.Modal, true, 20, true, 0.05f);
            UIScreenDefinition overlay = CreateOrLoad<UIScreenDefinition>(StageData + "/UIScreen_Overlay.asset");
            ConfigureScreen(overlay, "stage11.overlay", prefab, UIScreenKind.Overlay, false, 30, false, 0.05f);
            registry.screens = new List<UIScreenDefinition> { home, popup, modal, overlay };
            EditorUtility.SetDirty(registry);
        }

        private static void ConfigureScreen(UIScreenDefinition definition, string id, UIScreen prefab, UIScreenKind kind, bool singleton, int order, bool closeOnBack, float animation)
        {
            definition.id = id;
            definition.prefab = prefab;
            definition.kind = kind;
            definition.singleton = singleton;
            definition.sortingOrder = order;
            definition.closeOnBack = closeOnBack;
            definition.blocksInputUnderneath = kind == UIScreenKind.Modal || kind == UIScreenKind.Popup || kind == UIScreenKind.FullScreen;
            definition.animationDuration = animation;
            definition.modal = kind == UIScreenKind.Modal;
            EditorUtility.SetDirty(definition);
        }

        private static void ConfigureSceneRegistry(SceneRegistry registry)
        {
            registry.scenes = new List<SceneRegistryEntry>();
            var scenePaths = new List<string>();
            string[] guids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/GameKit/Scenes" });
            for (int i = 0; i < guids.Length && i < 8; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                string name = Path.GetFileNameWithoutExtension(path);
                registry.scenes.Add(new SceneRegistryEntry { id = name.ToLowerInvariant(), scenePath = path, mode = SceneLoadMode.Single });
                scenePaths.Add(path);
            }
            Stage11AuthoringTools.EnsureScenePathsInBuildSettings(scenePaths);
            EditorUtility.SetDirty(registry);
        }

        private static void ConfigureAudioFeedback()
        {
            string audioCues = "Assets/GameKit/Audio/Cues";
            string feedbackCues = "Assets/GameKit/Feedback/Cues";
            AudioCue click = EnsureAudioCue(audioCues + "/ui_click.asset", "ui_click", "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/ApplicationUX/Button1.wav", "sfx", false, 0.8f);
            AudioCue success = EnsureAudioCue(audioCues + "/success.asset", "success", "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/Objects/Coins2.wav", "sfx", false, 0.8f);
            AudioCue error = EnsureAudioCue(audioCues + "/ui_error.asset", "ui_error", "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/ApplicationUX/Alert1.wav", "sfx", false, 0.75f);
            AudioCue ambient = EnsureAudioCue(audioCues + "/ambient_nature.asset", "ambient_nature", "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/Nature/Rain1.wav", "ambient", true, 0.35f);
            if (ambient != null && ambient.bus != "ambient") { ambient.bus = "ambient"; EditorUtility.SetDirty(ambient); }
            AudioCue loop = EnsureAudioCue(audioCues + "/ui_loop.asset", "ui_loop", "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/ApplicationUX/Button1.wav", "sfx", true, 0.5f);

            AudioCatalog catalog = CreateOrLoad<AudioCatalog>(Data + "/AudioCatalog.asset");
            if (catalog.cues == null) catalog.cues = new List<AudioCue>();
            for (int i = catalog.cues.Count - 1; i >= 0; i--) if (catalog.cues[i] == null) catalog.cues.RemoveAt(i);
            AddUnique(catalog.cues, click);
            AddUnique(catalog.cues, success);
            AddUnique(catalog.cues, error);
            AddUnique(catalog.cues, ambient);
            AddUnique(catalog.cues, loop);
            EditorUtility.SetDirty(catalog);

            FeedbackCue clickFeedback = EnsureFeedbackCue(feedbackCues + "/ui_button_click.asset", "ui_button_click", FeedbackType.Click, click, HapticType.Light, false, 1.04f);
            FeedbackCue successFeedback = EnsureFeedbackCue(feedbackCues + "/success.asset", "success", FeedbackType.Success, success, HapticType.Light, false, 1.08f);
            FeedbackCue errorFeedback = EnsureFeedbackCue(feedbackCues + "/ui_error.asset", "ui_error", FeedbackType.Error, error, HapticType.Medium, false, 1.02f);
            FeedbackCue rewardFeedback = EnsureFeedbackCue(feedbackCues + "/reward.asset", "reward", FeedbackType.Reward, success, HapticType.Light, false, 1.12f);
            FeedbackCue warningFeedback = EnsureFeedbackCue(feedbackCues + "/warning.asset", "warning", FeedbackType.Warning, error, HapticType.Medium, false, 1.02f);
            FeedbackCue damageFeedback = EnsureFeedbackCue(feedbackCues + "/damage.asset", "damage", FeedbackType.Damage, error, HapticType.Heavy, true, 0.94f);

            FeedbackLibrary library = CreateOrLoad<FeedbackLibrary>(Data + "/FeedbackLibrary.asset");
            if (library.cues == null) library.cues = new List<FeedbackCue>();
            AddUnique(library.cues, clickFeedback);
            AddUnique(library.cues, successFeedback);
            AddUnique(library.cues, errorFeedback);
            AddUnique(library.cues, rewardFeedback);
            AddUnique(library.cues, warningFeedback);
            AddUnique(library.cues, damageFeedback);
            EditorUtility.SetDirty(library);

            GameKitProjectDefinition project = AssetDatabase.LoadAssetAtPath<GameKitProjectDefinition>(Data + "/GameProject.asset");
            if (project != null && project.feedbackLibrary == null)
            {
                SerializedObject so = new SerializedObject(project);
                SetRef(so, "feedbackLibrary", library);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(project);
            }
        }

        private static AudioCue EnsureAudioCue(string path, string id, string clipPath, string bus, bool loop, float volume)
        {
            bool exists = AssetDatabase.LoadAssetAtPath<AudioCue>(path) != null;
            AudioCue cue = CreateOrLoad<AudioCue>(path);
            if (cue.clip == null) cue.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            if (string.IsNullOrEmpty(cue.id)) cue.id = id;
            if (!exists && !string.IsNullOrEmpty(bus)) cue.bus = bus;
            else if (string.IsNullOrEmpty(cue.bus)) cue.bus = bus;
            if (loop) cue.loop = true;
            if (cue.tags == null) cue.tags = new List<string>();
            if (!exists && volume > 0f) cue.volume = volume;
            EditorUtility.SetDirty(cue);
            return cue;
        }

        private static FeedbackCue EnsureFeedbackCue(string path, string id, FeedbackType type, AudioCue sound, HapticType haptic, bool cameraShake, float targetScale)
        {
            bool exists = AssetDatabase.LoadAssetAtPath<FeedbackCue>(path) != null;
            FeedbackCue cue = CreateOrLoad<FeedbackCue>(path);
            if (string.IsNullOrEmpty(cue.id)) cue.id = id;
            if (cue.sound == null) cue.sound = sound;
            if (exists) { EditorUtility.SetDirty(cue); return cue; }
            cue.type = type;
            cue.haptic = haptic;
            cue.cameraShake = cameraShake;
            cue.targetScale = targetScale;
            cue.targetAnimationDuration = 0.12f;
            cue.effectLifetime = 2f;
            EditorUtility.SetDirty(cue);
            return cue;
        }

        private static void AddUnique<T>(List<T> list, T value) where T : Object
        {
            if (value == null || list.Contains(value)) return;
            list.Add(value);
        }

        private static void ConfigureAdConfig(AdProviderConfig config, AdProviderKind kind, AdEnvironment environment, string appId)        {
            config.providerKind = kind;
            config.environment = environment;
            config.appId = appId;
            config.enableLogging = false;
            AdPlacementDefinition rewarded = CreateOrLoad<AdPlacementDefinition>(StageData + "/AdPlacement_Rewarded.asset");
            rewarded.id = "rewarded_ad";
            rewarded.placementId = "test_rewarded";
            rewarded.rewarded = true;
            rewarded.format = AdFormat.Rewarded;
            rewarded.formatConfigured = true;
            rewarded.requireConsent = true;
            rewarded.reward = new Reward { type = RewardType.Currency, id = "coin", amount = 50 };
            rewarded.minIntervalSeconds = 0f;
            rewarded.maxPerMinute = 0;
            rewarded.maxPerSession = 0;
            EditorUtility.SetDirty(rewarded);
            AdPlacementDefinition interstitial = CreateOrLoad<AdPlacementDefinition>(StageData + "/AdPlacement_Interstitial.asset");
            interstitial.id = "interstitial_ad";
            interstitial.placementId = "test_interstitial";
            interstitial.rewarded = false;
            interstitial.format = AdFormat.Interstitial;
            interstitial.formatConfigured = true;
            interstitial.requireConsent = true;
            interstitial.reward = null;
            interstitial.minIntervalSeconds = 30f;
            interstitial.maxPerMinute = 2;
            interstitial.maxPerSession = 5;
            EditorUtility.SetDirty(interstitial);
            AdPlacementDefinition banner = CreateOrLoad<AdPlacementDefinition>(StageData + "/AdPlacement_Banner.asset");
            banner.id = "banner_ad";
            banner.placementId = "test_banner";
            banner.rewarded = false;
            banner.format = AdFormat.Banner;
            banner.formatConfigured = true;
            banner.requireConsent = true;
            banner.reward = null;
            banner.bannerType = 0;
            banner.bannerPosition = 1;
            EditorUtility.SetDirty(banner);
            config.placements = new List<AdPlacementDefinition> { rewarded, interstitial, banner };
            EditorUtility.SetDirty(config);
        }

        private static void UpdateRuntimePrefab()
        {
            string path = "Assets/GameKit/Prefabs/GameKitRoot.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            EnsureComponent<ProgressionSystem>(root);
            EnsureComponent<HapticService>(root);
            EnsureComponent<LiveOpsService>(root);
            EnsureComponent<AnalyticsSessionTracker>(root);
            EnsureComponent<UIInputNavigator>(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void EnsureComponent<T>(GameObject root) where T : Component
        {
            if (root.GetComponent<T>() == null) root.AddComponent<T>();
        }
    }
}
#endif
