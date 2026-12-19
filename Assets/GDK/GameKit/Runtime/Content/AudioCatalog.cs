using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Audio Catalog")]
    public sealed class AudioCatalog : ScriptableObject
    {
        public List<AudioCue> cues = new List<AudioCue>();
        public AudioCue Find(string id)
        {
            if (cues == null) return null;
            for (int i = 0; i < cues.Count; i++) if (cues[i] != null && cues[i].id == id) return cues[i];
            return null;
        }

        public List<AudioCue> FindByTag(string tag)
        {
            List<AudioCue> result = new List<AudioCue>();
            if (string.IsNullOrEmpty(tag) || cues == null) return result;
            for (int i = 0; i < cues.Count; i++)
            {
                AudioCue cue = cues[i];
                if (cue == null || cue.tags == null || !cue.tags.Contains(tag)) continue;
                result.Add(cue);
            }
            return result;
        }
    }

}
