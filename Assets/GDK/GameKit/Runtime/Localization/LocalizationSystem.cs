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

    [Serializable]
    public class LocalizationFontRule
    {
        public string language;
        public TMP_FontAsset font;
        public List<TMP_FontAsset> fallbacks = new List<TMP_FontAsset>();
    }

    /// <summary>Representative strings used by RTL/LTR shaping and layout checks.</summary>
    public static class MultilingualTestStrings
    {
        public const string Persian = "سلام خوش آمدید";
        public const string PersianMixed = "خرید 3 جواهر در Shop";
        public const string PersianNumerals = "۱۲۳۴۵۶۷۸۹۰";
        public const string Arabic = "مرحبا بكم في المتجر";
        public const string English = "Welcome to the shop";
        public const string EnglishMixed = "Buy 3 gems in Shop";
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
        [SerializeField] private List<LocalizationFontRule> fontRules = new List<LocalizationFontRule>();
        private readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> fallbackValues = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<string> missingKeys = new List<string>();
        private readonly HashSet<string> missingSet = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> missingFontDiagnostics = new List<string>();

        public string CurrentLanguage { get; private set; }
        public string FallbackLanguage { get { return fallbackLanguage; } }
        public IReadOnlyList<string> MissingKeys { get { return missingKeys; } }
        public IReadOnlyList<string> MissingFontDiagnostics { get { return missingFontDiagnostics; } }
        public event Action<string> LanguageChanged;
        public event Action<string> MissingKey;

        public static bool IsRightToLeftLanguage(string language)
        {
            if (string.IsNullOrWhiteSpace(language)) return false;
            string code = language.Trim().ToLowerInvariant();
            int dash = code.IndexOfAny(new[] { '-', '_' });
            if (dash > 0) code = code.Substring(0, dash);
            return code == "fa" || code == "ar" || code == "he" || code == "ur" || code == "ps" || code == "yi" || code == "dv";
        }

        public void SetFontRules(IEnumerable<LocalizationFontRule> rules)
        {
            fontRules.Clear();
            if (rules != null) fontRules.AddRange(rules);
            missingFontDiagnostics.Clear();
        }

        public void ClearMissingFontDiagnostics() { missingFontDiagnostics.Clear(); }

        /// <summary>
        /// Resolves the configured font for a language. A missing rule is normal (callers keep the font already
        /// assigned on the text component); a rule with no font records a diagnostic and falls back safely.
        /// </summary>
        public bool TryResolveFont(string language, out TMP_FontAsset font, out IReadOnlyList<TMP_FontAsset> fallbacks)
        {
            font = null;
            fallbacks = null;
            if (string.IsNullOrWhiteSpace(language)) return false;
            LocalizationFontRule rule = null;
            for (int i = 0; i < fontRules.Count; i++)
            {
                if (fontRules[i] != null && string.Equals(fontRules[i].language, language, StringComparison.OrdinalIgnoreCase)) { rule = fontRules[i]; break; }
            }
            if (rule == null) return false;
            if (rule.font == null)
            {
                string message = "Font rule for language '" + language + "' has no primary font; retaining the component's configured font.";
                if (!missingFontDiagnostics.Contains(message)) missingFontDiagnostics.Add(message);
                return false;
            }
            font = rule.font;
            fallbacks = rule.fallbacks;
            return true;
        }

        public TMP_FontAsset GetFontAsset(string language)
        {
            TMP_FontAsset font;
            IReadOnlyList<TMP_FontAsset> fallbacks;
            return TryResolveFont(language, out font, out fallbacks) ? font : null;
        }

        /// <summary>
        /// Glyph coverage check across the configured primary font and its fallback chain. Whitespace and
        /// control characters are ignored. Missing glyphs are reported for diagnostics/editor validation;
        /// at runtime TMP renders its missing-glyph glyph and keeps the text readable.
        /// </summary>
        public List<char> FindMissingGlyphs(string language, string text)
        {
            var missing = new List<char>();
            if (string.IsNullOrEmpty(text)) return missing;
            TMP_FontAsset primary;
            IReadOnlyList<TMP_FontAsset> fallbacks;
            if (!TryResolveFont(language, out primary, out fallbacks) || primary == null) return missing;
            var fonts = new List<TMP_FontAsset> { primary };
            if (fallbacks != null)
            {
                for (int i = 0; i < fallbacks.Count; i++)
                    if (fallbacks[i] != null && !fonts.Contains(fallbacks[i])) fonts.Add(fallbacks[i]);
            }
            var seen = new HashSet<char>();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c) || char.IsControl(c) || c == '\u200c' || c == '\u200d' || c == '\u200e' || c == '\u200f') continue;
                if (!seen.Add(c)) continue;
                bool covered = false;
                for (int f = 0; f < fonts.Count && !covered; f++)
                {
                    TMP_FontAsset font = fonts[f];
                    if (font == null) continue;
                    try { covered = font.HasCharacter(c, false, false); }
                    catch (Exception) { covered = false; }
                }
                if (!covered) missing.Add(c);
            }
            return missing;
        }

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
        [SerializeField] private bool applyLanguageFont = true;
        [SerializeField] private bool diagnoseMissingGlyphs = true;
        private TMP_Text label;
        private RTLTextMeshPro rtl;
        private LocalizationManager localization;
        private bool subscribed;
        private readonly List<char> lastMissingGlyphs = new List<char>();

        public string Key { get { return key; } }
        public string CurrentText { get; private set; }
        public string ActiveLanguage { get; private set; }
        public bool IsSubscribed { get { return subscribed; } }
        public IReadOnlyList<char> LastMissingGlyphs { get { return lastMissingGlyphs; } }
        public TMP_Text Label { get { Cache(); return label; } }

        private void Awake() { Cache(); }

        private void Cache()
        {
            if (label == null) label = GetComponent<TMP_Text>();
            if (rtl == null) rtl = label as RTLTextMeshPro;
            if (localization == null) localization = GameKitRuntime.Service<LocalizationManager>();
        }

        public void BindLocalizationManager(LocalizationManager manager)
        {
            localization = manager;
            if (manager != null && label != null)
            {
                Unsubscribe();
                EnsureSubscribed();
            }
            Refresh(manager == null ? null : manager.CurrentLanguage);
        }

        private void EnsureSubscribed()
        {
            if (subscribed) return;
            if (localization == null) Cache();
            if (localization == null) return;
            localization.LanguageChanged += Refresh;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            if (localization != null) localization.LanguageChanged -= Refresh;
            subscribed = false;
        }

        private void OnEnable()
        {
            Cache();
            EnsureSubscribed();
            Refresh(localization == null ? null : localization.CurrentLanguage);
        }

        private void OnDisable() { Unsubscribe(); }

        public void SetKey(string value) { key = value; Refresh(localization == null ? null : localization.CurrentLanguage); }
        public void SetFallback(string value) { fallback = value; Refresh(localization == null ? null : localization.CurrentLanguage); }
        public void Refresh()
        {
            if (!enabled && !Application.isPlaying) { /* editor tooling or manual call */ }
            Cache();
            EnsureSubscribed();
            Refresh(localization == null ? null : localization.CurrentLanguage);
        }

        private void Refresh(string language)
        {
            Cache();
            if (label == null) return;
            string activeLanguage = string.IsNullOrEmpty(language) && localization != null ? localization.CurrentLanguage : language;
            ActiveLanguage = activeLanguage;
            string value = localization == null ? (fallback ?? key ?? string.Empty) : localization.Get(key, fallback);
            bool isRtlLanguage = LocalizationManager.IsRightToLeftLanguage(activeLanguage);
            if (rtl != null)
            {
                rtl.PreserveNumbers = preserveNumbers;
                rtl.Farsi = isRtlLanguage;
                if (direction == TextDirection.RTL) rtl.ForceFix = true;
                else if (direction == TextDirection.LTR) rtl.ForceFix = false;
            }
            else
            {
                label.isRightToLeftText = direction == TextDirection.RTL || (direction == TextDirection.Auto && isRtlLanguage);
            }
            if (applyLanguageFont && localization != null && !string.IsNullOrEmpty(activeLanguage))
            {
                TMP_FontAsset font;
                IReadOnlyList<TMP_FontAsset> fallbacks;
                if (localization.TryResolveFont(activeLanguage, out font, out fallbacks) && font != null)
                    label.font = font;
            }
            CurrentText = value ?? string.Empty;
            label.text = CurrentText;
            bool rightAligned = direction == TextDirection.RTL || (direction == TextDirection.Auto && isRtlLanguage);
            bool leftAligned = direction == TextDirection.LTR || (direction == TextDirection.Auto && !isRtlLanguage && !string.IsNullOrEmpty(activeLanguage));
            if (rightAligned) label.alignment = TextAlignmentOptions.Right;
            else if (leftAligned) label.alignment = TextAlignmentOptions.Left;
            lastMissingGlyphs.Clear();
            if (diagnoseMissingGlyphs && localization != null && !string.IsNullOrEmpty(activeLanguage) && !string.IsNullOrEmpty(CurrentText))
            {
                List<char> missing = localization.FindMissingGlyphs(activeLanguage, CurrentText);
                if (missing != null && missing.Count > 0)
                {
                    lastMissingGlyphs.AddRange(missing);
                    Debug.LogWarning("[GameKit] LocalizedText '" + key + "' (" + activeLanguage + ") has " + missing.Count + " missing glyph(s); configure the language font fallback chain or TMP Settings fallback fonts.", this);
                }
            }
        }
    }

    /// <summary>
    /// Configurable per-screen/component RTL layout helper: mirrors only the elements that opt in, flips
    /// directional icons/arrows and swaps explicit horizontal Selectable navigation. It never changes
    /// global project UI or text inside elements unless the designer explicitly configures them.
    /// </summary>
    public sealed class UILayoutDirectionController : MonoBehaviour
    {
        [SerializeField] private TextDirection direction = TextDirection.Auto;
        [SerializeField] private RectTransform[] mirroredElements;
        [SerializeField] private RectTransform[] directionalIcons;
        [SerializeField] private Selectable[] navigationControls;
        private LocalizationManager localizationOverride;
        private bool navigationApplied;
        private bool navigationRtl;

        public TextDirection Direction { get { return direction; } set { direction = value; Apply(); } }
        public bool IsRightToLeft { get; private set; }
        public bool Exists { get { return true; } }

        public void Configure(RectTransform[] mirrored, RectTransform[] icons, Selectable[] navigation)
        {
            mirroredElements = mirrored;
            directionalIcons = icons;
            navigationControls = navigation;
            navigationApplied = false;
            Apply();
        }

        private void OnEnable() { Apply(); }

        public void BindLocalizationManager(LocalizationManager manager) { localizationOverride = manager; Apply(); }

        public void Apply() { ApplyForLanguage(null); }

        public void ApplyForLanguage(string languageOverride)
        {
            bool rtl;
            if (direction == TextDirection.RTL) rtl = true;
            else if (direction == TextDirection.LTR) rtl = false;
            else
            {
                string language = languageOverride;
                if (string.IsNullOrEmpty(language))
                {
                    LocalizationManager localization = localizationOverride != null ? localizationOverride : GameKitRuntime.Service<LocalizationManager>();
                    language = localization == null ? null : localization.CurrentLanguage;
                }
                rtl = LocalizationManager.IsRightToLeftLanguage(language);
            }
            IsRightToLeft = rtl;
            Flip(mirroredElements, rtl);
            Flip(directionalIcons, rtl);
            if (navigationControls != null && (!navigationApplied || navigationRtl != rtl))
            {
                // Swap explicit left/right navigation only when entering RTL or leaving it; an initial
                // LTR configuration must keep the authored navigation untouched.
                if (rtl != navigationRtl || !navigationApplied && rtl)
                {
                    for (int i = 0; i < navigationControls.Length; i++)
                    {
                        Selectable selectable = navigationControls[i];
                        if (selectable == null) continue;
                        Navigation navigation = selectable.navigation;
                        if (navigation.mode != Navigation.Mode.Explicit) continue;
                        Selectable left = navigation.selectOnLeft;
                        navigation.selectOnLeft = navigation.selectOnRight;
                        navigation.selectOnRight = left;
                        selectable.navigation = navigation;
                    }
                }
                navigationApplied = true;
                navigationRtl = rtl;
            }
        }

        private static void Flip(RectTransform[] elements, bool rtl)
        {
            if (elements == null) return;
            for (int i = 0; i < elements.Length; i++)
            {
                RectTransform element = elements[i];
                if (element == null) continue;
                Vector3 scale = element.localScale;
                scale.x = rtl ? -Mathf.Abs(scale.x) : Mathf.Abs(scale.x);
                element.localScale = scale;
            }
        }
    }
}
