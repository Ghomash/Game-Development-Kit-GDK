using System;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public class PlayerProfileData
    {
        public string playerId;
        public string displayName;
        public int avatarIndex;
        public string createdAtUtc;
        public string lastLoginAtUtc;
    }

    public sealed class PlayerProfileSystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "player_profile";
        public string SaveKey { get { return Key; } }
        public PlayerProfileData Data { get; private set; }
        public event Action<PlayerProfileData> Changed;

        public override void Initialize(GameKitRuntime runtime)
        {
            base.Initialize(runtime);
            if (Data == null)
            {
                Data = new PlayerProfileData
                {
                    playerId = Guid.NewGuid().ToString("N"),
                    displayName = "Player",
                    createdAtUtc = DateTime.UtcNow.ToString("O"),
                    lastLoginAtUtc = DateTime.UtcNow.ToString("O")
                };
            }
        }

        public void SetDisplayName(string value)
        {
            if (Data == null) return;
            Data.displayName = value;
            NotifyChanged();
        }

        public void SetAvatar(int index)
        {
            if (Data == null) return;
            Data.avatarIndex = Mathf.Max(0, index);
            NotifyChanged();
        }

        public string CaptureJson() { return JsonUtility.ToJson(Data); }

        public void RestoreJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            Data = JsonUtility.FromJson<PlayerProfileData>(json);
            if (Data != null) NotifyChanged();
        }

        private void NotifyChanged()
        {
            if (Changed != null) Changed(Data);
        }
    }
}
