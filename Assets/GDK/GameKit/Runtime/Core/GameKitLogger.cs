using UnityEngine;

namespace Ghomash.GameKit
{
    public enum GameKitLogLevel
    {
        Debug = 0,
        Info = 1,
        Warning = 2,
        Error = 3,
        None = 4
    }

    public static class GameKitLogger
    {
        private static bool enabled = true;
        private static GameKitLogLevel minimumLevel = GameKitLogLevel.Info;

        public static void Configure(GameKitRuntimeSettings settings)
        {
            if (settings == null) return;
            enabled = settings.enableLogging;
            minimumLevel = settings.minimumLogLevel;
        }

        public static void Debug(string category, string message, Object context = null) { Write(GameKitLogLevel.Debug, category, message, context); }
        public static void Info(string category, string message, Object context = null) { Write(GameKitLogLevel.Info, category, message, context); }
        public static void Warning(string category, string message, Object context = null) { Write(GameKitLogLevel.Warning, category, message, context); }
        public static void Error(string category, string message, Object context = null) { Write(GameKitLogLevel.Error, category, message, context); }

        private static void Write(GameKitLogLevel level, string category, string message, Object context)
        {
            if (!enabled || level < minimumLevel || minimumLevel == GameKitLogLevel.None) return;
            string prefix = "[GameKit][" + (string.IsNullOrEmpty(category) ? "General" : category) + "] ";
            string text = prefix + (message ?? string.Empty);
            if (level == GameKitLogLevel.Error) UnityEngine.Debug.LogError(text, context);
            else if (level == GameKitLogLevel.Warning) UnityEngine.Debug.LogWarning(text, context);
            else UnityEngine.Debug.Log(text, context);
        }
    }
}
