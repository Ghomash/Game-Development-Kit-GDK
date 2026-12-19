using System;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum SessionState { Idle, Loading, Playing, Paused, Results, Failed }

    [Serializable]
    public class GameSessionState
    {
        public string levelId;
        public int attempts;
        public SessionState state;
        public int lastStars;
        public long lastScore;
    }

    public sealed class GameSessionManager : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "game_session";
        private GameSessionState session = new GameSessionState { state = SessionState.Idle };
        public string SaveKey { get { return Key; } }
        public GameSessionState State { get { return session; } }
        public SessionState CurrentState { get { return session.state; } }
        public event Action<SessionState> StateChanged;
        public event Action<LevelDefinition> LevelStarted;
        public event Action<LevelDefinition, int, long> LevelCompleted;
        public event Action<LevelDefinition> LevelFailed;

        public bool StartLevel(string levelId)
        {
            LevelProgressionSystem progression = GetService<LevelProgressionSystem>();
            LevelDefinition level = progression == null ? null : progression.Find(levelId);
            return StartLevel(level);
        }

        public bool StartLevel(LevelDefinition level)
        {
            if (level == null || (GetService<LevelProgressionSystem>() != null && !GetService<LevelProgressionSystem>().IsUnlocked(level))) return false;
            EnergySystem energy = GetService<EnergySystem>();
            if (energy != null && level.energyCost > 0 && !energy.TrySpend(level.energyCost)) return false;
            session.levelId = level.id;
            session.attempts++;
            session.lastStars = 0;
            session.lastScore = 0;
            SetState(SessionState.Loading);
            GameSceneManager scenes = GetService<GameSceneManager>();
            if (scenes != null && !string.IsNullOrEmpty(level.sceneName)) scenes.Load(level.sceneName);
            SetState(SessionState.Playing);
            AnalyticsService analytics = GetService<AnalyticsService>();
            if (analytics != null) analytics.Track("level_started");
            if (LevelStarted != null) LevelStarted(level);
            return true;
        }

        public void Pause() { if (CurrentState == SessionState.Playing) SetState(SessionState.Paused); }
        public void Resume() { if (CurrentState == SessionState.Paused) SetState(SessionState.Playing); }

        public bool Complete(int stars, long score)
        {
            LevelProgressionSystem progression = GetService<LevelProgressionSystem>();
            LevelDefinition level = progression == null ? null : progression.Find(session.levelId);
            if (level == null || (CurrentState != SessionState.Playing && CurrentState != SessionState.Paused)) return false;
            session.lastStars = Mathf.Clamp(stars, 0, level.maxStars);
            session.lastScore = Math.Max(0, score);
            progression.Complete(level, session.lastStars, session.lastScore);
            XpSystem xp = GetService<XpSystem>();
            if (xp != null) xp.AddXp(Mathf.Max(1, session.lastStars) * 25);
            SetState(SessionState.Results);
            AnalyticsService analytics = GetService<AnalyticsService>();
            if (analytics != null) analytics.Track("level_completed");
            if (LevelCompleted != null) LevelCompleted(level, session.lastStars, session.lastScore);
            SaveSystem save = GetService<SaveSystem>();
            if (save != null) save.Save();
            return true;
        }

        public bool Fail()
        {
            LevelProgressionSystem progression = GetService<LevelProgressionSystem>();
            LevelDefinition level = progression == null ? null : progression.Find(session.levelId);
            if (level == null) return false;
            SetState(SessionState.Failed);
            AnalyticsService analytics = GetService<AnalyticsService>();
            if (analytics != null) analytics.Track("level_failed");
            if (LevelFailed != null) LevelFailed(level);
            return true;
        }

        public bool Retry() { return StartLevel(session.levelId); }
        public void EndSession() { session.levelId = string.Empty; SetState(SessionState.Idle); }
        public string CaptureJson() { return JsonUtility.ToJson(session); }
        public void RestoreJson(string json) { GameSessionState restored = JsonUtility.FromJson<GameSessionState>(json); if (restored != null) session = restored; }
        private void SetState(SessionState value)
        {
            if (session.state == value) return;
            session.state = value;
            GameStateManager gameState = GetService<GameStateManager>();
            if (gameState != null)
            {
                if (value == SessionState.Loading) gameState.SetState(GameState.Loading);
                else if (value == SessionState.Playing) gameState.SetState(GameState.Playing);
                else if (value == SessionState.Paused) gameState.SetState(GameState.Paused);
                else if (value == SessionState.Results || value == SessionState.Failed) gameState.SetState(GameState.Results);
                else gameState.SetState(GameState.MainMenu);
            }
            if (StateChanged != null) StateChanged(value);
        }
    }
}
