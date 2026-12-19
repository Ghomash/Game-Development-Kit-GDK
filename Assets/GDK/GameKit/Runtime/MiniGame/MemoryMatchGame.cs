using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    [Serializable]
    public class MemoryMatchState
    {
        public int wins;
        public int bestMoves;
        public int bestSeconds;
        public int totalPairsMatched;
    }

    /// <summary>
    /// Gem Memory: flip two cards per turn and find every pair before the timer ends.
    /// Uses Currency, Save, RewardGrant, Mission, Achievement, Analytics, Audio, Feedback and Feel services.
    /// </summary>
    [RequireComponent(typeof(CurrencySystem), typeof(SaveSystem), typeof(AudioManager))]
    [RequireComponent(typeof(FeedbackManager), typeof(FeelService))]
    public sealed class MemoryMatchGame : MonoBehaviour, IGameKitSaveParticipant
    {
        public const string StateSaveKey = "memory_match";
        public const string CurrencyId = "memory.coins";
        public const string MissionId = "memory.match.pairs";
        public const string AchievementId = "memory.first_win";
        public const string WinRewardTransactionPrefix = "memory_match:win:";
        public const string FlipCueId = "minigame.memory.flip";
        public const string MatchCueId = "minigame.memory.match";
        public const string MissCueId = "minigame.memory.miss";
        public const string WinCueId = "minigame.memory.win";
        public const string StartedAnalyticsEvent = "memory_match_started";
        public const string WonAnalyticsEvent = "memory_match_won";
        public const string LostAnalyticsEvent = "memory_match_lost";
        public const string MissionClaimedAnalyticsEvent = "memory_match_mission_claimed";

        [Header("Board")]
        [SerializeField] private MemoryMatchCard[] cards;
        [SerializeField] private Sprite[] cardFaces;
        [SerializeField] private int pairs = 6;

        [Header("Hud")]
        [SerializeField] private TMP_Text coinText;
        [SerializeField] private TMP_Text pairsText;
        [SerializeField] private TMP_Text movesText;
        [SerializeField] private TMP_Text bestText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text missionText;
        [SerializeField] private TMP_Text statusText;

        [Header("Result")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TMP_Text resultTitleText;
        [SerializeField] private TMP_Text resultText;
        [SerializeField] private TMP_Text rewardText;
        [SerializeField] private Button claimButton;
        [SerializeField] private TMP_Text claimButtonLabel;

        [Header("Audio")]
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private AudioClip flipClip;
        [SerializeField] private AudioClip matchClip;
        [SerializeField] private AudioClip missClip;
        [SerializeField] private AudioClip winClip;

        [Header("Feedback")]
        [SerializeField] private FeedbackManager feedbackManager;
        [SerializeField] private GameObject matchEffect;
        [SerializeField] private GameObject flipEffect;
        [SerializeField] private GameObject winEffect;
        [SerializeField] private GameObject winCoinsEffect;
        [SerializeField] private GameObject claimEffect;
        [SerializeField] private Transform winEffectAnchor;
        [SerializeField] private Transform winCoinsAnchor;
        [SerializeField] private float effectDepth = 0.8f;
        [SerializeField] private float flipEffectScale = 0.38f;
        [SerializeField] private float matchEffectScale = 0.6f;
        [SerializeField] private float winEffectScale = 1f;
        [SerializeField] private float winCoinsEffectScale = 1f;
        [SerializeField] private float claimEffectScale = 0.6f;

        [Header("Data")]
        [SerializeField] private MissionDefinition missionDefinition;

        [Header("Rules")]
        [SerializeField] private int winReward = 25;
        [SerializeField] private float roundSeconds = 75f;
        [SerializeField] private float mismatchDelay = 0.8f;

        private GameKitRuntime runtime;
        private CurrencySystem currency;
        private SaveSystem saveSystem;
        private RewardGrantService rewardGrants;
        private MissionSystem missionSystem;
        private AchievementSystem achievementSystem;
        private AnalyticsService analytics;
        private AudioCue flipCue;
        private AudioCue matchCue;
        private AudioCue missCue;
        private AudioCue winCue;
        private FeedbackCue matchFeedback;
        private FeelPreset matchPreset;

        private MemoryMatchState state = new MemoryMatchState();
        private int[] cardFaceIndexes;
        private int firstCard = -1;
        private int pendingFirst = -1;
        private int pendingSecond = -1;
        private float mismatchTimer;
        private bool busy;
        private bool running;
        private bool roundWon;
        private bool rewardGranted;
        private int matches;
        private int attempts;
        private float timeLeft;
        private float elapsed;
        private string status = string.Empty;
        private string resultSummary = string.Empty;

        public string SaveKey { get { return StateSaveKey; } }
        public bool IsConfigured
        {
            get
            {
                if (cards == null || cardFaces == null || pairs < 2) return false;
                if (cards.Length != pairs * 2 || cardFaces.Length < pairs) return false;
                for (int i = 0; i < cards.Length; i++) if (cards[i] == null) return false;
                for (int i = 0; i < pairs; i++) if (cardFaces[i] == null) return false;
                return true;
            }
        }
        public bool IsReady { get { return runtime != null && currency != null && cardFaceIndexes != null; } }
        public bool IsRunning { get { return running; } }
        public bool IsBusy { get { return busy; } }
        public int Pairs { get { return pairs; } }
        public int CardCount { get { return cards == null ? 0 : cards.Length; } }
        public int Matches { get { return matches; } }
        public int Attempts { get { return attempts; } }
        public float TimeLeft { get { return timeLeft; } }
        public float Elapsed { get { return elapsed; } }
        public int Wins { get { return state.wins; } }
        public int BestMoves { get { return state.bestMoves; } }
        public int BestSeconds { get { return state.bestSeconds; } }
        public int TotalPairsMatched { get { return state.totalPairsMatched; } }
        public bool LastRewardGranted { get { return rewardGranted; } }
        public bool LastRoundWon { get { return roundWon; } }
        public string StatusMessage { get { return status; } }
        public string ResultSummary { get { return resultSummary; } }
        public long CoinBalance { get { return currency == null ? 0L : currency.Get(CurrencyId); } }
        public CurrencySystem Currency { get { return currency; } }
        public SaveSystem Save { get { return saveSystem; } }
        public RewardGrantService RewardGrants { get { return rewardGrants; } }
        public MissionSystem Missions { get { return missionSystem; } }
        public AchievementSystem Achievements { get { return achievementSystem; } }
        public AnalyticsService Analytics { get { return analytics; } }

        public MemoryMatchCard CardAt(int index)
        {
            return cards != null && index >= 0 && index < cards.Length ? cards[index] : null;
        }

        public int FaceIndexOf(int index)
        {
            return cardFaceIndexes != null && index >= 0 && index < cardFaceIndexes.Length ? cardFaceIndexes[index] : -1;
        }

        public bool IsMissionClaimed
        {
            get
            {
                MissionProgress progress = missionSystem == null ? null : missionSystem.GetProgress(MissionId);
                return progress != null && progress.claimed;
            }
        }

        public bool IsMissionClaimable
        {
            get
            {
                MissionProgress progress = missionSystem == null ? null : missionSystem.GetProgress(MissionId);
                if (progress == null || progress.claimed) return false;
                float target = missionDefinition == null ? 10f : Mathf.Max(1f, missionDefinition.target);
                return progress.value >= target;
            }
        }

        public string CaptureJson()
        {
            return JsonUtility.ToJson(state);
        }

        public void RestoreJson(string json)
        {
            MemoryMatchState restored = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<MemoryMatchState>(json);
            if (restored != null) state = restored;
        }

        private void Start()
        {
            runtime = GameKitRuntime.Ensure();
            audioManager = audioManager != null ? audioManager : GetComponent<AudioManager>();
            feedbackManager = feedbackManager != null ? feedbackManager : GetComponent<FeedbackManager>();
            currency = GetComponent<CurrencySystem>();
            saveSystem = GetComponent<SaveSystem>();
            rewardGrants = GetComponent<RewardGrantService>();
            missionSystem = GetComponent<MissionSystem>();
            achievementSystem = GetComponent<AchievementSystem>();
            analytics = GetComponent<AnalyticsService>();
            FeelService feel = GetComponent<FeelService>();

            runtime.InitializeService(currency);
            runtime.InitializeService(saveSystem);
            runtime.InitializeService(rewardGrants);
            runtime.InitializeService(missionSystem);
            runtime.InitializeService(achievementSystem);
            runtime.InitializeService(analytics);
            runtime.InitializeService(audioManager);
            runtime.InitializeService(feedbackManager);
            runtime.InitializeService(feel);

            runtime.Register(this);
            if (currency != null) currency.Changed += HandleCurrencyChanged;

            bool loaded = false;
            if (saveSystem != null && saveSystem.HasSave(saveSystem.ActiveSlot))
                loaded = saveSystem.Load();
            if (!loaded)
            {
                state = new MemoryMatchState();
                if (currency != null) currency.Set(CurrencyId, 0);
            }

            BuildCues();
            BindCards();
            StartRound();
        }

        private void BuildCues()
        {
            flipCue = MakeCue(FlipCueId, flipClip, 0.96f, 1.08f);
            matchCue = MakeCue(MatchCueId, matchClip, 0.96f, 1.06f);
            missCue = MakeCue(MissCueId, missClip, 0.94f, 1.02f);
            winCue = MakeCue(WinCueId, winClip, 0.98f, 1.02f);

            matchPreset = ScriptableObject.CreateInstance<FeelPreset>();
            matchPreset.id = "memory.match.punch";
            matchPreset.useUnscaledTime = true;
            matchPreset.callExternalFeelPlayer = false;
            matchPreset.steps.Add(new FeelStep
            {
                type = FeelStepType.ScalePunch,
                duration = 0.22f,
                vector = new Vector3(0.14f, 0.14f, 0f),
                vibrato = 8,
                elasticity = 0.6f
            });

            matchFeedback = ScriptableObject.CreateInstance<FeedbackCue>();
            matchFeedback.id = MatchCueId;
            matchFeedback.type = FeedbackType.Custom;
            matchFeedback.sound = matchCue;
            matchFeedback.effectPrefab = null;
            matchFeedback.effectLifetime = 1.2f;
            matchFeedback.animateTarget = false;
            matchFeedback.useVfxService = true;
            matchFeedback.feelPreset = matchPreset;
        }

        private static AudioCue MakeCue(string id, AudioClip clip, float minPitch, float maxPitch)
        {
            AudioCue cue = ScriptableObject.CreateInstance<AudioCue>();
            cue.id = id;
            cue.clip = clip;
            cue.volume = 1f;
            cue.minVolume = 0.9f;
            cue.maxVolume = 1f;
            cue.minPitch = minPitch;
            cue.maxPitch = maxPitch;
            return cue;
        }

        private void BindCards()
        {
            int count = CardCount;
            cardFaceIndexes = new int[count];
            for (int i = 0; i < count; i++)
            {
                cardFaceIndexes[i] = 0;
                if (cards[i] == null) continue;
                cards[i].Bind(this, i);
                cards[i].SetFace(cardFaces[0]);
                cards[i].ApplyState(MemoryMatchCardState.Hidden, false);
            }
        }

        public void Restart()
        {
            if (runtime == null) return;
            StartRound();
        }

        private void StartRound()
        {
            running = IsConfigured;
            busy = false;
            roundWon = false;
            rewardGranted = false;
            firstCard = -1;
            pendingFirst = -1;
            pendingSecond = -1;
            mismatchTimer = 0f;
            matches = 0;
            attempts = 0;
            elapsed = 0f;
            timeLeft = Mathf.Max(0.05f, roundSeconds);
            status = "Find all pairs";
            resultSummary = string.Empty;

            int count = CardCount;
            if (cardFaceIndexes == null || cardFaceIndexes.Length != count) cardFaceIndexes = new int[count];
            for (int i = 0; i < count; i++)
            {
                cardFaceIndexes[i] = i < pairs * 2 ? i / 2 : 0;
                if (cards[i] != null) cards[i].ResetVisual();
            }
            for (int i = count - 1; i > 0; i--)
            {
                int swap = UnityEngine.Random.Range(0, i + 1);
                int value = cardFaceIndexes[i];
                cardFaceIndexes[i] = cardFaceIndexes[swap];
                cardFaceIndexes[swap] = value;
            }
            for (int i = 0; i < count; i++)
            {
                if (cards[i] == null) continue;
                cards[i].SetFace(cardFaces[cardFaceIndexes[i]]);
                cards[i].ApplyState(MemoryMatchCardState.Hidden, false);
            }

            if (resultPanel != null) resultPanel.SetActive(false);
            RefreshHud();
            RefreshMission();
            RefreshResult();
            if (analytics != null) analytics.Track(StartedAnalyticsEvent);
        }

        /// <summary>Selects one hidden card. Returns false if the board is busy or the card is not available.</summary>
        public bool SelectCard(int index)
        {
            if (!running || busy) return false;
            if (cards == null || index < 0 || index >= cards.Length) return false;
            MemoryMatchCard card = cards[index];
            if (card == null || card.State != MemoryMatchCardState.Hidden) return false;

            card.ApplyState(MemoryMatchCardState.Revealed, true);
            SpawnEffect(flipEffect, card.transform.position, flipEffectScale, 0.6f);
            if (audioManager != null && flipCue != null) audioManager.PlaySfx(flipCue);

            if (firstCard < 0)
            {
                firstCard = index;
                status = "Pick the second card";
                RefreshHud();
                return true;
            }

            int first = firstCard;
            firstCard = -1;
            attempts++;
            if (cardFaceIndexes[first] == cardFaceIndexes[index]) ResolveMatch(first, index);
            else BeginMismatch(first, index);
            RefreshHud();
            return true;
        }

        private void ResolveMatch(int first, int second)
        {
            matches++;
            state.totalPairsMatched++;
            cards[first].ApplyState(MemoryMatchCardState.Matched, false);
            cards[second].ApplyState(MemoryMatchCardState.Matched, false);
            SpawnEffect(matchEffect, cards[first].transform.position, matchEffectScale, 1.1f);
            SpawnEffect(matchEffect, cards[second].transform.position, matchEffectScale, 1.1f);

            if (feedbackManager != null && matchFeedback != null)
                feedbackManager.Play(matchFeedback, Vector3.zero, cards[second].transform);
            if (missionSystem != null) missionSystem.Report(MissionId, 1f);

            status = "Match!";
            RefreshMission();
            if (matches >= pairs) CompleteRound(true);
        }

        private void BeginMismatch(int first, int second)
        {
            busy = true;
            pendingFirst = first;
            pendingSecond = second;
            mismatchTimer = Mathf.Max(0.05f, mismatchDelay);
            status = "Try again";
            if (audioManager != null && missCue != null) audioManager.PlaySfx(missCue);
        }

        private void Update()
        {
            if (!running) return;

            timeLeft -= Time.deltaTime;
            elapsed += Time.deltaTime;

            if (busy)
            {
                mismatchTimer -= Time.deltaTime;
                if (mismatchTimer <= 0f) ResolveMismatch();
            }

            if (running && timeLeft <= 0f)
            {
                timeLeft = 0f;
                CompleteRound(false);
                return;
            }

            if (timerText != null) timerText.text = Mathf.CeilToInt(Mathf.Max(0f, timeLeft)) + "s";
        }

        private void ResolveMismatch()
        {
            busy = false;
            if (pendingFirst >= 0 && cards[pendingFirst] != null && cards[pendingFirst].State == MemoryMatchCardState.Revealed)
                cards[pendingFirst].ApplyState(MemoryMatchCardState.Hidden, true);
            if (pendingSecond >= 0 && cards[pendingSecond] != null && cards[pendingSecond].State == MemoryMatchCardState.Revealed)
                cards[pendingSecond].ApplyState(MemoryMatchCardState.Hidden, true);
            pendingFirst = -1;
            pendingSecond = -1;
            status = "Keep looking";
            RefreshHud();
        }

        private void CompleteRound(bool won)
        {
            if (!running) return;
            running = false;
            busy = false;
            roundWon = won;
            firstCard = -1;
            pendingFirst = -1;
            pendingSecond = -1;
            int seconds = Mathf.Max(1, Mathf.CeilToInt(elapsed));

            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] == null) continue;
                if (cards[i].State == MemoryMatchCardState.Revealed) cards[i].ApplyState(MemoryMatchCardState.Hidden, false);
            }

            if (won)
            {
                state.wins++;
                if (state.bestMoves <= 0 || attempts < state.bestMoves) state.bestMoves = attempts;
                if (state.bestSeconds <= 0 || seconds < state.bestSeconds) state.bestSeconds = seconds;
                rewardGranted = GrantWinReward();
                if (achievementSystem != null) achievementSystem.Unlock(AchievementId);
                if (audioManager != null && winCue != null) audioManager.PlaySfx(winCue);
                SpawnEffect(winEffect, AnchorPosition(winEffectAnchor), winEffectScale, 2f);
                SpawnEffect(winCoinsEffect, AnchorPosition(winCoinsAnchor), winCoinsEffectScale, 1.6f);
                if (analytics != null)
                    analytics.Track(WonAnalyticsEvent, new Dictionary<string, object>
                    {
                        { "moves", attempts }, { "seconds", seconds }, { "reward", rewardGranted ? winReward : 0 }
                    });
                status = "All pairs found!";
            }
            else
            {
                if (analytics != null)
                    analytics.Track(LostAnalyticsEvent, new Dictionary<string, object>
                    {
                        { "moves", attempts }, { "matches", matches }
                    });
                status = "Time's up!";
            }

            if (saveSystem != null) saveSystem.Save();
            resultSummary = BuildResultSummary(won, seconds);
            RefreshHud();
            RefreshMission();
            RefreshResult();
            if (resultPanel != null) resultPanel.SetActive(true);
        }

        private bool GrantWinReward()
        {
            if (rewardGrants != null)
                return rewardGrants.Grant(WinRewardTransactionPrefix + state.wins,
                    new Reward { type = RewardType.Currency, id = CurrencyId, amount = winReward });
            if (currency != null)
            {
                currency.Add(CurrencyId, winReward);
                return true;
            }
            return false;
        }

        private string BuildResultSummary(bool won, int seconds)
        {
            string best = state.bestMoves > 0 ? state.bestMoves + " moves" : "-";
            string summary = "Moves: " + attempts + "\nTime: " + seconds + "s\nPairs: " + matches + "/" + pairs + "\nBest: " + best;
            return summary;
        }

        public void ClaimMission()
        {
            if (missionSystem == null) return;
            if (!missionSystem.Claim(MissionId))
            {
                status = "Mission reward is not ready";
                RefreshHud();
                RefreshMission();
                RefreshResult();
                return;
            }
            status = "Mission reward claimed!";
            SpawnEffect(claimEffect, claimButton != null ? claimButton.transform.position : Vector3.zero, claimEffectScale, 1.5f);
            if (analytics != null) analytics.Track(MissionClaimedAnalyticsEvent);
            if (saveSystem != null) saveSystem.Save();
            RefreshHud();
            RefreshMission();
            RefreshResult();
        }

        private Vector3 AnchorPosition(Transform anchor)
        {
            return anchor != null ? anchor.position : Vector3.zero;
        }

        /// <summary>Spawns a one-shot Epic Toon FX celebration slightly in front of the UI plane.</summary>
        private GameObject SpawnEffect(GameObject prefab, Vector3 worldPosition, float scale, float lifetime)
        {
            if (prefab == null) return null;
            worldPosition.z -= Mathf.Max(0f, effectDepth);
            GameObject instance = Instantiate(prefab, worldPosition, Quaternion.identity);
            instance.transform.localScale = instance.transform.localScale * Mathf.Max(0.01f, scale);
            Destroy(instance, Mathf.Max(0.05f, lifetime));
            return instance;
        }

        private void RefreshHud()
        {
            if (coinText != null) coinText.text = (currency == null ? 0L : currency.Get(CurrencyId)).ToString();
            if (pairsText != null) pairsText.text = "Pairs " + matches + "/" + pairs;
            if (movesText != null) movesText.text = "Moves " + attempts;
            if (bestText != null) bestText.text = state.bestMoves > 0 ? "Best " + state.bestMoves + " moves" : "Best -";
            if (timerText != null) timerText.text = Mathf.CeilToInt(Mathf.Max(0f, timeLeft)) + "s";
            if (statusText != null) statusText.text = status;
        }

        private void RefreshMission()
        {
            MissionProgress progress = missionSystem == null ? null : missionSystem.GetProgress(MissionId);
            float target = missionDefinition == null ? 10f : Mathf.Max(1f, missionDefinition.target);
            float value = progress == null ? 0f : progress.value;
            bool claimed = progress != null && progress.claimed;
            if (missionText != null)
            {
                missionText.text = "Mission: Match " + Mathf.RoundToInt(target) + " pairs  ("
                    + Mathf.RoundToInt(value) + "/" + Mathf.RoundToInt(target) + ")"
                    + (claimed ? "  Claimed" : value >= target ? "  Ready!" : string.Empty);
            }
            if (claimButton != null) claimButton.interactable = IsMissionClaimable;
            if (claimButtonLabel != null)
            {
                long amount = missionDefinition != null && missionDefinition.reward != null ? missionDefinition.reward.amount : 50L;
                claimButtonLabel.text = claimed ? "Claimed" : "Claim +" + amount;
            }
        }

        private void RefreshResult()
        {
            if (resultTitleText != null) resultTitleText.text = roundWon ? "You Win!" : "Time's Up!";
            if (resultText != null) resultText.text = string.IsNullOrEmpty(resultSummary) ? "Moves: 0\nTime: 0s\nPairs: 0/" + pairs + "\nBest: -" : resultSummary;
            if (rewardText != null)
            {
                rewardText.text = roundWon
                    ? (rewardGranted ? "+" + winReward + " Memory Coins" : "Reward already claimed")
                    : "No reward this time";
            }
        }

        private void OnDestroy()
        {
            if (currency != null) currency.Changed -= HandleCurrencyChanged;
            if (matchFeedback != null) Destroy(matchFeedback);
            if (matchPreset != null) Destroy(matchPreset);
            if (flipCue != null) Destroy(flipCue);
            if (matchCue != null) Destroy(matchCue);
            if (missCue != null) Destroy(missCue);
            if (winCue != null) Destroy(winCue);
        }

        private void HandleCurrencyChanged(string id, long oldValue, long newValue)
        {
            if (id == CurrencyId && coinText != null) coinText.text = newValue.ToString();
        }
    }
}
