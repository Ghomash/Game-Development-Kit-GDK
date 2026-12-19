using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Level Definition")]
    public sealed class LevelDefinition : ScriptableObject
    {
        public string id;
        public string sceneName;
        public int order;
        public int energyCost;
        public int unlockStars;
        public int maxStars = 3;
    }

    [Serializable]
    public class LevelResult { public string id; public int stars; public long score; public bool completed; }
    [Serializable]
    public class LevelProgressState { public List<LevelResult> levels = new List<LevelResult>(); }

    public sealed class LevelProgressionSystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "level_progression";
        private readonly List<LevelDefinition> definitions = new List<LevelDefinition>();
        private readonly Dictionary<string, LevelResult> results = new Dictionary<string, LevelResult>();
        public string SaveKey { get { return Key; } }
        public event Action<LevelDefinition, LevelResult> Completed;

        public void SetDefinitions(List<LevelDefinition> values)
        {
            definitions.Clear();
            if (values != null) definitions.AddRange(values);
            for (int i = 0; i < definitions.Count; i++) if (definitions[i] != null && !results.ContainsKey(definitions[i].id)) results.Add(definitions[i].id, new LevelResult { id = definitions[i].id });
        }

        public LevelResult GetResult(string id) { LevelResult result; return results.TryGetValue(id, out result) ? result : null; }
        public LevelDefinition Find(string id) { for (int i = 0; i < definitions.Count; i++) if (definitions[i] != null && definitions[i].id == id) return definitions[i]; return null; }
        public bool IsUnlocked(LevelDefinition level)
        {
            if (level == null) return false;
            if (level.order <= 0) return true;
            for (int i = 0; i < definitions.Count; i++)
            {
                LevelDefinition previous = definitions[i];
                if (previous != null && previous.order == level.order - 1) { LevelResult result = GetResult(previous.id); return result != null && result.completed; }
            }
            return level.unlockStars <= TotalStars();
        }

        public void Complete(LevelDefinition level, int stars, long score)
        {
            if (level == null) return;
            LevelResult result = GetResult(level.id);
            if (result == null) { result = new LevelResult { id = level.id }; results[level.id] = result; }
            result.completed = true;
            result.stars = Mathf.Clamp(Mathf.Max(result.stars, stars), 0, level.maxStars);
            result.score = Math.Max(result.score, score);
            if (Completed != null) Completed(level, result);
        }

        public int TotalStars() { int total = 0; foreach (KeyValuePair<string, LevelResult> pair in results) total += pair.Value.stars; return total; }
        public string CaptureJson() { LevelProgressState state = new LevelProgressState(); foreach (KeyValuePair<string, LevelResult> pair in results) state.levels.Add(pair.Value); return JsonUtility.ToJson(state); }
        public void RestoreJson(string json) { LevelProgressState state = JsonUtility.FromJson<LevelProgressState>(json); if (state == null || state.levels == null) return; results.Clear(); for (int i = 0; i < state.levels.Count; i++) results[state.levels[i].id] = state.levels[i]; }
    }
}
