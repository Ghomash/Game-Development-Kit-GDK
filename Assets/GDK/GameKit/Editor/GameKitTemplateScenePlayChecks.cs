#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Play Mode checks for the three Template Library scenes. These checks observe real runtime
    /// behavior (visibility, counters, score, round end and restart, purchase and feedback events).
    /// Run from Ghomash/GameKit/Checks/Run Template Scene Play Checks.
    /// </summary>
    [InitializeOnLoad]
    public static class GameKitTemplateScenePlayChecks
    {
        private const string StateKey = "GDK.TemplateScenePlayChecks";
        private const string ReportPath = "Assets/GameKit/AI/TemplateScenePlayChecksReport.json";

        [Serializable]
        private sealed class SceneEntry
        {
            public string path;
            public bool isLoaded;
            public bool isActive;
        }

        [Serializable]
        private sealed class Check
        {
            public string templateId;
            public string path;
            public string status = "pending";
            public string message;
            public string detail;
            public int phase;
        }

        [Serializable]
        private sealed class RunState
        {
            public string status = "running";
            public SceneEntry[] previous;
            public Check[] scenes;
            public int index;
            public bool leavingPlay;
            public long deadline;
        }

        static GameKitTemplateScenePlayChecks()
        {
            if (!string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                EditorApplication.update += Tick;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Templates/Run Template Scene Play Checks")]
        public static void StartChecks()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                return;

            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            if (setup.Length == 0 || setup.Any(entry => string.IsNullOrEmpty(entry.path))
                || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            {
                Debug.LogError("Save the current scenes before running template Play Mode checks.");
                return;
            }

            string[] paths =
            {
                GameKitTemplateSceneBuilder.PickupOutputPath,
                GameKitTemplateSceneBuilder.GemRushOutputPath,
                GameKitTemplateSceneBuilder.ShopTrialOutputPath
            };
            string[] ids = { "pickup", "gemrush", "shoptrial" };
            for (int i = 0; i < paths.Length; i++)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(paths[i]) != null) continue;
                Debug.LogError("Missing template scene: " + paths[i] + ". Run the Template Scene Checks or build it in Template Library first.");
                return;
            }

            var state = new RunState
            {
                previous = setup.Select(entry => new SceneEntry
                    { path = entry.path, isLoaded = entry.isLoaded, isActive = entry.isActive }).ToArray(),
                scenes = Enumerable.Range(0, paths.Length).Select(i => new Check
                {
                    templateId = ids[i],
                    path = paths[i]
                }).ToArray()
            };
            EditorApplication.update += Tick;
            BeginScene(state);
        }

        private static void BeginScene(RunState state)
        {
            Check check = state.scenes[state.index];
            try
            {
                Scene opened = EditorSceneManager.OpenScene(check.path, OpenSceneMode.Single);
                switch (check.templateId)
                {
                    case "pickup":
                    {
                        PickupDemo[] demos = opened.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PickupDemo>(true)).ToArray();
                        if (demos.Length != 1 || !demos[0].IsConfigured)
                            throw new InvalidOperationException("The saved pickup scene must contain one configured PickupDemo.");
                        break;
                    }
                    case "gemrush":
                    {
                        GemRushGame[] games = opened.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GemRushGame>(true)).ToArray();
                        if (games.Length != 1 || !games[0].IsConfigured)
                            throw new InvalidOperationException("The saved Gem Rush scene must contain one configured GemRushGame.");
                        break;
                    }
                    case "shoptrial":
                    {
                        ShopTrial[] shops = opened.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ShopTrial>(true)).ToArray();
                        if (shops.Length != 1 || !shops[0].IsConfigured)
                            throw new InvalidOperationException("The saved shop scene must contain one configured ShopTrial.");
                        SaveSystem save = shops[0].GetComponent<SaveSystem>();
                        if (save != null)
                        {
                            var saveObject = new SerializedObject(save);
                            saveObject.FindProperty("defaultSlot").intValue = 97;
                            saveObject.ApplyModifiedPropertiesWithoutUndo();
                            save.DeleteSlot(97);
                        }
                        break;
                    }
                }
                state.leavingPlay = false;
                state.deadline = DateTime.UtcNow.AddSeconds(90).Ticks;
                Store(state);
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception) { CompleteScene(state, false, exception.Message); }
        }

        private static void Tick()
        {
            string json = global::UnityEditor.SessionState.GetString(StateKey, "");
            if (string.IsNullOrEmpty(json)) return;
            RunState state = JsonUtility.FromJson<RunState>(json);
            if (state.leavingPlay)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                state.index++;
                if (state.index < state.scenes.Length) BeginScene(state);
                else Finish(state);
                return;
            }
            if (DateTime.UtcNow.Ticks > state.deadline)
            {
                CompleteScene(state, false, "Timed out waiting for the template scene check.");
                return;
            }
            if (!EditorApplication.isPlaying) return;

            Check check = state.scenes[state.index];
            try
            {
                if (check.templateId == "pickup")
                {
                    PickupDemo[] demos = UnityEngine.Object.FindObjectsByType<PickupDemo>(FindObjectsSortMode.None);
                    if (demos.Length > 1) throw new InvalidOperationException("Expected one active PickupDemo.");
                    if (demos.Length == 0 || !demos[0].IsReady) return;
                    string detail;
                    VerifyPickup(demos[0], out detail);
                    check.detail = detail;
                    CompleteScene(state, true, "Pickup visual, collect, counter, sound and effect verified in Play Mode.");
                    return;
                }
                if (check.templateId == "shoptrial")
                {
                    ShopTrial[] shops = UnityEngine.Object.FindObjectsByType<ShopTrial>(FindObjectsSortMode.None);
                    if (shops.Length > 1) throw new InvalidOperationException("Expected one active ShopTrial.");
                    if (shops.Length == 0 || !shops[0].IsReady) return;
                    string detail;
                    VerifyShopTrial(shops[0], out detail);
                    check.detail = detail;
                    CompleteScene(state, true, "Shop icon, display, purchase, currency, inventory, sound and effect verified in Play Mode.");
                    return;
                }
                if (check.templateId == "gemrush")
                {
                    GemRushGame[] games = UnityEngine.Object.FindObjectsByType<GemRushGame>(FindObjectsSortMode.None);
                    if (games.Length > 1) throw new InvalidOperationException("Expected one active GemRushGame.");
                    if (games.Length == 0) return;
                    GemRushGame game = games[0];
                    if (check.phase == 0)
                    {
                        if (!game.IsRunning) return;
                        string detail;
                        VerifyGemRushStart(game, out detail);
                        check.detail = detail;
                        check.phase = 1;
                        check.message = "Waiting for the round to end by missed gems...";
                        state.deadline = DateTime.UtcNow.AddSeconds(60).Ticks;
                        Store(state);
                        return;
                    }
                    if (game.IsRunning) return;
                    VerifyGemRushEnd(game, check);
                    CompleteScene(state, true, "Gem sprite, collect score, sound, round end and restart verified in Play Mode.");
                    return;
                }
                throw new InvalidOperationException("Unknown template id: " + check.templateId);
            }
            catch (Exception exception) { CompleteScene(state, false, exception.Message); }
        }

        private static void CompleteScene(RunState state, bool passed, string message)
        {
            Check check = state.scenes[state.index];
            check.status = passed ? "passed" : "failed";
            check.message = message;
            if (check.templateId == "shoptrial" && EditorApplication.isPlaying)
            {
                ShopTrial[] shops = UnityEngine.Object.FindObjectsByType<ShopTrial>(FindObjectsSortMode.None);
                if (shops.Length > 0 && shops[0].Save != null) shops[0].Save.DeleteSlot(97);
            }
            state.leavingPlay = true;
            Store(state);
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        }

        private static void Store(RunState state)
        {
            global::UnityEditor.SessionState.SetString(StateKey, JsonUtility.ToJson(state));
        }

        private static void Finish(RunState state)
        {
            EditorApplication.update -= Tick;
            global::UnityEditor.SessionState.EraseString(StateKey);
            state.status = state.scenes.All(scene => scene.status == "passed") ? "passed_play_mode" : "failed";
            try
            {
                EditorSceneManager.RestoreSceneManagerSetup(state.previous.Select(entry => new SceneSetup
                    { path = entry.path, isLoaded = entry.isLoaded, isActive = entry.isActive }).ToArray());
            }
            finally
            {
                File.WriteAllText(ReportPath, JsonUtility.ToJson(state, true));
                AssetDatabase.ImportAsset(ReportPath);
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<TextAsset>(ReportPath));
                Debug.Log("[GameKit][TemplateScenePlayChecks] status=" + state.status + " report=" + ReportPath);
            }
        }

        private static AssetMetadata Expected(string templateId, string roleId)
        {
            string message;
            bool usedDefault;
            AssetMetadata asset = GameKitTemplateSceneBuilder.ResolveRoleAsset(templateId, roleId, out usedDefault, out message);
            if (asset == null) throw new InvalidOperationException("Role " + roleId + " cannot resolve: " + message);
            return asset;
        }

        private static void VerifyPickup(PickupDemo demo, out string detail)
        {
            CurrencySystem currency = demo.GetComponent<CurrencySystem>();
            AudioManager audio = demo.GetComponent<AudioManager>();
            Scene scene = SceneManager.GetActiveScene();
            AssetMetadata visual = Expected("pickup", "pickup.visual");
            AssetMetadata sound = Expected("pickup", "pickup.sound");
            AssetMetadata effect = Expected("pickup", "pickup.effect");
            Require(currency != null && audio != null, "PickupDemo is missing CurrencySystem or AudioManager.");
            Require(currency.Get(PickupDemo.CurrencyId) == 0 && demo.CounterText == "Coins: 0" && demo.IsPickupVisible,
                "Unexpected initial pickup or counter state.");

            var serialized = new SerializedObject(demo);
            var visuals = new List<GameObject>();
            if (demo.Goal == 1) visuals.Add(serialized.FindProperty("pickup").objectReferenceValue as GameObject);
            else
            {
                SerializedProperty crystals = serialized.FindProperty("crystals");
                for (int i = 0; i < crystals.arraySize; i++)
                    visuals.Add(crystals.GetArrayElementAtIndex(i).objectReferenceValue as GameObject);
            }
            Camera camera = demo.GetComponentInChildren<Camera>(true);
            Require(camera != null, "Pickup scene has no camera.");
            for (int i = 0; i < visuals.Count; i++)
            {
                GameObject item = visuals[i];
                Require(item != null && item.activeInHierarchy, "Pickup visual object is missing or inactive.");
                SpriteRenderer renderer = item.GetComponent<SpriteRenderer>();
                Require(renderer != null && renderer.enabled && renderer.sprite != null, "Pickup SpriteRenderer is missing or has no Sprite.");
                Require(GameKitTemplateSceneBuilder.KeyOf(renderer.sprite) == visual.objectKey,
                    "Pickup visual does not use the selected Sprite: " + GameKitTemplateSceneBuilder.KeyOf(renderer.sprite) + " vs " + visual.objectKey);
                Vector3 viewport = camera.WorldToViewportPoint(item.transform.position);
                Require(viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f,
                    "Pickup visual is outside the camera view.");
            }
            Require(demo.PickupSound != null && GameKitTemplateSceneBuilder.KeyOf(demo.PickupSound) == sound.objectKey,
                "PickupDemo sound is not the selected AudioClip.");
            Require(demo.PickupEffect != null && GameKitTemplateSceneBuilder.KeyOf(demo.PickupEffect) == effect.objectKey,
                "PickupDemo effect is not the selected prefab.");

            string effectName = demo.PickupEffect.name + "(Clone)";
            int initialEffects = CountEffects(scene, effectName);
            int soundEvents = 0;
            void OnSound(AudioCue cue)
            {
                if (cue != null && cue.clip == demo.PickupSound) soundEvents++;
            }
            audio.SfxPlayed += OnSound;
            try
            {
                TMPro.TMP_Text hud = demo.Goal > 1 ? demo.GetComponentInChildren<CurrencyView>()?.GetComponentInChildren<TMPro.TMP_Text>() : null;
                if (demo.Goal > 1) Require(hud != null && hud.text == "0", "CurrencyView did not initialize at zero.");
                for (int i = 0; i < demo.Goal; i++)
                {
                    Require(demo.Collect(i), "Collection was rejected.");
                    Require(!demo.Collect(i), "A second collection of the same pickup was accepted.");
                    Require(currency.Get(PickupDemo.CurrencyId) == i + 1, "Currency did not increase by one.");
                    Require(demo.IsComplete == (i + 1 == demo.Goal), "Unexpected completion state.");
                    if (demo.Goal > 1)
                    {
                        Require(hud != null && hud.text == (i + 1).ToString(), "CurrencyView text is out of sync.");
                        Require(demo.IsCompletionVisible == demo.IsComplete, "Completion panel is out of sync.");
                    }
                }
                Require(!demo.IsPickupVisible, "First pickup is still visible after collecting all items.");
                Require(soundEvents == demo.Goal, "Expected " + demo.Goal + " SFX event(s), got " + soundEvents + ".");
                Require(CountEffects(scene, effectName) == initialEffects + demo.Goal,
                    "Expected one new effect instance per collectible.");
                detail = "visual=" + visual.objectName + " key=" + visual.objectKey + " localId=" + visual.localFileId
                    + " (sprite enabled and inside camera view); goal=" + demo.Goal + "; after collect: counter='" + demo.CounterText
                    + "', currency=" + currency.Get(PickupDemo.CurrencyId) + ", pickupVisible=" + demo.IsPickupVisible
                    + "; soundEvents=" + soundEvents + " clip=" + demo.PickupSound.name + " key=" + GameKitTemplateSceneBuilder.KeyOf(demo.PickupSound)
                    + "; newEffectInstances=" + (CountEffects(scene, effectName) - initialEffects) + " effect=" + effect.objectName + " key=" + effect.objectKey;
            }
            finally { audio.SfxPlayed -= OnSound; }
        }

        private static void VerifyGemRushStart(GemRushGame game, out string detail)
        {
            var serialized = new SerializedObject(game);
            AssetMetadata gem = Expected("gemrush", "gemrush.gem");
            string message;
            bool soundUsedDefault;
            AssetMetadata sound = GameKitTemplateSceneBuilder.ResolveRoleAsset("gemrush", "gemrush.collect_sound", out soundUsedDefault, out message);
            AudioClip expectedClip = sound == null ? null : sound.asset as AudioClip;

            SerializedProperty sprites = serialized.FindProperty("gemSprites");
            Require(sprites.arraySize > 0, "gemSprites is empty.");
            Sprite first = sprites.GetArrayElementAtIndex(0).objectReferenceValue as Sprite;
            Require(first != null && GameKitTemplateSceneBuilder.KeyOf(first) == gem.objectKey,
                "gemSprites[0] is not the selected gem Sprite.");
            AudioClip clip = serialized.FindProperty("collectClip").objectReferenceValue as AudioClip;
            Require(expectedClip == null ? clip == null : clip != null && GameKitTemplateSceneBuilder.KeyOf(clip) == GameKitTemplateSceneBuilder.KeyOf(expectedClip),
                "collectClip is not the selected sound (or the template default).");
            int maxLives = serialized.FindProperty("maxLives").intValue;
            float roundSeconds = serialized.FindProperty("roundSeconds").floatValue;
            Require(game.IsRunning && game.Score == 0 && game.TimeLeft > 0f && game.Lives == maxLives,
                "Gem Rush did not start with a zero score, full lives and a running timer.");

            AudioManager audio = game.GetComponent<AudioManager>();
            Require(audio != null, "Gem Rush scene has no AudioManager.");
            SerializedProperty slots = serialized.FindProperty("slots");
            int soundEvents = 0;
            void OnSound(AudioCue cue)
            {
                if (cue != null && cue.clip == clip) soundEvents++;
            }
            audio.SfxPlayed += OnSound;
            int hits = 0;
            bool selectedVisible = false;
            try
            {
                for (int attempt = 0; attempt < 60 && !selectedVisible; attempt++)
                {
                    Require(game.SpawnAt(0), "SpawnAt(0) failed during the check.");
                    GemRushSlot slot = slots.GetArrayElementAtIndex(0).objectReferenceValue as GemRushSlot;
                    Require(slot != null && slot.Gem != null && slot.Gem.enabled && slot.Gem.sprite != null,
                        "The spawned gem Image is not visible.");
                    Sprite spawned = slot.Gem.sprite;
                    bool inArray = false;
                    for (int i = 0; i < sprites.arraySize; i++)
                        if (sprites.GetArrayElementAtIndex(i).objectReferenceValue == spawned) inArray = true;
                    Require(inArray, "The gem Image uses a Sprite that is not in gemSprites.");
                    if (GameKitTemplateSceneBuilder.KeyOf(spawned) == gem.objectKey) selectedVisible = true;
                    int scoreBefore = game.Score;
                    Require(game.Hit(0), "Hit(0) failed during the check.");
                    Require(game.Score == scoreBefore + 1, "Collecting a gem did not increase the score by one.");
                    hits++;
                    Require(!slot.Gem.enabled, "The collected gem Image is still visible.");
                    if (clip != null) Require(soundEvents == hits, "Collect SFX event count mismatch: " + soundEvents + " vs " + hits + ".");
                }
                Require(selectedVisible, "The selected gem Sprite did not appear on a gem in 60 spawn tries.");
                Require(game.IsRunning && game.TimeLeft > 0f, "The game stopped running during the collect check.");
                detail = "gemSprites[0]=" + gem.objectName + " key=" + gem.objectKey + " localId=" + gem.localFileId
                    + " (also spawned on Gem slot 0 Image after " + hits + " hit(s)); score 0->" + game.Score
                    + "; collectClip=" + (clip == null ? "null" : clip.name + " key=" + GameKitTemplateSceneBuilder.KeyOf(clip) + (soundUsedDefault ? " (template default)" : ""))
                    + "; sfxEvents=" + soundEvents + "; roundSeconds=" + roundSeconds + "; maxLives=" + maxLives
                    + "; spawnCount=" + hits + " gem Image visible before Hit and hidden after Hit";
            }
            finally { audio.SfxPlayed -= OnSound; }
        }

        private static void VerifyGemRushEnd(GemRushGame game, Check check)
        {
            var serialized = new SerializedObject(game);
            int maxLives = serialized.FindProperty("maxLives").intValue;
            GameObject resultPanel = serialized.FindProperty("resultPanel").objectReferenceValue as GameObject;
            TMP_Text resultText = serialized.FindProperty("resultText").objectReferenceValue as TMP_Text;
            Require(!game.IsRunning, "The round did not end after missing gems.");
            Require(game.ActiveGemCount == 0, "Gems are still active after the round ended.");
            Require(resultPanel != null && resultPanel.activeInHierarchy, "The result panel is not visible after the round ended.");
            Require(resultText != null && resultText.text.Contains("Score "), "Result text does not show the score.");
            string panelText = resultText.text.Replace("\n", " | ");
            int finalScore = game.Score;
            game.Restart();
            Require(game.IsRunning, "Restart did not start a new round.");
            Require(game.Score == 0 && game.Lives == maxLives && game.ActiveGemCount == 0,
                "Restart did not reset score, lives or the board.");
            Require(resultPanel == null || !resultPanel.activeInHierarchy, "The result panel is still visible after Restart.");
            check.detail += "; round ended by misses: panel='" + panelText + "', finalScore=" + finalScore
                + ", panelVisible=True; Restart(): running=" + game.IsRunning + ", score=" + game.Score
                + ", lives=" + game.Lives + ", activeGems=" + game.ActiveGemCount + ", panelHidden=True";
        }

        private static void VerifyShopTrial(ShopTrial shop, out string detail)
        {
            var serialized = new SerializedObject(shop);
            AssetMetadata icon = Expected("shoptrial", "shoptrial.icon");
            AssetMetadata sound = Expected("shoptrial", "shoptrial.purchase_sound");
            AssetMetadata effect = Expected("shoptrial", "shoptrial.purchase_effect");
            Sprite iconValue = serialized.FindProperty("icon").objectReferenceValue as Sprite;
            AudioClip soundValue = serialized.FindProperty("purchaseSound").objectReferenceValue as AudioClip;
            GameObject effectValue = serialized.FindProperty("purchaseEffect").objectReferenceValue as GameObject;
            Require(iconValue != null && GameKitTemplateSceneBuilder.KeyOf(iconValue) == icon.objectKey,
                "ShopTrial icon is not the selected Sprite.");
            Require(soundValue != null && GameKitTemplateSceneBuilder.KeyOf(soundValue) == sound.objectKey,
                "ShopTrial purchaseSound is not the selected AudioClip.");
            Require(effectValue != null && GameKitTemplateSceneBuilder.KeyOf(effectValue) == effect.objectKey,
                "ShopTrial purchaseEffect is not the selected prefab.");
            Require(shop.IsReady && shop.IsConfigured, "ShopTrial is not ready or not configured.");

            // GameKitRuntime moves the shop root to DontDestroyOnLoad, so search from the component root.
            SpriteRenderer display = shop.GetComponentsInChildren<SpriteRenderer>(true)
                .FirstOrDefault(item => item.gameObject.name == "Gem display");
            Require(display != null && display.enabled && display.gameObject.activeInHierarchy && display.sprite != null,
                "The Gem display SpriteRenderer is missing or disabled.");
            Require(GameKitTemplateSceneBuilder.KeyOf(display.sprite) == icon.objectKey,
                "Gem display does not show the selected icon.");
            Camera camera = shop.GetComponentInChildren<Camera>(true);
            Require(camera != null, "Shop scene has no camera.");
            Vector3 viewport = camera.WorldToViewportPoint(display.transform.position);
            Require(viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f,
                "The shop icon display is outside the camera view.");

            FieldInfo starterField = typeof(ShopTrial).GetField("starter", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo refillField = typeof(ShopTrial).GetField("refill", BindingFlags.Instance | BindingFlags.NonPublic);
            ShopOffer starter = starterField == null ? null : starterField.GetValue(shop) as ShopOffer;
            ShopOffer refill = refillField == null ? null : refillField.GetValue(shop) as ShopOffer;
            Require(starter != null && refill != null && starter.icon == iconValue && refill.icon == iconValue,
                "Shop offers do not use the selected icon.");

            bool passed = shop.RunPurchaseCheck(out string purchaseDetail);
            Require(passed, "RunPurchaseCheck failed: " + purchaseDetail);
            detail = "icon=" + icon.objectName + " key=" + icon.objectKey + " localId=" + icon.localFileId
                + " (ShopTrial.icon, both offer icons and Gem display SpriteRenderer visible inside camera view); "
                + "sound=" + sound.objectName + " key=" + sound.objectKey + "; effect=" + effect.objectName + " key=" + effect.objectKey
                + "; purchase path: " + purchaseDetail;
        }

        private static int CountEffects(Scene scene, string name)
        {
            return scene.GetRootGameObjects().Count(root => root.name == name && root.activeInHierarchy);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
#endif
