using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum UIScreenKind { FullScreen, Popup, Modal, Overlay, Toast, Hud }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/UI Screen Definition")]
    public sealed class UIScreenDefinition : ScriptableObject
    {
        public string id;
        public UIScreen prefab;
        public UIScreenKind kind = UIScreenKind.FullScreen;
        public bool singleton = true;
        public int sortingOrder;
        public bool modal;
        public bool blocksInputUnderneath = true;
        public bool closeOnBack = true;
        public float animationDuration = 0.18f;
        public bool supportsSafeArea = true;
        public bool supportsRTL = true;
        public List<string> requiredServices = new List<string>();
    }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/UI Screen Registry")]
    public sealed class UIScreenRegistry : ScriptableObject
    {
        public List<UIScreenDefinition> screens = new List<UIScreenDefinition>();

        public UIScreenDefinition Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || screens == null) return null;
            for (int i = 0; i < screens.Count; i++)
                if (screens[i] != null && string.Equals(screens[i].id, id, StringComparison.Ordinal)) return screens[i];
            return null;
        }
    }

    public static class UIScreenValidator
    {
        public static List<ValidationIssue> Validate(IEnumerable<UIScreenDefinition> definitions)
        {
            var issues = new List<ValidationIssue>();
            if (definitions == null) return issues;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (UIScreenDefinition definition in definitions)
            {
                if (definition == null) { issues.Add(new ValidationIssue { code = "null_screen", message = "UI screen list contains a null entry." }); continue; }
                string id = definition.id ?? string.Empty;
                string prefix = "UI screen '" + (string.IsNullOrWhiteSpace(id) ? "<missing>" : id) + "': ";
                if (string.IsNullOrWhiteSpace(id) || !string.Equals(id, id.Trim(), StringComparison.Ordinal))
                    issues.Add(new ValidationIssue { code = "invalid_screen_id", message = prefix + "needs a stable id without whitespace.", assetId = id });
                else if (!ids.Add(id))
                    issues.Add(new ValidationIssue { code = "duplicate_screen_id", message = prefix + "duplicate screen id.", assetId = id });
                if (definition.prefab == null)
                    issues.Add(new ValidationIssue { code = "missing_prefab", message = prefix + "needs a UIScreen prefab.", assetId = id });
                else if (definition.prefab.GetComponent<UIScreen>() == null)
                    issues.Add(new ValidationIssue { code = "wrong_prefab_type", message = prefix + "prefab root needs a UIScreen component.", assetId = id });
                if (definition.animationDuration < 0f)
                    issues.Add(new ValidationIssue { code = "invalid_animation", message = prefix + "animationDuration cannot be negative.", assetId = id });
                if (definition.kind == UIScreenKind.Modal && !definition.blocksInputUnderneath)
                    issues.Add(new ValidationIssue { code = "modal_without_block", message = prefix + "modal screens must block input underneath.", assetId = id });
                if (definition.requiredServices != null)
                {
                    var seenServices = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < definition.requiredServices.Count; i++)
                    {
                        string service = definition.requiredServices[i];
                        if (string.IsNullOrWhiteSpace(service))
                            issues.Add(new ValidationIssue { code = "empty_service", message = prefix + "requiredServices contains an empty entry.", assetId = id });
                        else if (!seenServices.Add(service))
                            issues.Add(new ValidationIssue { code = "duplicate_service", message = prefix + "requiredServices lists '" + service + "' more than once.", assetId = id });
                    }
                }
            }
            return issues;
        }
    }

    public sealed class UIFactory : GameKitServiceBehaviour
    {
        [SerializeField] private Transform defaultParent;
        private readonly Dictionary<string, UIScreen> instances = new Dictionary<string, UIScreen>(StringComparer.Ordinal);

        public bool CanCreate(UIScreenDefinition definition, out string reason)
        {
            reason = string.Empty;
            if (definition == null) { reason = "Screen definition is null."; return false; }
            if (string.IsNullOrEmpty(definition.id)) { reason = "Screen definition has no ID."; return false; }
            if (definition.prefab == null) { reason = "Screen definition has no prefab: " + definition.id; return false; }
            if (definition.requiredServices != null)
                for (int i = 0; i < definition.requiredServices.Count; i++)
                {
                    string serviceName = definition.requiredServices[i];
                    if (string.IsNullOrEmpty(serviceName)) continue;
                    Type type = ResolveType(serviceName);
                    if (type == null || Runtime == null || Runtime.Get(type) == null)
                    {
                        reason = "Required UI service is missing: " + serviceName;
                        return false;
                    }
                }
            return true;
        }

        private static Type ResolveType(string serviceName)
        {
            Type type = Type.GetType(serviceName);
            if (type != null) return type;
            type = Type.GetType("Ghomash.GameKit." + serviceName + ", Ghomash.GameKit");
            return type ?? Type.GetType(serviceName + ", Ghomash.GameKit");
        }

        public UIScreen FindOpen(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            UIScreen existing;
            if (instances.TryGetValue(id, out existing) && existing != null) return existing;
            instances.Remove(id);
            return null;
        }

        public UIScreen Create(UIScreenDefinition definition, Transform parent = null)
        {
            string reason;
            if (!CanCreate(definition, out reason)) return null;
            UIScreen existing;
            if (definition.singleton && instances.TryGetValue(definition.id, out existing) && existing != null) return existing;
            if (instances.ContainsKey(definition.id)) instances.Remove(definition.id);
            Transform target = parent == null ? defaultParent : parent;
            UIScreen instance = UnityEngine.Object.Instantiate(definition.prefab, target);
            instance.name = definition.id;
            if (definition.animationDuration >= 0f) instance.SetAnimationDuration(definition.animationDuration);
            if (definition.singleton) instances[definition.id] = instance;
            instance.Configure(definition);
            return instance;
        }

        public void Forget(string id, UIScreen instance)
        {
            if (string.IsNullOrEmpty(id)) return;
            UIScreen existing;
            if (instances.TryGetValue(id, out existing) && (instance == null || ReferenceEquals(existing, instance))) instances.Remove(id);
        }

        public bool TryShow(UIScreenDefinition definition, Transform parent = null)
        {
            UIScreen screen = Create(definition, parent);
            UIFlowManager flow = GetService<UIFlowManager>();
            if (screen == null || flow == null) return false;
            flow.Show(definition, parent);
            return true;
        }

        public void Clear()
        {
            foreach (KeyValuePair<string, UIScreen> pair in instances)
                if (pair.Value != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(pair.Value.gameObject);
                    else UnityEngine.Object.DestroyImmediate(pair.Value.gameObject);
                }
            instances.Clear();
        }
    }
}
