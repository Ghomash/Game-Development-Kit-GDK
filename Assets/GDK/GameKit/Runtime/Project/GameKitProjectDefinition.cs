using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Project Definition")]
    public sealed class GameKitProjectDefinition : ScriptableObject
    {
        public string gameId = "game_id";
        public string displayName = "New Game";
        public string version = "0.1.0";
        public int targetFrameRate = 60;
        public string defaultLanguage = "fa";
        public LocalizationTable localization;
        public UITheme uiTheme;
        public FeedbackLibrary feedbackLibrary;
        public AudioCatalog audioCatalog;
        public FeatureFlagSet featureFlags;
        public TutorialDefinition tutorial;
        public AssetCatalog assetCatalog;
        public TemplateLibrary templateLibrary;
        public ProgressionConfig progressionConfig;
        public List<LevelDefinition> levels = new List<LevelDefinition>();
    }

    public sealed class ProjectSettingsSystem : GameKitServiceBehaviour
    {
        [SerializeField] private GameKitProjectDefinition project;
        public GameKitProjectDefinition Project { get { return project; } }

        public override void Initialize(GameKitRuntime runtime)
        {
            base.Initialize(runtime);
            if (project == null) return;
            StartCoroutine(ApplyProjectNextFrame());
        }

        private System.Collections.IEnumerator ApplyProjectNextFrame()
        {
            yield return null;
            if (project == null) yield break;
            Application.targetFrameRate = project.targetFrameRate;
            LocalizationManager localizationManager = GetService<LocalizationManager>();
            if (localizationManager != null) { localizationManager.SetTable(project.localization); localizationManager.SetLanguage(project.defaultLanguage); }
            AudioManager audio = GetService<AudioManager>();
            if (audio != null) audio.SetCatalog(project.audioCatalog);
            UIThemeSystem theme = GetService<UIThemeSystem>();
            if (theme != null) theme.SetTheme(project.uiTheme);
            FeedbackManager feedback = GetService<FeedbackManager>();
            if (feedback != null) feedback.SetLibrary(project.feedbackLibrary);
            FeatureFlagSystem flags = GetService<FeatureFlagSystem>();
            if (flags != null) flags.SetDefinition(project.featureFlags);
            ContentCatalogService catalogs = GetService<ContentCatalogService>();
            if (catalogs != null) catalogs.SetCatalogs(project.assetCatalog, project.templateLibrary);
            TutorialSystem tutorial = GetService<TutorialSystem>();
            if (tutorial != null) tutorial.SetDefinition(project.tutorial);
            LevelProgressionSystem progression = GetService<LevelProgressionSystem>();
            if (progression != null) progression.SetDefinitions(project.levels);
            ProgressionSystem xpProgression = GetService<ProgressionSystem>();
            if (xpProgression != null && project.progressionConfig != null) xpProgression.SetConfig(project.progressionConfig);
        }
    }
}
