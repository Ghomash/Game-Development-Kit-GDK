using DG.Tweening;
using TMPro;
using UnityEngine;

namespace Ghomash.GameKit
{
    /// <summary>Gem Rush: tap the gems on the board before they fade. Three misses end the round.</summary>
    public sealed class GemRushGame : MonoBehaviour
    {
        public const string BestScoreKey = "GDK.GemRush.Best";
        public const string CollectCueId = "minigame.gemrush.collect";

        [Header("Board")]
        [SerializeField] private GemRushSlot[] slots;
        [SerializeField] private Sprite[] gemSprites;

        [Header("Hud")]
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text livesText;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TMP_Text resultText;

        [Header("Audio")]
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private AudioClip collectClip;

        [Header("Rules")]
        [SerializeField] private float roundSeconds = 30f;
        [SerializeField] private float gemLifetime = 1.1f;
        [SerializeField] private float spawnInterval = 0.65f;
        [SerializeField] private int maxLives = 3;

        private bool[] occupied;
        private float[] remaining;
        private int[] spriteIndexes;
        private AudioCue cue;
        private float spawnTimer;
        private bool running;
        private int score;
        private int lives;
        private float timeLeft;

        public int Score { get { return score; } }
        public int Lives { get { return lives; } }
        public float TimeLeft { get { return timeLeft; } }
        public bool IsRunning { get { return running; } }
        public int SlotCount { get { return slots == null ? 0 : slots.Length; } }
        public bool IsConfigured { get { return SlotCount > 0 && gemSprites != null && gemSprites.Length > 0; } }

        public int ActiveGemCount
        {
            get
            {
                int count = 0;
                if (occupied == null) return 0;
                for (int i = 0; i < occupied.Length; i++) if (occupied[i]) count++;
                return count;
            }
        }

        private void Start()
        {
            if (audioManager == null) audioManager = GetComponent<AudioManager>();
            if (audioManager != null)
            {
                GameKitRuntime runtime = GameKitRuntime.Ensure();
                runtime.InitializeService(audioManager);
            }

            cue = ScriptableObject.CreateInstance<AudioCue>();
            cue.id = CollectCueId;
            cue.clip = collectClip;
            cue.minPitch = 0.96f;
            cue.maxPitch = 1.08f;
            cue.minVolume = 0.9f;
            cue.maxVolume = 1f;

            BindSlots();
            StartGame();
        }

        private void BindSlots()
        {
            int count = SlotCount;
            occupied = new bool[count];
            remaining = new float[count];
            spriteIndexes = new int[count];
            for (int i = 0; i < count; i++)
            {
                if (slots[i] == null) continue;
                slots[i].Bind(this, i);
                slots[i].ShowGem(null, false);
            }
        }

        public void StartGame()
        {
            score = 0;
            lives = Mathf.Max(1, maxLives);
            timeLeft = Mathf.Max(1f, roundSeconds);
            spawnTimer = 0.15f;
            running = IsConfigured;

            if (occupied == null || occupied.Length != SlotCount) BindSlots();
            for (int i = 0; i < occupied.Length; i++) ClearSlot(i);
            if (resultPanel != null) resultPanel.SetActive(false);
            RefreshHud();
        }

        public void Restart()
        {
            StartGame();
        }

        private void Update()
        {
            if (!running) return;

            timeLeft -= Time.deltaTime;
            spawnTimer -= Time.deltaTime;

            if (timeLeft <= 0f)
            {
                timeLeft = 0f;
                RefreshHud();
                EndRound("Time's up!");
                return;
            }

            if (spawnTimer <= 0f)
            {
                SpawnRandom();
                spawnTimer = Mathf.Max(0.2f, spawnInterval);
            }

            for (int i = 0; i < occupied.Length; i++)
            {
                if (!occupied[i]) continue;
                remaining[i] -= Time.deltaTime;
                if (remaining[i] <= 0f) MissGem(i);
            }

            RefreshHud();
        }

        private void SpawnRandom()
        {
            int free = 0;
            for (int i = 0; i < occupied.Length; i++) if (!occupied[i]) free++;
            if (free == 0) return;

            int pick = Random.Range(0, free);
            for (int i = 0; i < occupied.Length; i++)
            {
                if (occupied[i]) continue;
                if (pick == 0) { SpawnAt(i); return; }
                pick--;
            }
        }

        public bool SpawnAt(int index)
        {
            if (occupied == null || index < 0 || index >= occupied.Length || occupied[index] || slots[index] == null) return false;
            if (gemSprites == null || gemSprites.Length == 0) return false;

            int spriteIndex = Random.Range(0, gemSprites.Length);
            Sprite sprite = gemSprites[spriteIndex];
            if (sprite == null) return false;

            occupied[index] = true;
            remaining[index] = Mathf.Max(0.3f, gemLifetime);
            spriteIndexes[index] = spriteIndex;
            slots[index].ShowGem(sprite, true);

            Transform gem = slots[index].Gem != null ? slots[index].Gem.transform : slots[index].transform;
            gem.DOKill();
            gem.localScale = Vector3.one * 0.55f;
            gem.DOScale(Vector3.one, 0.18f).SetEase(Ease.OutBack);
            return true;
        }

        public bool Hit(int index)
        {
            if (!running) return false;
            if (occupied == null || index < 0 || index >= occupied.Length || !occupied[index]) return false;

            ClearSlot(index);
            score++;
            PlayCollectSound();
            RefreshHud();
            return true;
        }

        private void MissGem(int index)
        {
            ClearSlot(index);
            lives--;
            if (lives <= 0)
            {
                lives = 0;
                RefreshHud();
                EndRound("No lives left");
            }
        }

        private void ClearSlot(int index)
        {
            occupied[index] = false;
            remaining[index] = 0f;
            if (slots[index] == null) return;
            slots[index].ShowGem(null, false);
            Transform gem = slots[index].Gem != null ? slots[index].Gem.transform : slots[index].transform;
            gem.DOKill();
            gem.localScale = Vector3.one;
        }

        private void PlayCollectSound()
        {
            if (audioManager != null && cue != null) audioManager.PlaySfx(cue);
        }

        private void EndRound(string reason)
        {
            running = false;
            for (int i = 0; i < occupied.Length; i++) ClearSlot(i);

            int best = Mathf.Max(PlayerPrefs.GetInt(BestScoreKey, 0), score);
            PlayerPrefs.SetInt(BestScoreKey, best);
            PlayerPrefs.Save();

            if (resultText != null) resultText.text = reason + "\nScore " + score + "\nBest " + best;
            if (resultPanel != null) resultPanel.SetActive(true);
            RefreshHud();
        }

        private void RefreshHud()
        {
            if (scoreText != null) scoreText.text = score.ToString();
            if (timerText != null) timerText.text = Mathf.CeilToInt(timeLeft) + "s";
            if (livesText != null) livesText.text = "Lives: " + lives;
        }

        private void OnDestroy()
        {
            if (occupied != null)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null) continue;
                    Transform gem = slots[i].Gem != null ? slots[i].Gem.transform : slots[i].transform;
                    gem.DOKill();
                }
            }

            if (cue != null) Destroy(cue);
        }
    }
}
