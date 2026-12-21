#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEditor.Build.Reporting;
using Ghomash.GameKit;

namespace Ghomash.GameKit.Editor
{
    public static class GameKitBuildProfileMenu
    {
        [MenuItem("Ghomash/GDK/Build & Release/Create Build Profile")]
        public static void CreateProfile()
        {
            const string folder = "Assets/GameKit/Project/Data";
            if (!AssetDatabase.IsValidFolder("Assets/GameKit")) AssetDatabase.CreateFolder("Assets", "GameKit");
            if (!AssetDatabase.IsValidFolder(folder))
            {
                if (!AssetDatabase.IsValidFolder("Assets/GameKit/Project")) AssetDatabase.CreateFolder("Assets/GameKit", "Project");
                AssetDatabase.CreateFolder("Assets/GameKit/Project", "Data");
            }
            BuildProfileDefinition profile = ScriptableObject.CreateInstance<BuildProfileDefinition>();
            AssetDatabase.CreateAsset(profile, folder + "/BuildProfile.asset");
            AssetDatabase.SaveAssets();
            Selection.activeObject = profile;
        }

        [MenuItem("Ghomash/GDK/Build & Release/Apply Selected Build Profile")]
        public static void ApplySelectedProfile()
        {
            BuildProfileDefinition profile = Selection.activeObject as BuildProfileDefinition;
            if (profile == null) { EditorUtility.DisplayDialog("GameKit", "Select a BuildProfileDefinition asset first.", "OK"); return; }
            Apply(profile);
            EditorUtility.DisplayDialog("GameKit", "Build profile applied.", "OK");
        }

        [MenuItem("Ghomash/GDK/Build & Release/Build Selected Profile")]
        public static void BuildSelectedProfile()
        {
            BuildProfileDefinition profile = Selection.activeObject as BuildProfileDefinition;
            if (profile == null) { EditorUtility.DisplayDialog("GameKit", "Select a BuildProfileDefinition asset first.", "OK"); return; }
            Apply(profile);
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = profile.scenes.ToArray(),
                locationPathName = profile.outputPath,
                target = profile.target,
                options = profile.developmentBuild ? BuildOptions.Development : BuildOptions.None
            };
            if (profile.autoConnectProfiler) options.options |= BuildOptions.ConnectWithProfiler;
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded) EditorUtility.DisplayDialog("GameKit", "Build completed.", "OK");
            else Debug.LogError("[GameKit] Build failed: " + report.summary.result);
        }

        private static void Apply(BuildProfileDefinition profile)
        {
            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(profile.target);
            EditorUserBuildSettings.SwitchActiveBuildTarget(group, profile.target);
            PlayerSettings.SetApplicationIdentifier(group, profile.applicationIdentifier);
            PlayerSettings.bundleVersion = profile.version;
#if UNITY_ANDROID
            if (profile.target == BuildTarget.Android) PlayerSettings.Android.bundleVersionCode = profile.bundleVersionCode;
#endif
        }
    }
}
#endif
