#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [System.Serializable]
    public sealed class GameKitAiTemplateManifest
    {
        public string manifestVersion = "1.0.0";
        public string generatedAt;
        public List<GameKitAiTemplateEntry> templates = new List<GameKitAiTemplateEntry>();
    }

    [System.Serializable]
    public sealed class GameKitAiTemplateEntry
    {
        public string id;
        public string version;
        public string type;
        public string description;
        public string prefabPath;
        public string purpose;
        public string usage;
        public string inputContract;
        public string outputContract;
        public string lifecycle;
        public string examplePrompt;
        public List<string> requiredServices = new List<string>();
        public List<string> tags = new List<string>();
        public List<string> setupSteps = new List<string>();
        public List<string> events = new List<string>();
        public List<string> failureModes = new List<string>();
    }

    public static class GameKitTemplateDocumentationBuilder
    {
        private const string LibraryPath = "Assets/GameKit/Project/Data/TemplateLibrary.asset";
        private const string ManifestPath = "Assets/GameKit/AI/TemplateManifest.json";

        [MenuItem("Ghomash/GDK/AI & Automation/Export Template Manifest")]
        public static void ExportTemplateManifest()
        {
            SyncUiTemplates();
            TemplateLibrary library = AssetDatabase.LoadAssetAtPath<TemplateLibrary>(LibraryPath);
            if (library == null) { Debug.LogWarning("[GameKit] Create Project Template before exporting the template manifest."); return; }
            EnsureFolder("Assets/GameKit/AI");
            GameKitAiTemplateManifest manifest = new GameKitAiTemplateManifest { generatedAt = System.DateTime.UtcNow.ToString("o") };
            for (int i = 0; i < library.templates.Count; i++)
            {
                TemplateDefinition template = library.templates[i];
                if (template == null) continue;
                manifest.templates.Add(ToManifest(template));
            }
            File.WriteAllText(ManifestPath, JsonUtility.ToJson(manifest, true));
            AssetDatabase.ImportAsset(ManifestPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[GameKit][TemplateLibrary] AI template manifest exported to " + ManifestPath);
        }

        public static void SyncUiTemplates()
        {
            EnsureFolder("Assets/GameKit");
            EnsureFolder("Assets/GameKit/Project");
            EnsureFolder("Assets/GameKit/Project/Data");
            TemplateLibrary library = AssetDatabase.LoadAssetAtPath<TemplateLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<TemplateLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            Upsert(library, Create("ui.currency.hud.v1", GdkTemplateType.UI, "Live currency balance strip with feedback-aware interaction.", "Currency HUD, updates immediately after CurrencySystem.Changed.", "CurrencySystem; FeedbackManager; LocalizationManager", "Events update the displayed balance.", "Create HUD, assign a horizontal parent, configure currency IDs.", "AI should use this when a game needs persistent currency feedback.", new[] { "currency", "hud", "economy", "ui" }, "CurrencySystem", "CurrencyChanged", "Missing CurrencySystem leaves the template empty."));
            Upsert(library, Create("ui.inventory.screen.v2", GdkTemplateType.Inventory, "Interactive inventory screen with item cards, quantities and detail selection.", "Inventory grid, item selection, empty state and localized labels.", "InventorySystem; LocalizationManager; FeedbackManager", "Clicking an item updates the detail area.", "Create screen, assign content and detail label, add InventorySystem.", "AI should use this for a basic inventory screen.", new[] { "inventory", "items", "ui", "screen" }, "InventorySystem", "InventoryChanged", "Missing definitions show item IDs as fallback labels."));
            Upsert(library, Create("ui.shop.screen.v2", GdkTemplateType.Shop, "Interactive shop screen with purchase validation and transaction feedback.", "Offer cards, currency price, unavailable state and transaction status.", "ShopSystem; CurrencySystem; InventorySystem; LocalizationManager; FeedbackManager", "Buy calls ShopSystem.TryBuy and rebuilds the offer state.", "Create screen, assign ShopDefinition and content parent.", "AI should use this for a functional shop prototype.", new[] { "shop", "offers", "economy", "ui" }, "ShopSystem.TryBuy", "TransactionCompleted; TransactionFailed", "Insufficient currency, inventory capacity or purchase limits disable the offer."));
            Upsert(library, Create("ui.reward.popup.v1", GdkTemplateType.Feedback, "Reusable reward confirmation popup with Continue action.", "Modal reward confirmation after quests, ads or purchases.", "UIFlowManager; FeedbackManager; LocalizationManager", "Show(message) opens the popup and Continue closes it.", "Create popup, assign message label and Continue button.", "AI should use this after a reward-granting operation.", new[] { "reward", "popup", "feedback", "modal" }, "RewardGrantService", "RewardShown; PopupClosed", "Missing popup references prevent visual feedback."));
            AssignPrefab(library, "ui.currency.hud.v1", "Assets/GameKit/UI/Templates/CurrencyHudTemplate.prefab");
            AssignPrefab(library, "ui.inventory.screen.v2", "Assets/GameKit/UI/Templates/InventoryScreenTemplate.prefab");
            AssignPrefab(library, "ui.shop.screen.v2", "Assets/GameKit/UI/Templates/ShopScreenTemplate.prefab");
            AssignPrefab(library, "ui.reward.popup.v1", "Assets/GameKit/UI/Templates/RewardPopupTemplate.prefab");
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
        }

        private static TemplateDefinition Create(string id, GdkTemplateType type, string description, string purpose, string input, string output, string setup, string prompt, string[] tags, string dependency, string eventName, string failure)
        {
            TemplateDefinition template = new TemplateDefinition
            {
                id = id, version = "2.0.0", type = type, description = description, purpose = purpose,
                usage = "Instantiate the prefab through UIFactory or place it under a Canvas.", inputContract = input,
                outputContract = output, lifecycle = "Awake resolves services. OnEnable subscribes to changes. OnDisable unsubscribes.",
                examplePrompt = prompt, requiredServices = new List<string>(System.Array.ConvertAll(input.Split(';'), delegate(string value) { return value.Trim(); })), tags = new List<string>(tags),
                dependencies = new List<string> { dependency }, events = new List<string> { eventName },
                failureModes = new List<string> { failure }, supportsRTL = true, supportsSafeArea = true
            };
            template.parameters.Add(new TemplateParameter { key = "outputName", type = TemplateParameterType.String, defaultValue = id, required = true, description = "Generated asset name" });
            template.validationRules.Add("required-prefab");
            template.validationRules.Add("required-services");
            return template;
        }

        private static GameKitAiTemplateEntry ToManifest(TemplateDefinition template)
        {
            return new GameKitAiTemplateEntry
            {
                id = template.id, version = template.version, type = template.type.ToString(), description = template.description,
                prefabPath = template.prefab == null ? string.Empty : AssetDatabase.GetAssetPath(template.prefab), purpose = template.purpose,
                usage = template.usage, inputContract = template.inputContract, outputContract = template.outputContract,
                lifecycle = template.lifecycle, examplePrompt = template.examplePrompt,
                requiredServices = template.requiredServices, tags = template.tags, setupSteps = template.setupSteps,
                events = template.events, failureModes = template.failureModes
            };
        }

        private static void Upsert(TemplateLibrary library, TemplateDefinition value)
        {
            TemplateDefinition existing = library.Find(value.id);
            if (existing == null) library.templates.Add(value);
            else
            {
                int index = library.templates.IndexOf(existing);
                library.templates[index] = value;
            }
        }

        private static void AssignPrefab(TemplateLibrary library, string id, string path)
        {
            TemplateDefinition template = library.Find(id);
            if (template != null) template.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace("\\", "/");
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
#endif
