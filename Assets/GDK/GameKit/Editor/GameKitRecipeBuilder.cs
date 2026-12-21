#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    public static class GameKitRecipeBuilder
    {
        [MenuItem("Ghomash/GDK/Game Builder/Create Starter Feature Recipe")]
        public static void CreateStarterRecipe()
        {
            EnsureFolder("Assets/GameKit");
            EnsureFolder("Assets/GameKit/AI");
            const string path = "Assets/GameKit/AI/StarterFeatureRecipe.asset";
            GameFeatureRecipe recipe = AssetDatabase.LoadAssetAtPath<GameFeatureRecipe>(path);
            if (recipe == null)
            {
                recipe = ScriptableObject.CreateInstance<GameFeatureRecipe>();
                AssetDatabase.CreateAsset(recipe, path);
            }
            recipe.id = "feature.starter.vertical_slice";
            recipe.description = "Starter recipe for a playable feature with UI, feedback and validation.";
            recipe.requiredServices = new List<string> { "ContentCatalogService", "FeedbackManager", "AudioManager" };
            recipe.steps = new List<GameFeatureStep>
            {
                new GameFeatureStep { id = "validate", type = GameFeatureStepType.Validate, referenceId = "quality-gate" },
                new GameFeatureStep { id = "feedback", type = GameFeatureStepType.InstallTemplate, referenceId = "feedback.reward.v1" }
            };
            EditorUtility.SetDirty(recipe);
            AssetDatabase.SaveAssets();
            Selection.activeObject = recipe;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace("\\", "/");
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
#endif
