using System;
using System.IO;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum SaveLoadOutcome { Loaded, LoadedFromBackup, Missing, Corrupt, UnsupportedVersion }

    /// <summary>Safe read/write for save files. Keeps one backup of the last valid save and survives interrupted writes.</summary>
    public static class SaveFileStore
    {
        public static string BackupPath(string path) { return path + ".bak"; }
        public static string TempPath(string path) { return path + ".tmp"; }

        public static void Write(string path, SaveEnvelope envelope)
        {
            if (path == null) throw new ArgumentNullException("path");
            if (envelope == null) throw new ArgumentNullException("envelope");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            envelope.integrity = string.Empty;
            envelope.integrity = SaveSystem.ComputeIntegrityHash(JsonUtility.ToJson(envelope));
            string json = JsonUtility.ToJson(envelope, true);
            string temporary = TempPath(path);
            File.WriteAllText(temporary, json);
            if (File.Exists(path))
            {
                string backup = BackupPath(path);
                try
                {
                    File.Replace(temporary, path, backup);
                }
                catch (IOException)
                {
                    File.Copy(path, backup, true);
                    File.Delete(path);
                    File.Move(temporary, path);
                }
            }
            else
            {
                File.Move(temporary, path);
            }
        }

        public static SaveLoadOutcome TryRead(string path, int currentVersion, out SaveEnvelope envelope, out string message)
        {
            envelope = null;
            message = string.Empty;
            if (path == null) { message = "Save path is empty."; return SaveLoadOutcome.Missing; }

            bool mainExists = File.Exists(path);
            bool backupExists = File.Exists(BackupPath(path));
            if (!mainExists && !backupExists) { message = "No save file exists."; return SaveLoadOutcome.Missing; }

            string error = string.Empty;
            if (mainExists)
            {
                SaveLoadOutcome outcome = ReadFile(path, currentVersion, out envelope, out error);
                if (outcome == SaveLoadOutcome.Loaded) { message = "Save loaded."; return outcome; }
                if (outcome == SaveLoadOutcome.UnsupportedVersion) { message = error; return outcome; }
            }

            if (backupExists)
            {
                string backupError;
                SaveLoadOutcome backupOutcome = ReadFile(BackupPath(path), currentVersion, out envelope, out backupError);
                if (backupOutcome == SaveLoadOutcome.Loaded)
                {
                    message = string.IsNullOrEmpty(error)
                        ? "Save loaded from backup."
                        : "Main save was unreadable (" + error + "). Loaded the last valid backup.";
                    return SaveLoadOutcome.LoadedFromBackup;
                }
                if (backupOutcome == SaveLoadOutcome.UnsupportedVersion)
                {
                    message = "Backup save uses a newer format: " + backupError;
                    return SaveLoadOutcome.UnsupportedVersion;
                }
                message = "Save file and backup are corrupt. Default values are used. " + error + " Backup: " + backupError;
                return SaveLoadOutcome.Corrupt;
            }

            message = "Save file is corrupt and no backup exists. Default values are used. " + error;
            return SaveLoadOutcome.Corrupt;
        }

        private static SaveLoadOutcome ReadFile(string path, int currentVersion, out SaveEnvelope envelope, out string error)
        {
            envelope = null;
            error = string.Empty;
            string text;
            try { text = File.ReadAllText(path); }
            catch (Exception exception) { error = "Read failed: " + exception.Message; return SaveLoadOutcome.Corrupt; }
            if (string.IsNullOrWhiteSpace(text)) { error = "File is empty."; return SaveLoadOutcome.Corrupt; }

            SaveEnvelope parsed;
            try { parsed = JsonUtility.FromJson<SaveEnvelope>(text); }
            catch (Exception exception) { error = "JSON parse failed: " + exception.Message; return SaveLoadOutcome.Corrupt; }
            if (parsed == null || parsed.chunks == null) { error = "Envelope is incomplete."; return SaveLoadOutcome.Corrupt; }

            if (!string.IsNullOrEmpty(parsed.integrity))
            {
                string expected = parsed.integrity;
                parsed.integrity = string.Empty;
                string actual = SaveSystem.ComputeIntegrityHash(JsonUtility.ToJson(parsed));
                if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                {
                    error = "Integrity check failed.";
                    return SaveLoadOutcome.Corrupt;
                }
                parsed.integrity = expected;
            }
            else if (parsed.formatVersion <= 0)
            {
                // Legacy files written before versioning have no formatVersion field.
                parsed.formatVersion = 1;
            }

            if (parsed.formatVersion > currentVersion)
            {
                error = "Save format " + parsed.formatVersion + " is newer than supported format " + currentVersion + ".";
                return SaveLoadOutcome.UnsupportedVersion;
            }

            envelope = parsed;
            return SaveLoadOutcome.Loaded;
        }
    }
}
