using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Feedback Library")]
    public sealed class FeedbackLibrary : ScriptableObject
    {
        public List<FeedbackCue> cues = new List<FeedbackCue>();

        public FeedbackCue Find(string id)
        {
            if (string.IsNullOrEmpty(id) || cues == null) return null;
            for (int i = 0; i < cues.Count; i++) if (cues[i] != null && cues[i].id == id) return cues[i];
            return null;
        }

        public FeedbackCue Find(FeedbackType type)
        {
            if (cues == null) return null;
            for (int i = 0; i < cues.Count; i++) if (cues[i] != null && cues[i].type == type) return cues[i];
            return null;
        }

        public FeedbackCue FindWithFallback(FeedbackType type)
        {
            FeedbackCue cue = Find(type);
            if (cue != null) return cue;
            if (type == FeedbackType.Failure || type == FeedbackType.Warning || type == FeedbackType.Damage) return Find(FeedbackType.Error);
            if (type == FeedbackType.Error) return Find(FeedbackType.Failure);
            if (type == FeedbackType.Reward) return Find(FeedbackType.Success);
            if (type == FeedbackType.Success) return Find(FeedbackType.Reward);
            return null;
        }
    }

    /// <summary>Validates reusable feedback definitions without mutating authored assets.</summary>
    public static class FeedbackCueValidator
    {
        public static List<ValidationIssue> Validate(FeedbackLibrary library)
        {
            List<ValidationIssue> issues = new List<ValidationIssue>();
            if (library == null)
            {
                issues.Add(new ValidationIssue { code = "missing_library", message = "Feedback library is missing." });
                return issues;
            }
            if (library.cues == null) return issues;
            HashSet<string> ids = new HashSet<string>(System.StringComparer.Ordinal);
            for (int i = 0; i < library.cues.Count; i++)
            {
                FeedbackCue cue = library.cues[i];
                if (cue == null)
                {
                    issues.Add(new ValidationIssue { code = "null_cue", message = "Feedback library contains a null cue at " + i + ".", assetId = library.name });
                    continue;
                }
                string label = string.IsNullOrWhiteSpace(cue.id) ? "<missing>" : cue.id;
                string assetLabel = string.IsNullOrWhiteSpace(cue.id) ? library.name : cue.id;
                if (string.IsNullOrWhiteSpace(cue.id)) issues.Add(new ValidationIssue { code = "invalid_cue_id", message = "Feedback cue " + i + " needs an id.", assetId = library.name });
                else if (!ids.Add(cue.id)) issues.Add(new ValidationIssue { code = "duplicate_cue_id", message = "Duplicate feedback cue id '" + cue.id + "'.", assetId = cue.id });
                if (!System.Enum.IsDefined(typeof(FeedbackType), cue.type)) issues.Add(new ValidationIssue { code = "invalid_feedback_type", message = "Feedback cue '" + label + "' has an invalid type.", assetId = assetLabel });
                if (cue.sound == null) issues.Add(new ValidationIssue { code = "missing_sound", message = "Feedback cue '" + label + "' has no AudioCue.", assetId = assetLabel });
                if (float.IsNaN(cue.effectLifetime) || float.IsInfinity(cue.effectLifetime) || cue.effectLifetime <= 0f) issues.Add(new ValidationIssue { code = "invalid_effect_lifetime", message = "Feedback cue '" + label + "' effectLifetime must be positive.", assetId = assetLabel });
                if (float.IsNaN(cue.shakeDuration) || float.IsInfinity(cue.shakeDuration) || cue.shakeDuration < 0f) issues.Add(new ValidationIssue { code = "invalid_shake_duration", message = "Feedback cue '" + label + "' shakeDuration cannot be negative.", assetId = assetLabel });
                if (float.IsNaN(cue.shakeStrength) || float.IsInfinity(cue.shakeStrength) || cue.shakeStrength < 0f) issues.Add(new ValidationIssue { code = "invalid_shake_strength", message = "Feedback cue '" + label + "' shakeStrength cannot be negative.", assetId = assetLabel });
                if (cue.shakeVibrato < 0) issues.Add(new ValidationIssue { code = "invalid_shake_vibrato", message = "Feedback cue '" + label + "' shakeVibrato cannot be negative.", assetId = assetLabel });
                if (float.IsNaN(cue.targetScale) || float.IsInfinity(cue.targetScale) || cue.targetScale <= 0f) issues.Add(new ValidationIssue { code = "invalid_target_scale", message = "Feedback cue '" + label + "' targetScale must be positive.", assetId = assetLabel });
                if (float.IsNaN(cue.targetAnimationDuration) || float.IsInfinity(cue.targetAnimationDuration) || cue.targetAnimationDuration < 0f) issues.Add(new ValidationIssue { code = "invalid_target_animation", message = "Feedback cue '" + label + "' targetAnimationDuration cannot be negative.", assetId = assetLabel });
                if (!System.Enum.IsDefined(typeof(HapticType), cue.haptic)) issues.Add(new ValidationIssue { code = "invalid_haptic_type", message = "Feedback cue '" + label + "' has an invalid haptic type.", assetId = assetLabel });
            }
            return issues;
        }
    }
}
