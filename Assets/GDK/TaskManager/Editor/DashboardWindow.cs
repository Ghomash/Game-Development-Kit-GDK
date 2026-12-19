using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public sealed class DashboardWindow : EditorWindow
    {
        private TaskBoard board;
        private VisualElement root;
        public static void Open(TaskBoard board)
        {
            var w = GetWindow<DashboardWindow>("Task Dashboard"); w.board = board; w.minSize = new Vector2(720, 440); w.CreateGUI();
        }

        private void CreateGUI()
        {
            root = rootVisualElement; root.Clear(); root.style.paddingLeft = 14; root.style.paddingRight = 14; root.style.paddingTop = 12; root.style.backgroundColor = new Color(0.075f, 0.08f, 0.09f);
            if (board == null) { root.Add(new Label("No board selected.")); return; }
            var cards = TaskQueries.AllCards(board).ToList(); var done = cards.Count(c => IsDone(c, board)); var overdue = cards.Count(TaskQueries.IsOverdue); var high = cards.Count(c => c.priority >= TaskPriority.High); var estimate = cards.Sum(c => c.estimateMinutes);
            root.Add(new Label(board.name) { style = { fontSize = 20, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 12 } });
            var grid = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            AddStat(grid, "Tasks", cards.Count.ToString()); AddStat(grid, "Done", done.ToString()); AddStat(grid, "Overdue", overdue.ToString()); AddStat(grid, "High Risk", high.ToString()); AddStat(grid, "Estimated", FormatMinutes(estimate)); root.Add(grid);
            var recent = new VisualElement { style = { marginTop = 14, paddingTop = 10, paddingBottom = 10, paddingLeft = 10, paddingRight = 10, backgroundColor = new Color(0.125f, 0.13f, 0.145f) } }; recent.Add(new Label("Recently Updated") { style = { fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6 } }); foreach (var c in cards.OrderByDescending(c => c.updatedAtUtcTicks).Take(10)) recent.Add(new Label($"{c.type}  •  {c.title}  •  {c.updatedAtUtcTicks}") { style = { marginBottom = 3 } }); root.Add(recent);
            root.Add(new Label("Tip: Ctrl+Alt+K opens Quick Capture. Search supports type:bug priority:high due:today.") { style = { color = new Color(0.55f, 0.59f, 0.64f), marginTop = 12 } });
        }

        private static void AddStat(VisualElement root, string name, string value)
        {
            var box = new VisualElement { style = { flexGrow = 1, marginRight = 7, paddingTop = 10, paddingBottom = 10, paddingLeft = 10, backgroundColor = new Color(0.13f, 0.14f, 0.155f), borderTopLeftRadius = 7, borderTopRightRadius = 7, borderBottomLeftRadius = 7, borderBottomRightRadius = 7 } };
            box.Add(new Label(value) { style = { fontSize = 20, unityFontStyleAndWeight = FontStyle.Bold } }); box.Add(new Label(name) { style = { color = new Color(0.58f, 0.61f, 0.66f), fontSize = 10 } }); root.Add(box);
        }
        private static bool IsDone(TaskCard card, TaskBoard board) { var list = board.lists.FirstOrDefault(l => l.cards.Contains(card)); return list != null && (list.name.ToLowerInvariant().Contains("done") || list.name.ToLowerInvariant().Contains("complete")); }
        private static string FormatMinutes(int m) => m <= 0 ? "0m" : m >= 60 ? $"{m / 60}h {m % 60}m" : $"{m}m";
    }
}