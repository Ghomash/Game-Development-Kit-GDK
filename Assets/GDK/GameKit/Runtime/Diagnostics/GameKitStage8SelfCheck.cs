using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit
{
    /// <summary>
    /// Stage 8 self-check that runs inside a real Player build. It is inactive unless the
    /// Player is started with -gdkStage8 fresh|relaunch (and optional -gdkStage8Report path,
    /// -gdkStage8Slot number). It works only on its own test save slot and never touches slot 0.
    /// </summary>
    public static class GameKitStage8Entry
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            string phase = FindArg(args, "-gdkStage8");
            if (string.IsNullOrEmpty(phase)) return;
            string report = FindArg(args, "-gdkStage8Report");
            int slot = 88;
            int parsed;
            if (int.TryParse(FindArg(args, "-gdkStage8Slot"), out parsed) && parsed > 0) slot = parsed;
            GameObject host = new GameObject("GDK Stage 8 Self Check");
            UnityEngine.Object.DontDestroyOnLoad(host);
            GameKitStage8PlayerDriver driver = host.AddComponent<GameKitStage8PlayerDriver>();
            driver.Configure(phase, slot, report);
        }

        private static string FindArg(string[] args, string name)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return i + 1 < args.Length ? args[i + 1] : null;
            return null;
        }
    }

    [Serializable]
    public sealed class Stage8Scenario
    {
        public string id;
        public string status;
        public string detail;
    }

    [Serializable]
    public sealed class Stage8PlayerReport
    {
        public string status;
        public string phase;
        public int slot;
        public string unityVersion;
        public string platform;
        public string persistentDataPath;
        public string slotPath;
        public string mainSlotBefore;
        public string mainSlotAfter;
        public bool mainSlotUntouched;
        public string chestClaimId;
        public string wheelClaimId;
        public string hudText;
        public List<Stage8Scenario> scenarios = new List<Stage8Scenario>();
    }

    [Serializable]
    public sealed class Stage8Baseline
    {
        public string mainSlotHash;
        public string chestClaimId;
        public string wheelClaimId;
        public long coins;
        public int gems;
        public int starterCount;
        public int refillCount;
    }

    public sealed class GameKitStage8PlayerDriver : MonoBehaviour
    {
        private string phase;
        private int slot;
        private string reportPath;
        private bool slotConfigured;

        public void Configure(string checkPhase, int checkSlot, string checkReportPath)
        {
            phase = checkPhase;
            slot = checkSlot;
            reportPath = checkReportPath;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (slotConfigured) return;
            SaveSystem save = FindFirst<SaveSystem>();
            if (save == null) return;
            save.SetActiveSlot(slot);
            if (phase == "fresh") save.DeleteSlot(slot);
            slotConfigured = true;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private IEnumerator Start()
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            ShopTrial trial = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                trial = FindFirst<ShopTrial>();
                if (trial != null && trial.IsReady && trial.Save != null && slotConfigured) break;
                trial = null;
                yield return null;
            }
            if (trial == null)
            {
                var failed = NewReport();
                failed.scenarios.Add(Fail("setup", "ShopTrial did not become ready."));
                Finish(failed, 2);
                yield break;
            }
            yield return null;

            var report = NewReport();
            try
            {
                if (phase == "fresh") RunFresh(trial, report);
                else if (phase == "relaunch") RunRelaunch(trial, report);
                else report.scenarios.Add(Fail("phase", "Unknown phase: " + phase));
            }
            catch (Exception exception)
            {
                report.scenarios.Add(Fail("exception", exception.GetType().Name + ": " + exception.Message));
            }

            bool passed = report.scenarios.Count > 0;
            for (int i = 0; i < report.scenarios.Count; i++) if (report.scenarios[i].status != "passed") passed = false;
            report.status = passed ? "passed_player_build" : "failed";
            Finish(report, passed ? 0 : 1);
        }

        private Stage8PlayerReport NewReport()
        {
            ShopTrial trial = FindFirst<ShopTrial>();
            SaveSystem save = FindFirst<SaveSystem>();
            return new Stage8PlayerReport
            {
                phase = phase,
                slot = slot,
                unityVersion = Application.unityVersion,
                platform = Application.platform.ToString(),
                persistentDataPath = Application.persistentDataPath,
                slotPath = save != null ? save.GetPath(slot) : "",
                mainSlotBefore = HashFile(MainSlotPath())
            };
        }

        private void RunFresh(ShopTrial trial, Stage8PlayerReport report)
        {
            CurrencySystem currency = trial.Currency;
            InventorySystem inventory = trial.Inventory;
            ShopSystem shop = trial.Shop;
            SaveSystem save = trial.Save;
            RewardGrantService grants = trial.RewardGrants;
            Require(save.ActiveSlot == slot && save.GetPath(slot).Contains("gamekit_slot_" + slot + ".json"),
                "Active slot is not the test slot " + slot + ".");
            Require(!save.HasSave(slot), "Test slot was not clean at start.");
            report.scenarios.Add(Pass("test_slot_isolation", "Player used save slot " + slot + " (" + save.GetPath(slot) + ")."));

            Require(currency.Get(trial.CurrencyId) == trial.StartingCoins && inventory.Get(trial.ItemId) == 0,
                "Fresh profile did not start at the configured state.");
            Require(trial.IsConfigured, "ShopTrial is not configured in the Player scene.");
            report.scenarios.Add(Pass("fresh_state", "Coins=" + currency.Get(trial.CurrencyId) + ", Gems=" + inventory.Get(trial.ItemId)));

            AudioManager audio = trial.GetComponent<AudioManager>();
            int sfxCount = 0;
            Action<AudioCue> onSfx = cue => { if (cue != null) sfxCount++; };
            int purchasedEvents = 0;
            int failedEvents = 0;
            int busEvents = 0;
            Action<ShopOffer> onPurchased = _ => purchasedEvents++;
            Action<ShopTransactionResult> onFailed = _ => failedEvents++;
            Action<ShopTransactionResult> onBus = _ => busEvents++;
            audio.SfxPlayed += onSfx;
            shop.Purchased += onPurchased;
            shop.TransactionFailed += onFailed;
            GameKitRuntime.Instance.Events.Subscribe(onBus);
            try
            {
                ShopTransactionResult first = trial.BuyStarter("stage8-req-starter");
                Require(first.success, "Starter purchase failed: " + first.Message);
                Require(currency.Get(trial.CurrencyId) == 40 && inventory.Get(trial.ItemId) == 1 && shop.GetPurchaseCount(trial.Starter.id) == 1,
                    "Starter purchase state is wrong.");
                Require(purchasedEvents == 1 && busEvents == 1 && failedEvents == 0 && sfxCount == 1,
                    "Purchase events are wrong: Purchased=" + purchasedEvents + ", Bus=" + busEvents + ", Failed=" + failedEvents + ", Sfx=" + sfxCount + ".");
                Require(trial.HudText.Contains("Coins: 40") && trial.HudText.Contains("Gems: 1") && trial.HudText.Contains("x1"),
                    "HUD text does not match runtime state: " + trial.HudText);
                Require(save.HasSave(slot) && File.Exists(save.GetPath(slot)), "Save file was not written after purchase.");
                report.scenarios.Add(Pass("purchase_audio_events_hud",
                    "Starter bought: Coins 100->40, Gems 0->1, Purchased=1, Bus=1, SfxPlayed=1, save file written, Hud=[" + trial.HudText + "]."));

                string hashAfterFirst = HashFile(save.GetPath(slot));
                ShopTransactionResult repeatOneTime = trial.BuyStarter("stage8-req-starter-2");
                Require(repeatOneTime.failureReason == ShopFailureReason.AlreadyPurchased && failedEvents == 1,
                    "One-time offer was not blocked: " + repeatOneTime.Message);
                Require(HashFile(save.GetPath(slot)) == hashAfterFirst, "Blocked one-time purchase changed the save file.");
                report.scenarios.Add(Pass("repeat_one_time", "Second starter purchase returned AlreadyPurchased; save unchanged; TransactionFailed=1."));

                Require(trial.EarnCurrency(trial.EarnAmount) == 65, "EarnCurrency did not add 25 coins.");
                ShopTransactionResult refill = trial.BuyRefill("stage8-req-refill");
                Require(refill.success && currency.Get(trial.CurrencyId) == 15 && inventory.Get(trial.ItemId) == 2,
                    "Repeatable purchase state is wrong: " + refill.Message);
                Require(purchasedEvents == 2 && busEvents == 2 && failedEvents == 1 && sfxCount == 2,
                    "Repeatable purchase counters are wrong.");
                string hashAfterRefill = HashFile(save.GetPath(slot));
                ShopTransactionResult duplicate = trial.BuyRefill("stage8-req-refill");
                Require(duplicate.failureReason == ShopFailureReason.DuplicateRequest && failedEvents == 2,
                    "Duplicate request was not blocked: " + duplicate.Message);
                Require(currency.Get(trial.CurrencyId) == 15 && inventory.Get(trial.ItemId) == 2 && HashFile(save.GetPath(slot)) == hashAfterRefill,
                    "Duplicate request changed state or save.");
                report.scenarios.Add(Pass("duplicate_request", "Refill purchase succeeded (Coins 65->15, Gems 1->2); same requestId returned DuplicateRequest with no state or save change."));

                string hashBeforePoor = HashFile(save.GetPath(slot));
                ShopTransactionResult poor = trial.BuyRefill("stage8-req-poor");
                Require(poor.failureReason == ShopFailureReason.MissingCurrency && failedEvents == 3,
                    "Insufficient funds check failed: " + poor.Message);
                Require(currency.Get(trial.CurrencyId) == 15 && inventory.Get(trial.ItemId) == 2 && HashFile(save.GetPath(slot)) == hashBeforePoor,
                    "Insufficient funds changed state or save.");
                report.scenarios.Add(Pass("insufficient_funds", "Refill price 50 > Coins 15 returned MissingCurrency; no state or save change."));

                currency.Set(trial.CurrencyId, 100);
                save.Save();
                string hashBeforeFail = HashFile(save.GetPath(slot));
                ShopSystem.TestFailDuringItemGrant = _ => throw new InvalidOperationException("Injected item grant failure");
                ShopTransactionResult grantFail = trial.BuyRefill("stage8-req-fail-grant");
                ShopSystem.TestFailDuringItemGrant = null;
                Require(grantFail.failureReason == ShopFailureReason.GrantFailed && failedEvents == 4 && purchasedEvents == 2,
                    "Item grant failure was not reported or fired wrong events: " + grantFail.Message + ", failed=" + failedEvents + ", purchased=" + purchasedEvents);
                Require(currency.Get(trial.CurrencyId) == 100 && inventory.Get(trial.ItemId) == 2 && shop.GetPurchaseCount(trial.Refill.id) == 1
                    && HashFile(save.GetPath(slot)) == hashBeforeFail,
                    "Item grant failure left partial state or changed save.");
                SaveSystem.TestFailBeforeWrite = _ => throw new IOException("Injected save failure");
                ShopTransactionResult saveFail = trial.BuyRefill("stage8-req-fail-save");
                SaveSystem.TestFailBeforeWrite = null;
                Require(saveFail.failureReason == ShopFailureReason.SaveFailed && failedEvents == 5 && purchasedEvents == 2,
                    "Save failure was not reported or fired wrong events: " + saveFail.Message + ", failed=" + failedEvents + ", purchased=" + purchasedEvents);
                Require(currency.Get(trial.CurrencyId) == 100 && inventory.Get(trial.ItemId) == 2 && shop.GetPurchaseCount(trial.Refill.id) == 1
                    && HashFile(save.GetPath(slot)) == hashBeforeFail,
                    "Save failure left partial state or changed save.");
                Require(save.Load() && currency.Get(trial.CurrencyId) == 100 && inventory.Get(trial.ItemId) == 2 && shop.GetPurchaseCount(trial.Refill.id) == 1,
                    "Reload after injected failures does not match state before failures.");
                ShopTransactionResult afterFailures = trial.BuyRefill("stage8-req-after-fail");
                Require(afterFailures.success && currency.Get(trial.CurrencyId) == 50 && inventory.Get(trial.ItemId) == 3 && shop.GetPurchaseCount(trial.Refill.id) == 2,
                    "Recovery purchase after failed attempts did not succeed: " + afterFailures.Message);
                Require(purchasedEvents == 3 && failedEvents == 5 && sfxCount == 3, "Recovery purchase event counters are wrong.");
            }
            finally
            {
                ShopSystem.TestFailDuringItemGrant = null;
                SaveSystem.TestFailBeforeWrite = null;
                audio.SfxPlayed -= onSfx;
                shop.Purchased -= onPurchased;
                shop.TransactionFailed -= onFailed;
                GameKitRuntime.Instance.Events.Unsubscribe(onBus);
            }

            report.scenarios.Add(Pass("failure_rollback",
                "Coins set to 100 for this test. Grant failure -> GrantFailed, save failure -> SaveFailed; both rolled back, fired no Purchased event, left the save unchanged and kept Coins=100 / Gems=2 / refillCount=1. Reload matched. A new purchase req-after-fail then succeeded: Coins 100->50, Gems 2->3, refillCount=2."));

            // Chest default claim: deterministic ID, so a restart cannot grant it again.
            string defaultChest = trial.ActiveChestClaimId;
            Require(defaultChest == ShopTrial.DefaultChestClaimId, "Default chest claim id is not stable: " + defaultChest);
            Reward[] chest1 = trial.OpenChest(null);
            Require(chest1 != null && chest1.Length > 0 && currency.Get(trial.CurrencyId) == 80, "Default chest open did not grant +30 coins.");
            Reward[] chestRepeat = trial.OpenChest(null);
            Require(chestRepeat.Length == 0 && currency.Get(trial.CurrencyId) == 80 && grants.IsGranted("chest:trial.chest:" + ShopTrial.DefaultChestClaimId + ":0"),
                "Repeated default chest claim granted again or was not recorded.");
            report.scenarios.Add(Pass("chest_default_claim", "OpenChest(null) used stable id " + defaultChest + "; granted +30 coins once (50->80); repeat returned no reward."));

            string defaultWheel = trial.ActiveWheelClaimId;
            Require(defaultWheel == ShopTrial.DefaultWheelClaimId, "Default wheel claim id is not stable: " + defaultWheel);
            Reward wheel1 = trial.SpinWheel(null);
            Require(wheel1 != null && inventory.Get(trial.ItemId) == 4, "Default wheel spin did not grant +1 gem.");
            Reward wheelRepeat = trial.SpinWheel(null);
            Require(wheelRepeat == null && inventory.Get(trial.ItemId) == 4 && grants.IsGranted("wheel:trial.wheel:" + ShopTrial.DefaultWheelClaimId),
                "Repeated default wheel spin granted again or was not recorded.");
            report.scenarios.Add(Pass("wheel_default_claim", "SpinWheel(null) used stable id " + defaultWheel + "; granted +1 gem once (3->4); repeat returned null."));

            trial.ResetChestClaim();
            string resetChest = trial.ActiveChestClaimId;
            Require(!string.IsNullOrEmpty(resetChest) && resetChest != ShopTrial.DefaultChestClaimId, "Reset chest claim did not create a new id.");
            Require(save.Load() && trial.ActiveChestClaimId == resetChest, "Reset chest claim id did not persist to the save file.");
            Reward[] chest2 = trial.OpenChest(null);
            Require(chest2 != null && chest2.Length > 0 && currency.Get(trial.CurrencyId) == 110, "Chest open after reset did not grant +30 coins.");
            trial.ResetWheelClaim();
            string resetWheel = trial.ActiveWheelClaimId;
            Require(!string.IsNullOrEmpty(resetWheel) && resetWheel != ShopTrial.DefaultWheelClaimId, "Reset wheel claim did not create a new id.");
            Require(save.Load() && trial.ActiveWheelClaimId == resetWheel, "Reset wheel claim id did not persist to the save file.");
            Reward wheel2 = trial.SpinWheel(null);
            Require(wheel2 != null && inventory.Get(trial.ItemId) == 5, "Wheel spin after reset did not grant +1 gem.");
            Require(trial.HudText.Contains("Coins: 110") && trial.HudText.Contains("Gems: 5") && trial.HudText.Contains("x5"),
                "Final HUD text is wrong: " + trial.HudText);
            report.scenarios.Add(Pass("reset_claim_persists",
                "ResetChestClaim -> " + resetChest + ", ResetWheelClaim -> " + resetWheel + "; both saved and reloaded; chest +30 (80->110), wheel +1 gem (4->5); Hud=[" + trial.HudText + "]."));

            report.chestClaimId = trial.ActiveChestClaimId;
            report.wheelClaimId = trial.ActiveWheelClaimId;
            report.hudText = trial.HudText;
            // The baseline file is written next to the report in Finish() so it also records slot 0 state.
        }

        private void RunRelaunch(ShopTrial trial, Stage8PlayerReport report)
        {
            CurrencySystem currency = trial.Currency;
            InventorySystem inventory = trial.Inventory;
            ShopSystem shop = trial.Shop;
            SaveSystem save = trial.Save;
            RewardGrantService grants = trial.RewardGrants;

            string baselinePath = BaselinePath();
            Require(File.Exists(baselinePath), "Baseline from the fresh run is missing: " + baselinePath);
            Stage8Baseline baseline = JsonUtility.FromJson<Stage8Baseline>(File.ReadAllText(baselinePath));
            Require(baseline != null, "Baseline file is invalid.");

            Require(save.ActiveSlot == slot && save.HasSave(slot), "Test slot save from the fresh run is missing on relaunch.");
            Require(currency.Get(trial.CurrencyId) == baseline.coins && inventory.Get(trial.ItemId) == baseline.gems,
                "Relaunch state differs: Coins=" + currency.Get(trial.CurrencyId) + ", Gems=" + inventory.Get(trial.ItemId));
            Require(shop.GetPurchaseCount(trial.Starter.id) == baseline.starterCount && shop.GetPurchaseCount(trial.Refill.id) == baseline.refillCount,
                "Relaunch purchase counts differ.");
            Require(trial.HudText.Contains("Coins: " + baseline.coins) && trial.HudText.Contains("Gems: " + baseline.gems)
                && trial.HudText.Contains("x" + baseline.gems),
                "Relaunch HUD text is out of sync: " + trial.HudText);
            report.chestClaimId = trial.ActiveChestClaimId;
            report.wheelClaimId = trial.ActiveWheelClaimId;
            report.hudText = trial.HudText;
            report.scenarios.Add(Pass("relaunch_loaded_state",
                "New Player process loaded slot " + slot + ": Coins=" + baseline.coins + ", Gems=" + baseline.gems
                + ", starterCount=" + baseline.starterCount + ", refillCount=" + baseline.refillCount + ", Hud=[" + trial.HudText + "]."));

            Require(trial.ActiveChestClaimId == baseline.chestClaimId && trial.ActiveWheelClaimId == baseline.wheelClaimId,
                "Claim ids did not survive the Player restart: chest=" + trial.ActiveChestClaimId + ", wheel=" + trial.ActiveWheelClaimId);
            long coinsBefore = currency.Get(trial.CurrencyId);
            int gemsBefore = inventory.Get(trial.ItemId);
            Require(trial.OpenChest(null).Length == 0 && trial.SpinWheel(null) == null,
                "Default chest or wheel claim granted again after restart.");
            Require(currency.Get(trial.CurrencyId) == coinsBefore && inventory.Get(trial.ItemId) == gemsBefore,
                "Blocked claims changed state after restart.");
            Require(grants.IsGranted("chest:trial.chest:" + ShopTrial.DefaultChestClaimId + ":0")
                && grants.IsGranted("chest:trial.chest:" + baseline.chestClaimId + ":0")
                && grants.IsGranted("wheel:trial.wheel:" + ShopTrial.DefaultWheelClaimId)
                && grants.IsGranted("wheel:trial.wheel:" + baseline.wheelClaimId),
                "Grant records are missing after restart.");
            report.scenarios.Add(Pass("claim_ids_after_restart",
                "Chest claim id=" + trial.ActiveChestClaimId + " and wheel claim id=" + trial.ActiveWheelClaimId + " persisted. OpenChest(null) and SpinWheel(null) granted nothing; default and reset claims stay recorded."));

            ShopTransactionResult oneTimeAgain = trial.BuyStarter("stage8-relaunch-starter");
            Require(oneTimeAgain.failureReason == ShopFailureReason.AlreadyPurchased, "One-time purchase state did not survive restart.");
            ShopTransactionResult duplicateAgain = trial.BuyRefill("stage8-req-refill");
            Require(duplicateAgain.failureReason == ShopFailureReason.DuplicateRequest, "Processed request id did not survive restart.");
            Require(currency.Get(trial.CurrencyId) == coinsBefore && inventory.Get(trial.ItemId) == gemsBefore,
                "Blocked purchases changed state after restart.");
            report.scenarios.Add(Pass("duplicate_protection_after_restart",
                "Starter returned AlreadyPurchased and requestId stage8-req-refill returned DuplicateRequest after restart; state unchanged."));

            long earned = trial.EarnCurrency(100);
            Require(earned == coinsBefore + 100, "EarnCurrency failed after restart.");
            ShopTransactionResult newPurchase = trial.BuyRefill("stage8-relaunch-refill");
            Require(newPurchase.success && currency.Get(trial.CurrencyId) == coinsBefore + 50 && inventory.Get(trial.ItemId) == gemsBefore + 1
                && shop.GetPurchaseCount(trial.Refill.id) == baseline.refillCount + 1,
                "New purchase after restart failed: " + newPurchase.Message);
            Require(save.Load() && currency.Get(trial.CurrencyId) == coinsBefore + 50 && inventory.Get(trial.ItemId) == gemsBefore + 1,
                "New purchase after restart was not saved.");
            report.scenarios.Add(Pass("new_purchase_after_restart",
                "Earned +100 and bought refill: Coins " + coinsBefore + "->" + (coinsBefore + 50) + ", Gems " + gemsBefore + "->" + (gemsBefore + 1) + ", refillCount=" + shop.GetPurchaseCount(trial.Refill.id) + "; reloaded state matches."));

            report.mainSlotAfter = HashFile(MainSlotPath());
            report.mainSlotUntouched = report.mainSlotBefore == report.mainSlotAfter && report.mainSlotAfter == baseline.mainSlotHash;
            if (report.mainSlotUntouched)
                report.scenarios.Add(Pass("main_slot_untouched", "Slot 0 hash unchanged across fresh run and relaunch: " + report.mainSlotAfter));
            else
                report.scenarios.Add(Fail("main_slot_untouched", "Slot 0 changed: before=" + report.mainSlotBefore + ", current=" + report.mainSlotAfter + ", baseline=" + baseline.mainSlotHash));

            save.DeleteSlot(slot);
            Require(!save.HasSave(slot), "Test slot was not removed after relaunch checks.");
            report.scenarios.Add(Pass("test_slot_cleanup", "Test slot " + slot + " was deleted."));
        }

        private void Finish(Stage8PlayerReport report, int exitCode)
        {
            try
            {
                if (!string.IsNullOrEmpty(reportPath))
                {
                    string directory = Path.GetDirectoryName(reportPath);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
                    if (phase == "fresh")
                    {
                        ShopTrial trial = FindFirst<ShopTrial>();
                        var baseline = new Stage8Baseline
                        {
                            mainSlotHash = HashFile(MainSlotPath()),
                            chestClaimId = report.chestClaimId,
                            wheelClaimId = report.wheelClaimId
                        };
                        if (trial != null && trial.Currency != null && trial.Inventory != null && trial.Shop != null)
                        {
                            baseline.coins = trial.Currency.Get(trial.CurrencyId);
                            baseline.gems = trial.Inventory.Get(trial.ItemId);
                            baseline.starterCount = trial.Shop.GetPurchaseCount(trial.Starter.id);
                            baseline.refillCount = trial.Shop.GetPurchaseCount(trial.Refill.id);
                        }
                        File.WriteAllText(BaselinePath(), JsonUtility.ToJson(baseline, true));
                    }
                    if (phase == "relaunch" && File.Exists(BaselinePath())) File.Delete(BaselinePath());
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("[GameKit][Stage8] Could not write report: " + exception.Message);
                exitCode = 3;
            }
            Application.Quit(exitCode);
        }

        private string BaselinePath()
        {
            return Path.Combine(Application.persistentDataPath, "gamekit_stage8_baseline.json");
        }

        private static string MainSlotPath()
        {
            return Path.Combine(Application.persistentDataPath, "gamekit_slot_0.json");
        }

        private static string HashFile(string path)
        {
            if (!File.Exists(path)) return "missing";
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] bytes = sha.ComputeHash(stream);
                StringBuilder builder = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++) builder.Append(bytes[i].ToString("x2"));
                return builder.ToString();
            }
        }

        private static T FindFirst<T>() where T : UnityEngine.Object
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return found != null && found.Length > 0 ? found[0] : null;
        }

        private static Stage8Scenario Pass(string id, string detail)
        {
            return new Stage8Scenario { id = id, status = "passed", detail = detail };
        }

        private static Stage8Scenario Fail(string id, string detail)
        {
            return new Stage8Scenario { id = id, status = "failed", detail = detail };
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
