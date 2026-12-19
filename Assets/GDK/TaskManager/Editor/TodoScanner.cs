using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace PeakRallyTaskManagerV6
{
    public static class TodoScanner
    {
        private static readonly string[] Markers = { "TODO:", "FIXME:", "BUG:", "HACK:", "OPTIMIZE:", "REFACTOR:", "NOTE:" };

        public static void ScanAndCreateBoard() => ScanAndCreateBoard(null);

        public static void ScanAndCreateBoard(string folderPath = null)
        {
            var guids = AssetDatabase.FindAssets("t:Script", string.IsNullOrEmpty(folderPath) ? null : new[] { folderPath });
            var result = new List<(string title, string path, int line)>();
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid); if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) continue;
                var full = Path.GetFullPath(Path.Combine(Directory.GetParent(UnityEngine.Application.dataPath).FullName, path)); if (!File.Exists(full)) continue;
                var lines = File.ReadAllLines(full);
                for (int i = 0; i < lines.Length; i++)
                {
                    var text = lines[i].TrimStart(); if (!text.StartsWith("//", StringComparison.Ordinal)) continue;
                    foreach (var marker in Markers)
                    {
                        var idx = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase); if (idx < 0) continue;
                        var title = text.Substring(idx + marker.Length).Trim(); result.Add(($"{marker.TrimEnd(':')} {title}", path, i + 1)); break;
                    }
                }
            }
            if (result.Count == 0) { EditorUtility.DisplayDialog("Task Scanner", "No TODO/FIXME/BUG/HACK markers found.", "OK"); return; }
            var board = new TaskBoard { name = "Code Scan" }; var list = new TaskList { name = "Found" }; board.lists.Add(list);
            foreach (var item in result)
            {
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(item.path); var card = new TaskCard { title = item.title, type = TaskType.TechDebt, priority = TaskPriority.Medium, order = list.cards.Count };
                var att = TaskAttachment.FromObject(script, item.line); if (att != null) card.attachments.Add(att); list.cards.Add(card);
            }
            TaskDataManager.Data.boards.Add(board); TaskDataManager.Data.activeBoardId = board.id; TaskDataManager.MarkBoardChanged(board);
        }
    }
}