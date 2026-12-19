using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using RTLTMPro;

namespace Ghomash.GameKit
{
    [Serializable]
    public class LocalizationEntry
    {
        public string key;
        public string language;
        [TextArea] public string value;
    }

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

    /// <summary>Validates localization tables (keys, duplicates, empty translations, formatting placeholders).</summary>
    public static class LocalizationValidator
    {
        public static List<ValidationIssue> Validate(LocalizationTable table, IList<string> requiredKeys = null)
        {
            List<ValidationIssue> issues = new List<ValidationIssue>();
            if (table == null)
            {
                issues.Add(new ValidationIssue { code = "missing_table", message = "Localization table is missing." });
                return issues;
            }
            if (table.entries == null)
            {
                issues.Add(new ValidationIssue { code = "missing_entries", message = "Localization table has no entries list.", assetId = table.name });
                return issues;
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var languages = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < table.entries.Count; i++)
            {
                LocalizationEntry entry = table.entries[i];
                if (entry == null)
                {
                    issues.Add(new ValidationIssue { code = "null_entry", message = "Entry " + i + " is null.", assetId = table.name });
                    continue;
                }
                if (string.IsNullOrWhiteSpace(entry.key) || !string.Equals(entry.key, entry.key.Trim(), StringComparison.Ordinal))
                    issues.Add(new ValidationIssue { code = "invalid_key", message = "Entry " + i + " needs a non-empty key without surrounding whitespace.", assetId = table.name });
                if (string.IsNullOrWhiteSpace(entry.language) || !string.Equals(entry.language, entry.language.Trim(), StringComparison.Ordinal))
                    issues.Add(new ValidationIssue { code = "invalid_language", message = "Entry '" + entry.key + "' needs a valid language code.", assetId = table.name });
                if (entry.value == null || string.IsNullOrWhiteSpace(entry.value))
                    issues.Add(new ValidationIssue { code = "empty_translation", message = "Entry '" + entry.key + "' (" + entry.language + ") is empty.", assetId = table.name });
                if (string.IsNullOrWhiteSpace(entry.key) || string.IsNullOrWhiteSpace(entry.language)) continue;
                keys.Add(entry.key);
                languages.Add(entry.language);
                string identity = entry.language + "|" + entry.key;
                if (!seen.Add(identity))
                    issues.Add(new ValidationIssue { code = "duplicate_key", message = "Duplicate translation for key '" + entry.key + "' in language '" + entry.language + "'.", assetId = table.name });
                ValidatePlaceholders(entry, issues, table.name);
            }
            if (requiredKeys != null)
            {
                for (int i = 0; i < requiredKeys.Count; i++)
                {
                    string key = requiredKeys[i];
                    if (string.IsNullOrWhiteSpace(key)) continue;
                    if (!keys.Contains(key))
                        issues.Add(new ValidationIssue { code = "missing_required_key", message = "Required key '" + key + "' is missing from the table.", assetId = table.name });
                    foreach (string language in languages)
                    {
                        if (!seen.Contains(language + "|" + key))
                            issues.Add(new ValidationIssue { code = "missing_translation", message = "Key '" + key + "' is missing for language '" + language + "'.", assetId = table.name });
                    }
                }
            }
            return issues;
        }

        private static void ValidatePlaceholders(LocalizationEntry entry, List<ValidationIssue> issues, string tableName)
        {
            if (string.IsNullOrEmpty(entry.value) || entry.value.IndexOf('{') < 0) return;
            try { string.Format(CultureInfo.InvariantCulture, entry.value, "0", "1", "2", "3"); }
            catch (FormatException)
            {
                try { string.Format(CultureInfo.InvariantCulture, entry.value, "0"); }
                catch (FormatException)
                {
                    issues.Add(new ValidationIssue { code = "bad_placeholder", message = "Entry '" + entry.key + "' (" + entry.language + ") has an invalid format placeholder.", assetId = tableName });
                }
            }
        }
    }

