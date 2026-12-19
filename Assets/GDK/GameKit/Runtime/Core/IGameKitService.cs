using System;

namespace Ghomash.GameKit
{
    public interface IGameKitService
    {
        void Initialize(GameKitRuntime runtime);
    }

    public interface IGameKitSaveParticipant
    {
        string SaveKey { get; }
        string CaptureJson();
        void RestoreJson(string json);
    }

    /// <summary>
    /// Optional two-phase validation for save chunks. SaveSystem validates every chunk that
    /// implements this interface before restoring any chunk, so invalid data never partially applies.
    /// </summary>
    public interface IGameKitValidatedSaveParticipant : IGameKitSaveParticipant
    {
        bool ValidateSavedJson(string json, out string error);
    }

    public abstract class GameKitServiceBehaviour : UnityEngine.MonoBehaviour, IGameKitService
    {
        protected GameKitRuntime Runtime { get; private set; }
        public bool IsInitialized { get; private set; }

        public virtual void Initialize(GameKitRuntime runtime)
        {
            if (runtime == null) return;
            Runtime = runtime;
            if (IsInitialized) return;
            IsInitialized = true;
            runtime.Register(this);
        }

        protected virtual void Awake()
        {
            if (GameKitRuntime.HasInstance)
            {
                GameKitRuntime.Instance.InitializeService(this);
            }
        }

        public T GetService<T>() where T : class
        {
            return Runtime == null ? null : Runtime.Get<T>();
        }
    }
}
