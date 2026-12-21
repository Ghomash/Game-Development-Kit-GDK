#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor.AssetIntelligenceStudio
{
    [Serializable] public sealed class ScanScope
    {
        public string name = "Default";
        public List<string> includes = new List<string>();
        public List<string> excludes = new List<string>();
    }

    [Serializable] public sealed class DiscoveryRecord
    {
        public string objectKey, guid, localId, path, name, unityType, category, extension, dependencyHash;
        public bool subAsset, active;
        public long fileBytes;
        public int width, height, audioChannels, audioFrequency;
        public float audioSeconds, animationSeconds;
        public string availability = "discovered";
        public List<string> roles = new List<string>(), components = new List<string>(), dependencies = new List<string>();
    }

    [Serializable] public sealed class ScanIssue
    {
        public string path, message;
    }

    [Serializable] public sealed class DiscoveryState
    {
        public int schemaVersion = 1;
        public List<ScanScope> scopes = new List<ScanScope> { new ScanScope() };
        public int activeScope;
        public string lastScanUtc = "", lastScopeSignature = "";
        public List<DiscoveryRecord> records = new List<DiscoveryRecord>();
        public List<string> selectedKeys = new List<string>();
        public List<ScanIssue> issues = new List<ScanIssue>();
        public int scannedPaths, reusedPaths;
    }

    public static class DiscoveryScopePolicy
    {
        // Generated evidence is not a source asset. GDK/Assets and GDK/Plugins remain selectable.
        public static readonly string[] Reserved = { "Assets/GDKGenerated", "Assets/GameKit/AI" };
        public static bool Within(string path, string folder) =>
            !string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(folder) &&
            (path == folder || path.StartsWith(folder + "/", StringComparison.Ordinal));
        public static bool ValidSyntax(string path) =>
            !string.IsNullOrEmpty(path) && Within(path, "Assets") &&
            !path.Contains("\\") && !path.Split('/').Any(s => s == "" || s == "." || s == "..");
        public static bool Allows(ScanScope scope, string path) =>
            ValidSyntax(path) && scope.includes.Any(x => ValidSyntax(x) && Within(path, x)) &&
            !scope.excludes.Any(x => Within(path, x)) && !Reserved.Any(x => Within(path, x));
        public static string Signature(ScanScope scope) =>
            JsonUtility.ToJson(new ScanScope { name = "",
                includes = scope.includes.Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList(),
                excludes = scope.excludes.Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList() });
        public static void Validate(ScanScope scope)
        {
            if (scope.includes.Count == 0) throw new InvalidOperationException("Select at least one folder.");
            foreach (var path in scope.includes.Concat(scope.excludes))
                if (!ValidSyntax(path) || !AssetDatabase.IsValidFolder(path))
                    throw new InvalidOperationException("Folder no longer exists or is invalid: " + path);
            if (!scope.includes.Any(p => Allows(scope, p)))
                throw new InvalidOperationException("All included roots are excluded or reserved.");
        }
    }

    public static class DiscoveryStore
    {
        // Inside project, outside Assets: no importer loop and no build inclusion.
        public static string FilePath => Path.Combine(Directory.GetParent(Application.dataPath).FullName,
            "ProjectSettings", "GDK", "AssetIntelligence", "discovery.json");
        public static DiscoveryState Load()
        {
            if (!File.Exists(FilePath)) return new DiscoveryState();
            var state = JsonUtility.FromJson<DiscoveryState>(File.ReadAllText(FilePath));
            if (state == null || state.schemaVersion != 1 || state.scopes == null || state.scopes.Count == 0 ||
                state.records == null || state.selectedKeys == null || state.issues == null ||
                state.activeScope < 0 || state.activeScope >= state.scopes.Count ||
                state.scopes.Any(s => s == null || s.includes == null || s.excludes == null) ||
                state.records.Any(r => r == null || string.IsNullOrEmpty(r.objectKey) || string.IsNullOrEmpty(r.path) ||
                    r.roles == null || r.components == null || r.dependencies == null) ||
                state.records.Select(r => r.objectKey).Distinct().Count() != state.records.Count)
                throw new InvalidDataException("Invalid or unsupported discovery catalog. Existing file was not overwritten.");
            return state;
        }
        public static void Save(DiscoveryState state)
        {
            var path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                File.WriteAllText(temp, JsonUtility.ToJson(state, true));
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static DiscoveryState Copy(DiscoveryState state) => JsonUtility.FromJson<DiscoveryState>(JsonUtility.ToJson(state));
    }
}
#endif
