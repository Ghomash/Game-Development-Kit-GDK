#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Ghomash.GameKit;

namespace Ghomash.GameKit.Editor
{
    public static class GameKitProjectWizard
    {
        private const string Root = "Assets/GameKit";
        private const string Data = Root + "/Project/Data";
        private const string Prefabs = Root + "/Prefabs";
        private const string Audio = Root + "/Audio/Cues";
        private const string Feedback = Root + "/Feedback/Cues";

        [MenuItem("Ghomash/GDK/Game Builder/Create Project Template")]
        public static void CreateProjectTemplate()
        {
            EnsureFolders();

            LocalizationTable localization = CreateAsset<LocalizationTable>(Data + "/LocalizationTable.asset");
            UITheme theme = CreateAsset<UITheme>(Data + "/UITheme.asset");
            FeatureFlagSet flags = CreateAsset<FeatureFlagSet>(Data + "/FeatureFlags.asset");
            TutorialDefinition tutorial = CreateAsset<TutorialDefinition>(Data + "/Tutorial.asset");
            AudioCatalog audioCatalog = CreateAsset<AudioCatalog>(Data + "/AudioCatalog.asset");
            FeedbackLibrary feedbackLibrary = CreateAsset<FeedbackLibrary>(Data + "/FeedbackLibrary.asset");
            GameKitRuntimeSettings runtimeSettings = CreateAsset<GameKitRuntimeSettings>(Data + "/RuntimeSettings.asset");
            AssetCatalog assetCatalog = CreateAsset<AssetCatalog>(Data + "/AssetCatalog.asset");
            TemplateLibrary templateLibrary = CreateAsset<TemplateLibrary>(Data + "/TemplateLibrary.asset");
            ItemDefinition demoItem = CreateAsset<ItemDefinition>(Data + "/DemoItem.asset");
            demoItem.id = "demo_item";
            demoItem.displayNameKey = "demo_item";
            demoItem.descriptionKey = "demo_item_description";
            demoItem.category = "demo";
            demoItem.maxStack = 99;
            SaveAsset(demoItem);
            ShopDefinition demoShop = CreateAsset<ShopDefinition>(Data + "/DemoShop.asset");
            demoShop.id = "demo_shop";
            demoShop.offers = new List<ShopOffer> { new ShopOffer { id = "demo_offer", titleKey = "demo_offer", itemId = "demo_item", itemAmount = 1, currencyId = "coin", price = 50 } };
            SaveAsset(demoShop);
            GameKitProjectDefinition project = CreateAsset<GameKitProjectDefinition>(Data + "/GameProject.asset");

            AudioCue clickAudio = CreateAsset<AudioCue>(Audio + "/ui_click.asset");
            clickAudio.id = "ui_click";
            AudioCue errorAudio = CreateAsset<AudioCue>(Audio + "/ui_error.asset");
            errorAudio.id = "ui_error";
            AudioCue successAudio = CreateAsset<AudioCue>(Audio + "/success.asset");
            successAudio.id = "success";
            SaveAsset(clickAudio);
            SaveAsset(errorAudio);
            SaveAsset(successAudio);

            FeedbackCue clickFeedback = CreateAsset<FeedbackCue>(Feedback + "/ui_button_click.asset");
            clickFeedback.id = "ui_button_click";
            clickFeedback.type = FeedbackType.Click;
            clickFeedback.sound = clickAudio;
            FeedbackCue errorFeedback = CreateAsset<FeedbackCue>(Feedback + "/ui_error.asset");
            errorFeedback.id = "ui_error";
            errorFeedback.type = FeedbackType.Error;
            errorFeedback.sound = errorAudio;
            FeedbackCue successFeedback = CreateAsset<FeedbackCue>(Feedback + "/success.asset");
            successFeedback.id = "success";
            successFeedback.type = FeedbackType.Success;
            successFeedback.sound = successAudio;
            SaveAsset(clickFeedback);
            SaveAsset(errorFeedback);
            SaveAsset(successFeedback);

            feedbackLibrary.cues = new List<FeedbackCue> { clickFeedback, errorFeedback, successFeedback };
            audioCatalog.cues = new List<AudioCue> { clickAudio, errorAudio, successAudio };
            project.localization = localization;
            project.uiTheme = theme;
            project.feedbackLibrary = feedbackLibrary;
            project.audioCatalog = audioCatalog;
            project.featureFlags = flags;
            project.tutorial = tutorial;
            project.assetCatalog = assetCatalog;
            project.templateLibrary = templateLibrary;
            SaveAsset(feedbackLibrary);
            SaveAsset(audioCatalog);
            SaveAsset(project);

            CreateRuntimePrefab(project, runtimeSettings, demoItem, demoShop);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = project;
            EditorUtility.DisplayDialog("GameKit", "Project template created in Assets/GameKit", "OK");
        }

