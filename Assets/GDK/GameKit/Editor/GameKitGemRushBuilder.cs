#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace Ghomash.GameKit.Editor
{
    internal static class GameKitGemRushBuilder
    {
        internal const string ScenePath = "Assets/GameKit/Scenes/GemRush.unity";
        internal const float DefaultRoundSeconds = 30f;
        internal const float DefaultGemLifetime = 1.1f;
        internal const float DefaultSpawnInterval = 0.65f;
        internal const int DefaultMaxLives = 3;
        private const string SpriteRoot = "Assets/GDK/Assets/GUI Kit Casual Game/ResourcesData/Sprite";
        private const string BackgroundPath = SpriteRoot + "/Lobby/lobby_bg.png";
        private const string CellPath = SpriteRoot + "/Common/common_white_box.png";
        private const string DimPath = SpriteRoot + "/Common/common_dimed.png";
        private const string ButtonPath = SpriteRoot + "/Common/button_green.png";
        private const string ClipPath = "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/Objects/Coins4.wav";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private static readonly string[] GemPaths =
        {
            SpriteRoot + "/Shop/shop_img_gem_0.png",
            SpriteRoot + "/Shop/shop_img_gem_1.png",
            SpriteRoot + "/Shop/shop_img_gem_2.png",
            SpriteRoot + "/Shop/shop_img_gem_3.png",
            SpriteRoot + "/Shop/shop_img_gem_4.png"
        };

        internal static Sprite[] LoadDefaultGemSprites()
        {
            var gems = new List<Sprite>();
            for (int i = 0; i < GemPaths.Length; i++)
            {
                Sprite gem = Load<Sprite>(GemPaths[i]);
                if (gem != null) gems.Add(gem);
            }
            return gems.ToArray();
        }

        [MenuItem("Ghomash/GDK/Samples & Demos/Mini Games/Build Gem Rush")]
        private static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Build Gem Rush in Edit Mode.");

            Sprite background = Load<Sprite>(BackgroundPath);
            Sprite cell = Load<Sprite>(CellPath);
            Sprite dim = Load<Sprite>(DimPath);
            Sprite buttonSprite = Load<Sprite>(ButtonPath);
            AudioClip clip = Load<AudioClip>(ClipPath);
            TMP_FontAsset font = Load<TMP_FontAsset>(FontPath);
            if (background == null || cell == null || dim == null || buttonSprite == null || clip == null)
                throw new InvalidOperationException("Import the GUI Kit sprites and the coin sound before building.");

            var gems = new List<Sprite>();
            for (int i = 0; i < GemPaths.Length; i++)
            {
                Sprite gem = Load<Sprite>(GemPaths[i]);
                if (gem == null) throw new InvalidOperationException("Missing gem Sprite: " + GemPaths[i]);
                gems.Add(gem);
            }

            EnsureFolder("Assets/GameKit", "Scenes");

            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                BuildContent(gems.ToArray(), clip, DefaultRoundSeconds, DefaultGemLifetime, DefaultSpawnInterval, DefaultMaxLives,
                    background, cell, dim, buttonSprite, font);
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new InvalidOperationException("Could not save " + ScenePath);
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath));
            Debug.Log("Gem Rush built at " + ScenePath);
        }

        /// <summary>Builds the full Gem Rush layout in the active additive scene. It never writes a scene file.</summary>
        internal static GameObject BuildContent(Sprite[] gems, AudioClip collectClip,
            float roundSeconds, float gemLifetime, float spawnInterval, int maxLives,
            Sprite background = null, Sprite cell = null, Sprite dim = null, Sprite buttonSprite = null, TMP_FontAsset font = null)
        {
            if (gems == null || gems.Length == 0 || gems[0] == null)
                throw new InvalidOperationException("Gem Rush needs at least one gem Sprite.");
            if (background == null) background = Load<Sprite>(BackgroundPath);
            if (cell == null) cell = Load<Sprite>(CellPath);
            if (dim == null) dim = Load<Sprite>(DimPath);
            if (buttonSprite == null) buttonSprite = Load<Sprite>(ButtonPath);
            if (font == null) font = Load<TMP_FontAsset>(FontPath);
            if (background == null || cell == null || dim == null || buttonSprite == null)
                throw new InvalidOperationException("Missing GUI Kit sprites required by the Gem Rush layout.");

            var gameObject = new GameObject("GDK Gem Rush");
            var game = gameObject.AddComponent<GemRushGame>();
            var audio = gameObject.AddComponent<AudioManager>();

            var viewObject = new GameObject("Main Camera");
            viewObject.tag = "MainCamera";
            viewObject.transform.SetParent(gameObject.transform, false);
            viewObject.transform.localPosition = new Vector3(0, 0, -10);
            Camera camera = viewObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.07f, 0.13f, 1f);
            camera.orthographic = true;
            viewObject.AddComponent<AudioListener>();

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(gameObject.transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            Image backgroundImage = AddImage("Background", canvasObject.transform, background, Color.white, false);
            Stretch(backgroundImage.gameObject);

            AddText("Title", canvasObject.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -230),
                new Vector2(900, 100), "Gem Rush", 76, Color.white, TextAlignmentOptions.Center, font);

            Image scoreBox = AddImage("Score Box", canvasObject.transform, cell, new Color(1f, 1f, 1f, 0.14f), false);
            Place(scoreBox.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -40), new Vector2(320, 130));
            TMP_Text scoreText = AddText("Score", scoreBox.transform, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero,
                Vector2.zero, "0", 60, Color.white, TextAlignmentOptions.Center, font);
            Stretch(scoreText.gameObject);

            Image timerBox = AddImage("Timer Box", canvasObject.transform, cell, new Color(1f, 1f, 1f, 0.14f), false);
            Place(timerBox.gameObject, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(300, 130));
            TMP_Text timerText = AddText("Timer", timerBox.transform, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero,
                Vector2.zero, "30s", 60, Color.white, TextAlignmentOptions.Center, font);
            Stretch(timerText.gameObject);

            Image livesBox = AddImage("Lives Box", canvasObject.transform, cell, new Color(1f, 1f, 1f, 0.14f), false);
            Place(livesBox.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -40), new Vector2(320, 130));
            TMP_Text livesText = AddText("Lives", livesBox.transform, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero,
                Vector2.zero, "Lives: 3", 44, Color.white, TextAlignmentOptions.Center, font);
            Stretch(livesText.gameObject);

            Image backdrop = AddImage("Board Backdrop", canvasObject.transform, cell, new Color(0.04f, 0.07f, 0.13f, 0.62f), false);
            Place(backdrop.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1010, 1010));

            var boardObject = new GameObject("Board", typeof(RectTransform));
            boardObject.transform.SetParent(canvasObject.transform, false);
            Place(boardObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960, 960));

            var slots = new List<GemRushSlot>();
            float[] offsets = { 310f, 0f, -310f };
            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 3; column++)
                {
                    string name = "Slot " + (row * 3 + column);
                    Image slotImage = AddImage(name, boardObject.transform, cell, new Color(1f, 1f, 1f, 0.10f), true);
                    Place(slotImage.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(offsets[column], offsets[row]), new Vector2(280, 280));

                    Image gem = AddImage("Gem", slotImage.transform, gems[0], Color.white, false);
                    Stretch(gem.gameObject, 18f);
                    gem.preserveAspect = true;
                    gem.enabled = false;

                    GemRushSlot slot = slotImage.gameObject.AddComponent<GemRushSlot>();
                    slot.Gem = gem;
                    slots.Add(slot);
                }
            }

            AddText("Hint", canvasObject.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 60),
                new Vector2(940, 70), "Tap each gem before it fades. Three misses end the round.", 32,
                new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Center, font);

            var panelObject = new GameObject("Result Panel", typeof(RectTransform));
            panelObject.transform.SetParent(canvasObject.transform, false);
            Stretch(panelObject);
            Image dimImage = panelObject.AddComponent<Image>();
            dimImage.sprite = dim;
            dimImage.color = new Color(1f, 1f, 1f, 0.92f);
            dimImage.raycastTarget = true;

            Image card = AddImage("Card", panelObject.transform, cell, Color.white, false);
            Place(card.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840, 720));

            AddText("Card Title", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -110),
                new Vector2(760, 100), "Round over", 68, new Color(0.11f, 0.16f, 0.25f), TextAlignmentOptions.Center, font);

            TMP_Text resultText = AddText("Result", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, 30), new Vector2(760, 320), "Score 0\nBest 0", 52, new Color(0.16f, 0.22f, 0.32f),
                TextAlignmentOptions.Center, font);
            resultText.textWrappingMode = TextWrappingModes.Normal;

            Image playAgain = AddImage("Play Again", card.transform, buttonSprite, Color.white, true);
            Place(playAgain.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 100), new Vector2(480, 150));
            Button button = playAgain.gameObject.AddComponent<Button>();
            button.targetGraphic = playAgain;
            AddText("Label", playAgain.transform, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero,
                "Play again", 46, Color.white, TextAlignmentOptions.Center, font);
            UnityEventTools.AddVoidPersistentListener(button.onClick, game.Restart);

            panelObject.SetActive(false);

            var serialized = new SerializedObject(game);
            SerializedProperty slotProperty = serialized.FindProperty("slots");
            slotProperty.arraySize = slots.Count;
            for (int i = 0; i < slots.Count; i++)
                slotProperty.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];

            SerializedProperty spriteProperty = serialized.FindProperty("gemSprites");
            spriteProperty.arraySize = gems.Length;
            for (int i = 0; i < gems.Length; i++)
                spriteProperty.GetArrayElementAtIndex(i).objectReferenceValue = gems[i];

            serialized.FindProperty("scoreText").objectReferenceValue = scoreText;
            serialized.FindProperty("timerText").objectReferenceValue = timerText;
            serialized.FindProperty("livesText").objectReferenceValue = livesText;
            serialized.FindProperty("resultPanel").objectReferenceValue = panelObject;
            serialized.FindProperty("resultText").objectReferenceValue = resultText;
            serialized.FindProperty("audioManager").objectReferenceValue = audio;
            serialized.FindProperty("collectClip").objectReferenceValue = collectClip;
            serialized.FindProperty("roundSeconds").floatValue = roundSeconds;
            serialized.FindProperty("gemLifetime").floatValue = gemLifetime;
            serialized.FindProperty("spawnInterval").floatValue = spawnInterval;
            serialized.FindProperty("maxLives").intValue = maxLives;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return gameObject;
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent)) AssetDatabase.CreateFolder("Assets", "GameKit");
            if (!AssetDatabase.IsValidFolder(parent + "/" + child)) AssetDatabase.CreateFolder(parent, child);
        }

        private static Image AddImage(string name, Transform parent, Sprite sprite, Color color, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private static TMP_Text AddText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 position,
            Vector2 size, string value, float fontSize, Color color, TextAlignmentOptions alignment, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), position, size);
            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            if (font != null) text.font = font;
            return text;
        }

        private static RectTransform Place(GameObject go, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            RectTransform rect = go.GetComponent<RectTransform>();
            if (rect == null) rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform Stretch(GameObject go, float margin = 0f)
        {
            RectTransform rect = Place(go, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rect.offsetMin = new Vector2(margin, margin);
            rect.offsetMax = new Vector2(-margin, -margin);
            return rect;
        }
    }
}
#endif
