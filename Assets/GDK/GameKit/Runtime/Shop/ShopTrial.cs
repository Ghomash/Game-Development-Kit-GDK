using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit
{
    [RequireComponent(typeof(ShopSystem), typeof(CurrencySystem), typeof(InventorySystem))]
    [RequireComponent(typeof(GameKitRuntime), typeof(AudioManager), typeof(FeedbackManager))]
    [Serializable]
    public class ShopTrialClaimState
    {
        public string chestClaimId;
        public string wheelClaimId;
    }

    public sealed class ShopTrial : MonoBehaviour, IGameKitSaveParticipant
    {
        public const string DefaultChestClaimId = "default-chest";
        public const string DefaultWheelClaimId = "default-wheel";
        public const string StateSaveKey = "shop_trial";
        [SerializeField] private Sprite icon;
        [SerializeField] private AudioClip purchaseSound;
        [SerializeField] private GameObject purchaseEffect;
        [SerializeField] private string currencyId = "shop-trial.coins";
        [SerializeField] private string itemId = "shop-trial.gem";
        [SerializeField] private long startingCoins = 100;
        [SerializeField] private int earnAmount = 25;
        [SerializeField] private ShopOffer starter = new ShopOffer
        {
            id = "trial.starter", itemId = "shop-trial.gem", currencyId = "shop-trial.coins", price = 60, oneTime = true
        };
        [SerializeField] private ShopOffer refill = new ShopOffer
        {
            id = "trial.refill", itemId = "shop-trial.gem", currencyId = "shop-trial.coins", price = 50
        };
        [SerializeField] private WheelDefinition wheelDefinition;
        [SerializeField] private ChestDefinition chestDefinition;

        private ShopSystem shop;
        private CurrencySystem currency;
        private InventorySystem inventory;
        private SaveSystem saveSystem;
        private RewardGrantService rewardGrants;
        private WheelSystem wheel;
        private ChestSystem chest;
        private AudioCue audioCue;
        private FeedbackCue feedbackCue;
        private string message = "";
        private string rewardMessage = "";
        private string activeChestClaimId = DefaultChestClaimId;
        private string activeWheelClaimId = DefaultWheelClaimId;

        public string SaveKey { get { return StateSaveKey; } }

        public string CaptureJson()
        {
            return JsonUtility.ToJson(new ShopTrialClaimState { chestClaimId = activeChestClaimId, wheelClaimId = activeWheelClaimId });
        }

        public void RestoreJson(string json)
        {
            ShopTrialClaimState state = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<ShopTrialClaimState>(json);
            if (state == null) return;
            if (!string.IsNullOrEmpty(state.chestClaimId)) activeChestClaimId = state.chestClaimId;
            if (!string.IsNullOrEmpty(state.wheelClaimId)) activeWheelClaimId = state.wheelClaimId;
        }

        public void Configure(Sprite visual, AudioClip sound, GameObject effect)
        {
            icon = visual;
            purchaseSound = sound;
            purchaseEffect = effect;
        }

        public string CurrencyId => currencyId;
        public string ItemId => itemId;
        public long StartingCoins => startingCoins;
        public int EarnAmount => earnAmount;
        public ShopOffer Starter => starter;
        public ShopOffer Refill => refill;
        public ShopSystem Shop => shop;
        public CurrencySystem Currency => currency;
        public InventorySystem Inventory => inventory;
        public SaveSystem Save => saveSystem;
        public RewardGrantService RewardGrants => rewardGrants;
        public WheelSystem Wheel => wheel;
        public ChestSystem Chest => chest;
        public WheelDefinition WheelDefinition => wheelDefinition;
        public ChestDefinition ChestDefinition => chestDefinition;
        public string LastMessage => message;
        public string LastRewardMessage => rewardMessage;
        public string ActiveChestClaimId => activeChestClaimId;
        public string ActiveWheelClaimId => activeWheelClaimId;

        private void Start()
        {
            GameKitRuntime runtime = GameKitRuntime.Ensure();
            shop = GetComponent<ShopSystem>();
            currency = GetComponent<CurrencySystem>();
            inventory = GetComponent<InventorySystem>();
            var feedback = GetComponent<FeedbackManager>();
            saveSystem = GetComponent<SaveSystem>();
            rewardGrants = GetComponent<RewardGrantService>();
            wheel = GetComponent<WheelSystem>();
            chest = GetComponent<ChestSystem>();
            runtime.InitializeService(currency);
            runtime.InitializeService(inventory);
            runtime.InitializeService(shop);
            runtime.InitializeService(GetComponent<AudioManager>());
            runtime.InitializeService(feedback);
            if (saveSystem != null) runtime.InitializeService(saveSystem);
            if (rewardGrants != null) runtime.InitializeService(rewardGrants);
            if (wheel != null) runtime.InitializeService(wheel);
            if (chest != null) runtime.InitializeService(chest);
            var xp = GetComponent<XpSystem>();
            if (xp != null) runtime.InitializeService(xp);
            var energy = GetComponent<EnergySystem>();
            if (energy != null) runtime.InitializeService(energy);

            runtime.Register(this);
            EnsureOffers();
            bool loaded = false;
            if (saveSystem != null && saveSystem.HasSave(saveSystem.ActiveSlot))
                loaded = saveSystem.Load();
            if (!loaded) currency.Set(currencyId, startingCoins);

            starter.icon = refill.icon = icon;
            audioCue = ScriptableObject.CreateInstance<AudioCue>();
            audioCue.clip = purchaseSound;
            feedbackCue = ScriptableObject.CreateInstance<FeedbackCue>();
            feedbackCue.sound = audioCue;
            feedbackCue.effectPrefab = purchaseEffect;
        }

        private void EnsureOffers()
        {
            if (starter == null)
                starter = new ShopOffer { id = "trial.starter", itemId = itemId, currencyId = currencyId, price = 60, oneTime = true };
            if (refill == null)
                refill = new ShopOffer { id = "trial.refill", itemId = itemId, currencyId = currencyId, price = 50 };
            if (string.IsNullOrEmpty(starter.itemId)) starter.itemId = itemId;
            if (string.IsNullOrEmpty(starter.currencyId)) starter.currencyId = currencyId;
            if (string.IsNullOrEmpty(refill.itemId)) refill.itemId = itemId;
            if (string.IsNullOrEmpty(refill.currencyId)) refill.currencyId = currencyId;
        }

        public long EarnCurrency(long amount)
        {
            if (currency == null || amount <= 0) return 0;
            currency.Add(currencyId, amount);
            if (saveSystem != null) saveSystem.Save();
            return currency.Get(currencyId);
        }

        private ShopTransactionResult Purchase(ShopOffer offer)
        {
            return PurchaseWithRequest(offer, null);
        }

        public ShopTransactionResult PurchaseWithRequest(ShopOffer offer, string requestId)
        {
            if (shop == null)
                return new ShopTransactionResult { offer = offer, success = false, failureReason = ShopFailureReason.InvalidOffer };
            ShopTransactionResult result;
            if (shop.TryBuy(offer, requestId, out result))
                GetComponent<FeedbackManager>().Play(feedbackCue, transform.position);
            message = result.Message;
            return result;
        }

        public ShopTransactionResult BuyStarter(string requestId)
        {
            return PurchaseWithRequest(starter, requestId);
        }

        public ShopTransactionResult BuyRefill(string requestId)
        {
            return PurchaseWithRequest(refill, requestId);
        }

        public Reward[] OpenChest(string claimId)
        {
            if (chest == null || chestDefinition == null) return new Reward[0];
            bool usesActive = string.IsNullOrEmpty(claimId);
            string id = usesActive ? (string.IsNullOrEmpty(activeChestClaimId) ? (activeChestClaimId = DefaultChestClaimId) : activeChestClaimId) : claimId;
            Reward[] rewards = chest.Open(chestDefinition, id);
            if (rewards != null && rewards.Any(reward => reward != null))
            {
                if (!usesActive)
                {
                    activeChestClaimId = id;
                    if (saveSystem != null && saveSystem.HasSave(saveSystem.ActiveSlot)) saveSystem.Save();
                }
                rewardMessage = "Chest: " + DescribeRewards(rewards);
                return rewards;
            }
            rewardMessage = "Chest: already claimed or failed.";
            return new Reward[0];
        }

        public Reward SpinWheel(string claimId)
        {
            if (wheel == null || wheelDefinition == null) return null;
            bool usesActive = string.IsNullOrEmpty(claimId);
            string id = usesActive ? (string.IsNullOrEmpty(activeWheelClaimId) ? (activeWheelClaimId = DefaultWheelClaimId) : activeWheelClaimId) : claimId;
            Reward reward = wheel.Spin(wheelDefinition, id);
            if (reward != null)
            {
                if (!usesActive)
                {
                    activeWheelClaimId = id;
                    if (saveSystem != null && saveSystem.HasSave(saveSystem.ActiveSlot)) saveSystem.Save();
                }
                rewardMessage = "Wheel: " + (reward.type == RewardType.Item
                    ? $"{GetDisplayName(reward.id)} x{reward.amount}"
                    : $"{reward.id} +{reward.amount}");
                return reward;
            }
            rewardMessage = "Wheel: already claimed or failed.";
            return null;
        }

        public void ResetChestClaim()
        {
            ResetClaim(ref activeChestClaimId, "chest-");
        }

        public void ResetWheelClaim()
        {
            ResetClaim(ref activeWheelClaimId, "wheel-");
        }

        private void ResetClaim(ref string claimId, string prefix)
        {
            claimId = prefix + Guid.NewGuid().ToString("N");
            rewardMessage = "";
            if (saveSystem != null && saveSystem.HasSave(saveSystem.ActiveSlot)) saveSystem.Save();
        }

        private string GetDisplayName(string id)
        {
            ItemDefinition definition = inventory == null ? null : inventory.FindDefinition(id);
            if (definition != null && !string.IsNullOrEmpty(definition.displayNameKey)) return definition.displayNameKey;
            return id;
        }

        private string DescribeRewards(Reward[] rewards)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < rewards.Length; i++)
            {
                Reward reward = rewards[i];
                if (reward == null) continue;
                if (builder.Length > 0) builder.Append(", ");
                builder.Append(reward.type == RewardType.Item ? GetDisplayName(reward.id) : reward.id);
                builder.Append(" +").Append(reward.amount);
            }
            return builder.Length > 0 ? builder.ToString() : "none";
        }

        public string InventorySummary
        {
            get
            {
                if (inventory == null) return "(empty)";
                List<string> ids = inventory.GetItemIds();
                ids.Sort(StringComparer.Ordinal);
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < ids.Count; i++)
                {
                    int amount = inventory.Get(ids[i]);
                    if (amount <= 0) continue;
                    if (builder.Length > 0) builder.Append(", ");
                    string name = GetDisplayName(ids[i]);
                    builder.Append(name == ids[i] ? name : name + " (" + ids[i] + ")");
                    builder.Append(" x").Append(amount);
                }
                return builder.Length > 0 ? builder.ToString() : "(empty)";
            }
        }

        public string HudText
        {
            get
            {
                if (currency == null || inventory == null) return "";
                return $"Coins: {currency.Get(currencyId)}    Gems: {inventory.Get(itemId)}    Inventory: {InventorySummary}";
            }
        }

        public bool IsReady => shop != null && feedbackCue != null;
        public bool IsConfigured => icon != null && purchaseSound != null && purchaseEffect != null;

        public bool RunPurchaseCheck(out string detail)
        {
            if (!IsReady || !IsConfigured || currency.Get(currencyId) != startingCoins || inventory.Get(itemId) != 0)
            {
                detail = "Start Play Mode with a fresh, configured shop.";
                return false;
            }

            var audio = GetComponent<AudioManager>();
            string effectName = purchaseEffect.name + "(Clone)";
            int initialEffects = CountEffects(effectName);
            int playbackEvents = 0;
            void OnSound(AudioCue cue)
            {
                if (cue != null && cue.clip == purchaseSound) playbackEvents++;
            }

            audio.SfxPlayed += OnSound;
            try
            {
                ShopTransactionResult first = Purchase(starter);
                bool updated = currency.Get(currencyId) == startingCoins - starter.price
                    && inventory.Get(itemId) == starter.itemAmount;
                ShopTransactionResult duplicate = Purchase(starter);
                ShopTransactionResult expensive = Purchase(refill);
                bool passed = first.success && updated
                    && duplicate.failureReason == ShopFailureReason.AlreadyPurchased
                    && expensive.failureReason == ShopFailureReason.MissingCurrency
                    && shop.GetPurchaseCount(starter.id) == 1 && shop.GetPurchaseCount(refill.id) == 0
                    && currency.Get(currencyId) == startingCoins - starter.price
                    && inventory.Get(itemId) == starter.itemAmount
                    && playbackEvents == 1 && CountEffects(effectName) == initialEffects + 1;
                detail = $"Purchase: {first.Message}. Repeat: {duplicate.Message}. Funds: {expensive.Message}. "
                    + $"Coins: {currency.Get(currencyId)}. Gems: {inventory.Get(itemId)}. "
                    + $"SFX events: {playbackEvents}. New effects: {CountEffects(effectName) - initialEffects}.";
                return passed;
            }
            finally { audio.SfxPlayed -= OnSound; }
        }

        private static int CountEffects(string name) =>
            SceneManager.GetActiveScene().GetRootGameObjects().Count(root => root.name == name && root.activeInHierarchy);

        private void OnGUI()
        {
            if (shop == null) return;
            GUI.Label(new Rect(20, 20, 760, 24), HudText);
            if (GUI.Button(new Rect(20, 52, 200, 30), $"Earn coins (+{earnAmount})")) EarnCurrency(earnAmount);
            if (GUI.Button(new Rect(230, 52, 200, 30), $"Buy starter gem ({starter.price})")) Purchase(starter);
            if (GUI.Button(new Rect(440, 52, 200, 30), "Reset chest claim")) ResetChestClaim();
            if (GUI.Button(new Rect(20, 88, 200, 30), $"Buy refill ({refill.price})")) Purchase(refill);
            if (GUI.Button(new Rect(230, 88, 200, 30), "Open chest")) OpenChest(null);
            if (GUI.Button(new Rect(440, 88, 200, 30), "Spin wheel")) SpinWheel(null);
            if (GUI.Button(new Rect(650, 88, 200, 30), "Reset wheel claim")) ResetWheelClaim();
            if (currency.Get(currencyId) == startingCoins && inventory.Get(itemId) == 0
                && GUI.Button(new Rect(20, 124, 200, 30), "Run purchase check"))
            {
                bool passed = RunPurchaseCheck(out string detail);
                message = passed ? "PASS: purchase checks." : "FAIL: see Console.";
                if (passed) Debug.Log(detail, this);
                else Debug.LogError(detail, this);
            }
            GUI.Label(new Rect(20, 162, 760, 24), "Result: " + message);
            GUI.Label(new Rect(20, 186, 760, 24), "Reward: " + rewardMessage);
        }

        private void OnDestroy()
        {
            if (feedbackCue != null) Destroy(feedbackCue);
            if (audioCue != null) Destroy(audioCue);
        }
    }
}
