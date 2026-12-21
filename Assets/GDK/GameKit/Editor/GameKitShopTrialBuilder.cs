#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit.Editor
{
    internal static class GameKitShopTrialBuilder
    {
        private const string Output = GameKitAssetScanner.Root + "/ShopTemplates";
        internal const string ScenePath = Output + "/GemShopTrial.unity";
        private const string IconPath = "Assets/GDK/Assets/GUI Kit Casual Game/ResourcesData/Sprite/Shop/shop_icon_gem.png";
        private const string SoundPath = "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/Objects/Coins4.wav";
        private const string EffectPath = "Assets/GDK/Assets/Epic Toon FX/Prefabs/Interactive/Loot/ItemSparkle/ItemSparkleYellow.prefab";
        internal const string DataFolder = "Assets/GameKit/Templates/Data";
        internal const int DemoSaveSlot = 10;

        [MenuItem("Ghomash/GDK/Samples & Demos/Build Gem Shop Trial")]
        private static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Build the shop in Edit Mode.");

            SceneAsset existing = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (existing != null)
            {
                EditorGUIUtility.PingObject(existing);
                return;
            }

            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);
            var sound = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundPath);
            var effect = AssetDatabase.LoadAssetAtPath<GameObject>(EffectPath);
            if (icon == null || sound == null || effect == null || effect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Import the shop gem Sprite, purchase AudioClip and yellow particle prefab before building.");

            if (!AssetDatabase.IsValidFolder("Assets/GameKit")) AssetDatabase.CreateFolder("Assets", "GameKit");
            if (!AssetDatabase.IsValidFolder(GameKitAssetScanner.Root)) AssetDatabase.CreateFolder("Assets/GameKit", "AI");
            if (!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder(GameKitAssetScanner.Root, "ShopTemplates");

            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                BuildContent(icon, sound, effect);
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new InvalidOperationException("Could not save " + ScenePath);
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }

            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath));
        }

        internal static void EnsureDataFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/GameKit/Templates"))
                AssetDatabase.CreateFolder("Assets/GameKit", "Templates");
            if (!AssetDatabase.IsValidFolder(DataFolder))
                AssetDatabase.CreateFolder("Assets/GameKit/Templates", "Data");
        }

        internal static ItemDefinition EnsureItemDefinition(Sprite icon)
        {
            EnsureDataFolder();
            string path = DataFolder + "/TrialGem.asset";
            ItemDefinition definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }
            definition.id = "shop-trial.gem";
            definition.displayNameKey = "Trial Gem";
            definition.descriptionKey = "Reward currency for the Shop Trial demo.";
            definition.category = "trial";
            definition.icon = icon;
            definition.maxStack = 99;
            definition.rarity = 1;
            EditorUtility.SetDirty(definition);
            return definition;
        }

        internal static WheelDefinition EnsureWheelDefinition()
        {
            EnsureDataFolder();
            string path = DataFolder + "/TrialWheel.asset";
            WheelDefinition definition = AssetDatabase.LoadAssetAtPath<WheelDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<WheelDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }
            definition.id = "trial.wheel";
            definition.freeSpinsPerDay = 1;
            definition.rewards = new List<WeightedReward>
            {
                new WeightedReward
                {
                    reward = new Reward { type = RewardType.Item, id = "shop-trial.gem", amount = 1 },
                    weight = 1f
                }
            };
            EditorUtility.SetDirty(definition);
            return definition;
        }

        internal static ChestDefinition EnsureChestDefinition()
        {
            EnsureDataFolder();
            string path = DataFolder + "/TrialChest.asset";
            ChestDefinition definition = AssetDatabase.LoadAssetAtPath<ChestDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<ChestDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }
            definition.id = "trial.chest";
            definition.rolls = 1;
            definition.rewards = new List<WeightedReward>
            {
                new WeightedReward
                {
                    reward = new Reward { type = RewardType.Currency, id = "shop-trial.coins", amount = 30 },
                    weight = 1f
                }
            };
            EditorUtility.SetDirty(definition);
            return definition;
        }

        /// <summary>Builds the full Shop Trial layout in the active additive scene. It never writes a scene file.</summary>
        internal static GameObject BuildContent(Sprite icon, AudioClip sound, GameObject effect)
        {
            if (icon == null) throw new InvalidOperationException("Shop icon Sprite is missing.");
            if (sound == null) throw new InvalidOperationException("Purchase AudioClip is missing.");
            if (effect == null || effect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Purchase effect prefab must contain a ParticleSystem.");

            ItemDefinition itemDefinition = EnsureItemDefinition(icon);
            WheelDefinition wheelDefinition = EnsureWheelDefinition();
            ChestDefinition chestDefinition = EnsureChestDefinition();
            AssetDatabase.SaveAssets();

            var root = new GameObject("GDK Gem Shop");
            ShopTrial trial = root.AddComponent<ShopTrial>();
            trial.Configure(icon, sound, effect);
            root.AddComponent<RewardGrantService>();
            root.AddComponent<WheelSystem>();
            root.AddComponent<ChestSystem>();
            root.AddComponent<XpSystem>();
            root.AddComponent<EnergySystem>();
            SaveSystem save = root.AddComponent<SaveSystem>();
            SerializedObject saveObject = new SerializedObject(save);
            saveObject.FindProperty("defaultSlot").intValue = DemoSaveSlot;
            saveObject.ApplyModifiedPropertiesWithoutUndo();

            InventorySystem inventory = root.GetComponent<InventorySystem>();
            SerializedObject inventoryObject = new SerializedObject(inventory);
            SerializedProperty definitions = inventoryObject.FindProperty("itemDefinitions");
            definitions.arraySize = 1;
            definitions.GetArrayElementAtIndex(0).objectReferenceValue = itemDefinition;
            inventoryObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject trialObject = new SerializedObject(trial);
            trialObject.FindProperty("wheelDefinition").objectReferenceValue = wheelDefinition;
            trialObject.FindProperty("chestDefinition").objectReferenceValue = chestDefinition;
            SerializedProperty starter = trialObject.FindProperty("starter");
            starter.FindPropertyRelative("id").stringValue = "trial.starter";
            starter.FindPropertyRelative("itemId").stringValue = "shop-trial.gem";
            starter.FindPropertyRelative("currencyId").stringValue = "shop-trial.coins";
            starter.FindPropertyRelative("itemAmount").intValue = 1;
            starter.FindPropertyRelative("price").longValue = 60;
            starter.FindPropertyRelative("oneTime").boolValue = true;
            starter.FindPropertyRelative("maxPurchases").intValue = 0;
            SerializedProperty refill = trialObject.FindProperty("refill");
            refill.FindPropertyRelative("id").stringValue = "trial.refill";
            refill.FindPropertyRelative("itemId").stringValue = "shop-trial.gem";
            refill.FindPropertyRelative("currencyId").stringValue = "shop-trial.coins";
            refill.FindPropertyRelative("itemAmount").intValue = 1;
            refill.FindPropertyRelative("price").longValue = 50;
            refill.FindPropertyRelative("oneTime").boolValue = false;
            refill.FindPropertyRelative("maxPurchases").intValue = 0;
            trialObject.ApplyModifiedPropertiesWithoutUndo();

            var product = new GameObject("Gem display");
            product.transform.SetParent(root.transform, false);
            product.AddComponent<SpriteRenderer>().sprite = icon;

            var view = new GameObject("Shop Camera");
            view.transform.SetParent(root.transform, false);
            view.transform.localPosition = new Vector3(0, 0, -10);
            Camera camera = view.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(2, icon.bounds.extents.y * 2);
            view.AddComponent<AudioListener>();
            return root;
        }
    }
}
#endif
