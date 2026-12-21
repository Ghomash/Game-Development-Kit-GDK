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
    public static class GameKitRuneCascadeBuilder
    {
        internal const string ScenePath = "Assets/GameKit/Scenes/RuneCascade.unity";
        internal const int DemoSaveSlot = 12;
        internal const int DefaultSize = 7;
        internal const int DefaultStartingMoves = 15;
        internal const int DefaultTargetScore = 300;
        internal const int DefaultWinReward = 40;
        internal const float DefaultCellPitch = 142f;
        internal const float CellSize = 130f;

        private const string SpriteRoot = "Assets/GDK/Assets/GUI Kit Casual Game/ResourcesData/Sprite";
        private const string BackgroundPath = SpriteRoot + "/Play/play_bg_forest.png";
        private const string GlowPath = SpriteRoot + "/RuneFuse/fusion_bg_glow.png";
        private const string PanelPath = SpriteRoot + "/Popup/popup_bg.png";
        private const string BoxPath = SpriteRoot + "/Common/common_white_box.png";
        private const string DimPath = SpriteRoot + "/Common/common_dimed.png";
        private const string RibbonPath = SpriteRoot + "/Common/ribbon_bg_yellow.png";
        private const string ButtonGreenPath = SpriteRoot + "/Common/button_green.png";
        private const string ButtonYellowPath = SpriteRoot + "/Common/button_yellow.png";
        private const string GoldIconPath = SpriteRoot + "/Common/reward_icon_gold.png";
        private const string TimeIconPath = SpriteRoot + "/Common/time_icon.png";
        private const string StarIconPath = SpriteRoot + "/Play_Continue_Pause_Result/result_star_large.png";

        private static readonly string[] RunePaths =
        {
            SpriteRoot + "/RuneFuse/rune_sample_1.png",
            SpriteRoot + "/RuneFuse/rune_sample_6.png",
            SpriteRoot + "/RuneFuse/rune_sample_12.png",
            SpriteRoot + "/RuneFuse/rune_sample_15.png",
            SpriteRoot + "/RuneFuse/rune_sample_19.png"
        };

        private const string ClipRoot = "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples";
        private const string PopClipPath = ClipRoot + "/ApplicationUX/Pop1.wav";
        private const string CascadeClipPath = ClipRoot + "/Objects/Coins4.wav";
        private const string MissClipPath = ClipRoot + "/ApplicationUX/Beep3.wav";
        private const string WinClipPath = ClipRoot + "/ApplicationUX/Award1.wav";

        private const string EffectRoot = "Assets/GDK/Assets/Epic Toon FX/Prefabs/Interactive";
        private const string PopEffectPath = EffectRoot + "/Stars/StarPoof.prefab";
        private const string CascadeEffectPath = EffectRoot + "/Sparkle/SparkleArea/SparkleAreaYellow.prefab";
        private const string WinEffectPath = EffectRoot + "/Stars/StarExplosion.prefab";
        private const string WinCoinsEffectPath = EffectRoot + "/Money/MoneyCoinFountain.prefab";
        private const string ClaimEffectPath = EffectRoot + "/Money/MoneyCoinBlast.prefab";

        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        internal const string DataFolder = "Assets/GameKit/Templates/Data";
        internal const string MissionAssetPath = DataFolder + "/RuneCascadeMission.asset";
        internal const string AchievementAssetPath = DataFolder + "/RuneCascadeAchievement.asset";

        internal static Sprite[] LoadDefaultRuneSprites()
        {
            var sprites = new List<Sprite>();
            for (int i = 0; i < RunePaths.Length; i++)
            {
                Sprite rune = Load<Sprite>(RunePaths[i]);
                if (rune != null) sprites.Add(rune);
            }
            return sprites.ToArray();
        }

        [MenuItem("Ghomash/GDK/Samples & Demos/Mini Games/Build Rune Cascade")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Build Rune Cascade in Edit Mode.");

            EnsureFolder("Assets/GameKit", "Scenes");
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                BuildContent(DefaultSize, DefaultStartingMoves, DefaultTargetScore, DefaultWinReward, DefaultCellPitch);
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
            Debug.Log("Rune Cascade built at " + ScenePath);
        }

        private static void EnsureDataFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/GameKit"))
                AssetDatabase.CreateFolder("Assets", "GameKit");
            if (!AssetDatabase.IsValidFolder("Assets/GameKit/Templates"))
                AssetDatabase.CreateFolder("Assets/GameKit", "Templates");
            if (!AssetDatabase.IsValidFolder(DataFolder))
                AssetDatabase.CreateFolder("Assets/GameKit/Templates", "Data");
        }

        internal static MissionDefinition EnsureMissionDefinition()
        {
            EnsureDataFolder();
            MissionDefinition definition = AssetDatabase.LoadAssetAtPath<MissionDefinition>(MissionAssetPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<MissionDefinition>();
                AssetDatabase.CreateAsset(definition, MissionAssetPath);
            }
            definition.id = RuneCascadeGame.MissionId;
            definition.titleKey = "Clear 30 runes";
            definition.target = RuneCascadeGame.MissionTarget;
            definition.reward = new Reward { type = RewardType.Currency, id = RuneCascadeGame.CurrencyId, amount = 50 };
            EditorUtility.SetDirty(definition);
            return definition;
        }

        internal static AchievementDefinition EnsureAchievementDefinition()
        {
            EnsureDataFolder();
            AchievementDefinition definition = AssetDatabase.LoadAssetAtPath<AchievementDefinition>(AchievementAssetPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<AchievementDefinition>();
                AssetDatabase.CreateAsset(definition, AchievementAssetPath);
            }
            definition.id = RuneCascadeGame.AchievementId;
            definition.titleKey = "First Rune Cascade win";
            definition.reward = new Reward { type = RewardType.Currency, id = RuneCascadeGame.CurrencyId, amount = 20 };
            EditorUtility.SetDirty(definition);
            return definition;
        }

        /// <summary>Builds the full Rune Cascade layout in the active additive scene.</summary>
        internal static GameObject BuildContent(int size = DefaultSize, int startingMoves = DefaultStartingMoves,
            int targetScore = DefaultTargetScore, int winReward = DefaultWinReward, float cellPitch = DefaultCellPitch)
        {
            if (size < 4 || size > 9)
                throw new InvalidOperationException("Rune Cascade supports a board size between 4 and 9.");
            if (startingMoves < 1 || targetScore < 1 || winReward < 1)
                throw new InvalidOperationException("Rune Cascade rules must be positive.");

            Sprite background = Load<Sprite>(BackgroundPath);
            Sprite glow = Load<Sprite>(GlowPath);
            Sprite panel = Load<Sprite>(PanelPath);
            Sprite box = Load<Sprite>(BoxPath);
            Sprite dim = Load<Sprite>(DimPath);
            Sprite ribbon = Load<Sprite>(RibbonPath);
            Sprite buttonGreen = Load<Sprite>(ButtonGreenPath);
            Sprite buttonYellow = Load<Sprite>(ButtonYellowPath);
            Sprite goldIcon = Load<Sprite>(GoldIconPath);
            Sprite timeIcon = Load<Sprite>(TimeIconPath);
            Sprite starIcon = Load<Sprite>(StarIconPath);
            AudioClip popClip = Load<AudioClip>(PopClipPath);
            AudioClip cascadeClip = Load<AudioClip>(CascadeClipPath);
            AudioClip missClip = Load<AudioClip>(MissClipPath);
            AudioClip winClip = Load<AudioClip>(WinClipPath);
            GameObject popEffect = Load<GameObject>(PopEffectPath);
            GameObject cascadeEffect = Load<GameObject>(CascadeEffectPath);
            GameObject winEffect = Load<GameObject>(WinEffectPath);
            GameObject winCoinsEffect = Load<GameObject>(WinCoinsEffectPath);
            GameObject claimEffect = Load<GameObject>(ClaimEffectPath);
            TMP_FontAsset font = Load<TMP_FontAsset>(FontPath);

            if (background == null || glow == null || panel == null || box == null || dim == null || ribbon == null
                || buttonGreen == null || buttonYellow == null || goldIcon == null || timeIcon == null || starIcon == null)
                throw new InvalidOperationException("Missing GUI Kit sprites required by the Rune Cascade layout.");
            if (popClip == null || cascadeClip == null || missClip == null || winClip == null)
                throw new InvalidOperationException("Missing Rune Cascade audio clips under " + ClipRoot + ".");
            if (popEffect == null || popEffect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Missing Rune Cascade pop effect prefab: " + PopEffectPath);
            if (cascadeEffect == null || cascadeEffect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Missing Rune Cascade cascade effect prefab: " + CascadeEffectPath);
            if (winEffect == null || winEffect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Missing Rune Cascade win effect prefab: " + WinEffectPath);
            if (winCoinsEffect == null || winCoinsEffect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Missing Rune Cascade win coins effect prefab: " + WinCoinsEffectPath);
            if (claimEffect == null || claimEffect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Missing Rune Cascade claim effect prefab: " + ClaimEffectPath);
            if (font == null)
                throw new InvalidOperationException("Missing TMP font: " + FontPath);

            var runeSprites = new Sprite[RunePaths.Length];
            for (int i = 0; i < RunePaths.Length; i++)
            {
                runeSprites[i] = Load<Sprite>(RunePaths[i]);
                if (runeSprites[i] == null) throw new InvalidOperationException("Missing rune Sprite: " + RunePaths[i]);
            }

            MissionDefinition mission = EnsureMissionDefinition();
            AchievementDefinition achievement = EnsureAchievementDefinition();
            AssetDatabase.SaveAssets();

            int cellCount = size * size;
            if (runeSprites.Length > cellCount) throw new InvalidOperationException("Board has fewer cells than rune types.");

            var root = new GameObject("GDK Rune Cascade");
            var audio = root.AddComponent<AudioManager>();
            var feedback = root.AddComponent<FeedbackManager>();
            root.AddComponent<FeelService>();
            var currency = root.AddComponent<CurrencySystem>();
            var save = root.AddComponent<SaveSystem>();
            root.AddComponent<RewardGrantService>();
            var missions = root.AddComponent<MissionSystem>();
            var achievements = root.AddComponent<AchievementSystem>();
            root.AddComponent<AnalyticsService>();
            var game = root.AddComponent<RuneCascadeGame>();

            SerializedObject saveObject = new SerializedObject(save);
            saveObject.FindProperty("defaultSlot").intValue = DemoSaveSlot;
            saveObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject missionObject = new SerializedObject(missions);
            SerializedProperty missionDefinitions = missionObject.FindProperty("definitions");
            missionDefinitions.arraySize = 1;
            missionDefinitions.GetArrayElementAtIndex(0).objectReferenceValue = mission;
            missionObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject achievementObject = new SerializedObject(achievements);
            SerializedProperty achievementDefinitions = achievementObject.FindProperty("definitions");
            achievementDefinitions.arraySize = 1;
            achievementDefinitions.GetArrayElementAtIndex(0).objectReferenceValue = achievement;
            achievementObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject currencyObject = new SerializedObject(currency);
            SerializedProperty starting = currencyObject.FindProperty("startingBalances");
            starting.arraySize = 1;
            starting.GetArrayElementAtIndex(0).FindPropertyRelative("id").stringValue = RuneCascadeGame.CurrencyId;
            starting.GetArrayElementAtIndex(0).FindPropertyRelative("amount").longValue = 0;
            currencyObject.ApplyModifiedPropertiesWithoutUndo();

            var viewObject = new GameObject("Main Camera");
            viewObject.tag = "MainCamera";
            viewObject.transform.SetParent(root.transform, false);
            viewObject.transform.localPosition = new Vector3(0, 0, -10);
            Camera camera = viewObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.07f, 0.13f, 1f);
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            viewObject.AddComponent<AudioListener>();

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(root.transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            // Screen Space - Camera keeps UI and Epic Toon FX particles on the same camera so bursts
            // spawned slightly in front of the UI plane render on top of the board.
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 10f;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            Transform canvasTransform = canvasObject.transform;

            // Background (cover crop, no stretching)
            Image backgroundImage = AddImage("Background", canvasTransform, background, Color.white, false);
            Stretch(backgroundImage.gameObject);
            AspectRatioFitter fitter = backgroundImage.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 16f / 9f;

            Image shade = AddImage("Shade", canvasTransform, box, new Color(0.03f, 0.05f, 0.12f, 0.42f), false, Image.Type.Sliced);
            Stretch(shade.gameObject);

            // Soft arcane glow behind the board
            Image boardGlow = AddImage("Board Glow", canvasTransform, glow, new Color(1f, 1f, 1f, 0.5f), false);
            Place(boardGlow.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, -10), new Vector2(1120, 1120));
            boardGlow.preserveAspect = true;

            Image backdrop = AddImage("Board Backdrop", canvasTransform, panel, new Color(0.94f, 0.96f, 1f, 0.97f), false, Image.Type.Sliced);
            Place(backdrop.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, -10), new Vector2(1040, 1040));

            float boardExtent = size * cellPitch;
            var boardObject = new GameObject("Board", typeof(RectTransform));
            boardObject.transform.SetParent(canvasTransform, false);
            Place(boardObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, -10), new Vector2(boardExtent, boardExtent));

            var runes = new List<RuneCascadeRune>();
            float half = (size - 1) * 0.5f;
            for (int row = 0; row < size; row++)
            {
                for (int col = 0; col < size; col++)
                {
                    float x = (col - half) * cellPitch;
                    float y = (half - row) * cellPitch;
                    var cellObject = new GameObject("Rune r" + row + " c" + col, typeof(RectTransform));
                    cellObject.transform.SetParent(boardObject.transform, false);
                    Place(cellObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(x, y), new Vector2(CellSize, CellSize));

                    Image tile = AddImage("Tile", cellObject.transform, box, new Color(0.45f, 0.38f, 0.68f, 1f), true, Image.Type.Sliced);
                    Stretch(tile.gameObject);

                    Image face = AddImage("Rune", cellObject.transform, runeSprites[0], Color.white, false);
                    Place(face.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(0, 2), new Vector2(CellSize - 24f, CellSize - 24f));
                    face.preserveAspect = true;

                    RuneCascadeRune rune = cellObject.AddComponent<RuneCascadeRune>();
                    SerializedObject runeObject = new SerializedObject(rune);
                    runeObject.FindProperty("tileImage").objectReferenceValue = tile;
                    runeObject.FindProperty("runeImage").objectReferenceValue = face;
                    runeObject.ApplyModifiedPropertiesWithoutUndo();
                    runes.Add(rune);
                }
            }

            // Top bar
            Image topBar = AddImage("Top Bar", canvasTransform, panel, Color.white, false, Image.Type.Sliced);
            Place(topBar.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(-48, 128));

            Image coinIcon = AddImage("Coin Icon", topBar.transform, goldIcon, Color.white, false);
            Place(coinIcon.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(76, 80));
            coinIcon.preserveAspect = true;
            TMP_Text coinText = AddText("Coin Amount", topBar.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(112, 0), new Vector2(170, 80), "0", 46, Color.white, TextAlignmentOptions.MidlineLeft, font);

            Image scoreIcon = AddImage("Score Icon", topBar.transform, starIcon, Color.white, false);
            Place(scoreIcon.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-176, 0), new Vector2(72, 72));
            scoreIcon.preserveAspect = true;
            TMP_Text scoreText = AddText("Score", topBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f),
                new Vector2(-128, 0), new Vector2(280, 80), "Score 0", 44, Color.white, TextAlignmentOptions.MidlineLeft, font);

            Image movesIcon = AddImage("Moves Icon", topBar.transform, timeIcon, Color.white, false);
            Place(movesIcon.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-244, 0), new Vector2(58, 66));
            movesIcon.preserveAspect = true;
            TMP_Text movesText = AddText("Moves", topBar.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                new Vector2(-24, 0), new Vector2(212, 80), "Moves " + startingMoves, 44, Color.white, TextAlignmentOptions.MidlineRight, font);

            // Title ribbon and side chips
            Image titleRibbon = AddImage("Title Ribbon", canvasTransform, ribbon, Color.white, false, Image.Type.Sliced);
            Place(titleRibbon.gameObject, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -168), new Vector2(580, 104));
            TMP_Text titleText = AddText("Title", titleRibbon.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                "Rune Cascade", 54, Color.white, TextAlignmentOptions.Center, font, FontStyles.Bold);
            Stretch(titleText.gameObject, 6f);

            TMP_Text targetText = AddText("Target", canvasTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(30, -186), new Vector2(260, 70), "Target " + targetScore, 34, Color.white, TextAlignmentOptions.MidlineLeft, font);
            TMP_Text bestText = AddText("Best", canvasTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-30, -186), new Vector2(240, 70), "Best -", 34, Color.white, TextAlignmentOptions.MidlineRight, font);

            // Bottom mission bar and status line
            Image missionBar = AddImage("Mission Bar", canvasTransform, panel, Color.white, false, Image.Type.Sliced);
            Place(missionBar.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(990, 104));
            TMP_Text missionText = AddText("Mission Text", missionBar.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                "Mission: Clear " + RuneCascadeGame.MissionTarget + " runes  (0/" + RuneCascadeGame.MissionTarget + ")", 34, Color.white, TextAlignmentOptions.Center, font);
            Stretch(missionText.gameObject, 12f);

            TMP_Text statusText = AddText("Status", canvasTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 52), new Vector2(960, 70), "Tap a matching rune group", 32, new Color(1f, 1f, 1f, 0.92f), TextAlignmentOptions.Center, font);

            // Result panel
            var panelObject = new GameObject("Result Panel", typeof(RectTransform));
            panelObject.transform.SetParent(canvasTransform, false);
            Stretch(panelObject);
            Image dimImage = panelObject.AddComponent<Image>();
            dimImage.sprite = dim;
            dimImage.type = Image.Type.Sliced;
            dimImage.color = new Color(0.02f, 0.03f, 0.08f, 0.86f);
            dimImage.raycastTarget = true;

            Image resultCard = AddImage("Card", panelObject.transform, panel, Color.white, false, Image.Type.Sliced);
            Place(resultCard.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880, 920));

            TMP_Text resultTitleText = AddText("Result Title", resultCard.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -64), new Vector2(800, 100), "Cascade Complete!", 58, Color.white, TextAlignmentOptions.Center, font, FontStyles.Bold);
            TMP_Text resultText = AddText("Result Text", resultCard.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -176), new Vector2(780, 240), "Score: 0\nTarget: " + targetScore + "\nBest: -\nBest cascade: x1", 42,
                new Color(1f, 1f, 1f, 0.95f), TextAlignmentOptions.Center, font);
            resultText.textWrappingMode = TextWrappingModes.Normal;

            var rewardRow = new GameObject("Reward Row", typeof(RectTransform));
            rewardRow.transform.SetParent(resultCard.transform, false);
            Place(rewardRow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(700, 100));
            Image rewardIcon = AddImage("Reward Icon", rewardRow.transform, goldIcon, Color.white, false);
            Place(rewardIcon.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-210, 0), new Vector2(84, 88));
            rewardIcon.preserveAspect = true;
            TMP_Text rewardText = AddText("Reward Text", rewardRow.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f),
                new Vector2(-150, 0), new Vector2(560, 90), "+" + winReward + " Rune Coins", 40,
                new Color(1f, 0.92f, 0.45f, 1f), TextAlignmentOptions.MidlineLeft, font);

            Image claimImage = AddImage("Claim Button", resultCard.transform, buttonYellow, Color.white, true, Image.Type.Sliced);
            Place(claimImage.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 190), new Vector2(480, 110));
            Button claimButton = claimImage.gameObject.AddComponent<Button>();
            claimButton.targetGraphic = claimImage;
            TMP_Text claimButtonLabel = AddText("Label", claimImage.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                "Claim +50", 42, Color.white, TextAlignmentOptions.Center, font);
            Stretch(claimButtonLabel.gameObject, 6f);
            UnityEventTools.AddVoidPersistentListener(claimButton.onClick, game.ClaimMission);

            Image playAgainImage = AddImage("Play Again", resultCard.transform, buttonGreen, Color.white, true, Image.Type.Sliced);
            Place(playAgainImage.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 45), new Vector2(480, 125));
            Button playAgainButton = playAgainImage.gameObject.AddComponent<Button>();
            playAgainButton.targetGraphic = playAgainImage;
            TMP_Text playAgainLabel = AddText("Label", playAgainImage.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                "Play Again", 46, Color.white, TextAlignmentOptions.Center, font);
            Stretch(playAgainLabel.gameObject, 6f);
            UnityEventTools.AddVoidPersistentListener(playAgainButton.onClick, game.Restart);

            panelObject.SetActive(false);

            var serialized = new SerializedObject(game);
            SerializedProperty runesProperty = serialized.FindProperty("runes");
            runesProperty.arraySize = runes.Count;
            for (int i = 0; i < runes.Count; i++)
                runesProperty.GetArrayElementAtIndex(i).objectReferenceValue = runes[i];
            SerializedProperty spritesProperty = serialized.FindProperty("runeSprites");
            spritesProperty.arraySize = runeSprites.Length;
            for (int i = 0; i < runeSprites.Length; i++)
                spritesProperty.GetArrayElementAtIndex(i).objectReferenceValue = runeSprites[i];
            serialized.FindProperty("size").intValue = size;
            serialized.FindProperty("cellPitch").floatValue = cellPitch;
            serialized.FindProperty("coinText").objectReferenceValue = coinText;
            serialized.FindProperty("scoreText").objectReferenceValue = scoreText;
            serialized.FindProperty("movesText").objectReferenceValue = movesText;
            serialized.FindProperty("bestText").objectReferenceValue = bestText;
            serialized.FindProperty("targetText").objectReferenceValue = targetText;
            serialized.FindProperty("missionText").objectReferenceValue = missionText;
            serialized.FindProperty("statusText").objectReferenceValue = statusText;
            serialized.FindProperty("resultPanel").objectReferenceValue = panelObject;
            serialized.FindProperty("resultTitleText").objectReferenceValue = resultTitleText;
            serialized.FindProperty("resultText").objectReferenceValue = resultText;
            serialized.FindProperty("rewardText").objectReferenceValue = rewardText;
            serialized.FindProperty("claimButton").objectReferenceValue = claimButton;
            serialized.FindProperty("claimButtonLabel").objectReferenceValue = claimButtonLabel;
            serialized.FindProperty("audioManager").objectReferenceValue = audio;
            serialized.FindProperty("popClip").objectReferenceValue = popClip;
            serialized.FindProperty("cascadeClip").objectReferenceValue = cascadeClip;
            serialized.FindProperty("missClip").objectReferenceValue = missClip;
            serialized.FindProperty("winClip").objectReferenceValue = winClip;
            serialized.FindProperty("feedbackManager").objectReferenceValue = feedback;
            serialized.FindProperty("popEffect").objectReferenceValue = popEffect;
            serialized.FindProperty("cascadeEffect").objectReferenceValue = cascadeEffect;
            serialized.FindProperty("winEffect").objectReferenceValue = winEffect;
            serialized.FindProperty("winCoinsEffect").objectReferenceValue = winCoinsEffect;
            serialized.FindProperty("claimEffect").objectReferenceValue = claimEffect;
            serialized.FindProperty("winEffectAnchor").objectReferenceValue = resultCard.transform;
            serialized.FindProperty("winCoinsAnchor").objectReferenceValue = rewardRow.transform;
            serialized.FindProperty("missionDefinition").objectReferenceValue = mission;
            serialized.FindProperty("winReward").intValue = winReward;
            serialized.FindProperty("startingMoves").intValue = startingMoves;
            serialized.FindProperty("targetScore").intValue = targetScore;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return root;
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

        private static Image AddImage(string name, Transform parent, Sprite sprite, Color color, bool raycast, Image.Type type = Image.Type.Simple)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = type;
            image.raycastTarget = raycast;
            return image;
        }

        private static TMP_Text AddText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 position, Vector2 size, string value, float fontSize, Color color, TextAlignmentOptions alignment,
            TMP_FontAsset font, FontStyles style = FontStyles.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, anchorMin, anchorMax, pivot, position, size);
            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.fontStyle = style;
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
