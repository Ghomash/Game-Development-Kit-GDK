#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit.Editor
{
    /// <summary>
    /// Stage 7 checks: ShopTrial purchase/reward transactions, failure rollback, duplicate protection
    /// and persistence across a Play Mode reload. Uses a separate test save slot and removes it afterwards.
    /// </summary>
    [InitializeOnLoad]
    public static class GameKitShopFlowChecks
    {
        private const string StateKey = "GDK.ShopFlowChecks";
        private const string ReportPath = "Assets/GameKit/AI/ShopRewardChecksReport.json";
        private const int TestSlot = 77;
        private const string TempScenePath = "Assets/GameKit/Templates/ShopTrial_Rebuild.unity";

        [Serializable]
        private sealed class SceneEntry
        {
            public string path;
            public bool isLoaded;
            public bool isActive;
        }

        [Serializable]
        private sealed class Scenario
        {
            public string id;
            public string title;
            public string status = "pending";
            public string before;
            public string after;
            public string detail;
        }

        [Serializable]
        private sealed class RunState
        {
            public string status = "running";
            public SceneEntry[] previous;
            public List<Scenario> scenarios = new List<Scenario>();
            public int phase;
            public bool leavingPlay;
            public long deadline;
            public string currentId;
            public string currentTitle;
            public string mainSlotBefore;
            public bool mainSlotExistedBefore;
            public bool failed;
        }

        static GameKitShopFlowChecks()
        {
            if (!string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                EditorApplication.update += Tick;
        }

        [MenuItem("Ghomash/GameKit/Checks/Rebuild Shop Trial Scene (Stage 7)")]
        public static void RebuildShopTrialSceneMenu()
        {
            RebuildShopTrialScene();
        }

        public static void RebuildShopTrialScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Rebuild the Shop Trial scene in Edit Mode.");
            if (File.Exists(GameKitTemplateSceneBuilder.ToAbsolute(TempScenePath)))
                AssetDatabase.DeleteAsset(TempScenePath);
            TemplateSceneBuildResult result = GameKitTemplateSceneBuilder.Build("shoptrial", TempScenePath, GameKitTemplateSceneBuilder.DefaultSettings());
            if (!result.success) throw new InvalidOperationException(result.message);
            string source = GameKitTemplateSceneBuilder.ToAbsolute(TempScenePath);
            string target = GameKitTemplateSceneBuilder.ToAbsolute(GameKitTemplateSceneBuilder.ShopTrialOutputPath);
            File.Copy(source, target, true);
            AssetDatabase.DeleteAsset(TempScenePath);
            AssetDatabase.Refresh();
            Debug.Log("[GameKit][ShopFlowChecks] Rebuilt " + GameKitTemplateSceneBuilder.ShopTrialOutputPath + " using existing role selections.");
        }

        public static void VerifyDemoAssets()
        {
            ShopDefinition shop = AssetDatabase.LoadAssetAtPath<ShopDefinition>("Assets/GameKit/Project/Data/DemoShop.asset");
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/GameKit/Project/Data/DemoItem.asset");
            Vault.Wheel = AssetDatabase.LoadAssetAtPath<WheelDefinition>("Assets/GameKit/Templates/Data/TrialWheel.asset");
            Vault.Chest = AssetDatabase.LoadAssetAtPath<ChestDefinition>("Assets/GameKit/Templates/Data/TrialChest.asset");
            Vault.Item = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/GameKit/Templates/Data/TrialGem.asset");
            Debug.Log("[GameKit][ShopFlowChecks] DemoShop=" + (shop != null) + " DemoItem=" + (item != null)
                + " TrialWheel=" + (Vault.Wheel != null) + " TrialChest=" + (Vault.Chest != null) + " TrialGem=" + (Vault.Item != null)
                + " demoShopOffers=" + (shop == null ? 0 : shop.offers.Count) + " demoItemId=" + (item == null ? "" : item.id));
        }

        private static class Vault
        {
            public static WheelDefinition Wheel;
            public static ChestDefinition Chest;
            public static ItemDefinition Item;
        }

        [MenuItem("Ghomash/GameKit/Checks/Run Shop Flow Checks (Stage 7)")]
        public static void StartChecks()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !string.IsNullOrEmpty(global::UnityEditor.SessionState.GetString(StateKey, "")))
                return;

            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            if (setup.Length == 0 || setup.Any(entry => string.IsNullOrEmpty(entry.path))
                || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            {
                Debug.LogError("Save the current scenes before running Shop Flow checks.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameKitTemplateSceneBuilder.ShopTrialOutputPath) == null)
            {
                Debug.LogError("Missing Shop Trial scene. Build it from the Template Library first.");
                return;
            }

            var state = new RunState
            {
                previous = setup.Select(entry => new SceneEntry
                    { path = entry.path, isLoaded = entry.isLoaded, isActive = entry.isActive }).ToArray()
            };
            string mainPath = Path.Combine(Application.persistentDataPath, "gamekit_slot_0.json");
            state.mainSlotExistedBefore = File.Exists(mainPath);
            state.mainSlotBefore = File.Exists(mainPath) ? HashFile(mainPath) : "missing";

            EditorApplication.update += Tick;
            state.phase = 0;
            OpenShopScene(state, true);
        }

        private static void OpenShopScene(RunState state, bool deleteTestSlot)
        {
            try
            {
                Scene opened = EditorSceneManager.OpenScene(GameKitTemplateSceneBuilder.ShopTrialOutputPath, OpenSceneMode.Single);
                ShopTrial[] shops = opened.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ShopTrial>(true)).ToArray();
                if (shops.Length != 1 || !shops[0].IsConfigured)
                    throw new InvalidOperationException("The shop scene must contain one configured ShopTrial.");
                SaveSystem save = shops[0].GetComponent<SaveSystem>();
                if (save == null) throw new InvalidOperationException("ShopTrial scene has no SaveSystem.");
                SerializedObject serialized = new SerializedObject(save);
                serialized.FindProperty("defaultSlot").intValue = TestSlot;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                if (deleteTestSlot) save.DeleteSlot(TestSlot);
                state.leavingPlay = false;
                state.deadline = DateTime.UtcNow.AddSeconds(120).Ticks;
                Store(state);
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception)
            {
                state.failed = true;
                state.currentId = "scene_setup";
                state.currentTitle = "آماده‌سازی صحنه";
                RecordFailure(state, exception.Message);
                CompletePhase(state, false, exception.Message);
            }
        }

        private static void Tick()
        {
            string json = global::UnityEditor.SessionState.GetString(StateKey, "");
            if (string.IsNullOrEmpty(json)) return;
            RunState state = JsonUtility.FromJson<RunState>(json);
            if (state.leavingPlay)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (state.failed) { Finish(state); return; }
                if (state.phase == 0)
                {
                    state.phase = 1;
                    OpenShopScene(state, false);
                    return;
                }
                Finish(state);
                return;
            }
            if (DateTime.UtcNow.Ticks > state.deadline)
            {
                RecordFailure(state, "Timed out waiting for Play Mode checks.");
                CompletePhase(state, false, "Timed out.");
                return;
            }
            if (!EditorApplication.isPlaying) return;

            try
            {
                ShopTrial[] shops = UnityEngine.Object.FindObjectsByType<ShopTrial>(FindObjectsSortMode.None);
                if (shops.Length != 1 || !shops[0].IsReady) return;
                ShopTrial trial = shops[0];
                if (trial.Save == null || trial.Shop == null || trial.Currency == null || trial.Inventory == null) return;
                if (state.phase == 0)
                {
                    RunFreshChecks(state, trial);
                    CompletePhase(state, true, "Fresh purchase, failure rollback, chest and wheel checks completed.");
                }
                else
                {
                    RunReloadChecks(state, trial);
                    CompletePhase(state, true, "Reload checks completed.");
                }
            }
            catch (Exception exception)
            {
                state.failed = true;
                RecordFailure(state, exception.Message);
                CompletePhase(state, false, exception.Message);
            }
        }

        private static void RunFreshChecks(RunState state, ShopTrial trial)
        {
            CurrencySystem currency = trial.Currency;
            InventorySystem inventory = trial.Inventory;
            ShopSystem shop = trial.Shop;
            SaveSystem save = trial.Save;
            RewardGrantService grants = trial.RewardGrants;
            ChestSystem chest = trial.Chest;
            WheelSystem wheel = trial.Wheel;
            Require(grants != null && chest != null && wheel != null, "Reward services are missing from the shop scene.");
            Require(trial.ChestDefinition != null && trial.WheelDefinition != null, "Chest or Wheel definition is missing.");
            Require(trial.Starter != null && trial.Refill != null, "Shop offers are missing.");
            string slotPath = save.GetPath(TestSlot);
            long startCoins = currency.Get(trial.CurrencyId);
            int startGems = inventory.Get(trial.ItemId);
            Require(startCoins == trial.StartingCoins && startGems == 0, "Fresh test profile did not start at the configured state.");

            BeginScenario(state, "successful_purchase", "خرید موفق در ShopTrial");
            string before1 = $"Coins={startCoins}, Gems={startGems}, starterCount={shop.GetPurchaseCount(trial.Starter.id)}, Hud=[{trial.HudText}]";
            ShopTransactionResult purchase = trial.BuyStarter("req-starter-1");
            Require(purchase.success, "Successful purchase failed: " + purchase.Message);
            Require(currency.Get(trial.CurrencyId) == 40 && inventory.Get(trial.ItemId) == 1, "Expected Coins 100->40 and Gems 0->1.");
            Require(shop.GetPurchaseCount(trial.Starter.id) == 1, "Starter purchase count was not recorded.");
            Require(trial.HudText.Contains("Coins: 40") && trial.HudText.Contains("Gems: 1") && trial.HudText.Contains("x1"),
                "HUD text does not match runtime state: " + trial.HudText);
            Require(File.Exists(slotPath), "Save file was not written after the purchase.");
            Require(save.Load(), "Saved state could not be loaded right after purchase.");
            Require(currency.Get(trial.CurrencyId) == 40 && inventory.Get(trial.ItemId) == 1 && shop.GetPurchaseCount(trial.Starter.id) == 1,
                "Loaded saved state does not match the successful purchase.");
            string after1 = $"Coins={currency.Get(trial.CurrencyId)}, Gems={inventory.Get(trial.ItemId)}, starterCount={shop.GetPurchaseCount(trial.Starter.id)}, Hud=[{trial.HudText}], saved=True";
            AddScenario(state, "successful_purchase", "خرید موفق در ShopTrial", before1, after1,
                "Offer trial.starter price=60 oneTime=true; result=success; saved state reload matches runtime.");

            BeginScenario(state, "insufficient_funds", "موجودی ناکافی");
            string before2 = $"Coins={currency.Get(trial.CurrencyId)}, Gems={inventory.Get(trial.ItemId)}, refillCount={shop.GetPurchaseCount(trial.Refill.id)}";
            string hash2 = HashFile(slotPath);
            ShopTransactionResult poor = trial.BuyRefill("req-refill-insufficient");
            Require(!poor.success && poor.failureReason == ShopFailureReason.MissingCurrency, "Expected MissingCurrency, got " + poor.Message);
            Require(currency.Get(trial.CurrencyId) == 40 && inventory.Get(trial.ItemId) == 1 && shop.GetPurchaseCount(trial.Refill.id) == 0,
                "Insufficient funds changed currency, inventory or purchase count.");
            Require(HashFile(slotPath) == hash2, "Insufficient funds changed the saved file.");
            AddScenario(state, "insufficient_funds", "موجودی ناکافی", before2,
                $"Coins=40, Gems=1, refillCount=0, saveHashUnchanged={HashFile(slotPath) == hash2}",
                "Refill price 50 > Coins 40; result=MissingCurrency; no state or save change.");

            BeginScenario(state, "repeat_one_time", "تکرار خرید یک‌بارمصرف");
            string before3 = $"Coins={currency.Get(trial.CurrencyId)}, Gems={inventory.Get(trial.ItemId)}, starterCount={shop.GetPurchaseCount(trial.Starter.id)}";
            string hash3 = HashFile(slotPath);
            ShopTransactionResult repeat = trial.BuyStarter("req-starter-2");
            Require(!repeat.success && repeat.failureReason == ShopFailureReason.AlreadyPurchased, "Expected AlreadyPurchased, got " + repeat.Message);
            Require(currency.Get(trial.CurrencyId) == 40 && inventory.Get(trial.ItemId) == 1 && shop.GetPurchaseCount(trial.Starter.id) == 1,
                "Repeated one-time purchase changed state.");
            Require(HashFile(slotPath) == hash3, "Repeated one-time purchase changed save file.");
            AddScenario(state, "repeat_one_time", "تکرار خرید یک‌بارمصرف", before3,
                $"Coins=40, Gems=1, starterCount=1, result=AlreadyPurchased, saveHashUnchanged={HashFile(slotPath) == hash3}",
                "Second starter purchase blocked by oneTime flag; no cost, item or save change.");

            BeginScenario(state, "repeatable_offer", "پیشنهاد تکرارپذیر");
            string before4 = $"Coins={currency.Get(trial.CurrencyId)}, Gems={inventory.Get(trial.ItemId)}, refillCount={shop.GetPurchaseCount(trial.Refill.id)}";
            long earned = trial.EarnCurrency(trial.EarnAmount);
            Require(earned == 65, "Earn currency path gave unexpected coins: " + earned);
            ShopTransactionResult refill1 = trial.BuyRefill("req-refill-1");
            Require(refill1.success, "First refill purchase failed: " + refill1.Message);
            Require(currency.Get(trial.CurrencyId) == 15 && inventory.Get(trial.ItemId) == 2 && shop.GetPurchaseCount(trial.Refill.id) == 1,
                "First repeatable purchase state is wrong.");
            string hash4 = HashFile(slotPath);
            ShopTransactionResult duplicate = trial.BuyRefill("req-refill-1");
            Require(!duplicate.success && duplicate.failureReason == ShopFailureReason.DuplicateRequest,
                "Duplicate request id was not rejected: " + duplicate.Message);
            Require(currency.Get(trial.CurrencyId) == 15 && inventory.Get(trial.ItemId) == 2 && shop.GetPurchaseCount(trial.Refill.id) == 1,
                "Duplicate request changed runtime state.");
            Require(HashFile(slotPath) == hash4, "Duplicate request changed saved state.");
            Require(trial.EarnCurrency(60) == 75, "Second earn did not give expected coins.");
            ShopTransactionResult refill2 = trial.BuyRefill("req-refill-2");
            Require(refill2.success, "Independent repeatable purchase failed: " + refill2.Message);
            Require(currency.Get(trial.CurrencyId) == 25 && inventory.Get(trial.ItemId) == 3 && shop.GetPurchaseCount(trial.Refill.id) == 2,
                "Second independent purchase state is wrong.");
            AddScenario(state, "repeatable_offer", "پیشنهاد تکرارپذیر", before4,
                $"Coins={currency.Get(trial.CurrencyId)}, Gems={inventory.Get(trial.ItemId)}, refillCount={shop.GetPurchaseCount(trial.Refill.id)}",
                "Earned +25 via CurrencySystem.Add (path used by Demo) then bought refill: 65->15, gems 1->2, count 0->1. "
                + "Same request id req-refill-1 returned DuplicateRequest with no state/save change. Earned +60 (15->75), new request req-refill-2 succeeded: 75->25, gems 2->3, count 1->2.");

            BeginScenario(state, "failure_mid_purchase", "شکست در میانهٔ خرید");
            currency.Set(trial.CurrencyId, 100);
            save.Save();
            string before5 = $"Coins={currency.Get(trial.CurrencyId)}, Gems={inventory.Get(trial.ItemId)}, refillCount={shop.GetPurchaseCount(trial.Refill.id)}, saveHash={HashFile(slotPath).Substring(0, 8)}";
            string failHash = HashFile(slotPath);
            int purchasedEvents = 0;
            int failedEvents = 0;
            Action<ShopOffer> onPurchased = _ => purchasedEvents++;
            Action<ShopTransactionResult> onFailed = _ => failedEvents++;
            shop.Purchased += onPurchased;
            shop.TransactionFailed += onFailed;
            try
            {
                ShopSystem.TestFailDuringItemGrant = _ => throw new InvalidOperationException("Injected item grant failure");
                ShopTransactionResult grantFail = trial.PurchaseWithRequest(trial.Refill, "req-fail-grant");
                Require(!grantFail.success && grantFail.failureReason == ShopFailureReason.GrantFailed,
                    "Injected item grant failure was not reported: " + grantFail.Message);
                Require(currency.Get(trial.CurrencyId) == 100 && inventory.Get(trial.ItemId) == 3 && shop.GetPurchaseCount(trial.Refill.id) == 2,
                    "Item grant failure left partial runtime state.");
                Require(HashFile(slotPath) == failHash, "Item grant failure changed saved file.");
                Require(purchasedEvents == 0 && failedEvents == 1, "Item grant failure fired wrong events.");
                ShopSystem.TestFailDuringItemGrant = null;

                SaveSystem.TestFailBeforeWrite = _ => throw new IOException("Injected save failure");
                ShopTransactionResult saveFail = trial.PurchaseWithRequest(trial.Refill, "req-fail-save");
                Require(!saveFail.success && saveFail.failureReason == ShopFailureReason.SaveFailed,
                    "Injected save failure was not reported: " + saveFail.Message);
                Require(currency.Get(trial.CurrencyId) == 100 && inventory.Get(trial.ItemId) == 3 && shop.GetPurchaseCount(trial.Refill.id) == 2,
                    "Save failure left partial runtime state.");
                Require(HashFile(slotPath) == failHash, "Save failure changed saved file.");
                Require(purchasedEvents == 0 && failedEvents == 2, "Save failure fired wrong events.");
                SaveSystem.TestFailBeforeWrite = null;

                Require(save.Load(), "Could not reload after injected failures.");
                Require(currency.Get(trial.CurrencyId) == 100 && inventory.Get(trial.ItemId) == 3 && shop.GetPurchaseCount(trial.Refill.id) == 2,
                    "State after reload does not match state before failed purchases.");

                ShopTransactionResult recovery = trial.BuyRefill("req-recover");
                Require(recovery.success, "Purchase after cleared failures did not succeed: " + recovery.Message);
                Require(currency.Get(trial.CurrencyId) == 50 && inventory.Get(trial.ItemId) == 4 && shop.GetPurchaseCount(trial.Refill.id) == 3,
                    "Recovery purchase state is wrong.");
            }
            finally
            {
                ShopSystem.TestFailDuringItemGrant = null;
                SaveSystem.TestFailBeforeWrite = null;
                shop.Purchased -= onPurchased;
                shop.TransactionFailed -= onFailed;
            }
            AddScenario(state, "failure_mid_purchase", "شکست در میانهٔ خرید", before5,
                $"after grant-fail: Coins=100, Gems=3, refillCount=2, result=GrantFailed, saveHashUnchanged=True; "
                + $"after save-fail: Coins=100, Gems=3, refillCount=2, result=SaveFailed, saveHashUnchanged=True; after save.Load: 100/3/2; "
                + $"recovery purchase: Coins={currency.Get(trial.CurrencyId)}, Gems={inventory.Get(trial.ItemId)}, refillCount={shop.GetPurchaseCount(trial.Refill.id)}",
                "Hooks ShopSystem.TestFailDuringItemGrant and SaveSystem.TestFailBeforeWrite injected an exception after item add and before disk write. "
                + "Both returned failure, rolled back currency/inventory/shop state and did not fire Purchased. A new purchase after clearing hooks succeeded.");

            BeginScenario(state, "chest_wheel_duplicates", "تکرار دریافت پاداش Chest و Wheel");
            string before6 = $"Coins={currency.Get(trial.CurrencyId)}, Gems={inventory.Get(trial.ItemId)}, grants=[{grants.CaptureJson().Length} bytes]";
            int openedEvents = 0;
            int spunEvents = 0;
            Action<Reward> onOpened = _ => openedEvents++;
            Action<Reward> onSpun = _ => spunEvents++;
            chest.Opened += onOpened;
            wheel.Spun += onSpun;
            try
            {
                Reward[] firstChest = trial.OpenChest("chest-claim-1");
                Require(firstChest.Any(r => r != null), "First chest open gave no reward.");
                Require(currency.Get(trial.CurrencyId) == 80 && openedEvents == 1, "Chest reward or event count is wrong.");
                string afterChestHash = HashFile(slotPath);
                Reward[] secondChest = trial.OpenChest("chest-claim-1");
                Require(secondChest.Length == 0 && currency.Get(trial.CurrencyId) == 80 && openedEvents == 1,
                    "Repeated chest claim granted a second reward.");
                Require(HashFile(slotPath) == afterChestHash, "Repeated chest claim changed saved file.");
                Require(grants.IsGranted("chest:trial.chest:chest-claim-1:0"), "Chest claim transaction was not persisted.");

                Reward firstWheel = trial.SpinWheel("wheel-claim-1");
                Require(firstWheel != null && inventory.Get(trial.ItemId) == 5 && spunEvents == 1, "Wheel reward or event count is wrong.");
                string afterWheelHash = HashFile(slotPath);
                Reward secondWheel = trial.SpinWheel("wheel-claim-1");
                Require(secondWheel == null && inventory.Get(trial.ItemId) == 5 && spunEvents == 1,
                    "Repeated wheel claim granted a second reward.");
                Require(HashFile(slotPath) == afterWheelHash, "Repeated wheel claim changed saved file.");
                Require(grants.IsGranted("wheel:trial.wheel:wheel-claim-1"), "Wheel claim transaction was not persisted.");

                Require(save.Load(), "Could not reload after reward claims.");
                Require(trial.OpenChest("chest-claim-1").Length == 0 && trial.SpinWheel("wheel-claim-1") == null,
                    "Reloaded state allowed the same claim id to grant again.");
                Require(currency.Get(trial.CurrencyId) == 80 && inventory.Get(trial.ItemId) == 5,
                    "Reloaded state after reward duplicate check is wrong.");

                SaveSystem.TestFailBeforeWrite = _ => throw new IOException("Injected reward save failure");
                Reward failedWheel = trial.SpinWheel("wheel-fail-save");
                Require(failedWheel == null && inventory.Get(trial.ItemId) == 5 && spunEvents == 1 && !grants.IsGranted("wheel:trial.wheel:wheel-fail-save"),
                    "Failed wheel save left reward state behind.");
                SaveSystem.TestFailBeforeWrite = null;

                Reward retriedWheel = trial.SpinWheel("wheel-fail-save");
                Require(retriedWheel != null && inventory.Get(trial.ItemId) == 6 && spunEvents == 2,
                    "Retry after failed wheel save did not grant once.");
            }
            finally
            {
                SaveSystem.TestFailBeforeWrite = null;
                chest.Opened -= onOpened;
                wheel.Spun -= onSpun;
            }
            AddScenario(state, "chest_wheel_duplicates", "تکرار دریافت پاداش Chest و Wheel", before6,
                $"Coins={currency.Get(trial.CurrencyId)}, Gems={inventory.Get(trial.ItemId)}, chestClaimGranted=1, wheelClaimGranted=1, openedEvents={openedEvents}, spunEvents={spunEvents}",
                "Chest claim chest-claim-1 granted +30 coins once (50->80); repeated calls and post-save.Load call returned empty and fired no event. "
                + "Wheel claim wheel-claim-1 granted +1 gem once (4->5); repeated/post-reload calls returned null. "
                + "Injected save failure during wheel spin rolled back gem and did not record the grant; retry with same claim id succeeded once (5->6).");
        }

        private static void RunReloadChecks(RunState state, ShopTrial trial)
        {
            CurrencySystem currency = trial.Currency;
            InventorySystem inventory = trial.Inventory;
            ShopSystem shop = trial.Shop;
            SaveSystem save = trial.Save;
            RewardGrantService grants = trial.RewardGrants;
            Require(save.HasSave(TestSlot), "Test save slot is missing after Play Mode reload.");
            Require(currency.Get(trial.CurrencyId) == 80 && inventory.Get(trial.ItemId) == 6,
                "Reload did not restore currency/inventory: Coins=" + currency.Get(trial.CurrencyId) + " Gems=" + inventory.Get(trial.ItemId));
            Require(shop.GetPurchaseCount(trial.Starter.id) == 1 && shop.GetPurchaseCount(trial.Refill.id) == 3,
                "Reload did not restore purchase counts.");
            Require(trial.HudText.Contains("Coins: 80") && trial.HudText.Contains("Gems: 6") && trial.HudText.Contains("Trial Gem")
                && trial.HudText.Contains("x6"), "Reloaded HUD text is out of sync: " + trial.HudText);

            BeginScenario(state, "reopen_player", "بازکردن دوباره (Play Mode reload)");
            string before7 = $"Coins={currency.Get(trial.CurrencyId)}, Gems={inventory.Get(trial.ItemId)}, starterCount={shop.GetPurchaseCount(trial.Starter.id)}, "
                + $"refillCount={shop.GetPurchaseCount(trial.Refill.id)}, Hud=[{trial.HudText}]";
            string reloadHud = trial.HudText;
            ShopTransactionResult oneTimeAgain = trial.BuyStarter("req-after-reload-one-time");
            Require(!oneTimeAgain.success && oneTimeAgain.failureReason == ShopFailureReason.AlreadyPurchased,
                "One-time purchase state did not survive reload.");
            Require(trial.BuyRefill("req-refill-1").failureReason == ShopFailureReason.DuplicateRequest,
                "Duplicate request record did not survive reload.");
            Require(trial.OpenChest("chest-claim-1").Length == 0, "Chest claim became grantable again after reload.");
            Require(trial.SpinWheel("wheel-claim-1") == null, "Wheel claim became grantable again after reload.");
            Require(grants.IsGranted("chest:trial.chest:chest-claim-1:0") && grants.IsGranted("wheel:trial.wheel:wheel-claim-1"),
                "Reward claim records are missing after reload.");
            Require(currency.Get(trial.CurrencyId) == 80 && inventory.Get(trial.ItemId) == 6,
                "Blocked post-reload operations changed state.");

            ShopTransactionResult newAfterReload = trial.BuyRefill("req-after-reload-new");
            Require(newAfterReload.success, "New repeatable purchase after reload failed: " + newAfterReload.Message);
            Require(currency.Get(trial.CurrencyId) == 30 && inventory.Get(trial.ItemId) == 7
                && shop.GetPurchaseCount(trial.Refill.id) == 4, "Post-reload purchase state is wrong.");
            Require(save.Load() && currency.Get(trial.CurrencyId) == 30 && inventory.Get(trial.ItemId) == 7
                && shop.GetPurchaseCount(trial.Refill.id) == 4, "Post-reload purchase was not saved.");
            AddScenario(state, "reopen_player", "بازکردن دوباره (Play Mode reload)", before7,
                $"after reload: Coins=80, Gems=6, starterCount=1, refillCount=3, Hud=[{reloadHud}]; "
                + $"after new purchase: Coins={currency.Get(trial.CurrencyId)}, Gems={inventory.Get(trial.ItemId)}, refillCount={shop.GetPurchaseCount(trial.Refill.id)}",
                "Play Mode was fully exited and re-entered on the same test save slot; ShopTrial.Start loaded the saved profile. "
                + "Currency, Inventory, one-time starter state, refill count, request ids and Chest/Wheel claim grants persisted. "
                + "A new repeatable purchase after reload succeeded and was saved.");

            save.DeleteSlot(TestSlot);
            Require(!save.HasSave(TestSlot), "Test save slot was not removed.");
        }

        private static void CompletePhase(RunState state, bool cleanExit, string message)
        {
            state.leavingPlay = true;
            Store(state);
            if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
            if (!cleanExit) Debug.LogWarning("[GameKit][ShopFlowChecks] " + message);
        }

        private static void BeginScenario(RunState state, string id, string title)
        {
            state.currentId = id;
            state.currentTitle = title;
            Store(state);
        }

        private static void AddScenario(RunState state, string id, string title, string before, string after, string detail)
        {
            state.scenarios.Add(new Scenario
            {
                id = id, title = title, status = "passed", before = before, after = after, detail = detail
            });
            state.currentId = null;
            state.currentTitle = null;
        }

        private static void RecordFailure(RunState state, string message)
        {
            if (string.IsNullOrEmpty(state.currentId))
            {
                state.currentId = "phase_" + state.phase;
                state.currentTitle = "خطای فاز " + (state.phase == 0 ? "آزمون اصلی" : "بارگذاری مجدد");
            }
            bool exists = state.scenarios.Any(s => s.id == state.currentId && s.status == "failed");
            if (exists) return;
            state.scenarios.Add(new Scenario
            {
                id = state.currentId, title = state.currentTitle, status = "failed",
                before = "", after = "", detail = message
            });
            state.currentId = null;
        }

        private static void Store(RunState state)
        {
            global::UnityEditor.SessionState.SetString(StateKey, JsonUtility.ToJson(state));
        }

        private static void Finish(RunState state)
        {
            EditorApplication.update -= Tick;
            global::UnityEditor.SessionState.EraseString(StateKey);
            string mainPath = Path.Combine(Application.persistentDataPath, "gamekit_slot_0.json");
            bool mainExistsAfter = File.Exists(mainPath);
            string mainAfter = mainExistsAfter ? HashFile(mainPath) : "missing";
            bool mainUntouched = state.mainSlotExistedBefore == mainExistsAfter && state.mainSlotBefore == mainAfter;
            state.scenarios.Add(new Scenario
            {
                id = "separate_test_profile",
                title = "پروفایل آزمایشی جداگانه",
                status = mainUntouched ? "passed" : "failed",
                before = "slot0=" + (state.mainSlotExistedBefore ? "exists" : "missing"),
                after = "slot0=" + (mainExistsAfter ? "exists" : "missing") + ", slot77=deleted",
                detail = "Test profile used save slot 77 and deleted it at the end; main save slot 0 hash unchanged=" + mainUntouched
            });
            // Always clean the test slot, including after a failed run.
            string testPath = Path.Combine(Application.persistentDataPath, "gamekit_slot_" + TestSlot + ".json");
            if (File.Exists(testPath)) File.Delete(testPath);
            if (File.Exists(SaveFileStore.BackupPath(testPath))) File.Delete(SaveFileStore.BackupPath(testPath));
            if (File.Exists(SaveFileStore.TempPath(testPath))) File.Delete(SaveFileStore.TempPath(testPath));
            state.status = !state.failed && state.scenarios.Count > 0 && state.scenarios.All(s => s.status == "passed") ? "passed_play_mode" : "failed";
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
                Debug.Log("[GameKit][ShopFlowChecks] status=" + state.status + " report=" + ReportPath);
            }
        }

        private static string HashFile(string path)
        {
            if (!File.Exists(path)) return "missing";
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] bytes = sha.ComputeHash(stream);
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
#endif
