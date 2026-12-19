using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public sealed class TaskBoardSettingsWindow : EditorWindow
    {
        private TaskBoard board;
        public static void Open(TaskBoard board)
        {
            var w = GetWindow<TaskBoardSettingsWindow>("Board View Settings"); w.board = board; w.minSize = new Vector2(420, 420); w.ShowUtility();
        }
        private void CreateGUI()
        {
            rootVisualElement.Clear(); rootVisualElement.style.paddingLeft = 12; rootVisualElement.style.paddingRight = 12; rootVisualElement.style.paddingTop = 10;
            if (board == null) { rootVisualElement.Add(new Label("No board.")); return; }
            rootVisualElement.Add(new Label("Board View & Card Settings") { style = { fontSize = 15, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 10 } });
            var mode = new EnumField("Card Mode", board.cardDisplayMode); rootVisualElement.Add(mode);
            var density = new EnumField("Density", board.cardDensity); rootVisualElement.Add(density);
            rootVisualElement.Add(MakeToggle("Show Labels", board.showLabels, v => board.showLabels = v));
            rootVisualElement.Add(MakeToggle("Show Assignee", board.showAssignee, v => board.showAssignee = v));
            rootVisualElement.Add(MakeToggle("Show Estimate", board.showEstimate, v => board.showEstimate = v));
            rootVisualElement.Add(MakeToggle("Show References", board.showReferences, v => board.showReferences = v));
            rootVisualElement.Add(MakeToggle("Show Due Date", board.showDueDate, v => board.showDueDate = v));
            rootVisualElement.Add(MakeToggle("Show Thumbnails", board.showThumbnails, v => board.showThumbnails = v));
            rootVisualElement.Add(MakeToggle("Show Scene Markers", board.showSceneMarkers, v => board.showSceneMarkers = v));
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 12 } };
            row.Add(new Button(() => { board.cardDisplayMode = (TaskCardDisplayMode)mode.value; board.cardDensity = (TaskViewDensity)density.value; TaskDataManager.MarkBoardChanged(board); }) { text = "Apply" });
            row.Add(new Button(() => Close()) { text = "Close" }); rootVisualElement.Add(row);
        }
        private static Toggle MakeToggle(string text, bool value, System.Action<bool> setter)
        {
            var t = new Toggle(text) { value = value }; t.RegisterValueChangedCallback(e => { setter(e.newValue); }); return t;
        }
    }
}