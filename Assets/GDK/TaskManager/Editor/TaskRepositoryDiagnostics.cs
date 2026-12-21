using System.IO;
using UnityEditor;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    internal static class TaskRepositoryDiagnostics
    {
        [MenuItem("Tools/Task Manager/Core/Validate Data")]
        private static void ValidateData()
        {
            var errors = TaskRepository.Validate();
            if (errors.Count == 0)
            {
                EditorUtility.DisplayDialog(
                    "Task Manager Validation",
                    "Task data is valid. No structural issues were found.",
                    "OK");
                Debug.Log("[Task Manager] Validation passed.");
                return;
            }

            var report = string.Join("\n", errors);
            Debug.LogError("[Task Manager] Validation found issues:\n" + report);
            EditorUtility.DisplayDialog(
                "Task Manager Validation",
                errors.Count + " issue(s) found. See the Console for details.",
                "OK");
        }

        [MenuItem("Tools/Task Manager/Core/Open Data Folder")]
        private static void OpenDataFolder()
        {
            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var path = Path.Combine(projectRoot, ".gdk", "TaskManager");
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
            EditorUtility.RevealInFinder(path);
        }
    }
}
