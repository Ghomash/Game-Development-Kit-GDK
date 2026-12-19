using System;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Notification Definition")]
    public sealed class NotificationDefinition : ScriptableObject
    {
        public string id;
        public string title;
        public string body;
        public int delayMinutes = 60;
        public bool requireConsent = true;
    }

    public sealed class NotificationScheduler : GameKitServiceBehaviour
    {
        public void Schedule(NotificationDefinition definition)
        {
            PlatformServices platform = GetService<PlatformServices>();
            ConsentSystem consent = GetService<ConsentSystem>();
            if (definition == null || platform == null || platform.Notifications == null || (definition.requireConsent && consent != null && !consent.HasConsent(ConsentPurpose.Notifications))) return;
            platform.Notifications.Schedule(definition.id, definition.title, definition.body, DateTime.UtcNow.AddMinutes(definition.delayMinutes));
        }

        public void Cancel(string id) { PlatformServices platform = GetService<PlatformServices>(); if (platform != null && platform.Notifications != null) platform.Notifications.Cancel(id); }
        public void CancelAll() { PlatformServices platform = GetService<PlatformServices>(); if (platform != null && platform.Notifications != null) platform.Notifications.CancelAll(); }
    }
}
