#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif
using TMPro;
using Ghomash.GameKit;

namespace Ghomash.GameKit.Editor
{
    public static class GameKitDemoSceneWizard
    {
        private const string ScenePath = "Assets/GameKit/Scenes/GameKitDemo.unity";
        private const string PrefabPath = "Assets/GameKit/Prefabs/GameKitRoot.prefab";
        private const string ShopPath = "Assets/GameKit/Project/Data/DemoShop.asset";

        [MenuItem("Ghomash/GDK/Samples & Demos/Create Demo Scene")]
        public static void CreateDemoScene()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { EditorUtility.DisplayDialog("GameKit", "Run Create Project Template first.", "OK"); return; }
            EnsureFolder("Assets/GameKit/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PrefabUtility.InstantiatePrefab(prefab, scene);
            EnsureEventSystem();
            CreateDemoUI(CreateCanvas().transform);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("GameKit", "Interactive Demo Scene created at " + ScenePath, "OK");
        }

        private static Canvas CreateCanvas()
        {
            GameObject root = new GameObject("DemoCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            return canvas;
        }

        private static void CreateDemoUI(Transform parent)
        {
            GameObject shell = Panel(parent, "GDK Interactive Demo", new Vector2(1100f, 620f), new Color(0.035f, 0.05f, 0.09f, 0.98f));
            CreateText(shell.transform, "GDK INTERACTIVE SHOWCASE", 28, new Vector2(0f, 270f), new Vector2(1000f, 42f), TextAlignmentOptions.Center);
            TMP_Text status = CreateText(shell.transform, "Ready. Use the controls to test the runtime systems.", 17, new Vector2(0f, 226f), new Vector2(1000f, 32f), TextAlignmentOptions.Center);

            GameObject nav = Panel(shell.transform, "Navigation", new Vector2(220f, 430f), new Color(0.06f, 0.08f, 0.14f, 1f));
            nav.GetComponent<RectTransform>().anchoredPosition = new Vector2(-420f, -25f);
            Button inventoryTab = CreateButton(nav.transform, "Inventory", new Vector2(0f, 130f), new Color(0.12f, 0.35f, 0.66f, 1f));
            Button shopTab = CreateButton(nav.transform, "Shop", new Vector2(0f, 55f), new Color(0.12f, 0.45f, 0.36f, 1f));
            Button reward = CreateButton(nav.transform, "Reward Popup", new Vector2(0f, -20f), new Color(0.52f, 0.3f, 0.12f, 1f));
            Button clearLog = CreateButton(nav.transform, "Clear Log", new Vector2(0f, -95f), new Color(0.25f, 0.25f, 0.3f, 1f));
            TMP_Text log = CreateText(nav.transform, "Event log", 15, new Vector2(0f, -165f), new Vector2(185f, 100f), TextAlignmentOptions.Center);

            GameObject inventoryPanel = Panel(shell.transform, "InventoryPanel", new Vector2(700f, 400f), new Color(0.07f, 0.11f, 0.18f, 1f));
            inventoryPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(120f, -20f);
            Transform inventoryContent = Content(inventoryPanel.transform, "InventoryContent", new Vector2(620f, 270f), new Vector2(0f, -40f));
            TMP_Text inventoryDetails = CreateText(inventoryPanel.transform, "Select an item", 16, new Vector2(0f, -165f), new Vector2(620f, 55f), TextAlignmentOptions.Center);
            GameKitInventoryTemplate inventory = inventoryPanel.AddComponent<GameKitInventoryTemplate>();
            Set(inventory, "content", inventoryContent);
            Set(inventory, "detailLabel", inventoryDetails);

            GameObject shopPanel = Panel(shell.transform, "ShopPanel", new Vector2(700f, 400f), new Color(0.07f, 0.14f, 0.13f, 1f));
            shopPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(120f, -20f);
            Transform shopContent = Content(shopPanel.transform, "ShopContent", new Vector2(620f, 300f), new Vector2(0f, -20f));
            TMP_Text shopStatus = CreateText(shopPanel.transform, "Select an offer to buy", 16, new Vector2(0f, -165f), new Vector2(620f, 55f), TextAlignmentOptions.Center);
            GameKitShopTemplate shop = shopPanel.AddComponent<GameKitShopTemplate>();
            Set(shop, "content", shopContent);
            Set(shop, "statusLabel", shopStatus);
            Set(shop, "shopDefinition", AssetDatabase.LoadAssetAtPath<ShopDefinition>(ShopPath));

            GameObject rewardPanel = Panel(shell.transform, "RewardPanel", new Vector2(520f, 250f), new Color(0.25f, 0.16f, 0.07f, 1f));
            rewardPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(120f, -20f);
            TMP_Text rewardText = CreateText(rewardPanel.transform, "Reward", 22, new Vector2(0f, 35f), new Vector2(440f, 70f), TextAlignmentOptions.Center);
            Button continueButton = CreateButton(rewardPanel.transform, "Continue", new Vector2(0f, -65f), new Color(0.65f, 0.38f, 0.12f, 1f));
            GameKitRewardPopupTemplate popup = rewardPanel.AddComponent<GameKitRewardPopupTemplate>();
            Set(popup, "messageLabel", rewardText);
            Set(popup, "continueButton", continueButton);

            GameObject actions = Panel(shell.transform, "Actions", new Vector2(1040f, 90f), new Color(0.06f, 0.08f, 0.14f, 1f));
            actions.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -255f);
            Button addCurrency = CreateButton(actions.transform, "+100 Currency", new Vector2(-390f, 0f), new Color(0.16f, 0.42f, 0.72f, 1f));
            Button addItem = CreateButton(actions.transform, "+1 Item", new Vector2(-210f, 0f), new Color(0.16f, 0.42f, 0.72f, 1f));
            Button buyItem = CreateButton(actions.transform, "Buy Offer", new Vector2(-30f, 0f), new Color(0.16f, 0.52f, 0.38f, 1f));
            Button addXp = CreateButton(actions.transform, "+25 XP", new Vector2(150f, 0f), new Color(0.48f, 0.28f, 0.64f, 1f));
            Button save = CreateButton(actions.transform, "Save", new Vector2(330f, 0f), new Color(0.3f, 0.32f, 0.38f, 1f));
            Button load = CreateButton(actions.transform, "Load", new Vector2(490f, 0f), new Color(0.3f, 0.32f, 0.38f, 1f));

            GameKitDemoController controller = shell.AddComponent<GameKitDemoController>();
            SerializedObject serialized = new SerializedObject(controller);
            Bind(serialized, "statusLabel", status); Bind(serialized, "eventLogLabel", log);
            Bind(serialized, "addCurrencyButton", addCurrency); Bind(serialized, "addItemButton", addItem); Bind(serialized, "buyItemButton", buyItem); Bind(serialized, "addXpButton", addXp); Bind(serialized, "saveButton", save); Bind(serialized, "loadButton", load);
            Bind(serialized, "inventoryTabButton", inventoryTab); Bind(serialized, "shopTabButton", shopTab); Bind(serialized, "rewardButton", reward); Bind(serialized, "clearLogButton", clearLog);
            Bind(serialized, "inventoryPanel", inventoryPanel); Bind(serialized, "shopPanel", shopPanel); Bind(serialized, "rewardPanel", rewardPanel);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            shopPanel.SetActive(false); rewardPanel.SetActive(false);
        }

