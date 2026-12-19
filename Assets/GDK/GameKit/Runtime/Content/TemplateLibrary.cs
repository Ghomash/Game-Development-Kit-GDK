using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Template Library")]
    public sealed class TemplateLibrary : ScriptableObject
    {
        public string version = "1.1.0";
        public string schemaVersion = "1.0.0";
        public List<TemplateDefinition> templates = new List<TemplateDefinition>();

        public TemplateDefinition Find(string id)
        {
            for (int i = 0; i < templates.Count; i++) if (templates[i] != null && templates[i].id == id) return templates[i];
            return null;
        }

        public List<TemplateDefinition> Search(string query, int limit = 20)
        {
            List<TemplateDefinition> result = new List<TemplateDefinition>();
            string normalized = string.IsNullOrEmpty(query) ? string.Empty : query.ToLowerInvariant();
            for (int i = 0; i < templates.Count && result.Count < Mathf.Max(1, limit); i++)
            {
                TemplateDefinition template = templates[i];
                if (template == null) continue;
                if (string.IsNullOrEmpty(normalized) || Contains(template.id, normalized) || Contains(template.description, normalized) || ContainsTags(template.tags, normalized)) result.Add(template);
            }
            return result;
        }

        private static bool Contains(string value, string query) { return !string.IsNullOrEmpty(value) && value.ToLowerInvariant().Contains(query); }

        private static bool ContainsTags(List<string> tags, string query)
        {
            for (int i = 0; i < tags.Count; i++) if (Contains(tags[i], query)) return true;
            return false;
        }
    }
}
