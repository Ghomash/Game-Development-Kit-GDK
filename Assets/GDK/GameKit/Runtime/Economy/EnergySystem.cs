using System;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public class EnergyState
    {
        public int current;
        public long nextRechargeUtcTicks;
    }

    public sealed class EnergySystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "energy";
        [SerializeField] private int maxEnergy = 20;
        [SerializeField] private int startingEnergy = 20;
        [SerializeField] private int rechargeMinutes = 5;
        private int current;
        private DateTime nextRechargeUtc;
        public string SaveKey { get { return Key; } }
        public int Current { get { return current; } }
        public int Max { get { return maxEnergy; } }
        public event Action<int> Changed;

        public override void Initialize(GameKitRuntime runtime)
        {
            base.Initialize(runtime);
            current = Mathf.Clamp(startingEnergy, 0, maxEnergy);
            nextRechargeUtc = DateTime.UtcNow.AddMinutes(rechargeMinutes);
        }

        private void Update() { RechargeIfNeeded(); }

        public bool TrySpend(int amount)
        {
            RechargeIfNeeded();
            if (amount < 0 || current < amount) return false;
            current -= amount;
            if (current < maxEnergy && nextRechargeUtc <= DateTime.UtcNow) nextRechargeUtc = DateTime.UtcNow.AddMinutes(rechargeMinutes);
            Notify();
            return true;
        }

        public void Add(int amount)
        {
            RechargeIfNeeded();
            current = Mathf.Clamp(current + amount, 0, maxEnergy);
            if (current >= maxEnergy) nextRechargeUtc = DateTime.UtcNow.AddMinutes(rechargeMinutes);
            Notify();
        }

        public TimeSpan TimeToNextRecharge()
        {
            RechargeIfNeeded();
            return current >= maxEnergy ? TimeSpan.Zero : nextRechargeUtc - DateTime.UtcNow;
        }

        private void RechargeIfNeeded()
        {
            if (current >= maxEnergy) return;
            DateTime now = DateTime.UtcNow;
            if (now < nextRechargeUtc) return;
            int steps = Mathf.Max(1, (int)Math.Floor((now - nextRechargeUtc).TotalMinutes / Math.Max(1, rechargeMinutes)) + 1);
            current = Mathf.Min(maxEnergy, current + steps);
            nextRechargeUtc = current >= maxEnergy ? now.AddMinutes(rechargeMinutes) : nextRechargeUtc.AddMinutes(steps * rechargeMinutes);
            Notify();
        }

        public string CaptureJson()
        {
            return JsonUtility.ToJson(new EnergyState { current = current, nextRechargeUtcTicks = nextRechargeUtc.Ticks });
        }

        public void RestoreJson(string json)
        {
            EnergyState state = JsonUtility.FromJson<EnergyState>(json);
            if (state == null) return;
            current = Mathf.Clamp(state.current, 0, maxEnergy);
            nextRechargeUtc = new DateTime(state.nextRechargeUtcTicks, DateTimeKind.Utc);
            RechargeIfNeeded();
        }

        private void Notify() { if (Changed != null) Changed(current); }
    }
}
