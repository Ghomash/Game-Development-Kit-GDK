using System;
using System.Collections.Generic;

namespace Ghomash.GameKit
{
    public sealed class GameKitEventBus
    {
        private readonly Dictionary<Type, Delegate> handlers = new Dictionary<Type, Delegate>();

        public void Subscribe<T>(Action<T> handler)
        {
            if (handler == null) throw new ArgumentNullException("handler");
            Type eventType = typeof(T);
            Delegate current;
            if (handlers.TryGetValue(eventType, out current)) handlers[eventType] = Delegate.Combine(current, handler);
            else handlers[eventType] = handler;
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null) return;
            Type eventType = typeof(T);
            Delegate current;
            if (!handlers.TryGetValue(eventType, out current)) return;
            Delegate remaining = Delegate.Remove(current, handler);
            if (remaining == null) handlers.Remove(eventType);
            else handlers[eventType] = remaining;
        }

        public void Publish<T>(T payload)
        {
            Delegate current;
            if (!handlers.TryGetValue(typeof(T), out current)) return;
            Action<T> callbacks = current as Action<T>;
            if (callbacks == null) return;
            Delegate[] invocationList = callbacks.GetInvocationList();
            for (int i = 0; i < invocationList.Length; i++)
            {
                try { ((Action<T>)invocationList[i])(payload); }
                catch (Exception exception) { GameKitLogger.Error("EventBus", "Subscriber failed for " + typeof(T).Name + ". " + exception.Message); }
            }
        }

        public void Clear()
        {
            handlers.Clear();
        }
    }

    public struct GameKitRuntimeInitialized
    {
        public GameKitRuntime Runtime;
        public GameKitRuntimeInitialized(GameKitRuntime runtime) { Runtime = runtime; }
    }

    public struct GameKitServiceRegistered
    {
        public object Service;
        public Type ServiceType;
        public GameKitServiceRegistered(object service)
        {
            Service = service;
            ServiceType = service == null ? null : service.GetType();
        }
    }

    public struct GameKitSceneServicesInitialized
    {
        public int ServiceCount;
        public GameKitSceneServicesInitialized(int serviceCount) { ServiceCount = serviceCount; }
    }
}
