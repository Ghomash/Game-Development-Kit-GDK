using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public sealed class LabelManagerWindow : EditorWindow
    {
        private TaskBoard currentBoard;
        private VisualElement listRoot;
        private Label statusLabel;

        public static LabelManagerWindow Open(TaskBoard board)
        {
            var w = GetWindow<LabelManagerWindow>("Task Labels");
            w.currentBoard = board;
            w.minSize = new Vector2(460, 430);
            w.Show();
            w.Refresh();
            return w;
        }

        private void CreateGUI() => Refresh();

        private void Refresh()
        {
            var root = rootVisualElement;
            root.Clear();
            root.style.paddingLeft = 10;
            root.style.paddingRight = 10;
            root.style.paddingTop = 8;
            root.style.paddingBottom = 10;

            var header = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 8 } };
            header.Add(new Label("Board Labels") { style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 14 } });
            header.Add(new Button(AddDefaultLabels) { text = "Add Default Labels" });
            root.Add(header);

            statusLabel = new Label { style = { fontSize = 10, color = new Color(0.50f, 0.55f, 0.60f), marginBottom = 6 } };
            root.Add(statusLabel);
            listRoot = new VisualElement();
            root.Add(listRoot);

            if (currentBoard == null)
            {
                statusLabel.text = "No board selected.";
                return;
            }

            var addRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };
            addRow.Add(new Button(AddDefaultLabels) { text = "+ Add Missing Defaults", style = { flexGrow = 1 } });
            addRow.Add(new Button(AddNewLabel) { text = "+ New Label", style = { marginLeft = 5 } });
            root.Add(addRow);

            foreach (var label in currentBoard.globalLabels?.ToArray() ?? Array.Empty<TaskLabel>())
            {
                if (label == null) continue;
                var local = label;
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 5 } };
                var swatch = new VisualElement { style = { width = 20, height = 20, marginRight = 6, backgroundColor = local.color, borderTopLeftRadius = 4, borderTopRightRadius = 4, borderBottomLeftRadius = 4, borderBottomRightRadius = 4 } };
                row.Add(swatch);

                var name = new TextField { value = local.name, style = { flexGrow = 1 } };
                name.RegisterValueChangedCallback(e =>
                {
                    if (local.name == e.newValue) return;
                    TaskHistory.CaptureBeforeChange();
                    local.name = e.newValue ?? "Label";
                    PropagateLabel(local);
                    TaskDataManager.MarkBoardChanged(currentBoard, false);
                    statusLabel.text = "Label updated.";
                });
                row.Add(name);

                var colorBox = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginLeft = 5 } };
                var color = new ColorField { value = local.color, showEyeDropper = true, style = { width = 120 } };
                color.tooltip = "Click the color field to open Unity's color picker.";
                color.RegisterValueChangedCallback(e =>
                {
                    TaskHistory.CaptureBeforeChange();
                    local.color = e.newValue;
                    swatch.style.backgroundColor = local.color;
                    PropagateLabel(local);
                    TaskDataManager.MarkBoardChanged(currentBoard, false);
                    statusLabel.text = "Label color updated.";
                });
                colorBox.Add(color);
                row.Add(colorBox);

                row.Add(new Button(() => { TaskHistory.CaptureBeforeChange(); RemoveLabel(local); }) { text = "Delete", style = { marginLeft = 5 } });
                listRoot.Add(row);
            }

            statusLabel.text = $"{currentBoard.globalLabels?.Count ?? 0} labels. Default presets can be added without creating duplicates.";
        }

        private void AddDefaultLabels()
        {
            if (currentBoard == null) return;
            TaskHistory.CaptureBeforeChange();
            var added = LabelPresetLibrary.AddMissingToBoard(currentBoard);
            TaskDataManager.MarkBoardChanged(currentBoard, false);
            Refresh();
            statusLabel.text = added == 0 ? "All default labels already exist." : $"Added {added} default label(s).";
        }

        private void AddNewLabel()
        {
            if (currentBoard == null) return;
            TaskHistory.CaptureBeforeChange();
            currentBoard.globalLabels.Add(new TaskLabel { name = "New Label", color = new Color(0.35f, 0.65f, 0.95f) });
            TaskDataManager.MarkBoardChanged(currentBoard, false);
            Refresh();
        }

        private void RemoveLabel(TaskLabel label)
        {
            if (currentBoard == null || label == null) return;
            currentBoard.globalLabels.Remove(label);
            foreach (var list in currentBoard.lists ?? new System.Collections.Generic.List<TaskList>())
            foreach (var card in list.cards ?? new System.Collections.Generic.List<TaskCard>())
                card.labels?.RemoveAll(x => x != null && x.id == label.id);
            TaskDataManager.MarkBoardChanged(currentBoard, false);
            Refresh();
        }

        private void PropagateLabel(TaskLabel source)
        {
            if (currentBoard == null || source == null) return;
            foreach (var list in currentBoard.lists ?? new System.Collections.Generic.List<TaskList>())
            foreach (var card in list.cards ?? new System.Collections.Generic.List<TaskCard>())
            foreach (var label in card.labels ?? new System.Collections.Generic.List<TaskLabel>())
            {
                if (label == null || label.id != source.id) continue;
                label.name = source.name;
                label.color = source.color;
            }
        }
    }
}