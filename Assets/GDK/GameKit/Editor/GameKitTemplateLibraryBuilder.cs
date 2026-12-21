#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    public static class GameKitTemplateLibraryBuilder
    {
        private const string Folder = "Assets/GameKit/AI";
        private const string LibraryPath = Folder + "/TemplateLibrary.asset";

        [MenuItem("Ghomash/GDK/Templates/Create Standard Template Library")]
        public static void CreateStandardTemplateLibrary()
        {
            EnsureFolder("Assets/GameKit");
            EnsureFolder(Folder);
            TemplateLibrary library = AssetDatabase.LoadAssetAtPath<TemplateLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<TemplateLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.templates = new List<TemplateDefinition>
            {
                Create("ui.main_menu.v1", GdkTemplateType.UI, "Main Menu with navigation, safe area and RTL support", "main_menu", "ui", "menu"),
                Create("ui.hud.v1", GdkTemplateType.UI, "Gameplay HUD for currency, health, score and pause", "hud", "ui", "gameplay"),
                Create("ui.shop.v1", GdkTemplateType.Shop, "Shop screen with offer cards and purchase states", "shop", "ui", "economy"),
                Create("ui.inventory.grid.v1", GdkTemplateType.Inventory, "Inventory grid with item selection and filtering", "inventory", "ui", "items"),
                Create("ui.item_detail.v1", GdkTemplateType.UI, "Item detail and equip panel", "item", "detail", "equip"),
                Create("ui.dialog.v1", GdkTemplateType.Dialog, "Dialog and confirmation panel", "dialog", "confirmation", "ui"),
                Create("ui.loading_error.v1", GdkTemplateType.UI, "Loading, empty and error state container", "loading", "error", "empty"),
                Create("feedback.reward.v1", GdkTemplateType.Feedback, "Reward popup with audio, VFX and DOTween hooks", "reward", "feedback", "vfx")
            };
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = library;
            Debug.Log("[GameKit][TemplateLibrary] Created standard template definitions at " + LibraryPath);
        }

        private static TemplateDefinition Create(string id, GdkTemplateType type, string description, string tagA, string tagB, string tagC)
        {
            TemplateDefinition template = new TemplateDefinition
            {
                id = id,
                type = type,
                description = description,
                tags = new List<string> { tagA, tagB, tagC },
                requiredServices = new List<string> { "UIFlowManager", "FeedbackManager", "LocalizationManager" },
                supportsRTL = true,
                supportsSafeArea = true
            };
            template.parameters.Add(new TemplateParameter { key = "outputName", type = TemplateParameterType.String, defaultValue = id, required = true, description = "Generated asset name" });
            template.validationRules.Add("required-prefab");
            return template;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace("\\", "/");
            string name = Path.GetFileName(folder);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
