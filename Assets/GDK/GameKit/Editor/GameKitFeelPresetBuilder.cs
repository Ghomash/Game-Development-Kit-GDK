#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    public static class GameKitFeelPresetBuilder
    {
        private const string Folder = "Assets/GameKit/Feedback/Feel";

        [MenuItem("Ghomash/GDK/Visual Design/Feedback/Create Standard Feel Presets")]
        public static void CreateStandardPresets()
        {
            EnsureFolder("Assets/GameKit");
            EnsureFolder("Assets/GameKit/Feedback");
            EnsureFolder(Folder);
            CreatePreset("ui_button_click", FeelStepType.ScalePunch, new Vector3(0.08f, 0.08f, 0.08f), 0.14f, 10);
            CreatePreset("item_collect", FeelStepType.ScalePunch, new Vector3(0.14f, 0.14f, 0.14f), 0.2f, 12);
            CreatePreset("damage_taken", FeelStepType.PositionPunch, new Vector3(0.12f, 0.04f, 0f), 0.2f, 14);
            CreatePreset("purchase_success", FeelStepType.ScalePunch, new Vector3(0.12f, 0.12f, 0.12f), 0.22f, 12);
            CreatePreset("panel_open", FeelStepType.ScaleTo, Vector3.one, 0.18f, 1);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GameKit][Feel] Standard Feel presets created at " + Folder);
        }

        private static void CreatePreset(string id, FeelStepType type, Vector3 vector, float duration, int vibrato)
        {
            string path = Folder + "/" + id + ".asset";
            FeelPreset preset = AssetDatabase.LoadAssetAtPath<FeelPreset>(path);
            if (preset == null)
            {
                preset = ScriptableObject.CreateInstance<FeelPreset>();
                AssetDatabase.CreateAsset(preset, path);
            }
            preset.id = id;
            preset.steps = new List<FeelStep>
            {
                new FeelStep { type = type, vector = vector, duration = duration, vibrato = vibrato, elasticity = 0.5f }
            };
            EditorUtility.SetDirty(preset);
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace("\\", "/");
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
#endif
