using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum ConsentPurpose { Ads, Analytics, Notifications }

    [Serializable]
    public class ConsentState
    {
        public bool ads;
        public bool analytics;
        public bool notifications;
    }

    public sealed class ConsentSystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "consent";
        private ConsentState state = new ConsentState();
        public string SaveKey { get { return Key; } }
        public ConsentState State { get { return state; } }
        public bool HasConsent(ConsentPurpose purpose)
        {
            if (purpose == ConsentPurpose.Ads) return state.ads;
            if (purpose == ConsentPurpose.Analytics) return state.analytics;
            return state.notifications;
        }
        public event Action<ConsentPurpose, bool> ConsentChanged;
        public void SetConsent(ConsentPurpose purpose, bool value)
        {
            bool previous = HasConsent(purpose);
            if (purpose == ConsentPurpose.Ads) state.ads = value;
            else if (purpose == ConsentPurpose.Analytics) state.analytics = value;
            else state.notifications = value;
            if (previous != value && ConsentChanged != null) ConsentChanged(purpose, value);
            AnalyticsService analytics = GetService<AnalyticsService>();
            if (analytics != null) analytics.TrackConsent(purpose, value);
        }
        public string CaptureJson() { return JsonUtility.ToJson(state); }
        public void RestoreJson(string json) { ConsentState restored = JsonUtility.FromJson<ConsentState>(json); if (restored != null) state = restored; }
        public void ResetConsent() { state = new ConsentState(); }
    }

    public interface IContentProvider
    {
        void Load<T>(string key, Action<T> completed) where T : UnityEngine.Object;
    }

    public sealed class ResourcesContentProvider : IContentProvider
    {
        public void Load<T>(string key, Action<T> completed) where T : UnityEngine.Object { if (completed != null) completed(Resources.Load<T>(key)); }
    }

    public sealed class ContentService : GameKitServiceBehaviour
    {
        public IContentProvider Provider { get; set; }
        public void Load<T>(string key, Action<T> completed) where T : UnityEngine.Object
        {
            if (Provider == null) Provider = new ResourcesContentProvider();
            Provider.Load(key, completed);
        }
    }
}
