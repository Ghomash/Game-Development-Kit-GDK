using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public interface IHapticProvider
    {
        bool IsSupported { get; }
        void Vibrate(HapticType type);
    }

    /// <summary>Platform haptic adapter. Unsupported platforms are explicit no-ops.</summary>
    public sealed class DefaultHapticProvider : IHapticProvider
    {
        public bool IsSupported
        {
            get
            {
#if UNITY_ANDROID || UNITY_IOS
                return Application.isMobilePlatform;
#else
                return false;
#endif
            }
        }

        public void Vibrate(HapticType type)
        {
            if (type == HapticType.None || !IsSupported) return;
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }
    }

    public sealed class HapticService : GameKitServiceBehaviour
    {
        private IHapticProvider provider = new DefaultHapticProvider();
        private int lastPlayFrame = -1;
        public int PlayCount { get; private set; }
        public int SuppressedCount { get; private set; }
        public int FailedCount { get; private set; }
        public string LastDiagnostic { get; private set; }
        public bool IsSupported { get { return provider != null && provider.IsSupported; } }

        public void SetProvider(IHapticProvider value) { provider = value; }

        public bool Play(HapticType type)
        {
            if (type == HapticType.None) return false;
            try
            {
                if (provider == null || !provider.IsSupported) { SuppressedCount++; return false; }
            }
            catch (Exception exception)
            {
                SuppressedCount++;
                FailedCount++;
                LastDiagnostic = "Haptic capability check failed: " + exception.Message;
                return false;
            }
            PlayerSettingsSystem settings = GetService<PlayerSettingsSystem>();
            if (settings != null && !settings.IsHapticsEnabled) { SuppressedCount++; return false; }
            if (lastPlayFrame == Time.frameCount) { SuppressedCount++; return false; }
            lastPlayFrame = Time.frameCount;
            try { provider.Vibrate(type); }
            catch (Exception exception)
            {
                FailedCount++;
                LastDiagnostic = "Haptic provider failed: " + exception.Message;
                Debug.LogWarning("[GameKit] " + LastDiagnostic);
                return false;
            }
            PlayCount++;
            return true;
        }
    }

    public static class AudioCueValidator
    {
        public static List<ValidationIssue> Validate(AudioCatalog catalog)
        {
            List<ValidationIssue> issues = new List<ValidationIssue>();
            if (catalog == null)
            {
                issues.Add(new ValidationIssue { code = "missing_catalog", message = "Audio catalog is missing." });
                return issues;
            }
            if (catalog.cues == null) return issues;
            var ids = new HashSet<string>(System.StringComparer.Ordinal);
            for (int i = 0; i < catalog.cues.Count; i++)
            {
                AudioCue cue = catalog.cues[i];
                if (cue == null) { issues.Add(new ValidationIssue { code = "null_cue", message = "Audio catalog contains a null cue at " + i + ".", assetId = catalog.name }); continue; }
                string label = string.IsNullOrWhiteSpace(cue.id) ? "<missing>" : cue.id;
                if (string.IsNullOrWhiteSpace(cue.id)) issues.Add(new ValidationIssue { code = "invalid_cue_id", message = "Audio cue " + i + " needs an id.", assetId = catalog.name });
                else if (!ids.Add(cue.id)) issues.Add(new ValidationIssue { code = "duplicate_cue_id", message = "Duplicate audio cue id '" + cue.id + "'.", assetId = cue.id });
                if (cue.clip == null) issues.Add(new ValidationIssue { code = "missing_clip", message = "Audio cue '" + label + "' has no clip.", assetId = cue.id });
                if (float.IsNaN(cue.volume) || float.IsInfinity(cue.volume) || cue.volume < 0f || cue.volume > 1f) issues.Add(new ValidationIssue { code = "invalid_volume", message = "Audio cue '" + label + "' volume must be between 0 and 1.", assetId = cue.id });
                if (float.IsNaN(cue.minVolume) || float.IsInfinity(cue.minVolume) || float.IsNaN(cue.maxVolume) || float.IsInfinity(cue.maxVolume) || cue.minVolume < 0f || cue.maxVolume > 1f || cue.minVolume > cue.maxVolume) issues.Add(new ValidationIssue { code = "invalid_volume_range", message = "Audio cue '" + label + "' has an invalid volume range.", assetId = cue.id });
                if (float.IsNaN(cue.pitch) || float.IsInfinity(cue.pitch) || float.IsNaN(cue.minPitch) || float.IsInfinity(cue.minPitch) || float.IsNaN(cue.maxPitch) || float.IsInfinity(cue.maxPitch) || cue.pitch <= 0f || cue.minPitch <= 0f || cue.maxPitch <= 0f || cue.minPitch > cue.maxPitch) issues.Add(new ValidationIssue { code = "invalid_pitch_range", message = "Audio cue '" + label + "' has an invalid pitch range.", assetId = cue.id });
                if (float.IsNaN(cue.cooldownSeconds) || float.IsInfinity(cue.cooldownSeconds) || cue.cooldownSeconds < 0f) issues.Add(new ValidationIssue { code = "invalid_cooldown", message = "Audio cue '" + label + "' cooldown cannot be negative.", assetId = cue.id });
                if (float.IsNaN(cue.spatialBlend) || cue.spatialBlend < 0f || cue.spatialBlend > 1f) issues.Add(new ValidationIssue { code = "invalid_spatial_blend", message = "Audio cue '" + label + "' spatialBlend must be between 0 and 1.", assetId = cue.id });
                if (cue.priority < 0 || cue.priority > 256) issues.Add(new ValidationIssue { code = "invalid_priority", message = "Audio cue '" + label + "' priority must be between 0 and 256.", assetId = cue.id });
                string bus = (cue.bus ?? string.Empty).Trim().ToLowerInvariant();
                if (bus != "music" && bus != "sfx" && bus != "ui" && bus != "ambient" && bus != "voice" && bus != "master")
                    issues.Add(new ValidationIssue { code = "unknown_bus", message = "Audio cue '" + label + "' has unknown bus '" + cue.bus + "'.", assetId = cue.id });
            }
            return issues;
        }
    }
}
