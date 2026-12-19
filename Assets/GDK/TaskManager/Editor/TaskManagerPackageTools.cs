#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    public static class TaskManagerPackageTools
    {
        [MenuItem("Tools/Task Manager/Validate Data")]
        public static void ValidateData()
        {
            var errors = TaskDataManager.ValidateData();
            if (errors.Count == 0) EditorUtility.DisplayDialog("Task Manager", "Data validation passed.", "OK");
            else { foreach (var error in errors) Debug.LogError("[Task Manager] " + error); EditorUtility.DisplayDialog("Task Manager", errors.Count + " issue(s) found. See Console.", "OK"); }
        }

        [MenuItem("Tools/Task Manager/Export JSON")]
        public static void Export() { string path = EditorUtility.SaveFilePanel("Export Task Manager data", "", "TaskManagerData.json", "json"); if (!string.IsNullOrEmpty(path)) TaskDataManager.Export(path); }

        [MenuItem("Tools/Task Manager/Import JSON")]
        public static void Import() { string path = EditorUtility.OpenFilePanel("Import Task Manager data", "", "json"); if (!string.IsNullOrEmpty(path) && EditorUtility.DisplayDialog("Task Manager", "Replace current data with imported data?", "Import", "Cancel")) TaskDataManager.Import(path); }

        [MenuItem("Tools/Task Manager/Open Data Folder")]
        public static void OpenDataFolder() { EditorUtility.RevealInFinder(Path.Combine(Application.dataPath, "Editor")); }
    }
}
#endif
