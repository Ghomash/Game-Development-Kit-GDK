using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ghomash.GameKit
{
    [Serializable]
    public class RuneCascadeState
    {
        public int wins;
        public int bestScore;
        public int totalRunesCleared;
        public int totalCascades;
    }

    /// <summary>
    /// Rune Cascade: tap connected groups of 2+ matching runes to pop them before the moves run out.
    /// Cleared runes collapse, new runes drop in from above and any group of 4+ that forms
    /// auto-pops as a cascade for a growing combo multiplier. Reach the target score to win.
    /// Uses Currency, Save, RewardGrant, Mission, Achievement, Analytics, Audio, Feedback and Feel services.
    /// </summary>
    [RequireComponent(typeof(CurrencySystem), typeof(SaveSystem), typeof(AudioManager))]
    [RequireComponent(typeof(FeedbackManager), typeof(FeelService))]
    public sealed class RuneCascadeGame : MonoBehaviour, IGameKitSaveParticipant
    {
        public const string StateSaveKey = "rune_cascade";
        public const string CurrencyId = "rune.coins";
        public const string MissionId = "rune_cascade.clear_runes";
        public const string AchievementId = "rune_cascade.first_win";
        public const string WinRewardTransactionPrefix = "rune_cascade:win:";
        public const string PopCueId = "minigame.rune.pop";
        public const string CascadeCueId = "minigame.rune.cascade";
        public const string MissCueId = "minigame.rune.miss";
        public const string WinCueId = "minigame.rune.win";
        public const string StartedAnalyticsEvent = "rune_cascade_started";
        public const string WonAnalyticsEvent = "rune_cascade_won";
        public const string LostAnalyticsEvent = "rune_cascade_lost";
        public const string MissionClaimedAnalyticsEvent = "rune_cascade_mission_claimed";
        public const int MissionTarget = 30;

        [Header("Board")]
        [SerializeField] private RuneCascadeRune[] runes;
        [SerializeField] private Sprite[] runeSprites;
        [SerializeField] private int size = 7;
        [SerializeField] private float cellPitch = 142f;

        [Header("Hud")]
        [SerializeField] private TMP_Text coinText;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text movesText;
        [SerializeField] private TMP_Text bestText;
        [SerializeField] private TMP_Text targetText;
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
        [SerializeField] private AudioClip popClip;
        [SerializeField] private AudioClip cascadeClip;
        [SerializeField] private AudioClip missClip;
        [SerializeField] private AudioClip winClip;

        [Header("Feedback")]
        [SerializeField] private FeedbackManager feedbackManager;
        [SerializeField] private GameObject popEffect;
        [SerializeField] private GameObject cascadeEffect;
        [SerializeField] private GameObject winEffect;
        [SerializeField] private GameObject winCoinsEffect;
        [SerializeField] private GameObject claimEffect;
        [SerializeField] private Transform winEffectAnchor;
        [SerializeField] private Transform winCoinsAnchor;
        [SerializeField] private float effectDepth = 0.8f;
        [SerializeField] private float popEffectScale = 0.42f;
        [SerializeField] private float cascadeEffectScale = 0.85f;
        [SerializeField] private float winEffectScale = 1f;
        [SerializeField] private float winCoinsEffectScale = 1f;
        [SerializeField] private float claimEffectScale = 0.6f;

        [Header("Data")]
        [SerializeField] private MissionDefinition missionDefinition;

        [Header("Rules")]
        [SerializeField] private int winReward = 40;
        [SerializeField] private int startingMoves = 15;
        [SerializeField] private int targetScore = 300;
        [SerializeField] private float popDuration = 0.18f;
        [SerializeField] private float fallDuration = 0.22f;

        private GameKitRuntime runtime;
        private CurrencySystem currency;
        private SaveSystem saveSystem;
        private RewardGrantService rewardGrants;
        private MissionSystem missionSystem;
        private AchievementSystem achievementSystem;
        private AnalyticsService analytics;
        private AudioCue popCue;
        private AudioCue cascadeCue;
        private AudioCue missCue;
        private AudioCue winCue;
        private FeedbackCue cascadeFeedback;
        private FeelPreset cascadePreset;

        private RuneCascadeState state = new RuneCascadeState();
        private int[,] types;
        private RuneCascadeRune[,] grid;
        private Coroutine resolveRoutine;
        private bool running;
        private bool busy;
        private bool roundWon;
        private bool rewardGranted;
        private int movesLeft;
        private int score;
        private int combo;
        private int maxCombo;
        private int clearedThisRound;
        private int lastCascadeDepth;
        private string status = string.Empty;
        private string resultSummary = string.Empty;

        public string SaveKey { get { return StateSaveKey; } }
        public bool IsConfigured
        {
            get
            {
                if (size < 3 || cellPitch <= 0f || runeSprites == null || runeSprites.Length < 2 || runeSprites.Length > 6) return false;
                for (int i = 0; i < runeSprites.Length; i++) if (runeSprites[i] == null) return false;
                if (runes == null || runes.Length != size * size) return false;
                for (int i = 0; i < runes.Length; i++) if (runes[i] == null) return false;
                return startingMoves >= 1 && targetScore >= 1 && winReward > 0;
            }
        }
        public bool IsReady { get { return runtime != null && currency != null && types != null && grid != null; } }
        public bool IsRunning { get { return running; } }
        public bool IsBusy { get { return busy; } }
        public int Size { get { return size; } }
        public int TypeCount { get { return runeSprites == null ? 0 : runeSprites.Length; } }
        public int Score { get { return score; } }
        public int MovesLeft { get { return movesLeft; } }
        public int StartingMoves { get { return startingMoves; } }
        public int TargetScore { get { return targetScore; } }
        public int Combo { get { return combo; } }
        public int MaxCombo { get { return maxCombo; } }
        public int LastCascadeDepth { get { return lastCascadeDepth; } }
        public int ClearedThisRound { get { return clearedThisRound; } }
        public int Wins { get { return state.wins; } }
        public int BestScore { get { return state.bestScore; } }
        public int TotalRunesCleared { get { return state.totalRunesCleared; } }
        public int TotalCascades { get { return state.totalCascades; } }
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

        public RuneCascadeRune RuneAt(int col, int row)
        {
            return grid != null && col >= 0 && col < size && row >= 0 && row < size ? grid[col, row] : null;
        }

        public int TypeAt(int col, int row)
        {
            return types != null && col >= 0 && col < size && row >= 0 && row < size ? types[col, row] : -1;
        }

        public int GroupSizeAt(int col, int row)
        {
            if (!IsReady || !InBounds(col, row) || types[col, row] < 0) return 0;
            return CollectGroup(col, row).Count;
        }

        public bool HasPlayableGroup()
        {
            return IsReady && HasAnyGroup();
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
                float target = missionDefinition == null ? MissionTarget : Mathf.Max(1f, missionDefinition.target);
                return progress.value >= target;
            }
        }

        public string CaptureJson()
        {
            return JsonUtility.ToJson(state);
        }

        public void RestoreJson(string json)
        {
            RuneCascadeState restored = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<RuneCascadeState>(json);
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
                state = new RuneCascadeState();
                if (currency != null) currency.Set(CurrencyId, 0);
            }

            BuildCues();
            BindRunes();
            StartRound();
        }

        private void BuildCues()
        {
            popCue = MakeCue(PopCueId, popClip, 0.96f, 1.08f);
            cascadeCue = MakeCue(CascadeCueId, cascadeClip, 1.02f, 1.16f);
            missCue = MakeCue(MissCueId, missClip, 0.92f, 1.0f);
            winCue = MakeCue(WinCueId, winClip, 0.98f, 1.02f);

            cascadePreset = ScriptableObject.CreateInstance<FeelPreset>();
            cascadePreset.id = "rune_cascade.cascade.thump";
            cascadePreset.useUnscaledTime = true;
            cascadePreset.callExternalFeelPlayer = false;
            cascadePreset.steps.Add(new FeelStep
            {
                type = FeelStepType.ScalePunch,
                duration = 0.24f,
                vector = new Vector3(0.012f, 0.012f, 0f),
                vibrato = 8,
                elasticity = 0.55f
            });

            cascadeFeedback = ScriptableObject.CreateInstance<FeedbackCue>();
            cascadeFeedback.id = CascadeCueId;
            cascadeFeedback.type = FeedbackType.Custom;
            cascadeFeedback.sound = cascadeCue;
            cascadeFeedback.effectPrefab = null;
            cascadeFeedback.effectLifetime = 1.2f;
            cascadeFeedback.animateTarget = false;
            cascadeFeedback.useVfxService = true;
            cascadeFeedback.feelPreset = cascadePreset;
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

        private void BindRunes()
        {
            if (runes == null || size < 3) return;
            types = new int[size, size];
            grid = new RuneCascadeRune[size, size];
            for (int row = 0; row < size; row++)
            {
                for (int col = 0; col < size; col++)
                {
                    int index = row * size + col;
                    RuneCascadeRune rune = index < runes.Length ? runes[index] : null;
                    grid[col, row] = rune;
                    types[col, row] = 0;
                    if (rune == null) continue;
                    rune.Bind(this, col, row);
                    Sprite sprite = runeSprites != null && runeSprites.Length > 0 ? runeSprites[0] : null;
                    rune.ApplyType(0, sprite);
                    rune.SetIdle();
                }
            }
        }

        public void Restart()
        {
            if (runtime == null) return;
            StartRound();
        }

        private void StartRound()
        {
            StopResolve();
            running = IsConfigured && IsReady;
            busy = false;
            roundWon = false;
            rewardGranted = false;
            movesLeft = Mathf.Max(1, startingMoves);
            score = 0;
            combo = 0;
            maxCombo = 0;
            clearedThisRound = 0;
            lastCascadeDepth = 0;
            status = "Tap a matching rune group";
            resultSummary = string.Empty;

            if (running)
            {
                GenerateBoardTypes();
                ApplyAllRunes(true);
            }

            if (resultPanel != null) resultPanel.SetActive(false);
            RefreshHud();
            RefreshMission();
            RefreshResult();
            if (analytics != null) analytics.Track(StartedAnalyticsEvent);
        }

        private void StopResolve()
        {
            if (resolveRoutine != null)
            {
                StopCoroutine(resolveRoutine);
                resolveRoutine = null;
            }
            if (grid != null)
            {
                for (int col = 0; col < size; col++)
                    for (int row = 0; row < size; row++)
                        if (grid[col, row] != null) grid[col, row].SetIdle();
            }
        }

        private void GenerateBoardTypes()
        {
            if (!IsReady) return;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                for (int col = 0; col < size; col++)
                    for (int row = 0; row < size; row++)
                        types[col, row] = UnityEngine.Random.Range(0, TypeCount);
                if (HasAnyGroup()) return;
            }
            // Guaranteed fallback: a vertical pair in the first column.
            types[0, 0] = 0;
            types[0, 1] = 0;
        }

        private void ApplyAllRunes(bool animate)
        {
            if (!IsReady) return;
            for (int col = 0; col < size; col++)
            {
                for (int row = 0; row < size; row++)
                {
                    int value = types[col, row];
                    RuneCascadeRune rune = grid[col, row];
                    if (rune == null || value < 0) continue;
                    rune.ApplyType(value, runeSprites[value]);
                    if (animate) rune.PlayAppear((row + col) * 0.018f);
                    else rune.SetIdle();
                }
            }
        }

        /// <summary>
        /// Loads a scripted board (row-major: index = row * Size + col, values 0..TypeCount-1).
        /// Useful for tutorial levels and deterministic tests. Only accepted while a round is running and idle.
        /// </summary>
        public bool SetBoard(IList<int> cellTypes)
        {
            if (!running || busy || !IsReady || cellTypes == null || cellTypes.Count != size * size) return false;
            for (int i = 0; i < cellTypes.Count; i++)
            {
                int value = cellTypes[i];
                if (value < 0 || value >= TypeCount) return false;
            }
            for (int row = 0; row < size; row++)
                for (int col = 0; col < size; col++)
                    types[col, row] = cellTypes[row * size + col];
            ApplyAllRunes(false);
            RefreshHud();
            RefreshMission();
            return true;
        }

        /// <summary>Returns the logical board as a row-major array (index = row * Size + col).</summary>
        public int[] SnapshotTypes()
        {
            if (!IsReady) return new int[0];
            int[] snapshot = new int[size * size];
            for (int row = 0; row < size; row++)
                for (int col = 0; col < size; col++)
                    snapshot[row * size + col] = types[col, row];
            return snapshot;
        }

        /// <summary>Attempts to pop the connected group of matching runes at (col, row). Returns false for single runes or while idle/busy.</summary>
        public bool TryPop(int col, int row)
        {
            if (!running || busy || !IsReady) return false;
            if (!InBounds(col, row)) return false;
            int type = types[col, row];
            if (type < 0) return false;

            List<Vector2Int> group = CollectGroup(col, row);
            if (group.Count < 2)
            {
                if (audioManager != null && missCue != null) audioManager.PlaySfx(missCue);
                status = "Need 2 or more connected runes";
                RefreshHud();
                return false;
            }

            busy = true;
            movesLeft--;
            combo = 1;
            maxCombo = Mathf.Max(maxCombo, combo);
            lastCascadeDepth = 1;
            status = "Pop!";

            if (audioManager != null && popCue != null) audioManager.PlaySfx(popCue);

            int gained = group.Count * 10 * combo;
            score += gained;
            clearedThisRound += group.Count;
            state.totalRunesCleared += group.Count;
            if (missionSystem != null) missionSystem.Report(MissionId, group.Count);

            PlayPopVisuals(group, popEffectScale, 1f);
            for (int i = 0; i < group.Count; i++) types[group[i].x, group[i].y] = -1;

            resolveRoutine = StartCoroutine(ResolveRoutine());
            RefreshHud();
            RefreshMission();
            return true;
        }

        private IEnumerator ResolveRoutine()
        {
            float popPhase = Mathf.Max(0.05f, popDuration) + 0.04f;
            yield return new WaitForSeconds(popPhase);

            int wave = 1;
            int guard = 0;
            while (guard++ < 24)
            {
                CollapseAndRefill();
                float fallPhase = Mathf.Max(0.08f, fallDuration) + 0.16f;
                yield return new WaitForSeconds(fallPhase + 0.06f);

                List<Vector2Int> cascadeCells = FindCascadeCells();
                if (cascadeCells.Count == 0) break;

                wave++;
                combo = wave;
                lastCascadeDepth = wave;
                maxCombo = Mathf.Max(maxCombo, combo);
                state.totalCascades++;
                int count = cascadeCells.Count;
                score += count * 10 * combo;
                clearedThisRound += count;
                state.totalRunesCleared += count;
                if (missionSystem != null) missionSystem.Report(MissionId, count);
                status = "Cascade x" + combo + "!";

                PlayCascadeVisuals(cascadeCells, combo);
                for (int i = 0; i < cascadeCells.Count; i++) types[cascadeCells[i].x, cascadeCells[i].y] = -1;
                RefreshHud();
                RefreshMission();
                yield return new WaitForSeconds(popPhase);
            }

            if (!HasAnyGroup())
            {
                status = "No moves - reshuffling!";
                RefreshHud();
                yield return ShuffleRoutine();
            }

            RefreshHud();
            RefreshMission();
            if (movesLeft <= 0)
            {
                resolveRoutine = null;
                CompleteRound();
                yield break;
            }

            combo = 0;
            status = "Tap a matching rune group";
            busy = false;
            resolveRoutine = null;
            RefreshHud();
            RefreshMission();
        }

        private void CollapseAndRefill()
        {
            int n = size;
            for (int col = 0; col < n; col++)
            {
                var survivors = new List<int>();
                var oldRows = new List<int>();
                for (int row = n - 1; row >= 0; row--)
                {
                    if (types[col, row] >= 0)
                    {
                        survivors.Add(types[col, row]);
                        oldRows.Add(row);
                    }
                }

                int survivorCount = survivors.Count;
                int empty = n - survivorCount;

                for (int i = 0; i < survivorCount; i++)
                {
                    int newRow = n - 1 - i;
                    int oldRow = oldRows[i];
                    int value = survivors[i];
                    int fall = newRow - oldRow;
                    types[col, newRow] = value;
                    if (fall <= 0) continue;
                    RuneCascadeRune rune = grid[col, newRow];
                    if (rune == null) continue;
                    rune.ApplyType(value, runeSprites[value]);
                    rune.SetIdle();
                    rune.PlayDrop(fall, cellPitch, fallDuration + Mathf.Min(0.12f, fall * 0.02f));
                }

                for (int row = 0; row < empty; row++)
                {
                    int value = UnityEngine.Random.Range(0, TypeCount);
                    types[col, row] = value;
                    RuneCascadeRune rune = grid[col, row];
                    if (rune == null) continue;
                    rune.ApplyType(value, runeSprites[value]);
                    rune.SetIdle();
                    rune.PlayDrop(empty, cellPitch, fallDuration + Mathf.Min(0.12f, empty * 0.02f));
                }
            }
        }

        private IEnumerator ShuffleRoutine()
        {
            GenerateBoardTypes();
            for (int col = 0; col < size; col++)
            {
                for (int row = 0; row < size; row++)
                {
                    int value = types[col, row];
                    RuneCascadeRune rune = grid[col, row];
                    if (rune == null) continue;
                    rune.ApplyType(value, runeSprites[value]);
                    rune.SetIdle();
                    rune.PlayDrop(2f + ((col + row) % 3), cellPitch, fallDuration + 0.05f, (col % 4) * 0.02f);
                }
            }
            yield return new WaitForSeconds(fallDuration + 0.22f);
        }

        private void PlayPopVisuals(List<Vector2Int> cells, float effectScale, float lifeScale)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                RuneCascadeRune rune = grid[cells[i].x, cells[i].y];
                if (rune == null) continue;
                Vector3 worldPosition = rune.transform.position;
                float angle = (i % 2 == 0 ? 1f : -1f) * (95f + 18f * (i % 3));
                rune.PlayPop(popDuration, angle);
                SpawnEffect(popEffect, worldPosition, effectScale, 0.75f * lifeScale);
            }
        }

        private void PlayCascadeVisuals(List<Vector2Int> cells, int wave)
        {
            if (cells.Count == 0) return;
            Vector3 center = Vector3.zero;
            for (int i = 0; i < cells.Count; i++)
            {
                RuneCascadeRune rune = grid[cells[i].x, cells[i].y];
                if (rune == null) continue;
                center += rune.transform.position;
                rune.PlayPop(popDuration, (i % 2 == 0 ? 1f : -1f) * (120f + 22f * wave));
                SpawnEffect(popEffect, rune.transform.position, popEffectScale * 0.9f, 0.85f);
            }
            center /= cells.Count;

            Transform boardTarget = null;
            RuneCascadeRune first = grid[cells[0].x, cells[0].y];
            if (first != null) boardTarget = first.transform.parent;
            if (feedbackManager != null && cascadeFeedback != null)
                feedbackManager.Play(cascadeFeedback, center, boardTarget);
            else if (audioManager != null && cascadeCue != null)
                audioManager.PlaySfx(cascadeCue);

            SpawnEffect(cascadeEffect, center, cascadeEffectScale, 2.4f);
        }

        private void CompleteRound()
        {
            running = false;
            busy = false;
            combo = 0;
            if (resolveRoutine != null)
            {
                StopCoroutine(resolveRoutine);
                resolveRoutine = null;
            }

            roundWon = score >= targetScore;
            if (score > state.bestScore) state.bestScore = score;

            if (roundWon)
            {
                state.wins++;
                rewardGranted = GrantWinReward();
                if (achievementSystem != null) achievementSystem.Unlock(AchievementId);
                if (audioManager != null && winCue != null) audioManager.PlaySfx(winCue);
                SpawnEffect(winEffect, AnchorPosition(winEffectAnchor), winEffectScale, 2f);
                SpawnEffect(winCoinsEffect, AnchorPosition(winCoinsAnchor), winCoinsEffectScale, 1.6f);
                if (analytics != null)
                    analytics.Track(WonAnalyticsEvent, new Dictionary<string, object>
                    {
                        { "score", score }, { "moves", CompletingMoves() }, { "maxCombo", maxCombo },
                        { "reward", rewardGranted ? winReward : 0 }
                    });
                status = "Target reached!";
            }
            else
            {
                if (analytics != null)
                    analytics.Track(LostAnalyticsEvent, new Dictionary<string, object>
                    {
                        { "score", score }, { "target", targetScore }, { "cleared", clearedThisRound }
                    });
                status = "Out of moves!";
            }

            if (saveSystem != null) saveSystem.Save();
            resultSummary = BuildResultSummary();
            RefreshHud();
            RefreshMission();
            RefreshResult();
            if (resultPanel != null) resultPanel.SetActive(true);
        }

        private int CompletingMoves()
        {
            return Mathf.Max(0, startingMoves);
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

        private string BuildResultSummary()
        {
            string best = state.bestScore > 0 ? state.bestScore.ToString() : "-";
            return "Score: " + score + "\nTarget: " + targetScore + "\nBest: " + best + "\nBest cascade: x" + Mathf.Max(1, maxCombo);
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

        /// <summary>Spawns a one-shot Epic Toon FX burst slightly in front of the UI plane.</summary>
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
            if (scoreText != null) scoreText.text = "Score " + score;
            if (movesText != null) movesText.text = "Moves " + movesLeft;
            if (bestText != null) bestText.text = state.bestScore > 0 ? "Best " + state.bestScore : "Best -";
            if (targetText != null) targetText.text = "Target " + targetScore;
            if (statusText != null) statusText.text = status;
            if (resultPanel != null && resultPanel.activeSelf && rewardText != null)
                rewardText.text = roundWon
                    ? (rewardGranted ? "+" + winReward + " Rune Coins" : "Reward already claimed")
                    : "No reward this time";
        }

        private void RefreshMission()
        {
            MissionProgress progress = missionSystem == null ? null : missionSystem.GetProgress(MissionId);
            float target = missionDefinition == null ? MissionTarget : Mathf.Max(1f, missionDefinition.target);
            float value = progress == null ? 0f : Mathf.Min(progress.value, target);
            bool claimed = progress != null && progress.claimed;
            if (missionText != null)
            {
                missionText.text = "Mission: Clear " + Mathf.RoundToInt(target) + " runes  ("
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
            if (resultTitleText != null) resultTitleText.text = roundWon ? "Cascade Complete!" : "Out of Moves!";
            if (resultText != null)
                resultText.text = string.IsNullOrEmpty(resultSummary)
                    ? "Score: 0\nTarget: " + targetScore + "\nBest: -\nBest cascade: x1"
                    : resultSummary;
            if (rewardText != null)
            {
                rewardText.text = roundWon
                    ? (rewardGranted ? "+" + winReward + " Rune Coins" : "Reward already claimed")
                    : "No reward this time";
            }
        }

        private bool InBounds(int col, int row)
        {
            return col >= 0 && col < size && row >= 0 && row < size;
        }

        private List<Vector2Int> CollectGroup(int col, int row)
        {
            int type = types[col, row];
            var group = new List<Vector2Int>();
            if (type < 0) return group;
            bool[,] seen = new bool[size, size];
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(new Vector2Int(col, row));
            seen[col, row] = true;
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                group.Add(cell);
                for (int direction = 0; direction < 4; direction++)
                {
                    int nc = cell.x + (direction == 0 ? 1 : direction == 1 ? -1 : 0);
                    int nr = cell.y + (direction == 2 ? 1 : direction == 3 ? -1 : 0);
                    if (!InBounds(nc, nr) || seen[nc, nr] || types[nc, nr] != type) continue;
                    seen[nc, nr] = true;
                    queue.Enqueue(new Vector2Int(nc, nr));
                }
            }
            return group;
        }

        private bool HasAnyGroup()
        {
            if (!IsReady) return false;
            for (int col = 0; col < size; col++)
            {
                for (int row = 0; row < size; row++)
                {
                    if (types[col, row] < 0) continue;
                    if (CollectGroup(col, row).Count >= 2) return true;
                }
            }
            return false;
        }

        private List<Vector2Int> FindCascadeCells()
        {
            var cells = new List<Vector2Int>();
            bool[,] seen = new bool[size, size];
            for (int col = 0; col < size; col++)
            {
                for (int row = 0; row < size; row++)
                {
                    if (seen[col, row] || types[col, row] < 0) continue;
                    List<Vector2Int> group = CollectGroup(col, row);
                    for (int i = 0; i < group.Count; i++) seen[group[i].x, group[i].y] = true;
                    if (group.Count >= 4) cells.AddRange(group);
                }
            }
            return cells;
        }

        private void OnDestroy()
        {
            if (currency != null) currency.Changed -= HandleCurrencyChanged;
            if (cascadeFeedback != null) Destroy(cascadeFeedback);
            if (cascadePreset != null) Destroy(cascadePreset);
            if (popCue != null) Destroy(popCue);
            if (cascadeCue != null) Destroy(cascadeCue);
            if (missCue != null) Destroy(missCue);
            if (winCue != null) Destroy(winCue);
        }

        private void HandleCurrencyChanged(string id, long oldValue, long newValue)
        {
            if (id == CurrencyId && coinText != null) coinText.text = newValue.ToString();
        }
    }
}
