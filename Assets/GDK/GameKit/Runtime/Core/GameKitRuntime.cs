using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit
{
    [DefaultExecutionOrder(-1000)]
    public sealed class GameKitRuntime : MonoBehaviour
    {
        private static GameKitRuntime instance;
        private readonly Dictionary<Type, object> services = new Dictionary<Type, object>();
        private readonly List<IGameKitSaveParticipant> saveParticipants = new List<IGameKitSaveParticipant>();
        private readonly HashSet<EntityId> initializedServices = new HashSet<EntityId>();
        private bool sceneServicesInitialized;
        [SerializeField] private GameKitRuntimeSettings settings;
        private readonly GameKitEventBus events = new GameKitEventBus();

        public static GameKitRuntime Instance { get { return instance; } }
        public static bool HasInstance { get { return instance != null; } }
        public IReadOnlyList<IGameKitSaveParticipant> SaveParticipants { get { return saveParticipants; } }
        public GameKitEventBus Events { get { return events; } }
        public GameKitRuntimeSettings Settings { get { return settings; } }
        public bool IsInitialized { get; private set; }

        public static GameKitRuntime Ensure()
        {
            if (instance != null) return instance;
            GameKitRuntime found = FindObjectOfType<GameKitRuntime>();
            if (found != null)
            {
                if (instance == null && found.isActiveAndEnabled) instance = found;
                return found;
            }
            GameObject root = new GameObject("GameKitRuntime");
            return root.AddComponent<GameKitRuntime>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (settings == null) settings = Resources.Load<GameKitRuntimeSettings>("GameKitRuntimeSettings");
            GameKitLogger.Configure(settings);
            if (settings == null || settings.keepRuntimeBetweenScenes) DontDestroyOnLoad(gameObject);
            if (settings == null || settings.initializeSceneServicesOnAwake) InitializeSceneServices();
            IsInitialized = true;
            events.Publish(new GameKitRuntimeInitialized(this));
        }

        private void OnDestroy()
        {
            if (instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ResetSceneServiceInitialization();
            if (settings == null || settings.initializeSceneServicesOnAwake) InitializeSceneServices();
        }

        public void InitializeSceneServices()
        {
            if (sceneServicesInitialized) return;
            MonoBehaviour[] behaviours = FindObjectsOfType<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++) InitializeService(behaviours[i]);
            sceneServicesInitialized = true;
            events.Publish(new GameKitSceneServicesInitialized(saveParticipants.Count));
        }

        public void InitializeService(MonoBehaviour behaviour)
        {
            if (behaviour == null || !initializedServices.Add(behaviour.GetEntityId())) return;
            GameKitServiceBehaviour existing = behaviour as GameKitServiceBehaviour;
            if (existing != null && existing.IsInitialized) return;
            IGameKitService service = behaviour as IGameKitService;
            if (service != null) service.Initialize(this);
        }

        public void ResetSceneServiceInitialization()
        {
            sceneServicesInitialized = false;
            initializedServices.Clear();
        }

        public void Register(object service)
        {
            if (service == null) return;
            Type concreteType = service.GetType();
            services[concreteType] = service;
            Type[] interfaces = concreteType.GetInterfaces();
            for (int i = 0; i < interfaces.Length; i++)
            {
                if (interfaces[i] == typeof(IGameKitService) || interfaces[i] == typeof(IGameKitSaveParticipant))
                {
                    services[interfaces[i]] = service;
                }
            }

            IGameKitSaveParticipant participant = service as IGameKitSaveParticipant;
            if (participant != null && !saveParticipants.Contains(participant)) saveParticipants.Add(participant);
            events.Publish(new GameKitServiceRegistered(service));
        }

        public T Get<T>() where T : class
        {
            object value;
            if (services.TryGetValue(typeof(T), out value)) return value as T;
            foreach (KeyValuePair<Type, object> pair in services)
            {
                T match = pair.Value as T;
                if (match != null) return match;
            }
            return null;
        }

        public object Get(Type serviceType)
        {
            if (serviceType == null) return null;
            object value;
            if (services.TryGetValue(serviceType, out value)) return value;
            foreach (KeyValuePair<Type, object> pair in services)
                if (serviceType.IsInstanceOfType(pair.Value)) return pair.Value;
            return null;
        }

        public static T Service<T>() where T : class
        {
            return HasInstance ? Instance.Get<T>() : null;
        }

        public bool TryGet<T>(out T service) where T : class
        {
            service = Get<T>();
            return service != null;
        }

        public bool Has<T>() where T : class
        {
            return Get<T>() != null;
        }

        public void Configure(GameKitRuntimeSettings value)
        {
            settings = value;
            GameKitLogger.Configure(settings);
        }
    }
}
