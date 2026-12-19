using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Ghomash.GameKit
{
    public interface ICloudSaveProvider
    {
        void Upload(string slotId, string json, Action<bool> completed);
        void Download(string slotId, Action<bool, string> completed);
    }

    public interface IAuthProvider
    {
        bool IsSignedIn { get; }
        string UserId { get; }
        void SignInGuest(Action<bool> completed);
        void SignOut();
    }

    public interface IRemoteConfigProvider
    {
        void Fetch(Action<bool> completed);
        bool TryGetString(string key, out string value);
        bool TryGetInt(string key, out int value);
        bool TryGetFloat(string key, out float value);
        bool TryGetBool(string key, out bool value);
    }

    public sealed class CloudSaveService : GameKitServiceBehaviour
    {
        public ICloudSaveProvider Provider { get; set; }

        public void Upload(string slotId, Action<bool> completed = null)
        {
            SaveSystem save = GetService<SaveSystem>();
            if (Provider == null || save == null)
            {
                if (completed != null) completed(false);
                return;
            }
            save.Save();
            string json = System.IO.File.ReadAllText(save.GetPath(save.ActiveSlot));
            Provider.Upload(slotId, json, completed);
        }

        public void Download(string slotId, Action<bool> completed = null)
        {
            SaveSystem save = GetService<SaveSystem>();
            if (Provider == null || save == null)
            {
                if (completed != null) completed(false);
                return;
            }
            Provider.Download(slotId, delegate(bool success, string json)
            {
                if (success && !string.IsNullOrEmpty(json))
                {
                    System.IO.File.WriteAllText(save.GetPath(save.ActiveSlot), json);
                    success = save.Load();
                }
                if (completed != null) completed(success);
            });
        }
    }

    public sealed class AuthenticationService : GameKitServiceBehaviour
    {
        public IAuthProvider Provider { get; set; }
        public bool IsSignedIn { get { return Provider != null && Provider.IsSignedIn; } }
        public string UserId { get { return Provider == null ? string.Empty : Provider.UserId; } }
        public void SignInGuest(Action<bool> completed) { if (Provider == null) { if (completed != null) completed(false); return; } Provider.SignInGuest(completed); }
        public void SignOut() { if (Provider != null) Provider.SignOut(); }
    }

    public enum RemoteConfigValueType { String, Int, Float, Bool }
    public enum RemoteConfigActivation { Immediate, NextSession }
    public enum RemoteConfigSource { Default, LocalOverride, Cache, Remote }

    [Serializable]
    public sealed class RemoteConfigEntry
    {
        public string key;
        public RemoteConfigValueType type = RemoteConfigValueType.String;
        public string defaultValue = "";
        public float minValue = float.MinValue;
        public float maxValue = float.MaxValue;
        public List<string> allowedValues = new List<string>();
        public RemoteConfigActivation activation = RemoteConfigActivation.Immediate;
        public int ttlSeconds = 3600;
    }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Remote Config Schema")]
    public sealed class RemoteConfigSchema : ScriptableObject
    {
        public int schemaVersion = 1;
        public List<RemoteConfigEntry> entries = new List<RemoteConfigEntry>();

        public RemoteConfigEntry Find(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || entries == null) return null;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && string.Equals(entries[i].key, key, StringComparison.Ordinal)) return entries[i];
            return null;
        }
    }

    [Serializable]
    public sealed class RemoteConfigCachedValue
    {
        public string key;
        public string value;
        public long fetchedUtcTicks;
        public bool pending;
        public long pendingSinceUtcTicks;
    }

    [Serializable]
    public sealed class RemoteConfigPersistedState
    {
        public int schemaVersion = RemoteConfigService.CurrentSchemaVersion;
        public List<RemoteConfigCachedValue> values = new List<RemoteConfigCachedValue>();
    }

    public sealed class RemoteConfigSnapshotEntry
    {
        public string key;
        public string value;
        public RemoteConfigSource source;
        public bool expired;
        public string pendingValue;
        public long fetchedUtcTicks;
    }

    public sealed class MockRemoteConfigProvider : IRemoteConfigProvider
    {
        private readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
        public bool FetchSucceeds = true;
        public int FetchCalls;
        public Action OnFetch;

        public void SetRaw(string key, string value) { if (!string.IsNullOrEmpty(key)) values[key] = value ?? string.Empty; }
        public void SetString(string key, string value) { SetRaw(key, value); }
        public void SetInt(string key, int value) { SetRaw(key, value.ToString(CultureInfo.InvariantCulture)); }
        public void SetFloat(string key, float value) { SetRaw(key, value.ToString("R", CultureInfo.InvariantCulture)); }
        public void SetBool(string key, bool value) { SetRaw(key, value ? "true" : "false"); }
        public void Remove(string key) { values.Remove(key); }
        public void Clear() { values.Clear(); }

        public void Fetch(Action<bool> completed)
        {
            FetchCalls++;
            if (OnFetch != null) OnFetch();
            if (completed != null) completed(FetchSucceeds);
        }

        public bool TryGetString(string key, out string value)
        {
            return values.TryGetValue(key, out value);
        }

        public bool TryGetInt(string key, out int value)
        {
            value = 0;
            string raw;
            return values.TryGetValue(key, out raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public bool TryGetFloat(string key, out float value)
        {
            value = 0f;
            string raw;
            return values.TryGetValue(key, out raw) && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        public bool TryGetBool(string key, out bool value)
        {
            value = false;
            string raw;
            if (!values.TryGetValue(key, out raw)) return false;
            if (bool.TryParse(raw, out value)) return true;
            if (raw == "1") { value = true; return true; }
            if (raw == "0") { value = false; return true; }
            return false;
        }
    }

    public static class RemoteConfigValidator
    {
        public static List<ValidationIssue> Validate(RemoteConfigSchema schema)
        {
            var issues = new List<ValidationIssue>();
            if (schema == null) { issues.Add(new ValidationIssue { code = "missing_schema", message = "Remote config schema is missing." }); return issues; }
            if (schema.entries == null) { issues.Add(new ValidationIssue { code = "missing_entries", message = "Remote config schema has no entries.", assetId = schema.name }); return issues; }
            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < schema.entries.Count; i++)
            {
                RemoteConfigEntry entry = schema.entries[i];
                if (entry == null) { issues.Add(new ValidationIssue { code = "null_entry", message = "Remote config entry " + i + " is null.", assetId = schema.name }); continue; }
                string label = string.IsNullOrWhiteSpace(entry.key) ? "<missing>" : entry.key;
                if (string.IsNullOrWhiteSpace(entry.key) || !string.Equals(entry.key, entry.key.Trim(), StringComparison.Ordinal))
                    issues.Add(new ValidationIssue { code = "invalid_key", message = "Remote config entry " + i + " needs a stable key without whitespace.", assetId = schema.name });
                else if (!keys.Add(entry.key)) issues.Add(new ValidationIssue { code = "duplicate_key", message = "Remote config key '" + entry.key + "' is duplicated.", assetId = entry.key });
                if (entry.ttlSeconds < 0) issues.Add(new ValidationIssue { code = "invalid_ttl", message = "Remote config key '" + label + "' cannot have negative TTL.", assetId = entry.key });
                if (entry.minValue > entry.maxValue) issues.Add(new ValidationIssue { code = "invalid_range", message = "Remote config key '" + label + "' has minValue greater than maxValue.", assetId = entry.key });
                string error;
                string normalized;
                if (!RemoteConfigValidation.TryNormalize(entry, entry.defaultValue, out normalized, out error))
                    issues.Add(new ValidationIssue { code = "invalid_default", message = "Remote config key '" + label + "' default is invalid: " + error, assetId = entry.key });
                if (entry.allowedValues != null)
                {
                    for (int j = 0; j < entry.allowedValues.Count; j++)
                        if (entry.allowedValues[j] == null) issues.Add(new ValidationIssue { code = "null_allowed_value", message = "Remote config key '" + label + "' allowedValues contains null.", assetId = entry.key });
                }
            }
            return issues;
        }
    }

    public static class RemoteConfigValidation
    {
        public static bool TryNormalize(RemoteConfigEntry entry, string raw, out string normalized, out string error)
        {
            normalized = null;
            error = string.Empty;
            if (entry == null) { error = "Entry is null."; return false; }
            if (string.IsNullOrWhiteSpace(entry.key)) { error = "Entry key is empty."; return false; }
            if (raw == null) { error = "Value is null."; return false; }
            switch (entry.type)
            {
                case RemoteConfigValueType.String:
                    if (raw.Length > 256) { error = "String exceeds 256 characters."; return false; }
                    normalized = raw;
                    break;
                case RemoteConfigValueType.Int:
                {
                    int parsed;
                    if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) { error = "Value is not an integer."; return false; }
                    if (parsed < entry.minValue || parsed > entry.maxValue) { error = "Integer is outside the allowed range."; return false; }
                    normalized = parsed.ToString(CultureInfo.InvariantCulture);
                    break;
                }
                case RemoteConfigValueType.Float:
                {
                    float parsed;
                    if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) || float.IsNaN(parsed) || float.IsInfinity(parsed))
                    { error = "Value is not a finite number."; return false; }
                    if (parsed < entry.minValue || parsed > entry.maxValue) { error = "Number is outside the allowed range."; return false; }
                    normalized = parsed.ToString("R", CultureInfo.InvariantCulture);
                    break;
                }
                case RemoteConfigValueType.Bool:
                {
                    bool parsed;
                    if (!bool.TryParse(raw, out parsed))
                    {
                        if (raw == "1") parsed = true;
                        else if (raw == "0") parsed = false;
                        else { error = "Value is not a boolean."; return false; }
                    }
                    normalized = parsed ? "true" : "false";
                    break;
                }
                default:
                    error = "Unknown value type.";
                    return false;
            }
            if (entry.allowedValues != null && entry.allowedValues.Count > 0)
            {
                bool allowed = false;
                for (int i = 0; i < entry.allowedValues.Count; i++)
                    if (string.Equals(entry.allowedValues[i], normalized, StringComparison.Ordinal)) { allowed = true; break; }
                if (!allowed) { error = "Value '" + normalized + "' is not in allowedValues."; return false; }
            }
            return true;
        }
    }

    /// <summary>
    /// Typed remote config with schema validation, local overrides, cached values with TTL and source
    /// labels, Immediate/NextSession activation, error reporting and versioned persistence.
    /// </summary>
    public sealed class RemoteConfigService : GameKitServiceBehaviour, IGameKitValidatedSaveParticipant
    {
        public const string Key = "remote_config";
        public const int CurrentSchemaVersion = 1;

        [SerializeField] private RemoteConfigSchema schema;
        private readonly Dictionary<string, RemoteConfigCachedValue> cache = new Dictionary<string, RemoteConfigCachedValue>(StringComparer.Ordinal);
        private readonly List<string> errors = new List<string>();
        private IGameClock clock = new SystemGameClock();
        private bool isFetching;

        public IRemoteConfigProvider Provider { get; set; }
        public string SaveKey { get { return Key; } }
        public bool IsFetching { get { return isFetching; } }
        public bool LastFetchSucceeded { get; private set; }
        public long LastFetchUtcTicks { get; private set; }
        public string LastError { get; private set; }
        public IReadOnlyList<string> Errors { get { return errors; } }
        public RemoteConfigSchema Schema { get { return schema; } }
        public IGameClock Clock { get { return clock; } }

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
        }

        public void SetSchema(RemoteConfigSchema value) { schema = value; }
        public void SetClock(IGameClock value) { clock = value ?? new SystemGameClock(); }

        public void Fetch(Action<bool> completed = null)
        {
            LastError = string.Empty;
            if (Provider == null) { CompleteFetch(false, "Remote config provider is not configured.", completed); return; }
            if (isFetching) { if (completed != null) completed(false); return; }
            isFetching = true;
            try
            {
                Provider.Fetch(delegate(bool success)
                {
                    isFetching = false;
                    if (!success) { CompleteFetch(false, "Remote config provider fetch failed.", completed); return; }
                    ApplyFetchedValues();
                    LastFetchUtcTicks = clock.UtcNowTicks;
                    LastFetchSucceeded = true;
                    AnalyticsService analytics = GetService<AnalyticsService>();
                    if (analytics != null) analytics.Track(AnalyticsEvents.RemoteConfigFetched, new Dictionary<string, object> { { AnalyticsPropertyKeys.Result, "success" } });
                    if (completed != null) completed(true);
                    if (Fetched != null) Fetched(true);
                });
            }
            catch (Exception exception)
            {
                isFetching = false;
                CompleteFetch(false, "Remote config fetch threw: " + exception.Message, completed);
            }
        }

        private void CompleteFetch(bool success, string error, Action<bool> completed)
        {
            LastFetchSucceeded = success;
            if (!string.IsNullOrEmpty(error))
            {
                LastError = error;
                errors.Add(error);
                if (errors.Count > 64) errors.RemoveAt(0);
            }
            if (completed != null) completed(success);
            if (Fetched != null) Fetched(success);
        }

        private void ApplyFetchedValues()
        {
            long now = clock.UtcNowTicks;
            if (schema == null || schema.entries == null) return;
            for (int i = 0; i < schema.entries.Count; i++)
            {
                RemoteConfigEntry entry = schema.entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.key)) continue;
                string raw;
                if (!TryReadRaw(entry, out raw)) { RecordError("Remote config key '" + entry.key + "' is missing from provider response."); continue; }
                string normalized;
                string validationError;
                if (!RemoteConfigValidation.TryNormalize(entry, raw, out normalized, out validationError))
                {
                    RecordError("Remote config key '" + entry.key + "' rejected: " + validationError);
                    continue;
                }
                cache[entry.key] = new RemoteConfigCachedValue
                {
                    key = entry.key,
                    value = normalized,
                    fetchedUtcTicks = now,
                    pending = entry.activation == RemoteConfigActivation.NextSession,
                    pendingSinceUtcTicks = now
                };
            }
        }

        private void RecordError(string message)
        {
            LastError = message;
            errors.Add(message);
            if (errors.Count > 64) errors.RemoveAt(0);
            Debug.LogWarning("[GameKit] " + message);
        }

        private bool TryReadRaw(RemoteConfigEntry entry, out string raw)
        {
            raw = null;
            if (Provider == null) return false;
            switch (entry.type)
            {
                case RemoteConfigValueType.String: return Provider.TryGetString(entry.key, out raw);
                case RemoteConfigValueType.Int:
                {
                    int value;
                    if (!Provider.TryGetInt(entry.key, out value)) return false;
                    raw = value.ToString(CultureInfo.InvariantCulture);
                    return true;
                }
                case RemoteConfigValueType.Float:
                {
                    float value;
                    if (!Provider.TryGetFloat(entry.key, out value)) return false;
                    raw = value.ToString("R", CultureInfo.InvariantCulture);
                    return true;
                }
                case RemoteConfigValueType.Bool:
                {
                    bool value;
                    if (!Provider.TryGetBool(entry.key, out value)) return false;
                    raw = value ? "true" : "false";
                    return true;
                }
            }
            return false;
        }

        /// <summary>Activates NextSession values staged by a previous session. Safe to call repeatedly.</summary>
        public void BeginSession()
        {
            bool changed = false;
            foreach (KeyValuePair<string, RemoteConfigCachedValue> pair in cache)
            {
                if (pair.Value != null && pair.Value.pending) { pair.Value.pending = false; changed = true; }
            }
            if (changed && SessionActivated != null) SessionActivated();
        }

        public event Action<bool> Fetched;
        public event Action SessionActivated;

        // ---- Typed getters -------------------------------------------------------------------

        private bool TryResolve(RemoteConfigEntry entry, out string value, out RemoteConfigSource source, out bool expired)
        {
            value = null;
            source = RemoteConfigSource.Default;
            expired = false;
            RuntimeConfigOverride local = GetService<RuntimeConfigOverride>();
            if (local != null && entry != null)
            {
                string raw;
                if (local.TryGet(rawKey(entry.key), out raw))
                {
                    string normalized;
                    string validationError;
                    if (RemoteConfigValidation.TryNormalize(entry, raw, out normalized, out validationError))
                    {
                        value = normalized;
                        source = RemoteConfigSource.LocalOverride;
                        return true;
                    }
                    RecordError("Local override for '" + entry.key + "' ignored: " + validationError);
                }
            }
            if (entry == null) return false;
            RemoteConfigCachedValue cached;
            if (cache.TryGetValue(entry.key, out cached) && cached != null && !cached.pending)
            {
                if (IsExpired(entry, cached, clock.UtcNowTicks))
                {
                    expired = true;
                    value = entry.defaultValue;
                    source = RemoteConfigSource.Default;
                    return true;
                }
                value = cached.value;
                source = RemoteConfigSource.Remote;
                return true;
            }
            value = entry.defaultValue;
            source = RemoteConfigSource.Default;
            return true;
        }

        private static string rawKey(string key) { return key; }

        private static bool IsExpired(RemoteConfigEntry entry, RemoteConfigCachedValue cached, long nowTicks)
        {
            if (entry.ttlSeconds <= 0) return false;
            if (cached.fetchedUtcTicks <= 0L) return false;
            return nowTicks - cached.fetchedUtcTicks > entry.ttlSeconds * TimeSpan.TicksPerSecond;
        }

        public string GetString(string key, string fallback = "")
        {
            if (string.IsNullOrEmpty(key)) return fallback;
            RemoteConfigEntry entry = schema == null ? null : schema.Find(key);
            if (entry == null)
            {
                if (schema != null) return fallback;
                RuntimeConfigOverride local = GetService<RuntimeConfigOverride>();
                string value;
                if (local != null && local.TryGet(key, out value)) return value;
                if (Provider != null && Provider.TryGetString(key, out value)) return value;
                return fallback;
            }
            string resolved; RemoteConfigSource source; bool expired;
            return TryResolve(entry, out resolved, out source, out expired) && resolved != null ? resolved : fallback;
        }

        public int GetInt(string key, int fallback = 0)
        {
            if (string.IsNullOrEmpty(key)) return fallback;
            RemoteConfigEntry entry = schema == null ? null : schema.Find(key);
            if (entry == null)
            {
                if (schema != null) return fallback;
                RuntimeConfigOverride local = GetService<RuntimeConfigOverride>();
                int value;
                if (local != null && local.TryGetInt(key, out value)) return value;
                if (Provider != null && Provider.TryGetInt(key, out value)) return value;
                return fallback;
            }
            string resolved; RemoteConfigSource source; bool expired;
            int parsed;
            if (!TryResolve(entry, out resolved, out source, out expired) || resolved == null) return fallback;
            return int.TryParse(resolved, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) ? parsed : fallback;
        }

        public float GetFloat(string key, float fallback = 0f)
        {
            if (string.IsNullOrEmpty(key)) return fallback;
            RemoteConfigEntry entry = schema == null ? null : schema.Find(key);
            if (entry == null)
            {
                if (schema != null) return fallback;
                RuntimeConfigOverride local = GetService<RuntimeConfigOverride>();
                float value;
                if (local != null && local.TryGetFloat(key, out value)) return value;
                if (Provider != null && Provider.TryGetFloat(key, out value)) return value;
                return fallback;
            }
            string resolved; RemoteConfigSource source; bool expired;
            float parsed;
            if (!TryResolve(entry, out resolved, out source, out expired) || resolved == null) return fallback;
            return float.TryParse(resolved, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) ? parsed : fallback;
        }

        public bool GetBool(string key, bool fallback = false)
        {
            if (string.IsNullOrEmpty(key)) return fallback;
            RemoteConfigEntry entry = schema == null ? null : schema.Find(key);
            if (entry == null)
            {
                if (schema != null) return fallback;
                RuntimeConfigOverride local = GetService<RuntimeConfigOverride>();
                bool value;
                if (local != null && local.TryGetBool(key, out value)) return value;
                if (Provider != null && Provider.TryGetBool(key, out value)) return value;
                return fallback;
            }
            string resolved; RemoteConfigSource source; bool expired;
            bool parsed;
            if (!TryResolve(entry, out resolved, out source, out expired) || resolved == null) return fallback;
            return bool.TryParse(resolved, out parsed) ? parsed : fallback;
        }

        public RemoteConfigSource GetSource(string key)
        {
            RemoteConfigEntry entry = schema == null ? null : schema.Find(key);
            if (entry == null) return RemoteConfigSource.Default;
            string resolved; RemoteConfigSource source; bool expired;
            TryResolve(entry, out resolved, out source, out expired);
            return source;
        }

        public List<RemoteConfigSnapshotEntry> GetSnapshot()
        {
            List<RemoteConfigSnapshotEntry> list = new List<RemoteConfigSnapshotEntry>();
            if (schema == null || schema.entries == null) return list;
            long now = clock.UtcNowTicks;
            for (int i = 0; i < schema.entries.Count; i++)
            {
                RemoteConfigEntry entry = schema.entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.key)) continue;
                string resolved; RemoteConfigSource source; bool expired;
                TryResolve(entry, out resolved, out source, out expired);
                RemoteConfigCachedValue cached;
                cache.TryGetValue(entry.key, out cached);
                if (cached != null) expired = expired || IsExpired(entry, cached, now);
                list.Add(new RemoteConfigSnapshotEntry
                {
                    key = entry.key,
                    value = resolved,
                    source = source,
                    expired = expired,
                    pendingValue = cached != null && cached.pending ? cached.value : null,
                    fetchedUtcTicks = cached == null ? 0L : cached.fetchedUtcTicks
                });
            }
            return list;
        }

        // ---- Persistence ----------------------------------------------------------------------

        public string CaptureJson()
        {
            RemoteConfigPersistedState state = new RemoteConfigPersistedState { schemaVersion = CurrentSchemaVersion };
            foreach (KeyValuePair<string, RemoteConfigCachedValue> pair in cache)
                if (pair.Value != null) state.values.Add(pair.Value);
            return JsonUtility.ToJson(state);
        }

        public bool ValidateSavedJson(string json, out string error)
        {
            RemoteConfigPersistedState parsed;
            return TryParse(json, out parsed, out error);
        }

        public void RestoreJson(string json)
        {
            RemoteConfigPersistedState parsed;
            string error;
            if (!TryParse(json, out parsed, out error))
            {
                LastError = "Remote config restore rejected: " + error;
                RecordError(LastError);
                return;
            }
            cache.Clear();
            for (int i = 0; i < parsed.values.Count; i++)
            {
                RemoteConfigCachedValue item = parsed.values[i];
                if (item == null || string.IsNullOrWhiteSpace(item.key)) continue;
                cache[item.key] = item;
            }
            LastFetchUtcTicks = 0L;
            foreach (KeyValuePair<string, RemoteConfigCachedValue> pair in cache)
                if (pair.Value.fetchedUtcTicks > LastFetchUtcTicks) LastFetchUtcTicks = pair.Value.fetchedUtcTicks;
            BeginSession();
        }

        private static bool TryParse(string json, out RemoteConfigPersistedState parsed, out string error)
        {
            parsed = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(json)) { error = "Remote config save is empty."; return false; }
            try { parsed = JsonUtility.FromJson<RemoteConfigPersistedState>(json); }
            catch (Exception exception) { error = "Remote config save is not valid JSON: " + exception.Message; return false; }
            if (parsed == null) { error = "Remote config save is empty."; return false; }
            if (parsed.schemaVersion != CurrentSchemaVersion) { error = "Remote config save schema version is not supported."; parsed = null; return false; }
            if (parsed.values == null) { error = "Remote config save is missing values."; parsed = null; return false; }
            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < parsed.values.Count; i++)
            {
                RemoteConfigCachedValue item = parsed.values[i];
                if (item == null || string.IsNullOrWhiteSpace(item.key) || item.value == null || item.value.Length > 256)
                { error = "Remote config save contains an invalid cached value."; parsed = null; return false; }
                if (!keys.Add(item.key)) { error = "Remote config save contains duplicate key '" + item.key + "'."; parsed = null; return false; }
            }
            return true;
        }
    }
}
