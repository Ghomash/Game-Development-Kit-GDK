using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Ghomash.GameKit
{
    public interface IAnalyticsProvider
    {
        void Track(string eventName, Dictionary<string, object> parameters);
        void SetUserProperty(string key, string value);
    }

    public interface IAnalyticsFlushProvider
    {
        void Flush();
    }

    public interface IAnalyticsIdProvider
    {
        string NewId();
    }

    public sealed class GuidAnalyticsIdProvider : IAnalyticsIdProvider
    {
        public string NewId() { return Guid.NewGuid().ToString("N"); }
    }

    [Serializable]
    public class AnalyticsEventRecord
    {
        public string eventName;
        public string utcTime;
        public string parametersJson;
    }

    [Serializable]
    public sealed class AnalyticsQueueItem
    {
        public string id;
        public string eventName;
        public string utcTime;
        public string sessionId;
        public int attempts;
        public long nextAttemptUtcTicks;
        public List<AnalyticsParam> parameters = new List<AnalyticsParam>();
    }

    [Serializable]
    public sealed class AnalyticsParam
    {
        public string key;
        public string type;
        public string value;
    }

    [Serializable]
    public sealed class AnalyticsPersistedState
    {
        public int schemaVersion = AnalyticsService.CurrentSchemaVersion;
        public List<AnalyticsQueueItem> queue = new List<AnalyticsQueueItem>();
    }

    public static class AnalyticsEvents
    {
        public const string SessionStart = "session_start";
        public const string SessionEnd = "session_end";
        public const string AppPause = "app_pause";
        public const string AppResume = "app_resume";
        public const string LevelStarted = "level_started";
        public const string LevelCompleted = "level_completed";
        public const string LevelFailed = "level_failed";
        public const string MissionClaimed = "mission_claimed";
        public const string AchievementUnlocked = "achievement_unlocked";
        public const string ShopPurchase = "shop_purchase";
        public const string AdRewarded = "ad_rewarded";
        public const string AdInterstitialShown = "ad_interstitial_shown";
        public const string ConsentUpdated = "consent_updated";
        public const string RemoteConfigFetched = "remote_config_fetched";
        public const string TutorialStep = "tutorial_step";
        public const string LiveOpsEventActive = "liveops_event_active";
    }

    public static class AnalyticsPropertyKeys
    {
        public const string SessionId = "session_id";
        public const string LevelId = "level_id";
        public const string PlacementId = "placement_id";
        public const string Result = "result";
        public const string ErrorCode = "error_code";
        public const string DurationSeconds = "duration_seconds";
        public const string ConsentPurpose = "consent_purpose";
        public const string ConsentGranted = "consent_granted";
        public const string Count = "count";
        public const string Source = "source";
    }

    /// <summary>In-memory provider for Editor checks and diagnostics.</summary>
    public sealed class MockAnalyticsProvider : IAnalyticsProvider, IAnalyticsFlushProvider
    {
        public readonly List<string> SentEvents = new List<string>();
        public readonly List<AnalyticsEventRecord> Sent = new List<AnalyticsEventRecord>();
        public bool FailNextTrack;
        public bool FailFlush;
        public int TrackCalls;
        public int FlushCalls;
        public Action<string, Dictionary<string, object>> OnTrack;

        public void Track(string eventName, Dictionary<string, object> parameters)
        {
            TrackCalls++;
            if (OnTrack != null) OnTrack(eventName, parameters);
            if (FailNextTrack) { FailNextTrack = false; throw new InvalidOperationException("Mock analytics provider failure."); }
            SentEvents.Add(eventName);
            Sent.Add(new AnalyticsEventRecord
            {
                eventName = eventName,
                utcTime = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                parametersJson = parameters == null ? "" : string.Join(";", Format(parameters))
            });
        }

        public void SetUserProperty(string key, string value) { }
        public void Flush() { FlushCalls++; if (FailFlush) throw new InvalidOperationException("Mock analytics flush failure."); }

        private static IEnumerable<string> Format(Dictionary<string, object> parameters)
        {
            foreach (KeyValuePair<string, object> pair in parameters) yield return pair.Key + "=" + (pair.Value == null ? "null" : pair.Value.ToString());
        }
    }

    /// <summary>
    /// Consent-aware analytics service with typed event helpers, schema sanitation, bounded persisted
    /// queue, retry/backoff via injectable clock and non-throwing provider delivery.
    /// </summary>
    public sealed class AnalyticsService : GameKitServiceBehaviour
    {
        public const string Key = "analytics_queue";
        public const int CurrentSchemaVersion = 1;
        public const int MaxParameters = 16;
        public const int MaxValueLength = 256;
        public const int MaxRecentEventIds = 256;

        [SerializeField] private bool persistQueue = true;
        [SerializeField] private int maxQueueSize = 256;
        [SerializeField] private int maxPersistedBytes = 131072;
        [SerializeField] private float retryBaseSeconds = 5f;
        [SerializeField] private bool enforceCatalog;
        private static readonly HashSet<string> SensitiveKeyFragments = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "email", "phone", "mobile", "password", "token", "secret", "userid", "user_id", "deviceid", "device_id", "name", "address", "iban", "card"
        };

        private IAnalyticsProvider provider;
        private IAnalyticsIdProvider idProvider = new GuidAnalyticsIdProvider();
        private IGameClock clock = new SystemGameClock();
        private readonly List<AnalyticsEventRecord> localEvents = new List<AnalyticsEventRecord>();
        private readonly List<AnalyticsQueueItem> queue = new List<AnalyticsQueueItem>();
        private readonly HashSet<string> recentEventIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<string> recentEventIdOrder = new Queue<string>();
        private string queuePath;
        private bool persistenceConfigured;

        public IReadOnlyList<AnalyticsEventRecord> LocalEvents { get { return localEvents; } }
        public IReadOnlyList<AnalyticsQueueItem> Queue { get { return queue; } }
        public string SessionId { get; private set; }
        public bool HasProvider { get { return provider != null; } }
        public bool IsQueueFull { get { return queue.Count >= Mathf.Max(1, maxQueueSize); } }
        public int BlockedByConsentCount { get; private set; }
        public int DroppedInvalidCount { get; private set; }
        public int DroppedQueueOverflowCount { get; private set; }
        public int DuplicateSuppressedCount { get; private set; }
        public int SentCount { get; private set; }
        public int FailedSendCount { get; private set; }
        public string LastError { get; private set; }
        public IGameClock Clock { get { return clock; } }

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            EnsurePersistence();
            if (string.IsNullOrEmpty(SessionId)) SessionId = idProvider.NewId();
            LoadQueueFromDisk();
        }

        public void SetProvider(IAnalyticsProvider value) { provider = value; }
        public void SetIdProvider(IAnalyticsIdProvider value) { idProvider = value ?? new GuidAnalyticsIdProvider(); }
        public IAnalyticsIdProvider IdProvider { get { return idProvider; } }
        public void SetClock(IGameClock value) { clock = value ?? new SystemGameClock(); }
        public void SetEnforceCatalog(bool value) { enforceCatalog = value; }
        public void SetPersistence(bool enabled, string customPath = null)
        {
            persistQueue = enabled;
            queuePath = customPath;
            persistenceConfigured = true;
        }

        private void EnsurePersistence()
        {
            if (queuePath == null) queuePath = Path.Combine(Application.persistentDataPath, "gamekit_analytics_queue.json");
        }

        public string QueuePath { get { EnsurePersistence(); return queuePath; } }

        /// <summary>Providers only receive events when a ConsentSystem exists and grants Analytics consent.</summary>
        public bool CanSendToProvider
        {
            get
            {
                ConsentSystem consent = GetService<ConsentSystem>();
                return consent != null && consent.HasConsent(ConsentPurpose.Analytics);
            }
        }

        /// <summary>Legacy scenes without ConsentSystem keep a bounded local debug buffer but never send to a provider.</summary>
        public bool CanRecordLocally
        {
            get
            {
                ConsentSystem consent = GetService<ConsentSystem>();
                return consent == null || consent.HasConsent(ConsentPurpose.Analytics);
            }
        }

        public void Track(string eventName, Dictionary<string, object> parameters = null)
        {
            TrackEvent(eventName, parameters, false);
        }

        public void TrackEvent(string eventName, Dictionary<string, object> parameters = null, bool isCritical = false)
        {
            TrackEventInternal(eventName, parameters, isCritical, null);
        }

        /// <summary>
        /// Tracks an event with a caller-supplied idempotency key. Duplicate IDs within the bounded
        /// in-memory window (last 256 accepted IDs) are suppressed and never delivered twice.
        /// </summary>
        public bool TrackEvent(string eventId, string eventName, Dictionary<string, object> parameters = null, bool isCritical = false)
        {
            if (string.IsNullOrWhiteSpace(eventId) || eventId.Length > 128)
            {
                DroppedInvalidCount++;
                return false;
            }
            if (recentEventIds.Contains(eventId))
            {
                DuplicateSuppressedCount++;
                return false;
            }
            return TrackEventInternal(eventName, parameters, isCritical, eventId);
        }

        private bool TrackEventInternal(string eventName, Dictionary<string, object> parameters, bool isCritical, string eventId)
        {
            LastError = string.Empty;
            if (string.IsNullOrWhiteSpace(eventName) || eventName.Length > 64)
            {
                DroppedInvalidCount++;
                return false;
            }
            if (enforceCatalog && !IsKnownCatalogEvent(eventName))
            {
                DroppedInvalidCount++;
                return false;
            }
            if (!CanRecordLocally)
            {
                BlockedByConsentCount++;
                return false;
            }
            if (!string.IsNullOrEmpty(eventId))
            {
                if (recentEventIds.Contains(eventId))
                {
                    DuplicateSuppressedCount++;
                    return false;
                }
                recentEventIds.Add(eventId);
                recentEventIdOrder.Enqueue(eventId);
                while (recentEventIdOrder.Count > MaxRecentEventIds)
                    recentEventIds.Remove(recentEventIdOrder.Dequeue());
            }
            List<AnalyticsParam> safeParams = SanitizeParameters(parameters);
            string timestamp = clock.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            localEvents.Add(new AnalyticsEventRecord { eventName = eventName, utcTime = timestamp, parametersJson = FormatParams(safeParams) });
            if (localEvents.Count > 1000) localEvents.RemoveAt(0);

            AnalyticsQueueItem item = new AnalyticsQueueItem
            {
                id = string.IsNullOrEmpty(eventId) ? idProvider.NewId() : eventId,
                eventName = eventName,
                utcTime = timestamp,
                sessionId = SessionId ?? string.Empty,
                parameters = safeParams
            };
            if (queue.Count >= Mathf.Max(1, maxQueueSize))
            {
                if (isCritical && queue.Count > 0) queue.RemoveAt(0);
                else { DroppedQueueOverflowCount++; PersistQueue(); return true; }
            }
            queue.Add(item);
            if (CanSendToProvider && provider != null) TryDeliver(item);
            PersistQueue();
            return true;
        }

        private static bool IsKnownCatalogEvent(string eventName)
        {
            switch (eventName)
            {
                case AnalyticsEvents.SessionStart:
                case AnalyticsEvents.SessionEnd:
                case AnalyticsEvents.AppPause:
                case AnalyticsEvents.AppResume:
                case AnalyticsEvents.LevelStarted:
                case AnalyticsEvents.LevelCompleted:
                case AnalyticsEvents.LevelFailed:
                case AnalyticsEvents.MissionClaimed:
                case AnalyticsEvents.AchievementUnlocked:
                case AnalyticsEvents.ShopPurchase:
                case AnalyticsEvents.AdRewarded:
                case AnalyticsEvents.AdInterstitialShown:
                case AnalyticsEvents.ConsentUpdated:
                case AnalyticsEvents.RemoteConfigFetched:
                case AnalyticsEvents.TutorialStep:
                case AnalyticsEvents.LiveOpsEventActive:
                    return true;
                default: return false;
            }
        }

        public void TrackLevelStarted(string levelId) { Track(AnalyticsEvents.LevelStarted, Single(AnalyticsPropertyKeys.LevelId, levelId)); }
        public void TrackLevelCompleted(string levelId, int stars, long score, double durationSeconds)
        {
            Dictionary<string, object> p = Single(AnalyticsPropertyKeys.LevelId, levelId);
            p[AnalyticsPropertyKeys.Result] = stars;
            p["score"] = score;
            p[AnalyticsPropertyKeys.DurationSeconds] = durationSeconds;
            Track(AnalyticsEvents.LevelCompleted, p);
        }
        public void TrackLevelFailed(string levelId, string reason) { Dictionary<string, object> p = Single(AnalyticsPropertyKeys.LevelId, levelId); p["reason"] = reason; Track(AnalyticsEvents.LevelFailed, p); }
        public void TrackPurchase(string productId, string currencyId, long amount) { Dictionary<string, object> p = Single("product_id", productId); p["currency"] = currencyId; p["amount"] = amount; Track(AnalyticsEvents.ShopPurchase, p); }
        public void TrackAdRewarded(string placementId, bool granted) { Dictionary<string, object> p = Single(AnalyticsPropertyKeys.PlacementId, placementId); p[AnalyticsPropertyKeys.Result] = granted ? "granted" : "not_granted"; Track(AnalyticsEvents.AdRewarded, p); }
        public void TrackAdInterstitial(string placementId) { Track(AnalyticsEvents.AdInterstitialShown, Single(AnalyticsPropertyKeys.PlacementId, placementId)); }
        public void TrackConsent(ConsentPurpose purpose, bool granted) { Dictionary<string, object> p = Single(AnalyticsPropertyKeys.ConsentPurpose, purpose.ToString()); p[AnalyticsPropertyKeys.ConsentGranted] = granted; Track(AnalyticsEvents.ConsentUpdated, p); }

        private static Dictionary<string, object> Single(string key, string value)
        {
            return new Dictionary<string, object> { { key, value } };
        }

        private List<AnalyticsParam> SanitizeParameters(Dictionary<string, object> parameters)
        {
            List<AnalyticsParam> safe = new List<AnalyticsParam>();
            if (parameters == null) return safe;
            int count = 0;
            foreach (KeyValuePair<string, object> pair in parameters)
            {
                if (count >= MaxParameters) break;
                string key = pair.Key;
                if (string.IsNullOrWhiteSpace(key)) continue;
                key = key.Trim();
                if (key.Length > 40) key = key.Substring(0, 40);
                string type = "s";
                string value;
                object raw = pair.Value;
                if (raw == null) { value = string.Empty; }
                else if (raw is bool) { type = "b"; value = ((bool)raw) ? "true" : "false"; }
                else if (raw is int || raw is long || raw is short || raw is byte) { type = "l"; value = Convert.ToInt64(raw, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture); }
                else if (raw is float || raw is double || raw is decimal) { type = "d"; value = Convert.ToDouble(raw, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture); }
                else { value = raw.ToString(); }
                if (IsSensitiveKey(key)) value = "[redacted]";
                if (value != null && value.Length > MaxValueLength) value = value.Substring(0, MaxValueLength);
                safe.Add(new AnalyticsParam { key = key, type = type, value = value ?? string.Empty });
                count++;
            }
            return safe;
        }

        private static bool IsSensitiveKey(string key)
        {
            foreach (string fragment in SensitiveKeyFragments)
                if (key.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private Dictionary<string, object> ToDictionary(List<AnalyticsParam> parameters)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            if (parameters == null) return result;
            for (int i = 0; i < parameters.Count; i++)
            {
                AnalyticsParam p = parameters[i];
                if (p == null || string.IsNullOrEmpty(p.key)) continue;
                object value = p.value;
                long l;
                double d;
                bool b;
                if (p.type == "l" && long.TryParse(p.value, NumberStyles.Integer, CultureInfo.InvariantCulture, out l)) value = l;
                else if (p.type == "d" && double.TryParse(p.value, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) value = d;
                else if (p.type == "b" && bool.TryParse(p.value, out b)) value = b;
                result[p.key] = value;
            }
            return result;
        }

        private bool TryDeliver(AnalyticsQueueItem item)
        {
            if (item == null) return false;
            if (!CanSendToProvider || provider == null)
            {
                if (!CanSendToProvider) BlockedByConsentCount++;
                return false;
            }
            try
            {
                provider.Track(item.eventName, ToDictionary(item.parameters));
                queue.Remove(item);
                SentCount++;
                LastError = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                item.attempts++;
                float backoff = Mathf.Max(0f, retryBaseSeconds) * Mathf.Pow(2f, Mathf.Min(8, Mathf.Max(0, item.attempts - 1)));
                item.nextAttemptUtcTicks = clock.UtcNowTicks + (long)(backoff * TimeSpan.TicksPerSecond);
                FailedSendCount++;
                LastError = "Analytics provider failed for '" + item.eventName + "': " + exception.Message;
                return false;
            }
        }

        /// <summary>Attempts queued events (manual flush ignores backoff) and provider flush without throwing.</summary>
        public bool TryFlush(bool ignoreBackoff = true)
        {
            LastError = string.Empty;
            if (!CanSendToProvider)
            {
                BlockedByConsentCount++;
                LastError = "Analytics consent is not granted.";
                return false;
            }
            if (queue.Count > 0 && provider == null)
            {
                LastError = "Analytics provider is not configured.";
                return false;
            }
            long now = clock.UtcNowTicks;
            for (int i = queue.Count - 1; i >= 0; i--)
            {
                AnalyticsQueueItem item = queue[i];
                if (item == null) { queue.RemoveAt(i); continue; }
                if (!ignoreBackoff && now < item.nextAttemptUtcTicks) continue;
                TryDeliver(item);
            }
            bool ok = queue.Count == 0;
            IAnalyticsFlushProvider flushProvider = provider as IAnalyticsFlushProvider;
            if (flushProvider != null)
            {
                try { flushProvider.Flush(); }
                catch (Exception exception) { ok = false; LastError = "Analytics flush failed: " + exception.Message; }
            }
            PersistQueue();
            return ok;
        }

        public void FlushProvider()
        {
            TryFlush(true);
        }

        public void Flush()
        {
            TryFlush(true);
            localEvents.Clear();
        }

        public void ClearQueue()
        {
            queue.Clear();
            localEvents.Clear();
            PersistQueue();
        }

        public void SetUserProperty(string key, string value)
        {
            if (string.IsNullOrWhiteSpace(key) || IsSensitiveKey(key)) return;
            if (!CanSendToProvider || provider == null) return;
            try { provider.SetUserProperty(key, value); }
            catch (Exception exception) { LastError = "Analytics user property failed: " + exception.Message; }
        }

        private string FormatParams(List<AnalyticsParam> parameters)
        {
            if (parameters == null || parameters.Count == 0) return string.Empty;
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < parameters.Count; i++)
            {
                if (i > 0) builder.Append(';');
                builder.Append(parameters[i].key).Append('=').Append(parameters[i].value);
            }
            return builder.ToString();
        }

        // ---- Persistence ----------------------------------------------------------------------

        private void PersistQueue()
        {
            if (!persistQueue) return;
            EnsurePersistence();
            AnalyticsPersistedState state = new AnalyticsPersistedState { schemaVersion = CurrentSchemaVersion, queue = queue };
            string json = JsonUtility.ToJson(state);
            if (json.Length > Mathf.Max(1024, maxPersistedBytes))
            {
                while (queue.Count > 0 && json.Length > maxPersistedBytes)
                {
                    queue.RemoveAt(0);
                    DroppedQueueOverflowCount++;
                    json = JsonUtility.ToJson(state);
                }
            }
            try
            {
                string directory = Path.GetDirectoryName(queuePath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                string temp = queuePath + ".tmp";
                File.WriteAllText(temp, json, Encoding.UTF8);
                if (File.Exists(queuePath)) File.Delete(queuePath);
                File.Move(temp, queuePath);
            }
            catch (Exception exception) { LastError = "Analytics queue persist failed: " + exception.Message; }
        }

        public void LoadQueueFromDisk()
        {
            if (!persistQueue) return;
            EnsurePersistence();
            try
            {
                if (!File.Exists(queuePath)) return;
                FileInfo info = new FileInfo(queuePath);
                if (info.Length > Mathf.Max(1024, maxPersistedBytes)) { LastError = "Analytics queue file exceeds size bound and was ignored."; return; }
                string json = File.ReadAllText(queuePath, Encoding.UTF8);
                AnalyticsPersistedState state = JsonUtility.FromJson<AnalyticsPersistedState>(json);
                if (state == null || state.schemaVersion != CurrentSchemaVersion || state.queue == null) { LastError = "Analytics queue file is invalid and was ignored."; return; }
                queue.Clear();
                for (int i = 0; i < state.queue.Count && queue.Count < maxQueueSize; i++)
                {
                    AnalyticsQueueItem item = state.queue[i];
                    if (item == null || string.IsNullOrWhiteSpace(item.id) || string.IsNullOrWhiteSpace(item.eventName)) continue;
                    if (item.parameters == null) item.parameters = new List<AnalyticsParam>();
                    queue.Add(item);
                }
            }
            catch (Exception exception) { LastError = "Analytics queue load failed: " + exception.Message; }
        }

        [Serializable]
        public sealed class QueueExport
        {
            public int schemaVersion;
            public List<string> events = new List<string>();
        }

        public string ExportRedacted()
        {
            QueueExport export = new QueueExport { schemaVersion = CurrentSchemaVersion };
            for (int i = 0; i < localEvents.Count; i++) export.events.Add(localEvents[i].eventName);
            return JsonUtility.ToJson(export);
        }
    }

    /// <summary>Session lifecycle tracker using the analytics service and injectable clock.</summary>
    public sealed class AnalyticsSessionTracker : GameKitServiceBehaviour
    {
        private AnalyticsService analytics;
        private long sessionStartTicks;
        private bool active;
        private bool paused;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            analytics = GetService<AnalyticsService>();
            if (analytics != null) sessionStartTicks = analytics.Clock.UtcNowTicks;
            active = true;
            paused = false;
            if (analytics != null)
            {
                Dictionary<string, object> p = new Dictionary<string, object> { { AnalyticsPropertyKeys.SessionId, analytics.SessionId } };
                analytics.Track(AnalyticsEvents.SessionStart, p);
            }
        }

        private void OnApplicationPause(bool pauseStatus) { HandlePause(pauseStatus); }
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) HandlePause(true); else HandlePause(false); }

        private void HandlePause(bool nowPaused)
        {
            if (analytics == null || !active || paused == nowPaused) return;
            paused = nowPaused;
            if (analytics.Clock.UtcNowTicks < sessionStartTicks) sessionStartTicks = analytics.Clock.UtcNowTicks;
            double duration = (analytics.Clock.UtcNowTicks - sessionStartTicks) / (double)TimeSpan.TicksPerSecond;
            Dictionary<string, object> p = new Dictionary<string, object>
            {
                { AnalyticsPropertyKeys.SessionId, analytics.SessionId },
                { AnalyticsPropertyKeys.DurationSeconds, Math.Max(0.0, duration) }
            };
            analytics.Track(nowPaused ? AnalyticsEvents.AppPause : AnalyticsEvents.AppResume, p);
        }

        private void OnDestroy()
        {
            if (analytics == null || !active) return;
            active = false;
            long now = analytics.Clock.UtcNowTicks;
            double duration = now < sessionStartTicks ? 0.0 : (now - sessionStartTicks) / (double)TimeSpan.TicksPerSecond;
            Dictionary<string, object> p = new Dictionary<string, object>
            {
                { AnalyticsPropertyKeys.SessionId, analytics.SessionId },
                { AnalyticsPropertyKeys.DurationSeconds, duration }
            };
            analytics.Track(AnalyticsEvents.SessionEnd, p);
        }
    }
}
