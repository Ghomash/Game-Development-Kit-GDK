using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [Serializable]
    public class DialogLine { public string speakerKey; public string textKey; public float duration = 3f; }

    [Serializable]
    public class DialogChoice
    {
        public string id;
        public string textKey;
        public string nextId;
        public string conditionId;
        public string commandId;
    }

    [Serializable]
    public class DialogNode
    {
        public string id;
        public string speakerKey;
        public string textKey;
        public float duration = 3f;
        public string nextId;
        public List<DialogChoice> choices = new List<DialogChoice>();
        public string conditionId;
        public string commandId;
        public bool allowRevisit;
    }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/Dialog Definition")]
    public class DialogDefinition : ScriptableObject
    {
        public string id;
        public string startNodeId;
        public List<DialogLine> lines = new List<DialogLine>();
        public List<DialogNode> nodes = new List<DialogNode>();

        public bool HasNodes { get { return nodes != null && nodes.Count > 0; } }
    }

    public static class DialogValidator
    {
        public static List<ValidationIssue> Validate(IEnumerable<DialogDefinition> definitions)
        {
            var issues = new List<ValidationIssue>();
            var dialogIds = new HashSet<string>(StringComparer.Ordinal);
            if (definitions == null) return issues;
            foreach (DialogDefinition definition in definitions)
            {
                if (definition == null) { issues.Add(new ValidationIssue { code = "null_dialog", message = "Dialog list contains a null entry." }); continue; }
                string prefix = "Dialog '" + (definition.id ?? "<missing>") + "': ";
                if (string.IsNullOrWhiteSpace(definition.id)) issues.Add(new ValidationIssue { code = "invalid_dialog_id", message = prefix + "needs a stable id." });
                else if (!dialogIds.Add(definition.id)) issues.Add(new ValidationIssue { code = "duplicate_dialog_id", message = prefix + "duplicate dialog id.", assetId = definition.id });
                ValidateOne(definition, prefix, issues);
            }
            return issues;
        }

        private static void ValidateOne(DialogDefinition definition, string prefix, List<ValidationIssue> issues)
        {
            if (!definition.HasNodes)
            {
                if (definition.lines == null || definition.lines.Count == 0)
                {
                    issues.Add(new ValidationIssue { code = "empty_dialog", message = prefix + "needs at least one node or legacy line.", assetId = definition.id });
                    return;
                }
                for (int i = 0; i < definition.lines.Count; i++)
                {
                    DialogLine line = definition.lines[i];
                    if (line == null) { issues.Add(new ValidationIssue { code = "null_line", message = prefix + "line " + i + " is null.", assetId = definition.id }); continue; }
                    if (string.IsNullOrWhiteSpace(line.textKey)) issues.Add(new ValidationIssue { code = "missing_line_text", message = prefix + "line " + i + " needs textKey.", assetId = definition.id });
                }
                return;
            }

            var nodeMap = new Dictionary<string, DialogNode>(StringComparer.Ordinal);
            for (int i = 0; i < definition.nodes.Count; i++)
            {
                DialogNode node = definition.nodes[i];
                if (node == null) { issues.Add(new ValidationIssue { code = "null_node", message = prefix + "node " + i + " is null.", assetId = definition.id }); continue; }
                if (string.IsNullOrWhiteSpace(node.id) || !string.Equals(node.id, node.id.Trim(), StringComparison.Ordinal))
                { issues.Add(new ValidationIssue { code = "invalid_node_id", message = prefix + "node " + i + " needs a stable id.", assetId = definition.id }); continue; }
                if (!nodeMap.ContainsKey(node.id)) nodeMap.Add(node.id, node);
                else { issues.Add(new ValidationIssue { code = "duplicate_node_id", message = prefix + "duplicate node id '" + node.id + "'.", assetId = definition.id }); continue; }
                if (string.IsNullOrWhiteSpace(node.textKey)) issues.Add(new ValidationIssue { code = "missing_text", message = prefix + "node '" + node.id + "' needs textKey.", assetId = definition.id });
                if (node.choices == null) node.choices = new List<DialogChoice>();
                var choiceIds = new HashSet<string>(StringComparer.Ordinal);
                for (int j = 0; j < node.choices.Count; j++)
                {
                    DialogChoice choice = node.choices[j];
                    if (choice == null) { issues.Add(new ValidationIssue { code = "null_choice", message = prefix + "node '" + node.id + "' has a null choice.", assetId = definition.id }); continue; }
                    if (string.IsNullOrWhiteSpace(choice.id) || !choiceIds.Add(choice.id))
                        issues.Add(new ValidationIssue { code = "invalid_choice_id", message = prefix + "node '" + node.id + "' choice " + j + " needs a unique id.", assetId = definition.id });
                    if (string.IsNullOrWhiteSpace(choice.textKey))
                        issues.Add(new ValidationIssue { code = "missing_choice_text", message = prefix + "choice '" + choice.id + "' needs textKey.", assetId = definition.id });
                }
            }

            string start = string.IsNullOrWhiteSpace(definition.startNodeId) && definition.nodes.Count > 0 && definition.nodes[0] != null
                ? definition.nodes[0].id : definition.startNodeId;
            if (string.IsNullOrWhiteSpace(start))
                issues.Add(new ValidationIssue { code = "missing_start", message = prefix + "needs startNodeId.", assetId = definition.id });
            else if (!nodeMap.ContainsKey(start))
                issues.Add(new ValidationIssue { code = "unknown_start", message = prefix + "startNodeId '" + start + "' does not exist.", assetId = definition.id });

            foreach (KeyValuePair<string, DialogNode> pair in nodeMap)
            {
                DialogNode node = pair.Value;
                if (!string.IsNullOrWhiteSpace(node.nextId) && !nodeMap.ContainsKey(node.nextId))
                    issues.Add(new ValidationIssue { code = "missing_next", message = prefix + "node '" + node.id + "' points to unknown nextId '" + node.nextId + "'.", assetId = definition.id });
                if (node.choices == null) continue;
                for (int j = 0; j < node.choices.Count; j++)
                {
                    DialogChoice choice = node.choices[j];
                    if (choice != null && !string.IsNullOrWhiteSpace(choice.nextId) && !nodeMap.ContainsKey(choice.nextId))
                        issues.Add(new ValidationIssue { code = "missing_choice_next", message = prefix + "choice '" + choice.id + "' points to unknown nextId '" + choice.nextId + "'.", assetId = definition.id });
                }
            }
            if (!string.IsNullOrWhiteSpace(start) && nodeMap.ContainsKey(start))
            {
                Reachability(start, nodeMap, issues, definition.id);
                DetectCycles(nodeMap, issues, definition.id);
            }
        }

        private static void Reachability(string start, Dictionary<string, DialogNode> map, List<ValidationIssue> issues, string dialogId)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<string>();
            visited.Add(start);
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                DialogNode node;
                if (!map.TryGetValue(queue.Dequeue(), out node) || node == null) continue;
                EnqueueTarget(node.nextId, visited, queue, map);
                if (node.choices != null)
                    for (int i = 0; i < node.choices.Count; i++)
                        if (node.choices[i] != null) EnqueueTarget(node.choices[i].nextId, visited, queue, map);
            }
            foreach (KeyValuePair<string, DialogNode> pair in map)
                if (!visited.Contains(pair.Key))
                    issues.Add(new ValidationIssue { code = "unreachable_node", message = "Dialog '" + dialogId + "' node '" + pair.Key + "' is unreachable from start.", assetId = dialogId });
        }

        private static void EnqueueTarget(string id, HashSet<string> visited, Queue<string> queue, Dictionary<string, DialogNode> map)
        {
            if (string.IsNullOrWhiteSpace(id) || !map.ContainsKey(id) || !visited.Add(id)) return;
            queue.Enqueue(id);
        }

        private static void DetectCycles(Dictionary<string, DialogNode> map, List<ValidationIssue> issues, string dialogId)
        {
            var marks = new Dictionary<string, int>(StringComparer.Ordinal);
            var reported = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in map.Keys) Visit(id, map, marks, reported, issues, dialogId);
        }

        private static void Visit(string id, Dictionary<string, DialogNode> map, Dictionary<string, int> marks, HashSet<string> reported,
            List<ValidationIssue> issues, string dialogId)
        {
            int mark;
            if (marks.TryGetValue(id, out mark) && mark != 0) return;
            marks[id] = 1;
            DialogNode node;
            if (map.TryGetValue(id, out node) && node != null)
            {
                CheckEdge(id, node.nextId, node.allowRevisit, map, marks, reported, issues, dialogId);
                if (node.choices != null)
                    for (int i = 0; i < node.choices.Count; i++)
                        if (node.choices[i] != null) CheckEdge(id, node.choices[i].nextId, node.allowRevisit, map, marks, reported, issues, dialogId);
            }
            marks[id] = 2;
        }

        private static void CheckEdge(string from, string target, bool fromAllowsRevisit, Dictionary<string, DialogNode> map,
            Dictionary<string, int> marks, HashSet<string> reported, List<ValidationIssue> issues, string dialogId)
        {
            if (string.IsNullOrWhiteSpace(target) || !map.ContainsKey(target)) return;
            int targetMark;
            marks.TryGetValue(target, out targetMark);
            if (targetMark == 1 && !fromAllowsRevisit)
            {
                string key = from + "->" + target;
                if (reported.Add(key))
                    issues.Add(new ValidationIssue { code = "dialog_cycle", message = "Dialog '" + dialogId + "' has a cycle from '" + from + "' to '" + target + "' without allowRevisit.", assetId = dialogId });
            }
            else if (targetMark == 0) Visit(target, map, marks, reported, issues, dialogId);
        }
    }

    [Serializable]
    public class DialogResumeState
    {
        public int schemaVersion = DialogSystem.CurrentSchemaVersion;
        public string dialogId;
        public string nodeId;
    }

    /// <summary>
    /// Branching dialog runner with legacy linear-line compatibility, condition/command registries,
    /// cycle-safe traversal, fast-forward and resumable versioned persistence.
    /// </summary>
    public sealed class DialogSystem : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key = "dialog";
        public const int CurrentSchemaVersion = 1;
        private const int MaxStepsPerCall = 256;

        [SerializeField] private List<DialogDefinition> registeredDialogs = new List<DialogDefinition>();
        private readonly Dictionary<string, Func<bool>> conditions = new Dictionary<string, Func<bool>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Action<DialogSystem, string>> commands = new Dictionary<string, Action<DialogSystem, string>>(StringComparer.Ordinal);
        private readonly HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
        private List<DialogNode> activeNodes;
        private int activeNodeIndex = -1;
        private DialogNode ActiveNode { get { return activeNodes != null && activeNodeIndex >= 0 && activeNodeIndex < activeNodes.Count ? activeNodes[activeNodeIndex] : null; } }
        private readonly List<DialogChoice> availableChoices = new List<DialogChoice>();

        public string SaveKey { get { return Key; } }
        public DialogDefinition ActiveDialog { get; private set; }
        public int ActiveLineIndex { get { return activeNodeIndex; } }
        public string ActiveNodeId { get { return ActiveNode == null ? null : ActiveNode.id; } }
        public IReadOnlyList<DialogChoice> AvailableChoices { get { return availableChoices; } }
        public bool HasChoices { get { return availableChoices.Count > 0; } }
        public bool IsActive { get { return ActiveDialog != null; } }
        public string LastDiagnostic { get; private set; }
        public event Action<DialogDefinition, DialogLine, int> LineStarted;
        public event Action<DialogDefinition, DialogNode> NodeStarted;
        public event Action<DialogDefinition, DialogNode, IReadOnlyList<DialogChoice>> ChoicesPresented;
        public event Action<DialogDefinition, DialogNode, DialogChoice> ChoiceSelected;
        public event Action<DialogDefinition, DialogNode, string> CommandExecuted;
        public event Action<DialogDefinition> Completed;
        public event Action<DialogDefinition> Closed;

        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
        }

        public void SetDialogs(IEnumerable<DialogDefinition> definitions)
        {
            registeredDialogs.Clear();
            if (definitions != null) registeredDialogs.AddRange(definitions);
        }

        public void RegisterCondition(string conditionId, Func<bool> condition)
        {
            if (string.IsNullOrWhiteSpace(conditionId) || condition == null) return;
            conditions[conditionId] = condition;
        }

        public void UnregisterCondition(string conditionId) { if (!string.IsNullOrWhiteSpace(conditionId)) conditions.Remove(conditionId); }

        public void RegisterCommand(string commandId, Action<DialogSystem, string> command)
        {
            if (string.IsNullOrWhiteSpace(commandId) || command == null) return;
            commands[commandId] = command;
        }

        public void UnregisterCommand(string commandId) { if (!string.IsNullOrWhiteSpace(commandId)) commands.Remove(commandId); }

        private List<DialogNode> BuildNodes(DialogDefinition definition)
        {
            if (definition.HasNodes) return definition.nodes;
            List<DialogNode> nodes = new List<DialogNode>();
            if (definition.lines == null) return nodes;
            for (int i = 0; i < definition.lines.Count; i++)
            {
                DialogLine line = definition.lines[i];
                if (line == null) continue;
                nodes.Add(new DialogNode
                {
                    id = "__line_" + i,
                    speakerKey = line.speakerKey,
                    textKey = line.textKey,
                    duration = line.duration,
                    nextId = i + 1 < definition.lines.Count ? "__line_" + (i + 1) : string.Empty
                });
            }
            return nodes;
        }

        public void Play(DialogDefinition definition)
        {
            LastDiagnostic = string.Empty;
            if (definition == null) return;
            List<DialogNode> nodes = BuildNodes(definition);
            if (nodes == null || nodes.Count == 0) return;
            ActiveDialog = definition;
            activeNodes = nodes;
            activeNodeIndex = -1;
            visited.Clear();
            availableChoices.Clear();
            EnterNode(string.IsNullOrWhiteSpace(definition.startNodeId) ? nodes[0].id : definition.startNodeId, 0, true);
        }

        private int IndexOfNode(string nodeId)
        {
            if (activeNodes == null || string.IsNullOrWhiteSpace(nodeId)) return -1;
            for (int i = 0; i < activeNodes.Count; i++)
            {
                DialogNode node = activeNodes[i];
                if (node != null && string.Equals(node.id, nodeId, StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        private void EnterNode(string nodeId, int depth, bool executeCommands)
        {
            if (depth > MaxStepsPerCall) { Diagnostic("Dialog step limit reached; closing to avoid an infinite loop."); Close(); return; }
            if (string.IsNullOrWhiteSpace(nodeId)) { Complete(); return; }
            int index = IndexOfNode(nodeId);
            if (index < 0) { Diagnostic("Dialog node '" + nodeId + "' does not exist; closing."); Close(); return; }
            DialogNode node = activeNodes[index];
            if (node == null) { Complete(); return; }
            if (visited.Contains(node.id) && !node.allowRevisit)
            {
                Diagnostic("Dialog node '" + node.id + "' revisited without allowRevisit; closing.");
                Close();
                return;
            }

            if (!string.IsNullOrWhiteSpace(node.conditionId) && !EvaluateCondition(node.conditionId))
            {
                EnterNode(node.nextId, depth + 1, executeCommands);
                return;
            }

            visited.Add(node.id);
            activeNodeIndex = index;
            availableChoices.Clear();

            if (NodeStarted != null) NodeStarted(ActiveDialog, node);
            if (LineStarted != null)
                LineStarted(ActiveDialog, new DialogLine { speakerKey = node.speakerKey, textKey = node.textKey, duration = node.duration }, index);
            if (executeCommands && !string.IsNullOrWhiteSpace(node.commandId)) ExecuteCommand(node.commandId);

            if (node.choices != null)
            {
                for (int i = 0; i < node.choices.Count; i++)
                {
                    DialogChoice choice = node.choices[i];
                    if (choice == null) continue;
                    if (!string.IsNullOrWhiteSpace(choice.conditionId) && !EvaluateCondition(choice.conditionId)) continue;
                    availableChoices.Add(choice);
                }
            }
            if (availableChoices.Count > 0)
            {
                if (ChoicesPresented != null) ChoicesPresented(ActiveDialog, node, availableChoices);
            }
            else if (node.choices != null && node.choices.Count > 0)
            {
                // All choices were filtered out: fail-safe close so the player cannot get stuck.
                Diagnostic("Dialog node '" + node.id + "' has no available choices; closing.");
                Close();
            }
        }

        private void ExecuteCommand(string commandId)
        {
            DialogNode node = ActiveNode;
            Action<DialogSystem, string> handler;
            if (commands.TryGetValue(commandId, out handler))
            {
                try { handler(this, commandId); }
                catch (Exception exception) { Diagnostic("Dialog command '" + commandId + "' failed: " + exception.Message); }
            }
            else
            {
                Diagnostic("Dialog command '" + commandId + "' is not registered.");
            }
            if (CommandExecuted != null) CommandExecuted(ActiveDialog, node, commandId);
        }

        private bool EvaluateCondition(string conditionId)
        {
            Func<bool> condition;
            if (!conditions.TryGetValue(conditionId, out condition) || condition == null)
            {
                Diagnostic("Dialog condition '" + conditionId + "' is not registered; treating as false.");
                return false;
            }
            try { return condition(); }
            catch (Exception exception) { Diagnostic("Dialog condition '" + conditionId + "' failed: " + exception.Message); return false; }
        }

        public void Next()
        {
            if (ActiveDialog == null) return;
            if (availableChoices.Count > 0)
            {
                Diagnostic("Dialog is waiting for a choice.");
                return;
            }
            DialogNode node = ActiveNode;
            if (node == null) { Close(); return; }
            EnterNode(node.nextId, 0, true);
        }

        public bool Choose(int index)
        {
            if (ActiveDialog == null || index < 0 || index >= availableChoices.Count) return false;
            return Choose(availableChoices[index].id);
        }

        public bool Choose(string choiceId)
        {
            if (ActiveDialog == null || availableChoices.Count == 0 || string.IsNullOrWhiteSpace(choiceId)) return false;
            DialogChoice selected = null;
            for (int i = 0; i < availableChoices.Count; i++)
            {
                if (string.Equals(availableChoices[i].id, choiceId, StringComparison.Ordinal)) { selected = availableChoices[i]; break; }
            }
            if (selected == null) return false;
            DialogNode node = ActiveNode;
            if (ChoiceSelected != null) ChoiceSelected(ActiveDialog, node, selected);
            if (!string.IsNullOrWhiteSpace(selected.commandId)) ExecuteCommand(selected.commandId);
            EnterNode(selected.nextId, 0, true);
            return true;
        }

        /// <summary>Fast-forwards along default edges until a choice, completion or safety limit.</summary>
        public void Skip()
        {
            if (ActiveDialog == null) return;
            int guard = 0;
            while (ActiveDialog != null && availableChoices.Count == 0 && guard++ < MaxStepsPerCall)
            {
                DialogNode node = ActiveNode;
                if (node == null) { Close(); return; }
                if (string.IsNullOrWhiteSpace(node.nextId)) { Complete(); return; }
                EnterNode(node.nextId, 0, false);
            }
        }

        public void Close()
        {
            if (ActiveDialog == null) return;
            DialogDefinition dialog = ActiveDialog;
            ActiveDialog = null;
            activeNodes = null;
            activeNodeIndex = -1;
            availableChoices.Clear();
            if (Closed != null) Closed(dialog);
        }

        private void Complete()
        {
            DialogDefinition dialog = ActiveDialog;
            if (dialog == null) return;
            ActiveDialog = null;
            activeNodes = null;
            activeNodeIndex = -1;
            availableChoices.Clear();
            if (Completed != null) Completed(dialog);
        }

        private void Diagnostic(string message)
        {
            LastDiagnostic = message;
            Debug.LogWarning("[GameKit] " + message);
        }

        // ---- Persistence ----------------------------------------------------------------------

        public string CaptureJson()
        {
            DialogResumeState state = new DialogResumeState
            {
                schemaVersion = CurrentSchemaVersion,
                dialogId = ActiveDialog == null ? null : ActiveDialog.id,
                nodeId = ActiveNode == null ? null : ActiveNode.id
            };
            return JsonUtility.ToJson(state);
        }

        public bool ValidateSavedJson(string json, out string error)
        {
            DialogResumeState parsed;
            return TryParseState(json, out parsed, out error);
        }

        public void RestoreJson(string json)
        {
            DialogResumeState parsed;
            string error;
            if (!TryParseState(json, out parsed, out error))
            {
                Debug.LogWarning("[GameKit] Dialog restore rejected: " + error);
                return;
            }
            ActiveDialog = null;
            activeNodes = null;
            activeNodeIndex = -1;
            availableChoices.Clear();
            if (string.IsNullOrWhiteSpace(parsed.dialogId) || string.IsNullOrWhiteSpace(parsed.nodeId)) return;
            DialogDefinition definition = FindRegisteredDialog(parsed.dialogId);
            if (definition == null) { Diagnostic("Saved dialog '" + parsed.dialogId + "' is not registered."); return; }
            List<DialogNode> nodes = BuildNodes(definition);
            if (IndexOfNodeFor(definition, nodes, parsed.nodeId) < 0) { Diagnostic("Saved dialog node '" + parsed.nodeId + "' no longer exists."); return; }
            ActiveDialog = definition;
            activeNodes = nodes;
            activeNodeIndex = -1;
            visited.Clear();
            EnterNode(parsed.nodeId, 0, false);
        }

        private DialogDefinition FindRegisteredDialog(string id)
        {
            for (int i = 0; i < registeredDialogs.Count; i++)
                if (registeredDialogs[i] != null && string.Equals(registeredDialogs[i].id, id, StringComparison.Ordinal)) return registeredDialogs[i];
            return null;
        }

        private static int IndexOfNodeFor(DialogDefinition definition, List<DialogNode> nodes, string nodeId)
        {
            if (nodes == null) return -1;
            for (int i = 0; i < nodes.Count; i++)
                if (nodes[i] != null && string.Equals(nodes[i].id, nodeId, StringComparison.Ordinal)) return i;
            return -1;
        }

        private static bool TryParseState(string json, out DialogResumeState parsed, out string error)
        {
            parsed = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(json)) { error = "Dialog save is empty."; return false; }
            try { parsed = JsonUtility.FromJson<DialogResumeState>(json); }
            catch (Exception exception) { error = "Dialog save is not valid JSON: " + exception.Message; return false; }
            if (parsed == null) { error = "Dialog save is empty."; return false; }
            if (parsed.schemaVersion < 0 || parsed.schemaVersion > CurrentSchemaVersion)
            { error = "Dialog save schema version " + parsed.schemaVersion + " is not supported."; parsed = null; return false; }
            parsed.schemaVersion = CurrentSchemaVersion;
            return true;
        }
    }
}
