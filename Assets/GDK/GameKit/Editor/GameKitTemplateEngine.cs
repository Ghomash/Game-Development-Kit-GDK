#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    public sealed class GameKitTemplateBuildResult
    {
        public bool success;
        public string message;
        public GameObject instance;
    }

    public static class GameKitTemplateEngine
    {
        public static GameKitTemplateBuildResult Validate(TemplateDefinition template, Dictionary<string, string> values)
        {
            if (template == null) return Fail("Template is null.");
            if (string.IsNullOrEmpty(template.id)) return Fail("Template has no ID.");
            for (int i = 0; i < template.parameters.Count; i++)
            {
                TemplateParameter parameter = template.parameters[i];
                if (parameter != null && parameter.required && (values == null || !values.ContainsKey(parameter.key)))
                    return Fail("Required parameter is missing: " + parameter.key);
            }
            if (template.prefab == null) return Fail("Template has no prefab: " + template.id);
            return new GameKitTemplateBuildResult { success = true, message = "Template is valid." };
        }

        public static GameKitTemplateBuildResult Preview(TemplateDefinition template, Dictionary<string, string> values)
        {
            GameKitTemplateBuildResult result = Validate(template, values);
            if (result.success) result.message = "Dry run passed for " + template.id + ". No asset was created.";
            return result;
        }

        public static GameKitTemplateBuildResult Instantiate(TemplateDefinition template, string outputPath, Dictionary<string, string> values)
        {
            GameKitTemplateBuildResult validation = Validate(template, values);
            if (!validation.success) return validation;
            if (string.IsNullOrEmpty(outputPath) || !outputPath.StartsWith("Assets/")) return Fail("Output path must be inside Assets/.");
            GameObject instance = PrefabUtility.InstantiatePrefab(template.prefab) as GameObject;
            if (instance == null) return Fail("Could not instantiate template prefab.");
            string folder = System.IO.Path.GetDirectoryName(outputPath).Replace("\\", "/");
            EnsureFolder(folder);
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(instance, outputPath);
            Object.DestroyImmediate(instance);
            if (asset == null) return Fail("Could not save generated prefab.");
            AssetDatabase.SaveAssets();
            return new GameKitTemplateBuildResult { success = true, message = "Generated " + outputPath, instance = asset };
        }

        private static GameKitTemplateBuildResult Fail(string message)
        {
            return new GameKitTemplateBuildResult { success = false, message = message };
        }

        private static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || folder == "Assets" || AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace("\\", "/");
            string name = System.IO.Path.GetFileName(folder);
            EnsureFolder(parent);
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
