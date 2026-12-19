#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    [Serializable]
    internal sealed class StageReportData
    {
        public string stage;
        public string title;
        public string executedUtc;
        public int passed;
        public int failed;
        public List<string> failures = new List<string>();
        public List<string> notes = new List<string>();
        public bool adiveryNativeSdkInstalled;
        public bool adiveryDeviceTested;
    }

    /// <summary>Edit Mode check harness: creates a runtime, registers services, records pass/fail and writes JSON reports.</summary>
    internal sealed class StageCheckHarness : IDisposable
    {
        public readonly GameObject root;
        public readonly GameKitRuntime runtime;
        public int Passed;
        public int Failed;
        public readonly List<string> Failures = new List<string>();
        public readonly List<string> Notes = new List<string>();
        private readonly string stage;

        public StageCheckHarness(string stageId, string name)
        {
            stage = stageId;
            root = new GameObject("StageCheck_" + stageId + "_" + name);
            runtime = root.AddComponent<GameKitRuntime>();
        }

        public T Add<T>() where T : GameKitServiceBehaviour
        {
            T service = root.AddComponent<T>();
            runtime.InitializeService(service);
            return service;
        }

        public void Check(string name, bool condition)
        {
            Check(name, condition, null);
        }

        public void Check(string name, bool condition, string detail)
        {
            if (condition) Passed++;
            else { Failed++; Failures.Add(string.IsNullOrEmpty(detail) ? name : name + " | " + detail); Debug.LogWarning("[StageCheck] FAIL: " + stage + " - " + name + (string.IsNullOrEmpty(detail) ? "" : " | " + detail)); }
        }

        public void Note(string note) { if (!string.IsNullOrEmpty(note)) Notes.Add(note); }

        public StageReportData WriteReport(string fileName, string title, bool adiveryNativeSdkInstalled = false, bool adiveryDeviceTested = false)
        {
            StageReportData data = new StageReportData
            {
                stage = stage,
                title = title,
                executedUtc = DateTime.UtcNow.ToString("O"),
                passed = Passed,
                failed = Failed,
                failures = Failures,
                notes = Notes,
                adiveryNativeSdkInstalled = adiveryNativeSdkInstalled,
                adiveryDeviceTested = adiveryDeviceTested
            };
            string directory = "Assets/GameKit/AI";
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
            string path = directory + "/" + fileName;
            File.WriteAllText(path, JsonUtility.ToJson(data, true));
            AssetDatabase.Refresh();
            return data;
        }

        public void Dispose()
        {
            Time.timeScale = 1f;
            TutorialTargetRegistry.Clear();
            if (root != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }

    internal static class StageCheckUtil
    {
        public static T Asset<T>(string path) where T : UnityEngine.Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        public static Reward Coin(long amount) { return new Reward { type = RewardType.Currency, id = "coin", amount = amount }; }
    }
}
#endif