    public sealed class LocalizationManager : GameKitServiceBehaviour
    {
        [SerializeField] private string defaultLanguage = "fa";
        [SerializeField] private string fallbackLanguage = "en";
        [SerializeField] private List<LocalizationTable> tables = new List<LocalizationTable>();
        private readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> fallbackValues = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<string> missingKeys = new List<string>();
        private readonly HashSet<string> missingSet = new HashSet<string>(StringComparer.Ordinal);

        public string CurrentLanguage { get; private set; }
        public string FallbackLanguage { get { return fallbackLanguage; } }
        public IReadOnlyList<string> MissingKeys { get { return missingKeys; } }
        public event Action<string> LanguageChanged;
        public event Action<string> MissingKey;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            SetLanguage(defaultLanguage);
        }

        public void SetTable(LocalizationTable table)
        {
            tables.Clear();
            if (table != null) tables.Add(table);
            SetLanguage(CurrentLanguage ?? defaultLanguage);
        }

        public void AddTable(LocalizationTable table)
        {
            if (table == null || tables.Contains(table)) return;
            tables.Add(table);
            SetLanguage(CurrentLanguage ?? defaultLanguage);
        }

        public void SetDefaultLanguage(string language)
        {
            defaultLanguage = string.IsNullOrWhiteSpace(language) ? "fa" : language;
            if (string.IsNullOrEmpty(CurrentLanguage)) SetLanguage(defaultLanguage);
        }

        public void SetFallbackLanguage(string language)
        {
            fallbackLanguage = string.IsNullOrWhiteSpace(language) ? "en" : language;
            Rebuild();
            if (LanguageChanged != null) LanguageChanged(CurrentLanguage);
        }

        public void SetLanguage(string language)
        {
            CurrentLanguage = string.IsNullOrEmpty(language) ? defaultLanguage : language;
            Rebuild();
            if (LanguageChanged != null) LanguageChanged(CurrentLanguage);
        }

