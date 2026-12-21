#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace PeakRallyTaskManagerV6
{
    public enum TaskPatchKind { Modify, Create }
    public enum TaskPatchRisk { Low, Medium, High }
    public enum TaskPatchStatus { Draft, Approved, Executed, Rejected, RolledBack, Failed }

    [Serializable]
    public class TaskFilePatch
    {
        public string id = Guid.NewGuid().ToString("N");
        public string relativePath = "";
        public TaskPatchKind kind = TaskPatchKind.Modify;
        public TaskPatchRisk risk = TaskPatchRisk.Medium;
        public string rationale = "";
        public string expectedResult = "";
        public string proposedContent = "";
        public string originalContent = "";
        public string originalSha256 = "";
        public bool approved;
        public TaskPatchStatus status = TaskPatchStatus.Draft;
        public string error = "";
        public string backupPath = "";
        public string executedSha256 = "";
    }

    [Serializable]
    public class TaskExecutionProposal
    {
        public int schemaVersion = 1;
        public string proposalId = Guid.NewGuid().ToString("N");
        public string taskId = "";
        public string planId = "";
        public string createdAtUtc = DateTime.UtcNow.ToString("o");
        public string status = "Draft";
        public List<TaskFilePatch> patches = new List<TaskFilePatch>();
        public List<string> warnings = new List<string>();
    }

    [Serializable]
    public class TaskPatchResponse
    {
        public TaskFilePatch[] patches;
        public string summary;
        public string riskNotes;
    }

    [Serializable]
    internal class TaskPatchChatRequest
    {
        public string model;
        public float temperature = 0.1f;
        public TaskPatchChatMessage[] messages;
        public TaskPatchResponseFormat response_format = new TaskPatchResponseFormat();
    }

    [Serializable]
    internal class TaskPatchResponseFormat
    {
        public string type = "json_object";
    }

    [Serializable]
    internal class TaskPatchChatMessage
    {
        public string role;
        public string content;
    }

    [Serializable]
    internal class TaskPatchChatEnvelope
    {
        public TaskPatchChatChoice[] choices;
        public TaskPatchChatError error;
    }

    [Serializable]
    internal class TaskPatchChatChoice { public TaskPatchChatMessage message; }
    [Serializable]
    internal class TaskPatchChatError { public string message; }

    public interface IGdkTaskExecutionProvider
    {
        string ProviderName { get; }
        bool IsConfigured { get; }
        void GeneratePatches(string taskId, Action<TaskPatchResponse, string> completed);
    }

    /// <summary>OpenAI-compatible patch generator. It proposes complete text-file contents; it never writes files.</summary>
    public sealed class OpenAICompatibleTaskExecutionProvider : IGdkTaskExecutionProvider
    {
        public string ProviderName => "OpenAI-compatible Patch Generator";
        public bool IsConfigured => TaskAISettings.IsConfigured;

        public void GeneratePatches(string taskId, Action<TaskPatchResponse, string> completed)
        {
            var task = TaskRepository.GetTask(taskId);
            var plan = TaskAIPlanRepository.Load(taskId);
            if (task == null || plan == null || plan.analysis == null)
            {
                completed?.Invoke(null, "Task or AI draft plan was not found.");
                return;
            }

            string context = TaskContextBuilder.BuildText(taskId, TaskAISettings.MaxContextCharacters);
            string planJson = JsonUtility.ToJson(plan.analysis, true);
            string system =
                "You are a Unity project code-change planner. Return ONLY JSON: " +
                "{\"summary\":\"...\",\"riskNotes\":\"...\",\"patches\":[{\"relativePath\":\"Assets/path/file.cs\",\"kind\":\"Modify|Create\",\"risk\":\"Low|Medium|High\",\"rationale\":\"...\",\"expectedResult\":\"...\",\"proposedContent\":\"FULL COMPLETE FILE CONTENT\"}]}. " +
                "Only propose complete text file contents. Never propose binary assets, scenes, prefabs, deletion, package files, project settings, credentials, generated folders, Library, Temp, obj, or files outside Assets. " +
                "Allowed extensions: .cs, .json, .txt, .asmdef, .shader, .compute, .uss, .uxml. " +
                "Do not claim a file was changed. Do not invent existing source content; use attached text content in the context. " +
                "If context is insufficient, return an empty patches array and explain in summary. Keep each patch focused.";

            var body = new TaskPatchChatRequest
            {
                model = TaskAISettings.Model,
                messages = new[]
                {
                    new TaskPatchChatMessage { role = "system", content = system },
                    new TaskPatchChatMessage { role = "user", content = "Task context:\n" + context + "\n\nApproved planning has NOT yet happened; this is only a proposal request. Current draft plan:\n" + planJson }
                }
            };

            var web = new UnityWebRequest(TaskAISettings.Endpoint.Trim(), "POST");
            web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
            web.downloadHandler = new DownloadHandlerBuffer();
            web.SetRequestHeader("Content-Type", "application/json");
            web.SetRequestHeader("Authorization", "Bearer " + TaskAISettings.ApiKey);
            web.timeout = 180;
            var op = web.SendWebRequest();
            op.completed += _ =>
            {
                try
                {
                    if (web.result != UnityWebRequest.Result.Success)
                    {
                        completed?.Invoke(null, "Patch generation failed (" + web.responseCode + "): " + web.error + " " + web.downloadHandler?.text);
                        return;
                    }
                    var envelope = JsonUtility.FromJson<TaskPatchChatEnvelope>(web.downloadHandler.text);
                    var content = envelope?.choices != null && envelope.choices.Length > 0 ? envelope.choices[0]?.message?.content : null;
                    var parsed = JsonUtility.FromJson<TaskPatchResponse>(StripFence(content));
                    if (parsed == null) { completed?.Invoke(null, "AI returned invalid patch JSON."); return; }
                    parsed.patches ??= new TaskFilePatch[0];
                    completed?.Invoke(parsed, null);
                }
                catch (Exception ex) { completed?.Invoke(null, ex.Message); }
                finally { web.Dispose(); }
            };
        }

        private static string StripFence(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "{}";
            var s = value.Trim();
            if (!s.StartsWith("```")) return s;
            int first = s.IndexOf('\n');
            int last = s.LastIndexOf("```", StringComparison.Ordinal);
            return first >= 0 && last > first ? s.Substring(first + 1, last - first - 1).Trim() : s;
        }
    }

    public static class TaskExecutionProviderRegistry
    {
        private static IGdkTaskExecutionProvider custom;
        private static readonly IGdkTaskExecutionProvider fallback = new OpenAICompatibleTaskExecutionProvider();
        public static IGdkTaskExecutionProvider Current => custom ?? fallback;
        public static void Register(IGdkTaskExecutionProvider provider) { custom = provider; }
        public static void Unregister(IGdkTaskExecutionProvider provider) { if (ReferenceEquals(custom, provider)) custom = null; }
    }

    public static class TaskExecutionRepository
    {
        private static string Root => Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), ".gdk", "TaskManager", "execution");
        private static string SafeFile(string taskId) => Path.Combine(Root, taskId + ".json");

        public static bool Save(TaskExecutionProposal proposal)
        {
            if (proposal == null || !SafeId(proposal.taskId)) return false;
            try
            {
                Directory.CreateDirectory(Root);
                string path = SafeFile(proposal.taskId), temp = path + ".tmp", backup = path + ".bak";
                File.WriteAllText(temp, JsonUtility.ToJson(proposal, true));
                if (File.Exists(path))
                {
                    try { File.Replace(temp, path, backup); }
                    catch { File.Copy(path, backup, true); File.Copy(temp, path, true); File.Delete(temp); }
                }
                else File.Move(temp, path);
                return true;
            }
            catch (Exception ex) { Debug.LogError("[GDK Execution] Save failed: " + ex); return false; }
        }

        public static TaskExecutionProposal Load(string taskId)
        {
            if (!SafeId(taskId)) return null;
            string path = SafeFile(taskId);
            if (!File.Exists(path)) return null;
            try { return JsonUtility.FromJson<TaskExecutionProposal>(File.ReadAllText(path)); }
            catch (Exception ex) { Debug.LogWarning("[GDK Execution] Load failed: " + ex.Message); return null; }
        }

        private static bool SafeId(string id) => !string.IsNullOrWhiteSpace(id) &&
            id.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !id.Contains("..") &&
            !id.Contains("/") && !id.Contains("\\");
    }

    public static class TaskExecutionSafetyPolicy
    {
        public static bool IsAuthorizedForTask(string taskId, TaskFilePatch patch, out string error)
        {
            error = "";
            var task = TaskRepository.GetTask(taskId);
            if (task == null) { error = "Task was not found."; return false; }
            string target = (patch.relativePath ?? "").Replace('\\', '/');
            var editable = (task.attachments ?? new List<TaskAttachment>())
                .Where(a => a != null && a.permission == TaskAttachmentPermission.Editable &&
                    a.role == TaskAttachmentRole.Editable)
                .Select(a =>
                {
                    string assetPath = !string.IsNullOrEmpty(a.assetGuid) ? AssetDatabase.GUIDToAssetPath(a.assetGuid) : a.assetPath;
                    return (assetPath ?? "").Replace('\\', '/');
                })
                .Where(p => !string.IsNullOrWhiteSpace(p)).ToList();

            bool authorized = patch.kind == TaskPatchKind.Modify
                ? editable.Any(p => string.Equals(p, target, StringComparison.OrdinalIgnoreCase))
                : editable.Any(p => string.Equals(Path.GetDirectoryName(p)?.Replace('\\', '/'),
                    Path.GetDirectoryName(target)?.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase));

            if (!authorized)
                error = patch.kind == TaskPatchKind.Modify
                    ? "This file is not attached to the Task with both Role=Editable and Permission=Editable."
                    : "New files may only be created in the same folder as an Editable attachment.";
            return authorized;
        }

        private static readonly HashSet<string> AllowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".cs", ".json", ".txt", ".asmdef", ".shader", ".compute", ".uss", ".uxml" };

        public static bool Validate(TaskFilePatch patch, out string error)
        {
            error = "";
            if (patch == null) { error = "Patch is null."; return false; }
            string path = (patch.relativePath ?? "").Replace('\\', '/').Trim();
            if (string.IsNullOrWhiteSpace(path)) { error = "Path is empty."; return false; }
            if (Path.IsPathRooted(path) || path.Contains(":") || path.StartsWith("/") || path.Contains(".."))
            { error = "Absolute paths and traversal segments are forbidden."; return false; }
            if (!path.StartsWith("Assets/", StringComparison.Ordinal))
            { error = "Only paths inside Assets/ are allowed."; return false; }
            string[] segments = path.Split('/');
            if (segments.Any(x => string.IsNullOrWhiteSpace(x) || x.Equals("Library", StringComparison.OrdinalIgnoreCase) ||
                x.Equals("Temp", StringComparison.OrdinalIgnoreCase) || x.Equals("obj", StringComparison.OrdinalIgnoreCase) ||
                x.Equals(".git", StringComparison.OrdinalIgnoreCase) || x.Equals("Packages", StringComparison.OrdinalIgnoreCase)))
            { error = "The target path contains a protected directory."; return false; }
            if (!AllowedExtensions.Contains(Path.GetExtension(path)))
            { error = "This file type is not supported for automated text patching."; return false; }
            if (patch.kind == TaskPatchKind.Create && File.Exists(Absolute(path)))
            { error = "Create operation refused because the target file already exists."; return false; }
            if (patch.kind == TaskPatchKind.Modify && !File.Exists(Absolute(path)))
            { error = "Modify operation refused because the target file does not exist."; return false; }
            if (string.IsNullOrEmpty(patch.proposedContent)) { error = "Proposed content is empty."; return false; }
            if (patch.proposedContent.Length > 500000) { error = "Patch exceeds the 500 KB safety limit."; return false; }
            return true;
        }

        public static string Absolute(string relativePath)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }

    public static class TaskExecutionDiff
    {
        public static string Create(string original, string proposed, int maxLines = 600)
        {
            var a = (original ?? "").Replace("\r\n", "\n").Split('\n');
            var b = (proposed ?? "").Replace("\r\n", "\n").Split('\n');
            if (a.Length * (long)b.Length > 250000)
                return "Diff omitted: file is too large for inline comparison. Review the complete before/after content.";
            int n = a.Length, m = b.Length;
            var lcs = new int[n + 1, m + 1];
            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                    lcs[i, j] = a[i] == b[j] ? 1 + lcs[i + 1, j + 1] : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            var sb = new StringBuilder();
            int x = 0, y = 0, lines = 0;
            while (x < n || y < m)
            {
                if (x < n && y < m && a[x] == b[y]) { sb.AppendLine("  " + a[x]); x++; y++; }
                else if (y < m && (x == n || lcs[x, y + 1] >= lcs[x + 1, y])) { sb.AppendLine("+ " + b[y++]); }
                else { sb.AppendLine("- " + a[x++]); }
                if (++lines >= maxLines) { sb.AppendLine("… diff truncated …"); break; }
            }
            return sb.ToString();
        }
    }

    public static class TaskExecutionEngine
    {
        private static string BackupRoot => Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), ".gdk", "TaskManager", "backups");

        public static bool Execute(TaskExecutionProposal proposal, TaskFilePatch patch, out string error)
        {
            error = "";
            if (proposal == null || patch == null) { error = "Proposal or patch is missing."; return false; }
            if (!patch.approved) { error = "Patch has not been explicitly approved."; return false; }
            if (patch.status == TaskPatchStatus.Executed) { error = "Patch was already executed."; return false; }
            if (!TaskExecutionSafetyPolicy.Validate(patch, out error)) return false;
            if (!TaskExecutionSafetyPolicy.IsAuthorizedForTask(proposal.taskId, patch, out error)) return false;

            string absolute = TaskExecutionSafetyPolicy.Absolute(patch.relativePath);
            bool existed = File.Exists(absolute);
            string current = existed ? File.ReadAllText(absolute) : "";
            string hash = existed ? Sha256(current) : "";
            if (patch.kind == TaskPatchKind.Modify && !string.Equals(hash, patch.originalSha256, StringComparison.OrdinalIgnoreCase))
            { error = "The source file changed after the proposal was generated. Regenerate or review the patch."; return false; }

            try
            {
                patch.originalContent = current;
                patch.originalSha256 = hash;
                string backupDir = Path.Combine(BackupRoot, proposal.taskId, proposal.proposalId);
                Directory.CreateDirectory(backupDir);
                string backup = Path.Combine(backupDir, patch.id + ".before");
                if (existed) File.WriteAllText(backup, current, new UTF8Encoding(false));
                patch.backupPath = existed ? backup : "";
                patch.executedSha256 = Sha256(patch.proposedContent);
                patch.status = TaskPatchStatus.Approved;
                if (!TaskExecutionRepository.Save(proposal))
                { error = "Could not persist approval and backup metadata before writing the file."; return false; }

                string directory = Path.GetDirectoryName(absolute);
                Directory.CreateDirectory(directory);
                string temp = absolute + ".gdk-tmp";
                File.WriteAllText(temp, patch.proposedContent, new UTF8Encoding(false));
                if (File.Exists(absolute))
                {
                    try { File.Replace(temp, absolute, null); }
                    catch { File.Copy(temp, absolute, true); File.Delete(temp); }
                }
                else File.Move(temp, absolute);

                patch.executedSha256 = Sha256(File.ReadAllText(absolute));
                patch.status = TaskPatchStatus.Executed;
                patch.error = "";
                if (!TaskExecutionRepository.Save(proposal))
                {
                    error = "File was written, but execution state could not be persisted. Do not retry blindly; inspect the file and backup.";
                    Debug.LogError("[GDK Execution] " + error);
                    AssetDatabase.Refresh();
                    return false;
                }
                AssetDatabase.Refresh();
                return true;
            }
            catch (Exception ex)
            {
                patch.status = TaskPatchStatus.Failed;
                patch.error = ex.Message;
                error = ex.ToString();
                TaskExecutionRepository.Save(proposal);
                return false;
            }
        }

        public static bool Rollback(TaskExecutionProposal proposal, TaskFilePatch patch, out string error)
        {
            error = "";
            if (proposal == null || patch == null || patch.status != TaskPatchStatus.Executed)
            { error = "Only executed patches can be rolled back."; return false; }
            if (string.IsNullOrWhiteSpace(patch.relativePath) ||
                !patch.relativePath.Replace('\\', '/').StartsWith("Assets/", StringComparison.Ordinal) ||
                patch.relativePath.Contains("..") || Path.IsPathRooted(patch.relativePath))
            { error = "Rollback path failed safety validation."; return false; }
            if (!TaskExecutionSafetyPolicy.IsAuthorizedForTask(proposal.taskId, patch, out error)) return false;
            string absolute = TaskExecutionSafetyPolicy.Absolute(patch.relativePath);
            try
            {
                if (!File.Exists(absolute))
                { error = "The executed file is missing; rollback was not performed."; return false; }
                string currentHash = Sha256(File.ReadAllText(absolute));
                if (!string.Equals(currentHash, patch.executedSha256, StringComparison.OrdinalIgnoreCase))
                { error = "The file has changed since execution. Rollback was blocked to avoid overwriting newer user changes."; return false; }

                if (patch.kind == TaskPatchKind.Create)
                {
                    File.Delete(absolute);
                }
                else
                {
                    if (string.IsNullOrEmpty(patch.backupPath) || !File.Exists(patch.backupPath))
                    { error = "Backup file is missing; rollback was not performed."; return false; }
                    File.Copy(patch.backupPath, absolute, true);
                }
                patch.status = TaskPatchStatus.RolledBack;
                if (!TaskExecutionRepository.Save(proposal))
                { error = "Rollback completed, but proposal status could not be saved."; }
                AssetDatabase.Refresh();
                return true;
            }
            catch (Exception ex) { error = ex.ToString(); return false; }
        }

        public static string Sha256(string value)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? ""))).Replace("-", "").ToLowerInvariant();
        }
    }

    public class TaskExecutionWindow : EditorWindow
    {
        private string taskId;
        private TaskExecutionProposal proposal;
        private Vector2 scroll;
        private int selected = -1;
        private bool busy;

        public static void Open(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            var w = GetWindow<TaskExecutionWindow>("Task Execution");
            w.minSize = new Vector2(760, 560);
            w.taskId = id;
            w.LoadProposal();
            w.Show();
        }

        private void LoadProposal() { proposal = TaskExecutionRepository.Load(taskId); Repaint(); }

        private void OnGUI()
        {
            var task = TaskRepository.GetTask(taskId);
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Controlled Execution", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Reload", EditorStyles.toolbarButton)) LoadProposal();
            EditorGUILayout.EndHorizontal();

            if (task == null) { EditorGUILayout.HelpBox("Task not found.", MessageType.Warning); return; }
            EditorGUILayout.LabelField(task.title, EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("AI proposals never change files by themselves. Review each diff, explicitly approve selected patches, then execute. Only allowlisted text files under Assets/ are supported.", MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(busy || !TaskExecutionProviderRegistry.Current.IsConfigured || TaskAIPlanRepository.Load(taskId) == null))
            {
                if (GUILayout.Button("Generate / Regenerate Patches", GUILayout.Height(30)))
                    Generate();
            }
            if (GUILayout.Button("Open AI Plan", GUILayout.Width(110), GUILayout.Height(30)))
                TaskConversationWindow.Open(taskId);
            EditorGUILayout.EndHorizontal();

            if (proposal == null)
            {
                EditorGUILayout.HelpBox("No patch proposal exists yet. Generate patches from the AI draft plan.", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("Proposal: " + proposal.proposalId + " | " + proposal.createdAtUtc, EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Status: " + proposal.status + " | Patches: " + proposal.patches.Count, EditorStyles.boldLabel);
            foreach (var warning in proposal.warnings ?? new List<string>())
                EditorGUILayout.HelpBox(warning, MessageType.Warning);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < proposal.patches.Count; i++)
            {
                var patch = proposal.patches[i];
                if (patch == null) continue;
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Toggle(selected == i, patch.relativePath, EditorStyles.radioButton)) selected = i;
                GUILayout.Label(patch.kind + " / " + patch.risk + " / " + patch.status, EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                patch.approved = EditorGUILayout.ToggleLeft("Approve", patch.approved, GUILayout.Width(75));
                EditorGUILayout.EndHorizontal();
                if (!string.IsNullOrWhiteSpace(patch.rationale))
                    EditorGUILayout.LabelField(patch.rationale, EditorStyles.wordWrappedMiniLabel);
                if (!string.IsNullOrWhiteSpace(patch.error))
                    EditorGUILayout.HelpBox(patch.error, MessageType.Warning);
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();

            if (selected >= 0 && selected < proposal.patches.Count)
                DrawSelectedPatch(proposal.patches[selected]);

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(busy || !proposal.patches.Any(p => p != null && p.approved && p.status != TaskPatchStatus.Executed)))
            {
                if (GUILayout.Button("Execute Approved Patches", GUILayout.Height(32)))
                    ExecuteApproved();
            }
            using (new EditorGUI.DisabledScope(busy || !proposal.patches.Any(p => p != null && p.status == TaskPatchStatus.Executed)))
            {
                if (GUILayout.Button("Rollback Executed", GUILayout.Height(32)))
                    RollbackExecuted();
            }
            if (GUILayout.Button("Save Proposal", GUILayout.Width(110), GUILayout.Height(32)))
                Save();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawSelectedPatch(TaskFilePatch patch)
        {
            if (patch == null) return;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Selected Patch Review", EditorStyles.boldLabel);
            string absolute = "";
            string validationError;
            string current = "";
            if (TaskExecutionSafetyPolicy.Validate(patch, out validationError))
            {
                absolute = TaskExecutionSafetyPolicy.Absolute(patch.relativePath);
                current = patch.kind == TaskPatchKind.Modify && File.Exists(absolute) ? File.ReadAllText(absolute) : "";
            }
            else
            {
                EditorGUILayout.HelpBox(validationError, MessageType.Error);
            }
            EditorGUILayout.LabelField("Current file", EditorStyles.miniBoldLabel);
            EditorGUILayout.TextArea(current, GUILayout.MinHeight(70));
            EditorGUILayout.LabelField("Proposed diff", EditorStyles.miniBoldLabel);
            EditorGUILayout.TextArea(TaskExecutionDiff.Create(current, patch.proposedContent), GUILayout.MinHeight(120));
            if (patch.risk == TaskPatchRisk.High)
                EditorGUILayout.HelpBox("High-risk patch. Review the complete diff and related project behavior carefully before approval.", MessageType.Error);
            else if (patch.risk == TaskPatchRisk.Medium)
                EditorGUILayout.HelpBox("Medium-risk patch. Review dependencies and compile impact.", MessageType.Warning);
        }

        private void Generate()
        {
            busy = true;
            var provider = TaskExecutionProviderRegistry.Current;
            provider.GeneratePatches(taskId, (response, error) =>
            {
                busy = false;
                if (!string.IsNullOrEmpty(error) || response == null)
                {
                    EditorUtility.DisplayDialog("Patch generation failed", error ?? "No response.", "OK");
                    Repaint(); return;
                }
                var next = new TaskExecutionProposal { taskId = taskId, planId = TaskAIPlanRepository.Load(taskId)?.planId ?? "" };
                foreach (var candidate in response.patches ?? new TaskFilePatch[0])
                {
                    if (candidate == null) continue;
                    candidate.id = string.IsNullOrEmpty(candidate.id) ? Guid.NewGuid().ToString("N") : candidate.id;
                    candidate.approved = false;
                    candidate.status = TaskPatchStatus.Draft;
                    candidate.error = "";
                    if (!TaskExecutionSafetyPolicy.Validate(candidate, out var validation) ||
                        !TaskExecutionSafetyPolicy.IsAuthorizedForTask(taskId, candidate, out validation))
                    {
                        candidate.status = TaskPatchStatus.Rejected;
                        candidate.error = validation;
                        next.warnings.Add(candidate.relativePath + ": " + validation);
                        next.patches.Add(candidate);
                        continue;
                    }
                    string abs = TaskExecutionSafetyPolicy.Absolute(candidate.relativePath);
                    candidate.originalContent = candidate.kind == TaskPatchKind.Modify ? File.ReadAllText(abs) : "";
                    candidate.originalSha256 = candidate.kind == TaskPatchKind.Modify
                        ? TaskExecutionEngine.Sha256(candidate.originalContent) : "";
                    next.patches.Add(candidate);
                }
                proposal = next;
                selected = proposal.patches.Count > 0 ? 0 : -1;
                Save();
                if (proposal.patches.Count == 0)
                    EditorUtility.DisplayDialog("No patches proposed", response.summary ?? "The AI did not propose any file changes.", "OK");
                Repaint();
            });
        }

        private void ExecuteApproved()
        {
            if (!EditorUtility.DisplayDialog("Confirm execution",
                "This will write the approved text-file patches into Assets/. Backups will be stored under .gdk/TaskManager/backups. Continue?",
                "Execute", "Cancel")) return;

            foreach (var patch in proposal.patches.Where(p => p != null && p.approved && p.status != TaskPatchStatus.Executed))
            {
                if (patch.risk == TaskPatchRisk.High &&
                    !EditorUtility.DisplayDialog("High-risk patch", "Execute high-risk patch?\n\n" + patch.relativePath, "Execute this patch", "Skip"))
                    continue;

                if (!TaskExecutionEngine.Execute(proposal, patch, out var error))
                {
                    patch.error = error;
                    Debug.LogError("[GDK Execution] " + error);
                }
            }
            proposal.status = proposal.patches.All(p => p == null || p.status == TaskPatchStatus.Executed || p.status == TaskPatchStatus.Rejected)
                ? "Executed" : "PartiallyExecuted";
            Save();
            Repaint();
        }

        private void RollbackExecuted()
        {
            if (!EditorUtility.DisplayDialog("Confirm rollback", "Rollback all executed patches in this proposal?", "Rollback", "Cancel")) return;
            foreach (var patch in proposal.patches.Where(p => p != null && p.status == TaskPatchStatus.Executed))
            {
                if (!TaskExecutionEngine.Rollback(proposal, patch, out var error))
                {
                    patch.error = error;
                    Debug.LogError("[GDK Execution] Rollback failed: " + error);
                }
            }
            proposal.status = proposal.patches.All(p => p == null || p.status == TaskPatchStatus.RolledBack || p.status == TaskPatchStatus.Rejected)
                ? "RolledBack" : "PartiallyRolledBack";
            Save();
            Repaint();
        }

        private void Save()
        {
            if (proposal != null && !TaskExecutionRepository.Save(proposal))
                EditorUtility.DisplayDialog("Save failed", "Could not save execution proposal.", "OK");
        }
    }

    public static class TaskExecutionMenu
    {
        [MenuItem("Tools/Task Manager/Controlled Execution")]
        public static void OpenFromMenu()
        {
            var tasks = TaskRepository.GetTasks(includeArchived: false);
            if (tasks == null || tasks.Count == 0)
            {
                EditorUtility.DisplayDialog("Task Manager", "Create a Task first, then open Controlled Execution from its Conversation window.", "OK");
                return;
            }
            TaskExecutionWindow.Open(tasks[0].id);
        }
    }
}
#endif
