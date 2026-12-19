using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
        private OpenEntry activeFocusEntry;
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
            public GameObject previousSelection;
            public bool capturedFocus;
        }

        private int nextSequence;

        public string SaveKey { get { return "ui_flow"; } }
        public UIScreen Current { get { return current; } }
        public IReadOnlyList<UIScreen> OpenScreens
        {
            get
            {
                PruneMissingScreens();
                List<UIScreen> list = new List<UIScreen>();
                for (int i = 0; i < open.Count; i++) if (open[i].screen != null) list.Add(open[i].screen);
                return list;
            }
        }
        public int HistoryCount { get { return fullScreenHistory.Count; } }
        public event Action<UIScreen> ScreenChanged;
        public event Action<UIScreen> ScreenOpened;
        public event Action<UIScreen> ScreenClosed;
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
            fullScreenHistory.Clear();
            open.Clear();
            activeFocusEntry = null;
            current = null;
            ScreenChanged = null;
            ScreenOpened = null;
            ScreenClosed = null;
            ShowFailed = null;
        }

        public void SetRegistry(UIScreenRegistry value) { registry = value; }

        private void PruneMissingScreens()
        {
            for (int i = open.Count - 1; i >= 0; i--)
            {
                if (open[i].screen == null)
                {
                    if (ReferenceEquals(activeFocusEntry, open[i])) activeFocusEntry = null;
                    open.RemoveAt(i);
                }
            }
        }

        public UIScreen FindOpen(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            PruneMissingScreens();
            for (int i = open.Count - 1; i >= 0; i--)
                if (open[i].screen != null && string.Equals(open[i].id, id, StringComparison.Ordinal)) return open[i].screen;
            return null;
        }

        public bool IsOpen(string id) { return FindOpen(id) != null; }

        private void Diagnose(string message, string screenId)
        {
            LastDiagnostic = message ?? string.Empty;
            if (!string.IsNullOrEmpty(screenId)) InvokeSafe(ShowFailed, screenId, "ShowFailed");
            if (!string.IsNullOrEmpty(LastDiagnostic)) Debug.LogWarning("[GameKit] " + LastDiagnostic);
        }

        public UIScreen Show(string screenId, Transform parent = null)
        {
            LastDiagnostic = string.Empty;
            UIScreenDefinition definition = registry == null ? null : registry.Find(screenId);
            if (definition == null)
            {
                Diagnose("UI screen '" + screenId + "' is not in the registry.", screenId);
                return null;
            }
            return Show(definition, parent);
        }

        public UIScreen Show(UIScreenDefinition definition, Transform parent = null)
        {
            LastDiagnostic = string.Empty;
            if (definition == null)
            {
                Diagnose("UI screen definition is null.", null);
                return null;
            }
            PruneMissingScreens();
            for (int i = 0; i < open.Count; i++)
            {
                if (open[i].screen != null && string.Equals(open[i].id, definition.id, StringComparison.Ordinal))
                {
                    if (definition.singleton)
                    {
                        UIScreen existing = open[i].screen;
                        BringToFront(definition);
                        return IsOpen(definition.id) ? existing : null;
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
                    Diagnose(reason, definition.id);
                    return null;
                }
                screen = factory.Create(definition, parent);
            }
            else
            {
                if (definition.prefab == null)
                {
                    Diagnose("UI screen '" + definition.id + "' has no prefab and UIFactory is missing.", definition.id);
                    return null;
                }
                screen = Instantiate(definition.prefab, parent);
                screen.name = definition.id;
                if (definition.animationDuration >= 0f) screen.SetAnimationDuration(definition.animationDuration);
                screen.Configure(definition);
            }
            if (screen == null)
            {
                Diagnose("UI screen '" + definition.id + "' could not be created.", definition.id);
                return null;
            }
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
            if (entry.kind == UIScreenKind.FullScreen && topBefore != null && topBefore.kind == UIScreenKind.FullScreen && !ReferenceEquals(topBefore.screen, screen))
            {
                // Temporarily hidden full screens are owned by history, not the open list.
                open.Remove(topBefore);
                fullScreenHistory.Push(topBefore);
                if (ReferenceEquals(activeFocusEntry, topBefore)) activeFocusEntry = null;
                topBefore.screen.Close();
            }
            bool capturesFocus = entry.blocksInput && (entry.kind == UIScreenKind.Modal || entry.kind == UIScreenKind.Popup);
            if (capturesFocus) CaptureFocus(entry);
            try
            {
                screen.Open();
            }
            catch (Exception exception)
            {
                LastDiagnostic = "UI screen '" + entry.id + "' failed to open: " + exception.Message;
                open.Remove(entry);
                if (capturesFocus && ReferenceEquals(activeFocusEntry, entry)) RestoreFocus(entry);
                if (factory != null) factory.Forget(entry.id, screen);
                if (screen != null)
                {
                    try { screen.Dispose(); } catch (Exception) { }
                }
                InvokeSafe(ShowFailed, entry.id, "ShowFailed");
                Debug.LogWarning("[GameKit] " + LastDiagnostic);
                return null;
            }
            ApplyInputBlocking();
            SetCurrentTop();
            if (capturesFocus && open.Contains(entry)) FocusEntry(entry);
            if (!open.Contains(entry)) return null;
            InvokeSafe(ScreenOpened, screen, "ScreenOpened");
            return ReferenceEquals(FindEntry(screen), entry) ? screen : null;
        }

        /// <summary>Legacy direct-component entry point.</summary>
        public void Show(UIScreen screen, bool addToHistory = true)
        {
            if (screen == null) return;
            PruneMissingScreens();
            for (int i = 0; i < open.Count; i++)
            {
                if (ReferenceEquals(open[i].screen, screen))
                {
                    BringToFront(open[i]);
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
            if (existingTop != null && existingTop.kind == UIScreenKind.FullScreen && !ReferenceEquals(existingTop.screen, screen))
            {
                open.Remove(existingTop);
                if (addToHistory) fullScreenHistory.Push(existingTop);
                existingTop.screen.Close();
            }
            AddEntry(entry);
            screen.Open();
            ApplyInputBlocking();
            SetCurrentTop();
            InvokeSafe(ScreenOpened, screen, "ScreenOpened");
        }

        private OpenEntry FindEntry(UIScreen screen)
        {
            for (int i = 0; i < open.Count; i++) if (ReferenceEquals(open[i].screen, screen)) return open[i];
            return null;
        }

        private void BringToFront(UIScreenDefinition definition)
        {
            OpenEntry found = null;
            for (int i = 0; i < open.Count; i++)
                if (open[i].screen != null && string.Equals(open[i].id, definition.id, StringComparison.Ordinal)) { found = open[i]; break; }
            if (found == null) return;
            BringToFront(found);
        }

        private void BringToFront(OpenEntry found)
        {
            if (found == null || found.screen == null) return;
            open.Remove(found);
            AddEntry(found);
            found.screen.transform.SetAsLastSibling();
            found.screen.Open();
            ApplyInputBlocking();
            SetCurrentTop();
            if (found.capturedFocus && open.Contains(found)) FocusEntry(found);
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
                case UIScreenKind.FullScreen: return 1;
                case UIScreenKind.Overlay: return 2;
                case UIScreenKind.Popup: return 3;
                case UIScreenKind.Modal: return 4;
                case UIScreenKind.Toast: return 5;
            }
            return 1;
        }

        private OpenEntry TopScreen()
        {
            PruneMissingScreens();
            for (int i = open.Count - 1; i >= 0; i--) if (open[i].screen != null) return open[i];
            return null;
        }

        private void SetCurrentTop()
        {
            PruneMissingScreens();
            UIScreen next = null;
            for (int i = open.Count - 1; i >= 0; i--)
            {
                UIScreenKind kind = open[i].kind;
                if (kind == UIScreenKind.Hud || kind == UIScreenKind.Overlay || kind == UIScreenKind.Toast) continue;
                next = open[i].screen;
                break;
            }
            current = next;
            if (current != null) InvokeSafe(ScreenChanged, current, "ScreenChanged");
        }

        private void ApplyInputBlocking()
        {
            PruneMissingScreens();
            int highestBlocking = -1;
            for (int i = open.Count - 1; i >= 0; i--)
            {
                if (open[i].screen != null && open[i].blocksInput) { highestBlocking = i; break; }
            }
            for (int i = 0; i < open.Count; i++)
            {
                UIScreen screen = open[i].screen;
                if (screen == null) continue;
                screen.SetInputEnabled(highestBlocking < 0 || i >= highestBlocking);
            }
        }

        private void CaptureFocus(OpenEntry entry)
        {
            EventSystem system = EventSystem.current;
            entry.previousSelection = system == null ? null : system.currentSelectedGameObject;
            entry.capturedFocus = true;
            activeFocusEntry = entry;
            if (system != null) system.SetSelectedGameObject(null);
        }

        private void FocusEntry(OpenEntry entry)
        {
            if (entry == null || entry.screen == null || EventSystem.current == null) return;
            activeFocusEntry = entry;
            Selectable first = FindFirstSelectable(entry.screen);
            if (first != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        private static Selectable FindFirstSelectable(UIScreen screen)
        {
            if (screen == null) return null;
            Selectable[] selectables = screen.GetComponentsInChildren<Selectable>(false);
            for (int i = 0; i < selectables.Length; i++)
            {
                Selectable selectable = selectables[i];
                if (selectable != null && selectable.IsInteractable() && selectable.gameObject.activeInHierarchy) return selectable;
            }
            return selectables.Length > 0 ? selectables[0] : null;
        }

        private void RestoreFocus(OpenEntry closed)
        {
            if (closed == null || !ReferenceEquals(activeFocusEntry, closed)) return;
            activeFocusEntry = null;
            EventSystem system = EventSystem.current;
            if (system == null)
            {
                closed.previousSelection = null;
                return;
            }
            GameObject restore = closed.previousSelection;
            closed.previousSelection = null;
            if (restore != null)
            {
                system.SetSelectedGameObject(restore);
                return;
            }
            for (int i = open.Count - 1; i >= 0; i--)
            {
                if (open[i].screen == null || !open[i].capturedFocus) continue;
                activeFocusEntry = open[i];
                Selectable first = FindFirstSelectable(open[i].screen);
                if (first != null) system.SetSelectedGameObject(first.gameObject);
                return;
            }
            system.SetSelectedGameObject(null);
        }

        public bool Close(string id)
        {
            UIScreen screen = FindOpen(id);
            if (screen == null) return false;
            CloseScreen(screen);
            return true;
        }

        public bool Hide(string id) { return Close(id); }

        public void CloseCurrent()
        {
            PruneMissingScreens();
            if (current == null) { CloseTop(); return; }
            CloseScreen(current);
        }

        public void CloseTop()
        {
            OpenEntry top = TopScreen();
            if (top == null) return;
            CloseEntry(top);
        }

        private void CloseScreen(UIScreen screen)
        {
            OpenEntry entry = FindEntry(screen);
            if (entry == null)
            {
                if (screen != null)
                {
                    screen.Close();
                    UIFactory factory = GetService<UIFactory>();
                    if (factory != null) factory.Forget(screen.name, screen);
                }
                return;
            }
            CloseEntry(entry);
        }

        private void CloseEntry(OpenEntry entry)
        {
            if (entry == null) return;
            bool wasFull = entry.kind == UIScreenKind.FullScreen;
            open.Remove(entry);
            DisposeEntry(entry);
            if (wasFull) RestorePreviousFromHistory();
            else RestoreLegacyCurrent();
            ApplyInputBlocking();
            SetCurrentTop();
            RestoreFocus(entry);
        }

        private void DisposeEntry(OpenEntry entry)
        {
            if (entry == null) return;
            UIScreen screen = entry.screen;
            if (screen != null) InvokeSafe(ScreenClosed, screen, "ScreenClosed");
            if (screen == null) return;
            if (entry.synthetic)
            {
                if (screen.IsOpen) screen.Close();
                if (entry.definition != null && !entry.definition.singleton) screen.Dispose();
            }
            else if (entry.definition != null && entry.definition.singleton)
            {
                if (screen.IsOpen) screen.Close();
            }
            else
            {
                UIFactory factory = GetService<UIFactory>();
                factory?.Forget(entry.id, screen);
                if (screen.IsOpen) screen.Close();
                screen.Dispose();
            }
        }

        private void RestorePreviousFromHistory()
        {
            while (fullScreenHistory.Count > 0)
            {
                OpenEntry previous = fullScreenHistory.Pop();
                if (previous == null) continue;
                if (previous.screen == null)
                {
                    previous.definition = null;
                    continue;
                }
                AddEntry(previous);
                previous.screen.Open();
                break;
            }
        }

        private void RestoreLegacyCurrent()
        {
            for (int i = open.Count - 1; i >= 0; i--)
            {
                if (open[i].screen != null && open[i].kind == UIScreenKind.FullScreen)
                {
                    if (!open[i].screen.IsOpen) open[i].screen.Open();
                    break;
                }
            }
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
            LastDiagnostic = string.Empty;
            UIScreenDefinition definition = registry == null ? null : registry.Find(screenId);
            if (definition == null)
            {
                Diagnose("UI screen '" + screenId + "' is not in the registry.", screenId);
                return null;
            }
            OpenEntry top = TopScreen();
            if (top != null && top.kind == UIScreenKind.FullScreen && string.Equals(top.id, definition.id, StringComparison.Ordinal))
            {
                BringToFront(definition);
                return FindOpen(definition.id);
            }
            UIScreen target = Show(definition, parent);
            if (target == null) return null;
            PruneMissingScreens();
            if (top != null && top.kind == UIScreenKind.FullScreen && !ReferenceEquals(top.screen, target))
            {
                // Show() moved the previous current full screen into history; replace must drop it.
                if (fullScreenHistory.Count > 0 && ReferenceEquals(fullScreenHistory.Peek(), top)) fullScreenHistory.Pop();
                if (open.Contains(top)) open.Remove(top);
                DisposeEntry(top);
                ApplyInputBlocking();
                SetCurrentTop();
                RestoreFocus(top);
            }
            return target;
        }

        public bool TryGetScreen(string id, out UIScreen screen)
        {
            screen = FindOpen(id);
            return screen != null;
        }

        public void ClearHistory() { fullScreenHistory.Clear(); }

        private void InvokeSafe<T>(Action<T> action, T value, string label)
        {
            if (action == null) return;
            try { action(value); }
            catch (Exception exception)
            {
                Debug.LogWarning("[GameKit] UIFlowManager " + label + " handler failed: " + exception.Message);
            }
        }
    }

    internal static class UIScreenCompatibilityExtensions
    {
        public static bool canvasGroupUnusedSafe(this UIScreen screen) { return screen != null; }
    }
}
