using System;

namespace Ghomash.GameKit
{
    public static class GameKitEvents
    {
        public static event Action<string, long, long> CurrencyChanged;
        public static event Action<string, int, int> InventoryChanged;
        public static event Action<string, float, float> MissionProgressed;
        public static event Action<string> AchievementUnlocked;
        public static event Action<string> FeedbackRequested;

        public static void RaiseCurrencyChanged(string id, long oldValue, long newValue) { if (CurrencyChanged != null) CurrencyChanged(id, oldValue, newValue); }
        public static void RaiseInventoryChanged(string id, int oldValue, int newValue) { if (InventoryChanged != null) InventoryChanged(id, oldValue, newValue); }
        public static void RaiseMissionProgressed(string id, float oldValue, float newValue) { if (MissionProgressed != null) MissionProgressed(id, oldValue, newValue); }
        public static void RaiseAchievementUnlocked(string id) { if (AchievementUnlocked != null) AchievementUnlocked(id); }
        public static void RaiseFeedbackRequested(string id)
        {
            Action<string> handler = FeedbackRequested;
            if (handler == null) return;
            Delegate[] listeners = handler.GetInvocationList();
            for (int i = 0; i < listeners.Length; i++)
            {
                try { ((Action<string>)listeners[i])(id); }
                catch (Exception exception) { UnityEngine.Debug.LogWarning("[GameKit] Feedback listener failed: " + exception.Message); }
            }
        }
    }
}
