#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Editor validation and human-readable objective/reward preview for Stage 9 mission and
    /// achievement definitions. Runtime domain code remains independent from this UI.
    /// </summary>
    public static class GameKitProgressionPreview
    {
        public const string CatalogPath = "Assets/GameKit/Project/Data/Stages8_14/MissionCatalog.asset";

        public static List<ValidationIssue> Validate(MissionCatalog catalog)
        {
            if (catalog == null) return new List<ValidationIssue>
            {
                new ValidationIssue { code = "missing_catalog", message = "MissionCatalog asset is missing." }
            };
            return ProgressionDefinitionValidator.Validate(catalog.missions, catalog.achievements);
        }

        public static string BuildPreview(MissionCatalog catalog)
        {
            StringBuilder text = new StringBuilder();
            if (catalog == null)
            {
                text.AppendLine("Mission catalog: <missing>");
                return text.ToString();
            }

            List<ValidationIssue> issues = Validate(catalog);
            text.AppendLine("Mission Catalog Preview");
            text.AppendLine("Missions: " + (catalog.missions == null ? 0 : catalog.missions.Count) +
                            " | Achievements: " + (catalog.achievements == null ? 0 : catalog.achievements.Count) +
                            " | Validation issues: " + issues.Count);
            text.AppendLine();

            if (catalog.missions != null)
            {
                List<MissionDefinition> sorted = new List<MissionDefinition>();
                for (int i = 0; i < catalog.missions.Count; i++)
                    if (catalog.missions[i] != null) sorted.Add(catalog.missions[i]);
                sorted.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
                for (int i = 0; i < sorted.Count; i++)
                {
                    MissionDefinition mission = sorted[i];
                    text.AppendLine("[Mission] " + Display(mission.id) + " | " + mission.missionType +
                                    " | autoActivate=" + mission.autoActivate +
                                    " | repeat=" + mission.repeatPolicy + (mission.repeatCooldownSeconds > 0 ? " (" + mission.repeatCooldownSeconds + "s cooldown)" : string.Empty));
                    if (mission.missionType == MissionType.LimitedTime)
                        text.AppendLine("  Window (UTC): " + Display(mission.startUtc) + " -> " + Display(mission.endUtc));
                    if (mission.prerequisites != null && mission.prerequisites.Count > 0)
                        text.AppendLine("  Prerequisites: " + string.Join(", ", mission.prerequisites));
                    AppendObjectives(text, mission.objectives);
                    AppendRewards(text, "  Reward", mission.reward, mission.rewards);
                }
            }

            if (catalog.achievements != null)
            for (int i = 0; i < catalog.achievements.Count; i++)
            {
                AchievementDefinition achievement = catalog.achievements[i];
                if (achievement == null) continue;
                text.AppendLine("[Achievement] " + Display(achievement.id) + " | legacyUnlock=" + achievement.hasLegacyUnlock +
                                " | grantRewardOnUnlock=" + achievement.grantRewardOnUnlock);
                AppendObjectives(text, achievement.objectives);
                AppendRewards(text, "  Base reward", achievement.reward, achievement.rewards);
                if (achievement.tiers != null)
                {
                    for (int t = 0; t < achievement.tiers.Count; t++)
                    {
                        AchievementTier tier = achievement.tiers[t];
                        if (tier == null) continue;
                        text.AppendLine("  Tier " + t + " at " + tier.threshold + ": " + DescribeReward(tier.reward));
                    }
                }
            }

            if (issues.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("Validation Issues");
                for (int i = 0; i < issues.Count; i++)
                    text.AppendLine("- [" + issues[i].code + "] " + issues[i].message);
            }
            return text.ToString();
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Gameplay/Validate Mission Catalog")]
        public static void ValidateCatalogMenu()
        {
            MissionCatalog catalog = AssetDatabase.LoadAssetAtPath<MissionCatalog>(CatalogPath);
            List<ValidationIssue> issues = Validate(catalog);
            if (issues.Count == 0)
            {
                Debug.Log("[GameKit] Progression catalog is valid.\n" + BuildPreview(catalog));
                return;
            }
            for (int i = 0; i < issues.Count; i++)
                Debug.LogWarning("[GameKit] Progression validation [" + issues[i].code + "] " + issues[i].message);
            GameKitProgressionPreviewWindow.ShowWindow();
        }

        [MenuItem("Ghomash/GDK/Gameplay Systems/Progression/Preview Objectives & Rewards")]
        public static void PreviewMenu()
        {
            GameKitProgressionPreviewWindow.ShowWindow();
        }

        private static void AppendObjectives(StringBuilder text, List<ObjectiveDefinition> objectives)
        {
            if (objectives == null || objectives.Count == 0)
            {
                text.AppendLine("  Objectives: <none>");
                return;
            }
            for (int i = 0; i < objectives.Count; i++)
            {
                ObjectiveDefinition objective = objectives[i];
                if (objective == null) { text.AppendLine("  Objective: <null>"); continue; }
                text.AppendLine("  Objective '" + Display(objective.id) + "': " + objective.type + " / " + objective.aggregation +
                                " target=" + objective.target + DetailFor(objective));
            }
        }

        private static string DetailFor(ObjectiveDefinition objective)
        {
            switch (objective.type)
            {
                case ObjectiveType.Event: return " event=" + Display(objective.eventId);
                case ObjectiveType.ReachLevel: return " requiredLevel=" + objective.requiredLevel;
                case ObjectiveType.UnlockContent: return " unlock=" + Display(objective.unlockId);
                case ObjectiveType.OwnItem: return " item=" + Display(objective.itemId);
                case ObjectiveType.CompleteMission: return " mission=" + Display(objective.missionId);
                default: return string.Empty;
            }
        }

        private static void AppendRewards(StringBuilder text, string label, Reward single, List<Reward> list)
        {
            if (list != null && list.Count > 0)
            {
                for (int i = 0; i < list.Count; i++)
                    text.AppendLine(label + "[" + i + "]: " + DescribeReward(list[i]));
                if (single != null) text.AppendLine("  Note: both single reward and rewards list are authored; list takes precedence.");
                return;
            }
            text.AppendLine(label + ": " + DescribeReward(single));
        }

        private static string DescribeReward(Reward reward)
        {
            if (reward == null) return "<none>";
            return reward.type + " " + Display(reward.id) + " x" + reward.amount;
        }

        private static string Display(string value)
        {
            return string.IsNullOrEmpty(value) ? "<none>" : value;
        }
    }

    public sealed class GameKitProgressionPreviewWindow : EditorWindow
    {
        private Vector2 scroll;
        private MissionCatalog catalog;

        public static void ShowWindow()
        {
            GameKitProgressionPreviewWindow window = GetWindow<GameKitProgressionPreviewWindow>("Progression Preview");
            window.minSize = new Vector2(520f, 360f);
            window.Refresh();
            window.Show();
        }

        private void OnEnable() { Refresh(); }

        private void Refresh()
        {
            catalog = AssetDatabase.LoadAssetAtPath<MissionCatalog>(GameKitProgressionPreview.CatalogPath);
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh", GUILayout.Width(90f))) Refresh();
            if (GUILayout.Button("Select Catalog", GUILayout.Width(110f)) && catalog != null)
                Selection.activeObject = catalog;
            EditorGUILayout.EndHorizontal();
            catalog = (MissionCatalog)EditorGUILayout.ObjectField("Catalog", catalog, typeof(MissionCatalog), false);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.SelectableLabel(GameKitProgressionPreview.BuildPreview(catalog), EditorStyles.textArea, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
