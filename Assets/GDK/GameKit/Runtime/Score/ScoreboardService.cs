using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public class ScoreEntry
    {
        public string playerId;
        public string displayName;
        public long score;
    }

    public interface ILeaderboardProvider
    {
        void Submit(string leaderboardId, ScoreEntry entry, Action<bool> completed);
        void Load(string leaderboardId, int limit, Action<List<ScoreEntry>> completed);
    }

    public sealed class ScoreboardService : GameKitServiceBehaviour
    {
        private readonly Dictionary<string, List<ScoreEntry>> localBoards = new Dictionary<string, List<ScoreEntry>>();
        public ILeaderboardProvider Provider { get; set; }

        public void Submit(string leaderboardId, ScoreEntry entry, Action<bool> completed = null)
        {
            if (Provider != null) { Provider.Submit(leaderboardId, entry, completed); return; }
            List<ScoreEntry> board;
            if (!localBoards.TryGetValue(leaderboardId, out board)) { board = new List<ScoreEntry>(); localBoards[leaderboardId] = board; }
            board.Add(entry);
            board.Sort(delegate(ScoreEntry a, ScoreEntry b) { return b.score.CompareTo(a.score); });
            if (completed != null) completed(true);
        }

        public void Load(string leaderboardId, int limit, Action<List<ScoreEntry>> completed)
        {
            if (Provider != null) { Provider.Load(leaderboardId, limit, completed); return; }
            List<ScoreEntry> result = new List<ScoreEntry>();
            List<ScoreEntry> board;
            if (localBoards.TryGetValue(leaderboardId, out board))
                for (int i = 0; i < Mathf.Min(limit, board.Count); i++) result.Add(board[i]);
            if (completed != null) completed(result);
        }
    }
}
