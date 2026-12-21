#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Edit Mode checks for the save layer. Run from Ghomash/GameKit/Checks/Run Save Checks.</summary>
    public static class GameKitSaveChecks
    {
        private const string ReportPath = "Assets/GameKit/AI/SaveChecksReport.json";

        [Serializable]
        public sealed class Report
        {
            public string generatedAtUtc;
            public int passed;
            public int failed;
            public string[] results;
        }

        [MenuItem("Ghomash/GDK/QA & Validation/Gameplay/Run Save Checks")]
        public static void RunMenu()
        {
            Report report = Run();
            Debug.Log("[GameKit][SaveChecks] passed=" + report.passed + " failed=" + report.failed);
        }

        public static Report Run()
        {
            string folder = Path.Combine(Application.temporaryCachePath, "gdk_save_checks_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var results = new System.Collections.Generic.List<string>();
            int passed = 0;
            int failed = 0;
            Action<string, bool, string> check = delegate(string name, bool ok, string detail)
            {
                if (ok) passed++; else failed++;
                results.Add((ok ? "PASS " : "FAIL ") + name + " | " + detail);
            };
            try
            {
                // 1. First run: no file at all.
                string path = Path.Combine(folder, "slot_0.json");
                SaveEnvelope envelope;
                string message;
                SaveLoadOutcome outcome = SaveFileStore.TryRead(path, SaveSystem.CurrentFormatVersion, out envelope, out message);
                check("first_run_missing", outcome == SaveLoadOutcome.Missing && envelope == null, outcome + ": " + message);
                check("first_run_message", !string.IsNullOrEmpty(message), message);

                // 2. Save and load round trip.
                SaveEnvelope first = Build(1, "currency", "{\"balances\":[{\"id\":\"coin\",\"amount\":500}]}");
                SaveFileStore.Write(path, first);
                outcome = SaveFileStore.TryRead(path, SaveSystem.CurrentFormatVersion, out envelope, out message);
                check("round_trip", outcome == SaveLoadOutcome.Loaded && envelope.chunks.Count == 1 && envelope.chunks[0].json == first.chunks[0].json, outcome + ": " + message);

                // 3. Second save keeps the previous valid save as backup.
                SaveEnvelope second = Build(1, "currency", "{\"balances\":[{\"id\":\"coin\",\"amount\":900}]}");
                SaveFileStore.Write(path, second);
                bool backupExists = File.Exists(SaveFileStore.BackupPath(path));
                SaveLoadOutcome backupOutcome = SaveFileStore.TryRead(SaveFileStore.BackupPath(path), SaveSystem.CurrentFormatVersion, out envelope, out message);
                check("backup_written", backupExists && backupOutcome == SaveLoadOutcome.Loaded && envelope.chunks[0].json.Contains("500"), backupOutcome + " backupExists=" + backupExists);

                // 4. Interrupted write leaves the valid main file intact.
                string temp = SaveFileStore.TempPath(path);
                File.WriteAllText(temp, "{ broken partial write");
                outcome = SaveFileStore.TryRead(path, SaveSystem.CurrentFormatVersion, out envelope, out message);
                check("partial_temp_ignored", outcome == SaveLoadOutcome.Loaded && envelope.chunks[0].json.Contains("900"), outcome + ": " + message);
                File.Delete(temp);

                // 5. Corrupt main file falls back to the backup.
                File.WriteAllText(path, "{ this is not valid json");
                outcome = SaveFileStore.TryRead(path, SaveSystem.CurrentFormatVersion, out envelope, out message);
                check("corrupt_main_uses_backup", outcome == SaveLoadOutcome.LoadedFromBackup && envelope.chunks[0].json.Contains("500"), outcome + ": " + message);

                // 6. Tampered main file (integrity) also falls back to the backup.
                SaveFileStore.Write(path, Build(1, "currency", "{\"balances\":[{\"id\":\"coin\",\"amount\":5}]}"));
                var tampered = Build(1, "currency", "{\"balances\":[{\"id\":\"coin\",\"amount\":1}]}");
                SaveFileStore.Write(path, tampered);
                string tamperedText = File.ReadAllText(path).Replace("amount\\\":1", "amount\\\":999999");
                File.WriteAllText(path, tamperedText);
                outcome = SaveFileStore.TryRead(path, SaveSystem.CurrentFormatVersion, out envelope, out message);
                check("tampered_main_uses_backup", outcome == SaveLoadOutcome.LoadedFromBackup, outcome + ": " + message);

                // 7. Both files corrupt: report a clear message, do not load.
                File.WriteAllText(path, "garbage");
                File.WriteAllText(SaveFileStore.BackupPath(path), "garbage");
                outcome = SaveFileStore.TryRead(path, SaveSystem.CurrentFormatVersion, out envelope, out message);
                check("both_corrupt_reports", outcome == SaveLoadOutcome.Corrupt && envelope == null && message.Contains("corrupt"), outcome + ": " + message);

                // 8. Legacy save without integrity field still loads.
                string legacyPath = Path.Combine(folder, "slot_legacy.json");
                File.WriteAllText(legacyPath, "{\"formatVersion\":1,\"slot\":1,\"savedAtUtc\":\"2025-01-01T00:00:00.0000000Z\",\"chunks\":[{\"key\":\"currency\",\"json\":\"{}\"}]}");
                outcome = SaveFileStore.TryRead(legacyPath, SaveSystem.CurrentFormatVersion, out envelope, out message);
                check("legacy_without_integrity_loads", outcome == SaveLoadOutcome.Loaded && envelope.chunks.Count == 1, outcome + ": " + message);

                // 9. Older format version is migrated by the registry up to the current version.
                string oldPath = Path.Combine(folder, "slot_old.json");
                File.WriteAllText(oldPath, "{\"formatVersion\":0,\"slot\":2,\"chunks\":[{\"key\":\"currency\",\"json\":\"{}\"}]}");
                outcome = SaveFileStore.TryRead(oldPath, SaveSystem.CurrentFormatVersion, out envelope, out message);
                SaveMigrationRegistry.Apply(envelope, SaveSystem.CurrentFormatVersion);
                check("old_version_reaches_current", outcome == SaveLoadOutcome.Loaded && envelope.formatVersion == SaveSystem.CurrentFormatVersion, outcome + ": version=" + (envelope == null ? -1 : envelope.formatVersion));

                // 10. A save from a newer game version is refused, not overwritten.
                string futurePath = Path.Combine(folder, "slot_future.json");
                File.WriteAllText(futurePath, "{\"formatVersion\":99,\"slot\":3,\"chunks\":[]}");
                outcome = SaveFileStore.TryRead(futurePath, SaveSystem.CurrentFormatVersion, out envelope, out message);
                check("future_version_refused", outcome == SaveLoadOutcome.UnsupportedVersion && envelope == null, outcome + ": " + message);
            }
            finally
            {
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (IOException) { }
            }
            Report report = new Report { generatedAtUtc = DateTime.UtcNow.ToString("O"), passed = passed, failed = failed, results = results.ToArray() };
            try
            {
                if (!AssetDatabase.IsValidFolder("Assets/GameKit")) AssetDatabase.CreateFolder("Assets", "GameKit");
                if (!AssetDatabase.IsValidFolder("Assets/GameKit/AI")) AssetDatabase.CreateFolder("Assets/GameKit", "AI");
                File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
                AssetDatabase.ImportAsset(ReportPath);
            }
            catch (Exception exception) { Debug.LogWarning("[GameKit][SaveChecks] Could not write report: " + exception.Message); }
            return report;
        }

        private static SaveEnvelope Build(int version, string key, string json)
        {
            var envelope = new SaveEnvelope { formatVersion = version, slot = 0, savedAtUtc = DateTime.UtcNow.ToString("O") };
            envelope.chunks.Add(new SaveChunk { key = key, json = json });
            return envelope;
        }
    }
}
#endif
