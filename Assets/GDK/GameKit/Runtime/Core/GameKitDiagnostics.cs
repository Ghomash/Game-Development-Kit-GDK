using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public sealed class GameKitDiagnostics : GameKitServiceBehaviour
    {
        [SerializeField] private bool logReportOnInitialize = true;
        public IReadOnlyList<string> MissingServices { get; private set; }

        public override void Initialize(GameKitRuntime runtime)
        {
            bool wasInitialized = IsInitialized;
            base.Initialize(runtime);
            if (!wasInitialized) StartCoroutine(ReportNextFrame());
        }

        private IEnumerator ReportNextFrame()
        {
            yield return null;
            List<string> missing = new List<string>();
            Check<SaveSystem>(missing);
            Check<PlayerProfileSystem>(missing);
            Check<CurrencySystem>(missing);
            Check<InventorySystem>(missing);
            Check<GameStateManager>(missing);
            Check<GameSessionManager>(missing);
            Check<LocalizationManager>(missing);
            Check<FeedbackManager>(missing);
            MissingServices = missing;
            if (!logReportOnInitialize) yield break;
            if (missing.Count == 0) Debug.Log("[GameKit] Required services are ready.");
            else for (int i = 0; i < missing.Count; i++) Debug.LogWarning("[GameKit] Missing service: " + missing[i]);
        }

        private void Check<T>(List<string> missing) where T : class { if (GameKitRuntime.Service<T>() == null) missing.Add(typeof(T).Name); }
    }
}
