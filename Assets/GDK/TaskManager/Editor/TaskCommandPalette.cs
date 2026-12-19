#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    public sealed class TaskCommandPalette : EditorWindow
    {
        private string filter = "";
        private Vector2 scroll;
        private readonly List<string> commands = new List<string> { "Open Dashboard", "Search Tasks", "Validate Data", "Export JSON", "Import JSON", "Scan TODO" };
        [MenuItem("Tools/Task Manager/Command Palette")]
        public static void Open() { GetWindow<TaskCommandPalette>("Task Commands"); }
        private void OnGUI()
        {
            GUI.SetNextControlName("CommandFilter"); filter = EditorGUILayout.TextField(filter); EditorGUI.FocusTextInControl("CommandFilter");
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var command in commands) if (string.IsNullOrEmpty(filter) || command.ToLowerInvariant().Contains(filter.ToLowerInvariant())) if (GUILayout.Button(command, GUILayout.Height(28))) Execute(command);
            EditorGUILayout.EndScrollView();
        }
        private static void Execute(string command)
        {
            switch (command)
            {
                case "Open Dashboard": DashboardWindow.Open(TaskDataManager.Data.boards.Count > 0 ? TaskDataManager.Data.boards[0] : null); break;
                case "Search Tasks": TaskSearchWindow.Open(); break;
                case "Validate Data": TaskManagerPackageTools.ValidateData(); break;
                case "Export JSON": TaskManagerPackageTools.Export(); break;
                case "Import JSON": TaskManagerPackageTools.Import(); break;
                case "Scan TODO": TodoScanner.ScanAndCreateBoard(); break;
            }
        }
    }
}
#endif
