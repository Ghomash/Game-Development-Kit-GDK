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
    public static class GameKitMemoryMatchBuilder
    {
        internal const string ScenePath = "Assets/GameKit/Scenes/MemoryMatch.unity";
        internal const int DemoSaveSlot = 11;
        internal const int DefaultPairs = 6;
        internal const float DefaultRoundSeconds = 75f;
        internal const float DefaultMismatchDelay = 0.8f;
        internal const int DefaultWinReward = 25;

        private const string SpriteRoot = "Assets/GDK/Assets/GUI Kit Casual Game/ResourcesData/Sprite";
        private const string BackgroundPath = SpriteRoot + "/Lobby/lobby_bg.png";
        private const string PanelPath = SpriteRoot + "/Popup/popup_bg.png";
        private const string BoxPath = SpriteRoot + "/Common/common_white_box.png";
        private const string DimPath = SpriteRoot + "/Common/common_dimed.png";
        private const string RibbonPath = SpriteRoot + "/Common/ribbon_bg_yellow.png";
        private const string CardBackPath = SpriteRoot + "/Character_List_Select/character_list_frame_blue.png";
        private const string CardBackEmblemPath = SpriteRoot + "/Play_Continue_Pause_Result/result_star_large.png";
        private const string FacePlatePath = SpriteRoot + "/Common/top_status_bg_white.png";
        private const string ButtonGreenPath = SpriteRoot + "/Common/button_green.png";
        private const string ButtonYellowPath = SpriteRoot + "/Common/button_yellow.png";
        private const string GoldIconPath = SpriteRoot + "/Common/reward_icon_gold.png";
        private const string TimeIconPath = SpriteRoot + "/Common/time_icon.png";

        private const string ClipRoot = "Assets/GDK/Plugins/Feel v5/NiceVibrations/HapticSamples/Objects";
        private const string FlipClipPath = ClipRoot + "/Switch6.wav";
        private const string MatchClipPath = ClipRoot + "/Coins4.wav";
        private const string MissClipPath = ClipRoot + "/SwitchHeavy1.wav";
        private const string WinClipPath = ClipRoot + "/Cash8.wav";
        private const string EffectPath = "Assets/GDK/Assets/Epic Toon FX/Prefabs/Interactive/Stars/StarPoof.prefab";
        private const string FlipEffectPath = "Assets/GDK/Assets/Epic Toon FX/Prefabs/Interactive/Stars/StarPoof.prefab";
        private const string WinEffectPath = "Assets/GDK/Assets/Epic Toon FX/Prefabs/Interactive/Stars/StarExplosion.prefab";
        private const string WinCoinsEffectPath = "Assets/GDK/Assets/Epic Toon FX/Prefabs/Interactive/Money/MoneyCoinFountain.prefab";
        private const string ClaimEffectPath = "Assets/GDK/Assets/Epic Toon FX/Prefabs/Interactive/Money/MoneyCoinBlast.prefab";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        internal const string DataFolder = "Assets/GameKit/Templates/Data";
        internal const string MissionAssetPath = DataFolder + "/MemoryMatchMission.asset";
        internal const string AchievementAssetPath = DataFolder + "/MemoryMatchAchievement.asset";

        private static readonly string[] FacePaths =
        {
            SpriteRoot + "/Shop/shop_icon_gem.png",
            SpriteRoot + "/Common/reward_icon_gold.png",
            SpriteRoot + "/Common/reward_icon_chest.png",
            SpriteRoot + "/Roulette/roulette_icon_clover.png",
            SpriteRoot + "/Play_Continue_Pause_Result/result_star_large.png",
            SpriteRoot + "/Common/reward_icon_energy.png"
        };

        internal static Sprite[] LoadDefaultFaceSprites()
        {
            var faces = new List<Sprite>();
            for (int i = 0; i < FacePaths.Length; i++)
            {
                Sprite face = Load<Sprite>(FacePaths[i]);
                if (face != null) faces.Add(face);
            }
            return faces.ToArray();
        }

        [MenuItem("Ghomash/GDK/Samples & Demos/Mini Games/Build Memory Match")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Build Gem Memory in Edit Mode.");

            EnsureFolder("Assets/GameKit", "Scenes");
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                BuildContent(DefaultPairs, DefaultRoundSeconds, DefaultMismatchDelay, DefaultWinReward);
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
            Debug.Log("Gem Memory built at " + ScenePath);
        }

        private static void EnsureDataFolder()
        {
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
            definition.id = MemoryMatchGame.MissionId;
            definition.titleKey = "Match 10 pairs";
            definition.target = 10f;
            definition.reward = new Reward { type = RewardType.Currency, id = MemoryMatchGame.CurrencyId, amount = 50 };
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
            definition.id = MemoryMatchGame.AchievementId;
            definition.titleKey = "First Win";
            definition.reward = new Reward { type = RewardType.Currency, id = MemoryMatchGame.CurrencyId, amount = 25 };
            EditorUtility.SetDirty(definition);
            return definition;
        }

        /// <summary>Builds the full Gem Memory layout in the active additive scene. It never writes a scene file.</summary>
        internal static GameObject BuildContent(int pairs = DefaultPairs, float roundSeconds = DefaultRoundSeconds,
            float mismatchDelay = DefaultMismatchDelay, int winReward = DefaultWinReward)
        {
            if (pairs < 2 || pairs > FacePaths.Length)
                throw new InvalidOperationException("Gem Memory needs between 2 and " + FacePaths.Length + " pairs.");

            Sprite background = Load<Sprite>(BackgroundPath);
            Sprite panel = Load<Sprite>(PanelPath);
            Sprite box = Load<Sprite>(BoxPath);
            Sprite dim = Load<Sprite>(DimPath);
            Sprite ribbon = Load<Sprite>(RibbonPath);
            Sprite cardBack = Load<Sprite>(CardBackPath);
            Sprite cardBackEmblem = Load<Sprite>(CardBackEmblemPath);
            Sprite facePlate = Load<Sprite>(FacePlatePath);
            Sprite buttonGreen = Load<Sprite>(ButtonGreenPath);
            Sprite buttonYellow = Load<Sprite>(ButtonYellowPath);
            Sprite goldIcon = Load<Sprite>(GoldIconPath);
            Sprite timeIcon = Load<Sprite>(TimeIconPath);
            AudioClip flipClip = Load<AudioClip>(FlipClipPath);
            AudioClip matchClip = Load<AudioClip>(MatchClipPath);
            AudioClip missClip = Load<AudioClip>(MissClipPath);
            AudioClip winClip = Load<AudioClip>(WinClipPath);
            GameObject effect = Load<GameObject>(EffectPath);
            GameObject flipEffect = Load<GameObject>(FlipEffectPath);
            GameObject winEffect = Load<GameObject>(WinEffectPath);
            GameObject winCoinsEffect = Load<GameObject>(WinCoinsEffectPath);
            GameObject claimEffect = Load<GameObject>(ClaimEffectPath);
            TMP_FontAsset font = Load<TMP_FontAsset>(FontPath);

            if (background == null || panel == null || box == null || dim == null || ribbon == null || cardBack == null
                || cardBackEmblem == null || facePlate == null || buttonGreen == null || buttonYellow == null || goldIcon == null || timeIcon == null)
                throw new InvalidOperationException("Missing GUI Kit sprites required by the Gem Memory layout.");
            if (flipClip == null || matchClip == null || missClip == null || winClip == null)
                throw new InvalidOperationException("Missing Gem Memory audio clips in " + ClipRoot + ".");
            if (effect == null || effect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Missing Gem Memory match effect prefab: " + EffectPath);
            if (flipEffect == null || flipEffect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Missing Gem Memory flip effect prefab: " + FlipEffectPath);
            if (winEffect == null || winEffect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Missing Gem Memory win effect prefab: " + WinEffectPath);
            if (winCoinsEffect == null || winCoinsEffect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Missing Gem Memory win coins effect prefab: " + WinCoinsEffectPath);
            if (claimEffect == null || claimEffect.GetComponentInChildren<ParticleSystem>(true) == null)
                throw new InvalidOperationException("Missing Gem Memory claim effect prefab: " + ClaimEffectPath);

            var faces = new Sprite[pairs];
            for (int i = 0; i < pairs; i++)
            {
                faces[i] = Load<Sprite>(FacePaths[i]);
                if (faces[i] == null) throw new InvalidOperationException("Missing card face Sprite: " + FacePaths[i]);
            }

            MissionDefinition mission = EnsureMissionDefinition();
            AchievementDefinition achievement = EnsureAchievementDefinition();
            AssetDatabase.SaveAssets();

            var root = new GameObject("GDK Memory Match");
            var audio = root.AddComponent<AudioManager>();
            var feedback = root.AddComponent<FeedbackManager>();
            root.AddComponent<FeelService>();
            var currency = root.AddComponent<CurrencySystem>();
            var save = root.AddComponent<SaveSystem>();
            root.AddComponent<RewardGrantService>();
            var missions = root.AddComponent<MissionSystem>();
            var achievements = root.AddComponent<AchievementSystem>();
            root.AddComponent<AnalyticsService>();
            var game = root.AddComponent<MemoryMatchGame>();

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
            starting.GetArrayElementAtIndex(0).FindPropertyRelative("id").stringValue = MemoryMatchGame.CurrencyId;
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
            // Screen Space - Camera keeps the UI and the Epic Toon FX particles on the same camera,
            // so sparkles spawned slightly in front of the UI plane render on top of the board.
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

            Image shade = AddImage("Shade", canvasTransform, box, new Color(0.03f, 0.05f, 0.12f, 0.32f), false, Image.Type.Sliced);
            Stretch(shade.gameObject);

            // Board
            Image backdrop = AddImage("Board Backdrop", canvasTransform, box, new Color(0.04f, 0.07f, 0.16f, 0.62f), false, Image.Type.Sliced);
            Place(backdrop.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1010, 1300));

            var boardObject = new GameObject("Board", typeof(RectTransform));
            boardObject.transform.SetParent(canvasTransform, false);
            Place(boardObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(900, 1180));

            const float cardWidth = 276f;
            const float cardHeight = 268f;
            const float cardGap = 24f;
            int rows = Mathf.CeilToInt((pairs * 2) / 3f);
            var cards = new List<MemoryMatchCard>();
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < 3; column++)
                {
                    int index = row * 3 + column;
                    if (index >= pairs * 2) break;
                    float x = (column - 1) * (cardWidth + cardGap);
                    float y = ((rows - 1) * 0.5f - row) * (cardHeight + cardGap);

                    Image cardImage = AddImage("Card " + index, boardObject.transform, cardBack, Color.white, true, Image.Type.Sliced);
                    Place(cardImage.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(x, y), new Vector2(cardWidth, cardHeight));

                    Image emblem = AddImage("Back Emblem", cardImage.transform, cardBackEmblem, new Color(1f, 1f, 1f, 0.30f), false);
                    Place(emblem.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(104, 104));
                    emblem.preserveAspect = true;

                    Image front = AddImage("Front", cardImage.transform, facePlate, Color.white, false, Image.Type.Sliced);
                    Stretch(front.gameObject, 10f);
                    front.enabled = false;

                    Image face = AddImage("Face", cardImage.transform, faces[0], Color.white, false);
                    Stretch(face.gameObject, 36f);
                    face.preserveAspect = true;
                    face.enabled = false;

                    MemoryMatchCard placedCard = cardImage.gameObject.AddComponent<MemoryMatchCard>();
                    SerializedObject cardObject = new SerializedObject(placedCard);
                    cardObject.FindProperty("backImage").objectReferenceValue = cardImage;
                    cardObject.FindProperty("backEmblem").objectReferenceValue = emblem;
                    cardObject.FindProperty("frontImage").objectReferenceValue = front;
                    cardObject.FindProperty("faceImage").objectReferenceValue = face;
                    cardObject.ApplyModifiedPropertiesWithoutUndo();
                    cards.Add(placedCard);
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

            Image timeIconImage = AddImage("Time Icon", topBar.transform, timeIcon, Color.white, false);
            Place(timeIconImage.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-88, 0), new Vector2(62, 68));
            timeIconImage.preserveAspect = true;
            TMP_Text timerText = AddText("Timer", topBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(18, 0), new Vector2(160, 80), Mathf.CeilToInt(roundSeconds) + "s", 48, Color.white, TextAlignmentOptions.Center, font);

            TMP_Text movesText = AddText("Moves", topBar.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                new Vector2(-28, 0), new Vector2(320, 80), "Moves 0", 44, Color.white, TextAlignmentOptions.MidlineRight, font);

            // Title ribbon and side chips
            Image titleRibbon = AddImage("Title Ribbon", canvasTransform, ribbon, Color.white, false, Image.Type.Sliced);
            Place(titleRibbon.gameObject, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -168), new Vector2(540, 104));
            TMP_Text titleText = AddText("Title", titleRibbon.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                "Gem Memory", 56, Color.white, TextAlignmentOptions.Center, font, FontStyles.Bold);
            Stretch(titleText.gameObject, 6f);

            TMP_Text pairsText = AddText("Pairs", canvasTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(30, -186), new Vector2(220, 70), "Pairs 0/" + pairs, 34, Color.white, TextAlignmentOptions.MidlineLeft, font);
            TMP_Text bestText = AddText("Best", canvasTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-30, -186), new Vector2(240, 70), "Best -", 34, Color.white, TextAlignmentOptions.MidlineRight, font);

            // Bottom mission bar and status line
            Image missionBar = AddImage("Mission Bar", canvasTransform, panel, Color.white, false, Image.Type.Sliced);
            Place(missionBar.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(990, 104));
            TMP_Text missionText = AddText("Mission Text", missionBar.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                "Mission: Match 10 pairs  (0/10)", 34, Color.white, TextAlignmentOptions.Center, font);
            Stretch(missionText.gameObject, 12f);

            TMP_Text statusText = AddText("Status", canvasTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 52), new Vector2(960, 70), "Tap two cards to find a pair", 32, new Color(1f, 1f, 1f, 0.92f), TextAlignmentOptions.Center, font);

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
            Place(resultCard.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 880));

            TMP_Text resultTitleText = AddText("Result Title", resultCard.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -64), new Vector2(780, 100), "You Win!", 64, Color.white, TextAlignmentOptions.Center, font, FontStyles.Bold);
            TMP_Text resultText = AddText("Result Text", resultCard.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -170), new Vector2(760, 220), "Moves: 0\nTime: 0s\nPairs: 0/" + pairs + "\nBest: -", 42,
                new Color(1f, 1f, 1f, 0.95f), TextAlignmentOptions.Center, font);
            resultText.textWrappingMode = TextWrappingModes.Normal;

            var rewardRow = new GameObject("Reward Row", typeof(RectTransform));
            rewardRow.transform.SetParent(resultCard.transform, false);
            Place(rewardRow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(700, 100));
            Image rewardIcon = AddImage("Reward Icon", rewardRow.transform, goldIcon, Color.white, false);
            Place(rewardIcon.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-200, 0), new Vector2(84, 88));
            rewardIcon.preserveAspect = true;
            TMP_Text rewardText = AddText("Reward Text", rewardRow.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f),
                new Vector2(-140, 0), new Vector2(560, 90), "+" + winReward + " Memory Coins", 40,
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
            SerializedProperty cardsProperty = serialized.FindProperty("cards");
            cardsProperty.arraySize = cards.Count;
            for (int i = 0; i < cards.Count; i++)
                cardsProperty.GetArrayElementAtIndex(i).objectReferenceValue = cards[i];
            SerializedProperty facesProperty = serialized.FindProperty("cardFaces");
            facesProperty.arraySize = faces.Length;
            for (int i = 0; i < faces.Length; i++)
                facesProperty.GetArrayElementAtIndex(i).objectReferenceValue = faces[i];
            serialized.FindProperty("pairs").intValue = pairs;
            serialized.FindProperty("coinText").objectReferenceValue = coinText;
            serialized.FindProperty("pairsText").objectReferenceValue = pairsText;
            serialized.FindProperty("movesText").objectReferenceValue = movesText;
            serialized.FindProperty("bestText").objectReferenceValue = bestText;
            serialized.FindProperty("timerText").objectReferenceValue = timerText;
            serialized.FindProperty("missionText").objectReferenceValue = missionText;
            serialized.FindProperty("statusText").objectReferenceValue = statusText;
            serialized.FindProperty("resultPanel").objectReferenceValue = panelObject;
            serialized.FindProperty("resultTitleText").objectReferenceValue = resultTitleText;
            serialized.FindProperty("resultText").objectReferenceValue = resultText;
            serialized.FindProperty("rewardText").objectReferenceValue = rewardText;
            serialized.FindProperty("claimButton").objectReferenceValue = claimButton;
            serialized.FindProperty("claimButtonLabel").objectReferenceValue = claimButtonLabel;
            serialized.FindProperty("audioManager").objectReferenceValue = audio;
            serialized.FindProperty("flipClip").objectReferenceValue = flipClip;
            serialized.FindProperty("matchClip").objectReferenceValue = matchClip;
            serialized.FindProperty("missClip").objectReferenceValue = missClip;
            serialized.FindProperty("winClip").objectReferenceValue = winClip;
            serialized.FindProperty("feedbackManager").objectReferenceValue = feedback;
            serialized.FindProperty("matchEffect").objectReferenceValue = effect;
            serialized.FindProperty("flipEffect").objectReferenceValue = flipEffect;
            serialized.FindProperty("winEffect").objectReferenceValue = winEffect;
            serialized.FindProperty("winCoinsEffect").objectReferenceValue = winCoinsEffect;
            serialized.FindProperty("claimEffect").objectReferenceValue = claimEffect;
            serialized.FindProperty("winEffectAnchor").objectReferenceValue = resultCard.transform;
            serialized.FindProperty("winCoinsAnchor").objectReferenceValue = rewardRow.transform;
            serialized.FindProperty("missionDefinition").objectReferenceValue = mission;
            serialized.FindProperty("winReward").intValue = winReward;
            serialized.FindProperty("roundSeconds").floatValue = roundSeconds;
            serialized.FindProperty("mismatchDelay").floatValue = mismatchDelay;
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

        private static TMP_Text AddText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position,
            Vector2 size, string value, float fontSize, Color color, TextAlignmentOptions alignment, TMP_FontAsset font,
            FontStyles style = FontStyles.Normal)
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