        private void Rebuild()
        {
            values.Clear();
            fallbackValues.Clear();
            for (int i = 0; i < tables.Count; i++)
            {
                LocalizationTable table = tables[i];
                if (table == null || table.entries == null) continue;
                for (int j = 0; j < table.entries.Count; j++)
                {
                    LocalizationEntry entry = table.entries[j];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.key)) continue;
                    if (string.Equals(entry.language, CurrentLanguage, StringComparison.Ordinal))
                    {
                        if (!values.ContainsKey(entry.key)) values[entry.key] = entry.value ?? string.Empty;
                    }
                    if (string.Equals(entry.language, fallbackLanguage, StringComparison.Ordinal))
                    {
                        if (!fallbackValues.ContainsKey(entry.key)) fallbackValues[entry.key] = entry.value ?? string.Empty;
                    }
                }
            }
            missingKeys.Clear();
            missingSet.Clear();
        }

        public bool HasKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return values.ContainsKey(key) || fallbackValues.ContainsKey(key);
        }

        public string Get(string key, string fallback = null)
        {
            if (string.IsNullOrEmpty(key)) return fallback ?? string.Empty;
            string value;
            if (values.TryGetValue(key, out value) && !string.IsNullOrEmpty(value)) return value;
            if (fallbackValues.TryGetValue(key, out value) && !string.IsNullOrEmpty(value)) return value;
            RecordMissing(key);
            return fallback ?? key;
        }

        public string GetFormatted(string key, params object[] args)
        {
            string pattern = Get(key);
            if (args == null || args.Length == 0) return pattern;
            try { return string.Format(CultureInfo.InvariantCulture, pattern, args); }
            catch (FormatException) { return pattern; }
        }

        /// <summary>Plural helper with zero/one/two/other suffixes, then a generic 'other' or base key fallback.</summary>
        public string GetPlural(string key, long count, params object[] extraArgs)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            string suffix = count == 0L ? ".zero" : count == 1L ? ".one" : count == 2L ? ".two" : ".other";
            string candidate = key + suffix;
            string pattern;
            if (HasKey(candidate)) pattern = Get(candidate);
            else if (HasKey(key + ".other")) pattern = Get(key + ".other");
            else pattern = Get(key);
            if (pattern.IndexOf('{') < 0) return pattern;
            object[] args;
            if (extraArgs == null || extraArgs.Length == 0) args = new object[] { count };
            else
            {
                args = new object[extraArgs.Length + 1];
                args[0] = count;
                Array.Copy(extraArgs, 0, args, 1, extraArgs.Length);
            }
            try { return string.Format(CultureInfo.InvariantCulture, pattern, args); }
            catch (FormatException) { return pattern; }
        }

        public List<string> GetAvailableLanguages()
        {
            List<string> languages = new List<string>();
            for (int i = 0; i < tables.Count; i++)
            {
                if (tables[i] == null) continue;
                List<string> tableLanguages = tables[i].GetLanguages();
                for (int j = 0; j < tableLanguages.Count; j++)
                    if (!languages.Contains(tableLanguages[j])) languages.Add(tableLanguages[j]);
            }
            languages.Sort(StringComparer.Ordinal);
            return languages;
        }

        public void ClearMissingKeys()
        {
            missingKeys.Clear();
            missingSet.Clear();
        }

        private void RecordMissing(string key)
        {
            if (!missingSet.Add(key)) return;
            if (missingKeys.Count >= 256) missingKeys.RemoveAt(0);
            missingKeys.Add(key);
            if (MissingKey != null) MissingKey(key);
        }
    }

    public enum TextDirection { Auto, LTR, RTL }

    [RequireComponent(typeof(TMP_Text))]
    public sealed class UITextDirectionController : MonoBehaviour
    {
        [SerializeField] private TextDirection direction = TextDirection.Auto;
        [SerializeField] private bool preserveNumbers = true;

        public TextDirection Direction { get { return direction; } set { direction = value; Apply(); } }

        private void OnEnable() { Apply(); }

        public void Apply()
        {
            TMP_Text text = GetComponent<TMP_Text>();
            if (text == null) return;
            RTLTextMeshPro rtl = text as RTLTextMeshPro;
            if (rtl != null)
            {
                rtl.PreserveNumbers = preserveNumbers;
                if (direction == TextDirection.RTL) rtl.ForceFix = true;
                else if (direction == TextDirection.LTR) rtl.ForceFix = false;
            }
            if (direction == TextDirection.RTL)
                text.alignment = TextAlignmentOptions.Right;
            else if (direction == TextDirection.LTR)
                text.alignment = TextAlignmentOptions.Left;
        }
    }

    public sealed class LocalizedText : MonoBehaviour
    {
        [SerializeField] private string key;
        [SerializeField] private string fallback;
        [SerializeField] private TextDirection direction = TextDirection.Auto;
        [SerializeField] private bool preserveNumbers = true;
        private TMP_Text label;
        private RTLTextMeshPro rtl;
        private LocalizationManager localization;

        private void Awake() { Cache(); }

        private void Cache()
        {
            if (label == null) label = GetComponent<TMP_Text>();
            if (rtl == null) rtl = label as RTLTextMeshPro;
            if (localization == null) localization = GameKitRuntime.Service<LocalizationManager>();
        }

        private void OnEnable()
        {
            Cache();
            if (localization != null) localization.LanguageChanged += Refresh;
            Refresh(localization == null ? null : localization.CurrentLanguage);
        }

        private void OnDisable() { if (localization != null) localization.LanguageChanged -= Refresh; }

        public void SetKey(string value) { key = value; Refresh(null); }

        private void Refresh(string language)
        {
            Cache();
            if (label == null) return;
            string value = localization == null ? (fallback ?? key ?? string.Empty) : localization.Get(key, fallback);
            if (rtl != null)
            {
                rtl.PreserveNumbers = preserveNumbers;
                bool isRtlLanguage = !string.IsNullOrEmpty(language) && (language == "fa" || language == "ar" || language == "ur" || language == "he");
                rtl.Farsi = isRtlLanguage;
                if (direction == TextDirection.RTL) rtl.ForceFix = true;
                else if (direction == TextDirection.LTR) rtl.ForceFix = false;
            }
            label.text = value ?? string.Empty;
            if (direction == TextDirection.RTL) label.alignment = TextAlignmentOptions.Right;
            else if (direction == TextDirection.LTR) label.alignment = TextAlignmentOptions.Left;
        }
    }
}
