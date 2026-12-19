using UnityEngine;

namespace Ghomash.GameKit
{
    public sealed class AutoSaveSystem : GameKitServiceBehaviour
    {
        [SerializeField] private float intervalSeconds = 60f;
        [SerializeField] private bool saveWhenApplicationPauses = true;
        private float elapsed;

        private void Update()
        {
            if (intervalSeconds <= 0f) return;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed < intervalSeconds) return;
            elapsed = 0f;
            Save();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && saveWhenApplicationPauses) Save();
        }

        private void OnApplicationQuit() { Save(); }

        public void Save()
        {
            SaveSystem save = GetService<SaveSystem>();
            if (save != null) save.Save();
        }
    }
}
