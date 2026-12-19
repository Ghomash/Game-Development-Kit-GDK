using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.Utility
{
    public struct TimerHandle { internal int id; public bool IsValid { get { return id > 0; } } }

    public sealed class TimerScheduler : SingletonDontDestroyOnLoad<TimerScheduler>
    {
        private int nextId;
        private readonly Dictionary<int, Coroutine> running = new Dictionary<int, Coroutine>();
        public TimerHandle Schedule(float seconds, Action callback, bool unscaled = true)
        {
            int id = ++nextId;
            running[id] = StartCoroutine(Run(id, Mathf.Max(0f, seconds), callback, unscaled));
            return new TimerHandle { id = id };
        }
        public bool Cancel(TimerHandle handle)
        {
            Coroutine coroutine;
            if (!running.TryGetValue(handle.id, out coroutine)) return false;
            StopCoroutine(coroutine); running.Remove(handle.id); return true;
        }
        private IEnumerator Run(int id, float seconds, Action callback, bool unscaled)
        {
            if (unscaled) yield return new WaitForSecondsRealtime(seconds); else yield return new WaitForSeconds(seconds);
            running.Remove(id); if (callback != null) callback();
        }
    }
}