        private static GameObject Panel(Transform parent, string name, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color; go.GetComponent<RectTransform>().sizeDelta = size; return go;
        }
        private static Transform Content(Transform parent, string name, Vector2 size, Vector2 position)
        {
            GameObject go = Panel(parent, name, size, new Color(0f, 0f, 0f, 0.12f)); go.GetComponent<RectTransform>().anchoredPosition = position;
            GridLayoutGroup grid = go.AddComponent<GridLayoutGroup>(); grid.cellSize = new Vector2(190f, 60f); grid.spacing = new Vector2(12f, 12f); grid.padding = new RectOffset(12, 12, 12, 12); return go.transform;
        }
        private static TMP_Text CreateText(Transform parent, string value, int size, Vector2 position, Vector2 dimensions, TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(value, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false); TMP_Text text = go.GetComponent<TMP_Text>(); text.text = value; text.fontSize = size; text.color = Color.white; text.alignment = alignment; go.GetComponent<RectTransform>().anchoredPosition = position; go.GetComponent<RectTransform>().sizeDelta = dimensions; return text;
        }
        private static Button CreateButton(Transform parent, string label, Vector2 position, Color color)
        {
            GameObject go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(GameKitInteractiveButton)); go.transform.SetParent(parent, false); go.GetComponent<Image>().color = color; go.GetComponent<RectTransform>().anchoredPosition = position; go.GetComponent<RectTransform>().sizeDelta = new Vector2(155f, 52f); TMP_Text text = CreateText(go.transform, label, 16, Vector2.zero, new Vector2(145f, 46f), TextAlignmentOptions.Center); return go.GetComponent<Button>();
        }
        private static void Bind(SerializedObject serialized, string field, Object value) { serialized.FindProperty(field).objectReferenceValue = value; }
        private static void Set(Object target, string field, Object value) { SerializedObject serialized = new SerializedObject(target); serialized.FindProperty(field).objectReferenceValue = value; serialized.ApplyModifiedPropertiesWithoutUndo(); }
        private static void EnsureFolder(string path) { if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder("Assets/GameKit", "Scenes"); }
        private static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() != null) return; GameObject go = new GameObject("EventSystem"); go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }
    }
}
#endif
