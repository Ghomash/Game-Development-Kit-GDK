using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public class SaveChunk
    {
        public string key;
        public string json;
    }

    [Serializable]
    public class SaveEnvelope
    {
        public int formatVersion = 1;
        public int slot;
        public string savedAtUtc;
        public string integrity;
        public List<SaveChunk> chunks = new List<SaveChunk>();
    }

    public sealed class SaveSystem : GameKitServiceBehaviour
    {
        public const int CurrentFormatVersion = 1;
        [SerializeField] private int defaultSlot;
        public int ActiveSlot { get; private set; }
        public event Action<int> Saved;
        public event Action<int> Loaded;
        internal static Action<int> TestFailBeforeWrite;

        public override void Initialize(GameKitRuntime runtime)
        {
            base.Initialize(runtime);
            ActiveSlot = defaultSlot;
        }

        public SaveLoadOutcome LastLoadOutcome { get; private set; }
        public string LastLoadMessage { get; private set; }
        public event Action<SaveLoadOutcome, string> LoadReported;

        public void SetActiveSlot(int slot)
        {
            if (slot < 0) throw new ArgumentOutOfRangeException("slot");
            ActiveSlot = slot;
        }

        public void Save() { SaveSlot(ActiveSlot); }

        public void SaveSlot(int slot)
        {
            if (slot < 0) throw new ArgumentOutOfRangeException("slot");
            SaveEnvelope envelope = new SaveEnvelope();
            envelope.formatVersion = CurrentFormatVersion;
            envelope.slot = slot;
            envelope.savedAtUtc = DateTime.UtcNow.ToString("O");
            if (Runtime != null)
            {
                for (int i = 0; i < Runtime.SaveParticipants.Count; i++)
                {
                    IGameKitSaveParticipant participant = Runtime.SaveParticipants[i];
                    if (participant == null || string.IsNullOrEmpty(participant.SaveKey)) continue;
                    envelope.chunks.Add(new SaveChunk { key = participant.SaveKey, json = participant.CaptureJson() });
                }
            }
            if (TestFailBeforeWrite != null) TestFailBeforeWrite(slot);
            Directory.CreateDirectory(Application.persistentDataPath);
            string path = GetPath(slot);
            SaveFileStore.Write(path, envelope);
            ActiveSlot = slot;
            if (Saved != null) Saved(slot);
        }

        public bool Load() { return LoadSlot(ActiveSlot); }

        public bool LoadSlot(int slot)
        {
            if (slot < 0) { Report(SaveLoadOutcome.Missing, "Slot must be zero or higher."); return false; }
            string path = GetPath(slot);
            SaveEnvelope envelope;
            string message;
            SaveLoadOutcome outcome = SaveFileStore.TryRead(path, CurrentFormatVersion, out envelope, out message);
            LastLoadOutcome = outcome;
            LastLoadMessage = message;
            if (outcome != SaveLoadOutcome.Loaded && outcome != SaveLoadOutcome.LoadedFromBackup)
            {
                if (outcome == SaveLoadOutcome.Corrupt) Debug.LogWarning("[GameKit] " + message);
                Report(outcome, message);
                return false;
            }
            SaveMigrationRegistry.Apply(envelope, CurrentFormatVersion);
            MigrateLegacyChunks(envelope);
            if (Runtime != null && envelope.chunks != null)
            {
                // Two-phase load: every validated participant is checked first. No chunk is restored
                // when any validation fails, so live state is never partially overwritten.
                for (int i = 0; i < envelope.chunks.Count; i++)
                {
                    SaveChunk chunk = envelope.chunks[i];
                    if (chunk == null || string.IsNullOrEmpty(chunk.key)) continue;
                    IGameKitSaveParticipant participant = FindParticipant(chunk.key);
                    IGameKitValidatedSaveParticipant validated = participant as IGameKitValidatedSaveParticipant;
                    if (validated == null) continue;
                    string validationError;
                    bool valid;
                    try { valid = validated.ValidateSavedJson(chunk.json, out validationError); }
                    catch (Exception exception) { valid = false; validationError = exception.Message; }
                    if (!valid)
                    {
                        LastLoadOutcome = SaveLoadOutcome.Corrupt;
                        LastLoadMessage = "Save validation failed for chunk '" + chunk.key + "': " + (validationError ?? "unknown error") + ".";
                        Report(LastLoadOutcome, LastLoadMessage);
                        return false;
                    }
                }

                for (int i = 0; i < envelope.chunks.Count; i++)
                {
                    SaveChunk chunk = envelope.chunks[i];
                    if (chunk == null || string.IsNullOrEmpty(chunk.key)) continue;
                    IGameKitSaveParticipant participant = FindParticipant(chunk.key);
                    if (participant != null) participant.RestoreJson(chunk.json);
                }
            }
            ActiveSlot = slot;
            if (outcome == SaveLoadOutcome.LoadedFromBackup) Debug.LogWarning("[GameKit] " + message);
            Report(outcome, message);
            if (Loaded != null) Loaded(slot);
            return true;
        }

        private IGameKitSaveParticipant FindParticipant(string key)
        {
            if (Runtime == null || string.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < Runtime.SaveParticipants.Count; i++)
            {
                IGameKitSaveParticipant participant = Runtime.SaveParticipants[i];
                if (participant != null && participant.SaveKey == key) return participant;
            }
            return null;
        }

        /// <summary>Migrates the legacy 'xp' chunk written by pre-Stage-8 versions into the 'progression' chunk.</summary>
        public static bool MigrateLegacyChunks(SaveEnvelope envelope)
        {
            if (envelope == null || envelope.chunks == null) return false;
            SaveChunk xpChunk = null;
            bool hasProgression = false;
            for (int i = 0; i < envelope.chunks.Count; i++)
            {
                SaveChunk chunk = envelope.chunks[i];
                if (chunk == null) continue;
                if (chunk.key == ProgressionSystem.Key) hasProgression = true;
                if (chunk.key == XpSystem.Key) xpChunk = chunk;
            }
            if (xpChunk == null) return false;
            if (!hasProgression)
            {
                string migratedJson;
                string migrationError;
                if (ProgressionSystem.TryMigrateLegacyXpJson(xpChunk.json, out migratedJson, out migrationError))
                {
                    envelope.chunks.Add(new SaveChunk { key = ProgressionSystem.Key, json = migratedJson });
                }
                else
                {
                    Debug.LogWarning("[GameKit] Legacy XP chunk could not be migrated: " + migrationError);
                }
            }
            envelope.chunks.Remove(xpChunk);
            return true;
        }

        private void Report(SaveLoadOutcome outcome, string message)
        {
            if (LoadReported != null) LoadReported(outcome, message);
        }

        public bool HasBackup(int slot)
        {
            return slot >= 0 && File.Exists(SaveFileStore.BackupPath(GetPath(slot)));
        }

        public bool HasSave(int slot)
        {
            return slot >= 0 && File.Exists(GetPath(slot));
        }

        public void DeleteSlot(int slot)
        {
            if (slot < 0) return;
            string path = GetPath(slot);
            if (File.Exists(path)) File.Delete(path);
            string backup = SaveFileStore.BackupPath(path);
            if (File.Exists(backup)) File.Delete(backup);
            string temporary = SaveFileStore.TempPath(path);
            if (File.Exists(temporary)) File.Delete(temporary);
        }

        public string GetPath(int slot)
        {
            return Path.Combine(Application.persistentDataPath, "gamekit_slot_" + slot + ".json");
        }

        public static string ComputeIntegrityHash(string json)
        {
            if (json == null) json = string.Empty;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(json));
                StringBuilder builder = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++) builder.Append(bytes[i].ToString("x2"));
                return builder.ToString();
            }
        }
    }
}
