using System;
using UnityEngine;

namespace Ghomash.GameKit
{
    public interface IAdsService
    {
        bool IsRewardedReady(string placementId);
        void ShowRewarded(string placementId, Action<bool> completed);
        void ShowInterstitial(string placementId, Action completed);
    }

    public interface IIapService
    {
        void Initialize(Action<bool> completed);
        void Purchase(string productId, Action<bool> completed);
        bool IsOwned(string productId);
    }

    public interface IIapRestoreService
    {
        void RestorePurchases(Action<bool> completed);
    }

    public interface INotificationService
    {
        void Schedule(string id, string title, string body, DateTime utcTime);
        void Cancel(string id);
        void CancelAll();
    }

    public sealed class PlatformServices : GameKitServiceBehaviour
    {
        /// <summary>Legacy ad interface kept for compatibility. New code uses AdProvider through AdsFlowService.</summary>
        public IAdsService Ads { get; set; }
        public IAdProvider AdProvider { get; set; }
        public IIapService Purchases { get; set; }
        public INotificationService Notifications { get; set; }

        public void ShowRewarded(string placementId, Action<bool> completed)
        {
            if (Ads == null) { if (completed != null) completed(false); return; }
            Ads.ShowRewarded(placementId, completed);
        }

        public void Purchase(string productId, Action<bool> completed)
        {
            if (Purchases == null) { if (completed != null) completed(false); return; }
            Purchases.Purchase(productId, completed);
        }
    }

    public sealed class EditorNotificationService : INotificationService
    {
        public void Schedule(string id, string title, string body, DateTime utcTime) { Debug.Log("Notification scheduled: " + id + " at " + utcTime.ToString("O")); }
        public void Cancel(string id) { Debug.Log("Notification cancelled: " + id); }
        public void CancelAll() { Debug.Log("All notifications cancelled"); }
    }
}
