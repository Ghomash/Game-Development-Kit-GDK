using UnityEngine;

namespace Ghomash.GameKit
{
    public sealed class PickupDemo : MonoBehaviour
    {
        public const string CurrencyId = "demo.pickup";

        [SerializeField] private GameObject pickup;
        [SerializeField] private AudioClip sound;
        [SerializeField] private GameObject effect;
        [SerializeField] private GameObject[] crystals;
        [SerializeField] private GameObject completionPanel;
        [SerializeField] private Camera playCamera;

        private CurrencySystem currency;
        private FeedbackCue feedback;
        private AudioCue audio;

        public int Goal => crystals != null && crystals.Length > 0 ? crystals.Length : 1;
        public bool IsCompletionVisible => completionPanel != null && completionPanel.activeInHierarchy;
        public bool IsComplete => currency != null && currency.Get(CurrencyId) == Goal;
        public bool IsConfigured => pickup != null && sound != null && effect != null;
        public bool IsReady => currency != null && feedback != null;
        public bool IsPickupVisible => pickup != null && pickup.activeInHierarchy;
        public string CounterText => currency == null ? "" : "Coins: " + currency.Get(CurrencyId);
        public AudioClip PickupSound => sound;
        public GameObject PickupEffect => effect;

        public void ConfigureCrystals(GameObject[] items, GameObject panel, Camera camera)
        {
            crystals = items;
            completionPanel = panel;
            playCamera = camera;
        }

        public void Configure(GameObject visual, AudioClip clip, GameObject effectPrefab)
        {
            pickup = visual;
            sound = clip;
            effect = effectPrefab;
        }

        private void Start()
        {
            if (!IsConfigured) return;

            GameKitRuntime runtime = GameKitRuntime.Ensure();
            runtime.InitializeService(GetComponent<CurrencySystem>());
            runtime.InitializeService(GetComponent<AudioManager>());
            runtime.InitializeService(GetComponent<FeedbackManager>());

            currency = GetComponent<CurrencySystem>();
            if (currency == null) return;

            audio = ScriptableObject.CreateInstance<AudioCue>();
            audio.id = CurrencyId;
            audio.clip = sound;

            feedback = ScriptableObject.CreateInstance<FeedbackCue>();
            feedback.id = CurrencyId;
            feedback.sound = audio;
            feedback.effectPrefab = effect;
            feedback.useVfxService = false;
        }

        public bool Collect() => Collect(0);

        public bool Collect(int index)
        {
            if (index < 0 || index >= Goal) return false;

            GameObject item = Goal == 1 ? pickup : crystals[index];
            FeedbackManager manager = GetComponent<FeedbackManager>();
            if (currency == null || feedback == null || manager == null
                || item == null || !item.activeInHierarchy) return false;

            item.SetActive(false);
            currency.Add(CurrencyId, 1);
            if (IsComplete && completionPanel != null) completionPanel.SetActive(true);
            manager.Play(feedback, item.transform.position);
            return true;
        }

        private void OnGUI()
        {
            if (currency == null) return;

            if (Goal == 1)
            {
                GUI.Label(new Rect(20, 20, 220, 30), CounterText);
                if (IsPickupVisible && GUI.Button(new Rect(20, 55, 180, 34), "Collect coin"))
                    Collect();
                return;
            }

            if (playCamera == null) return;

            for (int i = 0; i < crystals.Length; i++)
            {
                if (!crystals[i].activeInHierarchy) continue;
                Vector3 center = playCamera.WorldToScreenPoint(crystals[i].transform.position);
                var area = new Rect(center.x - 42, Screen.height - center.y - 42, 84, 84);
                if (GUI.Button(area, GUIContent.none, GUIStyle.none)) Collect(i);
            }
        }

        private void OnDestroy()
        {
            if (feedback != null) Destroy(feedback);
            if (audio != null) Destroy(audio);
        }
    }
}