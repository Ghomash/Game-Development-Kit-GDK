using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ghomash.GameKit
{
    public interface IUIScreenLifecycle
    {
        void OnScreenCreated();
        void OnScreenShown();
        void OnScreenHidden();
        void OnScreenDisposed();
    }

    public sealed class UIFlowManager : GameKitServiceBehaviour
    {
        [SerializeField] private List<UIScreen> screens = new List<UIScreen>();
        [SerializeField] private UIScreen initialScreen;
        [SerializeField] private UIScreenRegistry registry;
        [SerializeField] private string initialScreenId;
        private readonly List<OpenEntry> open = new List<OpenEntry>();
        private readonly Stack<OpenEntry> fullScreenHistory = new Stack<OpenEntry>();
        private GameObject previousSelection;
        private UIScreen current;

        private sealed class OpenEntry
        {
            public UIScreen screen;
            public UIScreenDefinition definition;
            public string id;
            public UIScreenKind kind;
            public int sortingOrder;
            public bool closeOnBack;
            public bool blocksInput;
            public bool synthetic;
            public int sequence;
        }

        private int nextSequence;

        public string SaveKey { get { return "ui_flow"; } }
        public UIScreen Current { get { return current; } }
        public IReadOnlyList<UIScreen> OpenScreens
        {
            get
            {
                List<UIScreen> list = new List<UIScreen>();
                for (int i = 0; i < open.Count; i++) if (open[i].screen != null) list.Add(open[i].screen);
                return list;
            }
        }
        public event Action<UIScreen> ScreenChanged;
        public event Action<string> ShowFailed;
        public string LastDiagnostic { get; private set; }

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            for (int i = 0; i < screens.Count; i++)
            {
                if (screens[i] != null && screens[i] != initialScreen) screens[i].Close();
            }
            if (initialScreen != null) Show(initialScreen, false);
            else if (!string.IsNullOrWhiteSpace(initialScreenId)) Show(initialScreenId);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < open.Count; i++)
                if (open[i].screen != null && open[i].screen.canvasGroupUnusedSafe()) { }
            open.Clear();
            fullScreenHistory.Clear();
        }

        public void SetRegistry(UIScreenRegistry value) { registry = value; }

        public UIScreen FindOpen(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            for (int i = open.Count - 1; i >= 0; i--)
                if (open[i].screen != null && string.Equals(open[i].id, id, StringComparison.Ordinal)) return open[i].screen;
            return null;
        }

        public bool IsOpen(string id) { return FindOpen(id) != null; }

        public UIScreen Show(string screenId, Transform parent = null)
        {
            LastDiagnostic = string.Empty;
            UIScreenDefinition definition = registry == null ? null : registry.Find(screenId);
            if (definition == null)
            {
                LastDiagnostic = "UI screen '" + screenId + "' is not in the registry.";
                if (ShowFailed != null) ShowFailed(screenId);
                Debug.LogWarning("[GameKit] " + LastDiagnostic);
                return null;
            }
            return Show(definition, parent);
        }

        public UIScreen Show(UIScreenDefinition definition, Transform parent = null)
        {
            LastDiagnostic = string.Empty;
            if (definition == null) { LastDiagnostic = "UI screen definition is null."; return null; }
            for (int i = 0; i < open.Count; i++)
            {
                if (open[i].screen != null && string.Equals(open[i].id, definition.id, StringComparison.Ordinal))
                {
                    if (definition.singleton)
                    {
                        BringToFront(definition);
                        return open[i].screen;
                    }
                }
            }
            UIFactory factory = GetService<UIFactory>();
            UIScreen screen;
            if (factory != null)
            {
                string reason;
                if (!factory.CanCreate(definition, out reason))
                {
                    LastDiagnostic = reason;
                    if (ShowFailed != null) ShowFailed(definition.id);
                    Debug.LogWarning("[GameKit] " + reason);
                    return null;
                }
                screen = factory.Create(definition, parent);
            }
            else
            {
                if (definition.prefab == null)
                {
                    LastDiagnostic = "UI screen '" + definition.id + "' has no prefab and UIFactory is missing.";
                    if (ShowFailed != null) ShowFailed(definition.id);
                    return null;
                }
                screen = Instantiate(definition.prefab, parent);
                screen.name = definition.id;
                if (definition.animationDuration >= 0f) screen.SetAnimationDuration(definition.animationDuration);
                screen.Configure(definition);
            }
            if (screen == null) { LastDiagnostic = "UI screen '" + definition.id + "' could not be created."; return null; }
            OpenEntry entry = new OpenEntry
            {
                screen = screen,
                definition = definition,
                id = definition.id,
                kind = definition.kind,
                sortingOrder = definition.sortingOrder,
                closeOnBack = definition.closeOnBack,
                blocksInput = definition.blocksInputUnderneath || definition.kind == UIScreenKind.Modal,
                sequence = ++nextSequence
            };
            OpenEntry topBefore = TopScreen();
            AddEntry(entry);
            if (entry.kind == UIScreenKind.FullScreen)
            {
                if (topBefore != null && topBefore.kind == UIScreenKind.FullScreen && !ReferenceEquals(topBefore.screen, screen))
                {
                    fullScreenHistory.Push(topBefore);
                    topBefore.screen.Close();
                }
            }
            if (entry.blocksInput && (entry.kind == UIScreenKind.Modal || entry.kind == UIScreenKind.Popup))
            {
                previousSelection = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            }
            screen.Open();
            ApplyInputBlocking();
            SetCurrentTop();
            return screen;
        }

        /// <summary>Legacy direct-component entry point.</summary>
        public void Show(UIScreen screen, bool addToHistory = true)
        {
            if (screen == null) return;
            for (int i = 0; i < open.Count; i++)
            {
                if (ReferenceEquals(open[i].screen, screen))
                {
                    screen.Open();
                    ApplyInputBlocking();
                    return;
                }
            }
            UIScreenDefinition definition = ScriptableObject.CreateInstance<UIScreenDefinition>();
            definition.id = screen.name;
            definition.kind = UIScreenKind.FullScreen;
            definition.singleton = true;
            definition.closeOnBack = true;
            definition.blocksInputUnderneath = true;
            definition.animationDuration = screen.AnimationDuration;
            screen.Configure(definition);
            OpenEntry existingTop = TopScreen();
            OpenEntry entry = new OpenEntry
            {
                screen = screen,
                definition = definition,
                id = screen.name,
                kind = UIScreenKind.FullScreen,
                closeOnBack = true,
                blocksInput = true,
                synthetic = true,
                sequence = ++nextSequence
            };
            AddEntry(entry);
            if (existingTop != null && !ReferenceEquals(existingTop.screen, screen))
            {
                if (addToHistory) fullScreenHistory.Push(existingTop);
                existingTop.screen.Close();
            }
            screen.Open();
            ApplyInputBlocking();
            SetCurrentTop();
        }

        private void BringToFront(UIScreenDefinition definition)
        {
            OpenEntry found = null;
            for (int i = 0; i < open.Count; i++)
                if (open[i].screen != null && string.Equals(open[i].id, definition.id, StringComparison.Ordinal)) found = open[i];
            if (found == null) return;
            open.Remove(found);
            AddEntry(found);
            found.screen.transform.SetAsLastSibling();
            found.screen.Open();
            ApplyInputBlocking();
            SetCurrentTop();
        }

        private void AddEntry(OpenEntry entry)
        {
            open.Add(entry);
            open.Sort(CompareEntries);
        }

        private static int CompareEntries(OpenEntry a, OpenEntry b)
        {
            int layer = LayerRank(a.kind).CompareTo(LayerRank(b.kind));
            if (layer != 0) return layer;
            int order = a.sortingOrder.CompareTo(b.sortingOrder);
            if (order != 0) return order;
            return a.sequence.CompareTo(b.sequence);
        }

        private static int LayerRank(UIScreenKind kind)
        {
            switch (kind)
            {
                case UIScreenKind.Hud: return 0;
                case UIScreenKind.Overlay: return 1;
                case UIScreenKind.FullScreen: return 2;
                case UIScreenKind.Popup: return 3;
                case UIScreenKind.Modal: return 4;
                case UIScreenKind.Toast: return 5;
            }
            return 2;
        }

        private OpenEntry TopScreen()
        {
            for (int i = open.Count - 1; i >= 0; i--) if (open[i].screen != null) return open[i];
            return null;
        }

        private void SetCurrentTop()
        {
            OpenEntry top = TopScreen();
            UIScreen next = null;
            for (int i = open.Count - 1; i >= 0; i--)
            {
                if (open[i].screen == null) continue;
                if (open[i].kind != UIScreenKind.Hud && open[i].kind != UIScreenKind.Overlay) { next = open[i].screen; break; }
            }
            if (next == null && top != null) next = top.screen;
            current = next;
            if (current != null && ScreenChanged != null) ScreenChanged(current);
        }

        private void ApplyInputBlocking()
        {
            int highestBlocking = -1;
            for (int i = open.Count - 1; i >= 0; i--)
            {
                if (open[i].screen != null && open[i].blocksInput) { highestBlocking = i; break; }
            }
            for (int i = 0; i < open.Count; i++)
            {
                UIScreen screen = open[i].screen;
                if (screen == null) continue;
                bool isTop = i == open.Count - 1 || (open[i].kind != UIScreenKind.Hud && open[i].kind != UIScreenKind.Toast && IsLastActive(i));
                if (highestBlocking >= 0 && i < highestBlocking)
                {
                    screen.SetInputEnabled(false);
                }
                else if (highestBlocking >= 0 && i == highestBlocking)
                {
                    screen.SetInputEnabled(true);
                }
                else
                {
                    screen.SetInputEnabled(true);
                }
            }
        }

        private bool IsLastActive(int index)
        {
            for (int i = open.Count - 1; i >= 0; i--) if (open[i].screen != null) return i == index;
            return false;
        }

        public bool Close(string id)
        {
            UIScreen screen = FindOpen(id);
            if (screen == null) return false;
            CloseScreen(screen, false);
            return true;
        }

        public bool Hide(string id) { return Close(id); }

        public void CloseCurrent()
        {
            if (current == null) { CloseTop(); return; }
            CloseScreen(current, false);
        }

        public void CloseTop()
        {
            OpenEntry top = TopScreen();
            if (top == null) return;
            bool wasFull = top.kind == UIScreenKind.FullScreen;
            RemoveEntry(top);
            DisposeEntry(top);
            if (wasFull) RestorePreviousFromHistory();
            else RestoreLegacyCurrent();
            ApplyInputBlocking();
            SetCurrentTop();
            RestoreFocus();
        }

        private void CloseScreen(UIScreen screen, bool fromBack)
        {
            OpenEntry entry = null;
            for (int i = 0; i < open.Count; i++)
                if (ReferenceEquals(open[i].screen, screen)) { entry = open[i]; break; }
            if (entry == null)
            {
                if (screen != null) screen.Close();
                return;
            }
            bool wasFull = entry.kind == UIScreenKind.FullScreen;
            RemoveEntry(entry);
            DisposeEntry(entry);
            if (wasFull) RestorePreviousFromHistory();
            else RestoreLegacyCurrent();
            ApplyInputBlocking();
            SetCurrentTop();
            RestoreFocus();
        }

        private void RemoveEntry(OpenEntry entry)
        {
            open.Remove(entry);
            if (entry.screen == null) return;
            if (entry.synthetic || entry.definition == null || !entry.definition.singleton)
            {
                UIFactory factory = GetService<UIFactory>();
                if (factory != null) factory.Forget(entry.id, entry.screen);
            }
        }

        private void DisposeEntry(OpenEntry entry)
        {
            if (entry == null || entry.screen == null) return;
            if (entry.synthetic)
            {
                entry.screen.Close();
                if (!entry.definition.singleton) entry.screen.Dispose();
            }
            else if (entry.definition != null && entry.definition.singleton)
            {
                entry.screen.Close();
            }
            else
            {
                entry.screen.Dispose();
            }
        }

        private void RestorePreviousFromHistory()
        {
            while (fullScreenHistory.Count > 0)
            {
                OpenEntry previous = fullScreenHistory.Pop();
                if (previous == null || previous.screen == null) continue;
                AddEntry(previous);
                previous.screen.Open();
                break;
            }
        }

        private void RestoreLegacyCurrent()
        {
            OpenEntry top = TopScreen();
            if (top != null && top.kind == UIScreenKind.FullScreen) top.screen.Open();
        }

        private void RestoreFocus()
        {
            if (EventSystem.current != null && previousSelection != null)
            {
                EventSystem.current.SetSelectedGameObject(previousSelection);
            }
            previousSelection = null;
        }

        public bool Back()
        {
            OpenEntry top = TopScreen();
            if (top == null) return false;
            if (top.kind == UIScreenKind.Hud) return false;
            if (top.kind == UIScreenKind.Overlay)
            {
                if (!top.closeOnBack) return false;
                CloseTop();
                return true;
            }
            if (top.kind == UIScreenKind.Popup || top.kind == UIScreenKind.Modal || top.kind == UIScreenKind.Toast)
            {
                if (!top.closeOnBack) return false;
                CloseTop();
                return true;
            }
            if (top.kind == UIScreenKind.FullScreen)
            {
                if (!top.closeOnBack) return false;
                if (fullScreenHistory.Count == 0) return false;
                CloseTop();
                return true;
            }
            return false;
        }

        public bool TryBack() { return Back(); }

        /// <summary>Closes the current screen and shows a new one without growing history.</summary>
        public UIScreen Replace(string screenId, Transform parent = null)
        {
            UIScreenDefinition definition = registry == null ? null : registry.Find(screenId);
            if (definition == null)
            {
                LastDiagnostic = "UI screen '" + screenId + "' is not in the registry.";
                if (ShowFailed != null) ShowFailed(screenId);
                return null;
            }
            OpenEntry top = TopScreen();
            UIScreen target = Show(definition, parent);
            if (top != null && !ReferenceEquals(top.screen, target) && top.kind == UIScreenKind.FullScreen)
            {
                if (fullScreenHistory.Count > 0 && ReferenceEquals(fullScreenHistory.Peek(), top)) fullScreenHistory.Pop();
                RemoveEntry(top);
                DisposeEntry(top);
                ApplyInputBlocking();
                SetCurrentTop();
            }
            return target;
        }

        public bool TryGetScreen(string id, out UIScreen screen)
        {
            screen = FindOpen(id);
            return screen != null;
        }

        public void ClearHistory() { fullScreenHistory.Clear(); }
    }

    internal static class UIScreenCompatibilityExtensions
    {
        public static bool canvasGroupUnusedSafe(this UIScreen screen) { return screen != null; }
    }
}