        private static void CreateRuntimePrefab(GameKitProjectDefinition project, GameKitRuntimeSettings runtimeSettings, ItemDefinition demoItem, ShopDefinition demoShop)
        {
            GameObject root = new GameObject("GameKitRoot");
            GameKitRuntime runtime = root.AddComponent<GameKitRuntime>();
            SerializedObject runtimeSerialized = new SerializedObject(runtime);
            runtimeSerialized.FindProperty("settings").objectReferenceValue = runtimeSettings;
            runtimeSerialized.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<GameKitBootstrap>();
            root.AddComponent<SaveSystem>();
            root.AddComponent<AutoSaveSystem>();
            root.AddComponent<GameKitDebugOverlay>();
            root.AddComponent<GameKitDiagnostics>();
            root.AddComponent<GameKitAiWorkflow>();
            root.AddComponent<PlayerProfileSystem>();
            CurrencySystem currency = root.AddComponent<CurrencySystem>();
            InventorySystem inventory = root.AddComponent<InventorySystem>();
            ShopSystem shop = root.AddComponent<ShopSystem>();
            SerializedObject currencySerialized = new SerializedObject(currency);
            SerializedProperty balances = currencySerialized.FindProperty("startingBalances");
            balances.arraySize = 1;
            balances.GetArrayElementAtIndex(0).FindPropertyRelative("id").stringValue = "coin";
            balances.GetArrayElementAtIndex(0).FindPropertyRelative("amount").longValue = 500L;
            currencySerialized.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject inventorySerialized = new SerializedObject(inventory);
            SerializedProperty definitions = inventorySerialized.FindProperty("itemDefinitions");
            definitions.arraySize = 1;
            definitions.GetArrayElementAtIndex(0).objectReferenceValue = demoItem;
            inventorySerialized.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject shopSerialized = new SerializedObject(shop);
            SerializedProperty shopDefinitions = shopSerialized.FindProperty("shops");
            shopDefinitions.arraySize = 1;
            shopDefinitions.GetArrayElementAtIndex(0).objectReferenceValue = demoShop;
            shopSerialized.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<WheelSystem>();
            root.AddComponent<ChestSystem>();
            root.AddComponent<RewardGrantService>();
            root.AddComponent<MissionSystem>();
            root.AddComponent<AchievementSystem>();
            root.AddComponent<XpSystem>();
            root.AddComponent<EnergySystem>();
            root.AddComponent<IncomeSystem>();
            root.AddComponent<GameStateManager>();
            root.AddComponent<GameSessionManager>();
            root.AddComponent<GameSceneManager>();
            root.AddComponent<AudioManager>();
            root.AddComponent<ContentCatalogService>();
            root.AddComponent<UIThemeSystem>();
            root.AddComponent<FeedbackManager>();
            root.AddComponent<FeelService>();
            root.AddComponent<VfxService>();
            root.AddComponent<ObjectPoolService>();
            root.AddComponent<LocalizationManager>();
            root.AddComponent<DialogSystem>();
            root.AddComponent<ScoreboardService>();
            root.AddComponent<PlatformServices>();
            root.AddComponent<ConsentSystem>();
            root.AddComponent<ContentService>();
            root.AddComponent<IapStoreService>();
            root.AddComponent<AdsFlowService>();
            root.AddComponent<CloudSaveService>();
            root.AddComponent<AuthenticationService>();
            root.AddComponent<RemoteConfigService>();
            root.AddComponent<RuntimeConfigOverride>();
            root.AddComponent<NotificationScheduler>();
            root.AddComponent<FeatureFlagSystem>();
            root.AddComponent<TutorialSystem>();
            root.AddComponent<LevelProgressionSystem>();
            root.AddComponent<DailyStreakSystem>();
            root.AddComponent<MonetizationFlow>();
            root.AddComponent<AnalyticsService>();
            root.AddComponent<PlayerSettingsSystem>();
            root.AddComponent<UIFlowManager>();
            root.AddComponent<UIFactory>();
            root.AddComponent<GameFeatureComposer>();
            ProjectSettingsSystem settings = root.AddComponent<ProjectSettingsSystem>();
            SerializedObject serialized = new SerializedObject(settings);
            serialized.FindProperty("project").objectReferenceValue = project;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/GameKitRoot.prefab");
            Object.DestroyImmediate(root);
        }

        private static T CreateAsset<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            T asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void SaveAsset(Object asset) { if (asset != null) EditorUtility.SetDirty(asset); }

        private static void EnsureFolders()
        {
            string[] folders = { "Assets/GameKit", "Assets/GameKit/Project", "Assets/GameKit/Project/Data", "Assets/GameKit/Prefabs", "Assets/GameKit/Audio", "Assets/GameKit/Audio/Cues", "Assets/GameKit/Feedback", "Assets/GameKit/Feedback/Cues", "Assets/GameKit/Feedback/Effects", "Assets/GameKit/Feedback/Feel", "Assets/GameKit/Scenes", "Assets/GameKit/UI", "Assets/GameKit/Levels", "Assets/GameKit/LiveOps", "Assets/GameKit/Skills" };
            for (int i = 0; i < folders.Length; i++)
            {
                string parent = System.IO.Path.GetDirectoryName(folders[i]).Replace("\\", "/");
                string name = System.IO.Path.GetFileName(folders[i]);
                if (!AssetDatabase.IsValidFolder(folders[i])) AssetDatabase.CreateFolder(parent, name);
            }
        }
    }
}
#endif
