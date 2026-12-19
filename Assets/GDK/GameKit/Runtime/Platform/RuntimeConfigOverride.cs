using System;
using System.Collections.Generic;
using System.Globalization;

namespace Ghomash.GameKit
{
    public sealed class RuntimeConfigOverride : GameKitServiceBehaviour
    {
        private readonly Dictionary<string, string> values = new Dictionary<string, string>();
        public void Set(string key, string value) { if (!string.IsNullOrEmpty(key)) values[key] = value; }
        public bool TryGet(string key, out string value) { return values.TryGetValue(key, out value); }
        public bool Has(string key) { return !string.IsNullOrEmpty(key) && values.ContainsKey(key); }
        public bool Remove(string key) { return !string.IsNullOrEmpty(key) && values.Remove(key); }
        public bool TryGetInt(string key, out int value)
        {
            value = 0;
            string raw;
            return values.TryGetValue(key, out raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }
        public bool TryGetFloat(string key, out float value)
        {
            value = 0f;
            string raw;
            return values.TryGetValue(key, out raw) && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
        public bool TryGetBool(string key, out bool value)
        {
            string raw;
            if (!values.TryGetValue(key, out raw)) { value = false; return false; }
            if (bool.TryParse(raw, out value)) return true;
            if (raw == "1") { value = true; return true; }
            if (raw == "0") { value = false; return true; }
            return false;
        }
        public void Clear() { values.Clear(); }
    }
}
