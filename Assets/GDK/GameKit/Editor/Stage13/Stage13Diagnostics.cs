#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    public sealed class Stage13DiagnosticsQueueEntry
    {
        public string eventName;
        public string utcTime;
        public int attempts;
    }

    [Serializable]
    public sealed class Stage13DiagnosticsConfigEntry
    {
        public string key;
        public string value;
        public string source;
        public bool expired;
        public bool pending;
        public string pendingValue;
        public long fetchedUtcTicks;
    }

    [Serializable]
    public sealed class Stage13DiagnosticsReport
    {
        public string generatedUtc;
        public bool consentAvailable;
        public bool consentAnalytics;
        public bool consentAds;
        public bool consentNotifications;
        public bool analyticsProviderConfigured;
        public int queueCount;
        public int localEventCount;
        public int blockedByConsentCount;
        public int droppedInvalidCount;
        public int droppedQueueOverflowCount;
        public int duplicateSuppressedCount;
        public int sentCount;
        public int failedSendCount;
        public string lastAnalyticsError;
        public List<Stage13DiagnosticsQueueEntry> queuedEvents = new List<Stage13DiagnosticsQueueEntry>();
        public bool remoteProviderConfigured;
        public string remoteProviderName;
        public bool remoteFetching;
        public bool lastFetchSucceeded;
        public string lastFetchUtc;
        public string lastRemoteError;
        public List<string> remoteValidationErrors = new List<string>();
        public List<Stage13DiagnosticsConfigEntry> configEntries = new List<Stage13DiagnosticsConfigEntry>();
        public bool liveOpsClockRollbackDetected;
        public string liveOpsLastSeenUtc;
        public List<string> activeLiveOpsEvents = new List<string>();
        public List<string> enabledFeatureFlags = new List<string>();
        public List<string> disabledFeatureFlags = new List<string>();
    }

    /// <summary>
    /// Stage 13 diagnostics snapshot builder and redacted export. Queue payloads are never exported;
    /// only event names/timestamps/counters and config keys/sources/values (sensitive keys redacted).
    /// </summary>
    public static class Stage13Diagnostics
    {
        public const string ExportPath = "Assets/GameKit/AI/Stage13_DiagnosticsExport.json";
        private const int MaxQueuedEntries = 64;
        private const int MaxErrorEntries = 32;
        private static readonly string[] SensitiveKeyFragments =
        {
            "email", "phone", "mobile", "password", "token", "secret", "userid", "user_id", "deviceid", "device_id", "name", "address", "iban", "card"
        };

        public static Stage13DiagnosticsReport BuildReport()
        {
            return BuildReport(
                FindService<AnalyticsService>(),
                FindService<ConsentSystem>(),
                FindService<RemoteConfigService>(),
                FindService<LiveOpsService>(),
                FindService<FeatureFlagSystem>());
        }

        private static T FindService<T>() where T : UnityEngine.Object
        {
            GameKitRuntime runtime = GameKitRuntime.HasInstance ? GameKitRuntime.Instance : UnityEngine.Object.FindObjectOfType<GameKitRuntime>();
            if (runtime != null)
            {
                T fromRuntime = runtime.Get<T>();
                if (fromRuntime != null) return fromRuntime;
            }
            return UnityEngine.Object.FindObjectOfType<T>();
        }

        public static Stage13DiagnosticsReport BuildReport(AnalyticsService analytics, ConsentSystem consent, RemoteConfigService remote, LiveOpsService liveOps, FeatureFlagSystem flags)
        {
            Stage13DiagnosticsReport report = new Stage13DiagnosticsReport { generatedUtc = DateTime.UtcNow.ToString("O") };

            report.consentAvailable = consent != null;
            if (consent != null && consent.State != null)
            {
                report.consentAnalytics = consent.State.analytics;
                report.consentAds = consent.State.ads;
                report.consentNotifications = consent.State.notifications;
            }

            if (analytics != null)
            {
                report.analyticsProviderConfigured = analytics.HasProvider;
                report.queueCount = analytics.Queue == null ? 0 : analytics.Queue.Count;
                report.localEventCount = analytics.LocalEvents == null ? 0 : analytics.LocalEvents.Count;
                report.blockedByConsentCount = analytics.BlockedByConsentCount;
                report.droppedInvalidCount = analytics.DroppedInvalidCount;
                report.droppedQueueOverflowCount = analytics.DroppedQueueOverflowCount;
                report.duplicateSuppressedCount = analytics.DuplicateSuppressedCount;
                report.sentCount = analytics.SentCount;
                report.failedSendCount = analytics.FailedSendCount;
                report.lastAnalyticsError = analytics.LastError ?? string.Empty;
                if (analytics.Queue != null)
                {
                    for (int i = 0; i < analytics.Queue.Count && i < MaxQueuedEntries; i++)
                    {
                        AnalyticsQueueItem item = analytics.Queue[i];
                        if (item == null) continue;
                        report.queuedEvents.Add(new Stage13DiagnosticsQueueEntry
                        {
                            eventName = item.eventName ?? string.Empty,
                            utcTime = item.utcTime ?? string.Empty,
                            attempts = item.attempts
                        });
                    }
                }
            }

            if (remote != null)
            {
                report.remoteProviderConfigured = remote.Provider != null;
                report.remoteProviderName = remote.Provider == null ? "None" : remote.Provider.GetType().Name;
                report.remoteFetching = remote.IsFetching;
                report.lastFetchSucceeded = remote.LastFetchSucceeded;
                report.lastFetchUtc = FormatTicks(remote.LastFetchUtcTicks);
                report.lastRemoteError = remote.LastError ?? string.Empty;
                if (remote.Errors != null)
                {
                    for (int i = 0; i < remote.Errors.Count && i < MaxErrorEntries; i++)
                        if (!string.IsNullOrEmpty(remote.Errors[i])) report.remoteValidationErrors.Add(RedactError(remote.Errors[i]));
                }
                List<RemoteConfigSnapshotEntry> entries = remote.GetSnapshot();
                for (int i = 0; i < entries.Count; i++)
                {
                    RemoteConfigSnapshotEntry entry = entries[i];
                    if (entry == null) continue;
                    bool sensitive = IsSensitiveKey(entry.key);
                    report.configEntries.Add(new Stage13DiagnosticsConfigEntry
                    {
                        key = entry.key ?? string.Empty,
                        value = sensitive ? "[redacted]" : (entry.value ?? string.Empty),
                        source = entry.source.ToString(),
                        expired = entry.expired,
                        pending = !string.IsNullOrEmpty(entry.pendingValue),
                        pendingValue = entry.pendingValue == null ? null : (sensitive ? "[redacted]" : entry.pendingValue),
                        fetchedUtcTicks = entry.fetchedUtcTicks
                    });
                }
            }

            if (liveOps != null)
            {
                liveOps.Evaluate();
                report.liveOpsClockRollbackDetected = liveOps.ClockRollbackDetected;
                LiveOpsState liveState = null;
                try { liveState = JsonUtility.FromJson<LiveOpsState>(liveOps.CaptureJson()); }
                catch (Exception) { }
                report.liveOpsLastSeenUtc = FormatTicks(liveState != null ? liveState.lastSeenUtcTicks : 0L);
                IReadOnlyList<LiveOpsEventDefinition> active = liveOps.ActiveEvents;
                if (active != null)
                    for (int i = 0; i < active.Count; i++)
                        if (active[i] != null && !string.IsNullOrEmpty(active[i].id)) report.activeLiveOpsEvents.Add(active[i].id);
            }

            if (flags != null)
            {
                IReadOnlyDictionary<string, bool> snapshot = flags.Snapshot();
                if (snapshot != null)
                {
                    foreach (KeyValuePair<string, bool> pair in snapshot)
                    {
                        if (string.IsNullOrEmpty(pair.Key)) continue;
                        if (pair.Value) report.enabledFeatureFlags.Add(pair.Key);
                        else report.disabledFeatureFlags.Add(pair.Key);
                    }
                }
            }
            return report;
        }

        public static Stage13DiagnosticsReport ExportRedactedReport()
        {
            Stage13DiagnosticsReport report = BuildReport();
            WriteExport(report, ExportPath);
            Debug.Log("[GameKit][Stage13] Redacted diagnostics exported to " + ExportPath);
            return report;
        }

        public static void WriteExport(Stage13DiagnosticsReport report, string path)
        {
            if (report == null) throw new ArgumentNullException("report");
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Export path is empty.", "path");
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(path, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            AssetDatabase.Refresh();
        }

        private static bool IsSensitiveKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            for (int i = 0; i < SensitiveKeyFragments.Length; i++)
                if (key.IndexOf(SensitiveKeyFragments[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static string RedactError(string message)
        {
            if (string.IsNullOrEmpty(message)) return string.Empty;
            const string marker = "Value '";
            int start = message.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0) return message;
            int valueStart = start + marker.Length;
            int valueEnd = message.IndexOf('\'', valueStart);
            if (valueEnd < 0) return message;
            return message.Substring(0, valueStart) + "[redacted]" + message.Substring(valueEnd);
        }

        private static string FormatTicks(long ticks)
        {
            if (ticks <= 0L) return "never";
            try { return new DateTime(ticks, DateTimeKind.Utc).ToString("O"); }
            catch (Exception) { return "invalid"; }
        }
    }

    /// <summary>Read-only Stage 13 diagnostics window with redacted JSON export.</summary>
    public sealed class Stage13AnalyticsDiagnosticsWindow : EditorWindow
    {
        private Vector2 scroll;
        private Stage13DiagnosticsReport report;

        [MenuItem("Ghomash/GDK/Gameplay Systems/Analytics & Remote Config Diagnostics")]
        public static void Open()
        {
            Stage13AnalyticsDiagnosticsWindow window = GetWindow<Stage13AnalyticsDiagnosticsWindow>(false, "Stage 13 Diagnostics", true);
            window.minSize = new Vector2(560f, 420f);
            window.Refresh();
            window.Show();
        }

        private void OnEnable()
        {
            Refresh();
        }

        private void Refresh()
        {
            report = Stage13Diagnostics.BuildReport();
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton)) Refresh();
            if (GUILayout.Button("Export Redacted Diagnostics", EditorStyles.toolbarButton))
                report = Stage13Diagnostics.ExportRedactedReport();
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            if (report == null) Refresh();

            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("Analytics", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Provider", report.analyticsProviderConfigured ? "Configured" : "Not configured (local buffer only)");
            EditorGUILayout.LabelField("Consent", report.consentAvailable
                ? "analytics=" + report.consentAnalytics + ", ads=" + report.consentAds + ", notifications=" + report.consentNotifications
                : "ConsentSystem missing");
            EditorGUILayout.LabelField("Queue", report.queueCount + " queued, " + report.localEventCount + " local, sent=" + report.sentCount + ", failed=" + report.failedSendCount);
            EditorGUILayout.LabelField("Dropped", "consent-blocked=" + report.blockedByConsentCount + ", invalid=" + report.droppedInvalidCount + ", duplicates=" + report.duplicateSuppressedCount + ", overflow=" + report.droppedQueueOverflowCount);
            if (!string.IsNullOrEmpty(report.lastAnalyticsError)) EditorGUILayout.HelpBox(report.lastAnalyticsError, MessageType.Warning);
            for (int i = 0; i < report.queuedEvents.Count; i++)
            {
                Stage13DiagnosticsQueueEntry entry = report.queuedEvents[i];
                EditorGUILayout.LabelField("  - " + entry.eventName + " @ " + entry.utcTime + " (attempts=" + entry.attempts + ")");
            }
            if (report.queueCount > report.queuedEvents.Count)
                EditorGUILayout.LabelField("  ... " + (report.queueCount - report.queuedEvents.Count) + " more queued events (not shown)");

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Remote Config", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Provider", report.remoteProviderConfigured ? report.remoteProviderName : "Not configured (defaults only)");
            EditorGUILayout.LabelField("Last Fetch", report.lastFetchSucceeded + " @ " + report.lastFetchUtc + (report.remoteFetching ? " (fetching)" : ""));
            if (!string.IsNullOrEmpty(report.lastRemoteError)) EditorGUILayout.HelpBox(report.lastRemoteError, MessageType.Warning);
            for (int i = 0; i < report.remoteValidationErrors.Count; i++)
                EditorGUILayout.HelpBox(report.remoteValidationErrors[i], MessageType.Warning);
            for (int i = 0; i < report.configEntries.Count; i++)
            {
                Stage13DiagnosticsConfigEntry entry = report.configEntries[i];
                string pending = string.IsNullOrEmpty(entry.pendingValue) ? "" : ", pending=" + entry.pendingValue;
                string expired = entry.expired ? ", expired" : "";
                EditorGUILayout.LabelField("  - " + entry.key + " = " + entry.value + " [" + entry.source + expired + pending + "]");
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("LiveOps", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Last Seen UTC", report.liveOpsLastSeenUtc + (report.liveOpsClockRollbackDetected ? " (clock rollback detected)" : ""));
            EditorGUILayout.LabelField("Active Events", report.activeLiveOpsEvents.Count == 0 ? "none" : string.Join(", ", report.activeLiveOpsEvents.ToArray()));

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Feature Flags", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Enabled", report.enabledFeatureFlags.Count == 0 ? "none" : string.Join(", ", report.enabledFeatureFlags.ToArray()));
            EditorGUILayout.LabelField("Disabled", report.disabledFeatureFlags.Count == 0 ? "none" : string.Join(", ", report.disabledFeatureFlags.ToArray()));

            EditorGUILayout.Space(8f);
            EditorGUILayout.HelpBox("Export omits analytics payloads and redacts sensitive config keys. Read-only view; no remote backend is contacted.", MessageType.Info);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
