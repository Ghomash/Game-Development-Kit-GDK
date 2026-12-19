using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public sealed class FloatingMiniViewWindow : EditorWindow
    {
        [MenuItem("Tools/Task Manager/Floating Focus")]
        public static void ShowWindow() { var w = GetWindow<FloatingMiniViewWindow>("Task Focus"); w.minSize = new Vector2(300, 230); w.Refresh(); }
        private void OnEnable() { TaskDataManager.OnDataChanged += Refresh; }
        private void OnDisable() { TaskDataManager.OnDataChanged -= Refresh; }
        private void CreateGUI() => Refresh();
        private void Refresh()
        {
            var root = rootVisualElement; root.Clear(); root.style.paddingLeft = 8; root.style.paddingRight = 8; root.style.paddingTop = 7;
            var board = TaskDataManager.Data.boards.FirstOrDefault(b => b.id == TaskDataManager.Data.activeBoardId); if (board == null) { root.Add(new Label("No active board.")); return; }
            root.Add(new Label("FOCUS • " + board.name) { style = { fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 8 } });
            var cards = TaskQueries.AllCards(board).Where(c => c.favorite || c.priority >= TaskPriority.High || TaskQueries.IsDueToday(c) || TaskQueries.IsOverdue(c)).OrderBy(c => TaskQueries.IsOverdue(c) ? 0 : c.priority >= TaskPriority.High ? 1 : 2).ThenBy(c => c.dueDate).Take(12).ToList();
            if (cards.Count == 0) { root.Add(new Label("Nothing urgent. Nice!")); return; }
            foreach (var c in cards)
            {
                var local = c; var row = new Button(() => { var w = EditorWindow.GetWindow<TaskManagerWindow>("Task Manager"); w.SetActiveBoard(board); w.SelectCard(local); }) { text = $"{Glyph(c.priority)}  {c.title}" }; row.style.unityTextAlign = TextAnchor.MiddleLeft; row.style.marginBottom = 3; root.Add(row);
            }
        }
        private static string Glyph(TaskPriority p) => p switch { TaskPriority.Critical => "🔥", TaskPriority.High => "▲", TaskPriority.Medium => "•", _ => "▽" };
    }
}