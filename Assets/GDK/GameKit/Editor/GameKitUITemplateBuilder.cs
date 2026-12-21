#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit.Editor
{
    public static class GameKitUITemplateBuilder
    {
        private const string Root = "Assets/GameKit/UI/Templates";
        [MenuItem("Ghomash/GDK/Templates/UI/Create Functional UI Templates")]
        public static void CreateFunctionalTemplates()
        {
            EnsureFolder("Assets/GDK/GameKit/UI");
            EnsureFolder(Root);
            CreateCurrency();
            CreateInventory();
            CreateShop();
            CreateReward();
            AssetDatabase.SaveAssets();
            GameKitTemplateDocumentationBuilder.SyncUiTemplates();
            GameKitTemplateDocumentationBuilder.ExportTemplateManifest();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("GDK UI Templates", "Currency, Inventory, Shop and Reward templates were created.", "OK");
        }

        private static void CreateCurrency()
        {
            GameObject root = RootObject("CurrencyHudTemplate");
            root.AddComponent<HorizontalLayoutGroup>();
            root.AddComponent<GameKitCurrencyHudTemplate>();
            Save(root, "CurrencyHudTemplate");
        }
        private static void CreateInventory()
        {
            GameObject root = RootObject("InventoryScreenTemplate");
            root.AddComponent<VerticalLayoutGroup>();
            root.AddComponent<GameKitInventoryTemplate>();
            Save(root, "InventoryScreenTemplate");
        }
        private static void CreateShop()
        {
            GameObject root = RootObject("ShopScreenTemplate");
            root.AddComponent<VerticalLayoutGroup>();
            root.AddComponent<GameKitShopTemplate>();
            Save(root, "ShopScreenTemplate");
        }
        private static void CreateReward()
        {
            GameObject root = RootObject("RewardPopupTemplate");
            root.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.14f, 0.98f);
            root.AddComponent<GameKitRewardPopupTemplate>();
            Save(root, "RewardPopupTemplate");
        }
        private static GameObject RootObject(string name)
        {
            GameObject root = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            RectTransform rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(720f, 480f);
            return root;
        }
        private static void Save(GameObject root, string name)
        {
            string path = Root + "/" + name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace("\\", "/");
            string folder = Path.GetFileName(path);
            AssetDatabase.CreateFolder(parent, folder);
        }
    }
}
#endif
