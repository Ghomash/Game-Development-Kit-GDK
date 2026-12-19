using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Localization Table")]
    public class LocalizationTable : ScriptableObject
    {
        public string defaultLanguage = "fa";
        public List<LocalizationEntry> entries = new List<LocalizationEntry>();

        public List<string> GetLanguages()
        {
            List<string> languages = new List<string>();
            if (entries == null) return languages;
            for (int i = 0; i < entries.Count; i++)
            {
                LocalizationEntry entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.language)) continue;
                if (!languages.Contains(entry.language)) languages.Add(entry.language);
            }
            languages.Sort(StringComparer.Ordinal);
            return languages;
        }
    }
}
