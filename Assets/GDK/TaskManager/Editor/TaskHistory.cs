using System.Collections.Generic;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    public static class TaskHistory
    {
        private const int MaxEntries = 40;
        private static readonly Stack<string> UndoStack = new Stack<string>();
        private static readonly Stack<string> RedoStack = new Stack<string>();
        private static bool _restoring;

        public static bool CanUndo => UndoStack.Count > 0;
        public static bool CanRedo => RedoStack.Count > 0;

        public static void CaptureBeforeChange()
        {
            if (_restoring) return;
            Trim(UndoStack);
            UndoStack.Push(JsonUtility.ToJson(TaskDataManager.Data));
            RedoStack.Clear();
        }

        public static void Undo()
        {
            if (!CanUndo) return;
            _restoring = true;
            try
            {
                RedoStack.Push(JsonUtility.ToJson(TaskDataManager.Data));
                var snapshot = UndoStack.Pop();
                Restore(snapshot);
            }
            finally { _restoring = false; }
        }

        public static void Redo()
        {
            if (!CanRedo) return;
            _restoring = true;
            try
            {
                UndoStack.Push(JsonUtility.ToJson(TaskDataManager.Data));
                var snapshot = RedoStack.Pop();
                Restore(snapshot);
            }
            finally { _restoring = false; }
        }

        private static void Restore(string json)
        {
            var current = TaskDataManager.Data;
            JsonUtility.FromJsonOverwrite(json, current);
            TaskDataManager.Save();
            TaskDataManager.NotifyChanged(new TaskChangeEvent(TaskChangeKind.Unknown));
        }

        private static void Trim(Stack<string> stack)
        {
            if (stack.Count < MaxEntries) return;
            var temp = new Stack<string>();
            while (stack.Count > MaxEntries - 1) temp.Push(stack.Pop());
            while (temp.Count > 0) stack.Push(temp.Pop());
        }
    }
}