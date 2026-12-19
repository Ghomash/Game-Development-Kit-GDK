using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public sealed class TaskCardView : VisualElement
    {
        private readonly TaskCard card;
        private readonly TaskList list;
        private readonly TaskManagerWindow window;

        private Label typeIcon;
        private Label titleLabel;
        private Image thumbnailImage;
        private Label descriptionLabel;
        private Label favoriteLabel;
        private Label progressLabel;
        private VisualElement progressFill;
        private VisualElement progressBar;
        private VisualElement progressRow;
        private Label priorityLabel;
        private Label typeLabel;
        private Label assigneeLabel;
        private Label estimateLabel;
        private Label attachmentLabel;
        private Label commentLabel;
        private Label blockedLabel;
        private VisualElement labelsRoot;
        private Label dueLabel;
        private readonly Label timerLabel;
        private VisualElement checklistRoot;

        public TaskCard Card => card;

        public TaskCardView(TaskCard card, TaskList list, TaskManagerWindow window)
        {
            this.card = card;
            this.list = list;
            this.window = window;

            userData = card;
            AddToClassList("task-card");
            pickingMode = PickingMode.Position;
            style.marginBottom = 4;
            style.minHeight = 0;
            style.paddingLeft = 8;
            style.paddingRight = 8;
            style.paddingTop = 6;
            style.paddingBottom = 6;
            style.backgroundColor = window.GetCardBackground(card == window.SelectedCard);
            style.borderTopLeftRadius = 8;
            style.borderTopRightRadius = 8;
            style.borderBottomLeftRadius = 8;
            style.borderBottomRightRadius = 8;
            style.borderLeftWidth = 3;
            style.borderLeftColor = window.GetPriorityColor(card.priority);

            var titleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, minHeight = 20 } };
            typeIcon = new Label();
            typeIcon.style.width = 20;
            typeIcon.style.unityTextAlign = TextAnchor.MiddleCenter;
            titleRow.Add(typeIcon);

            thumbnailImage = new Image();
            thumbnailImage.scaleMode = ScaleMode.ScaleToFit;
            thumbnailImage.style.width = 28;
            thumbnailImage.style.height = 28;
            thumbnailImage.style.marginLeft = 2;
            thumbnailImage.style.marginRight = 5;
            thumbnailImage.pickingMode = PickingMode.Ignore;
            titleRow.Add(thumbnailImage);

            titleLabel = new Label();
            titleLabel.style.flexGrow = 1;
            titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLabel.style.fontSize = 11;
            titleLabel.style.whiteSpace = WhiteSpace.NoWrap;
            titleRow.Add(titleLabel);

            favoriteLabel = new Label();
            favoriteLabel.style.width = 20;
            favoriteLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            favoriteLabel.style.color = new Color(1f, 0.75f, 0.2f);
            favoriteLabel.tooltip = "Toggle favorite";
            favoriteLabel.RegisterCallback<ClickEvent>(evt =>
            {
                card.favorite = !card.favorite;
                TaskDataManager.MarkChanged(card, false);
                RefreshVisual();
                evt.StopPropagation();
            });
            titleRow.Add(favoriteLabel);
            Add(titleRow);

            descriptionLabel = new Label();
            descriptionLabel.style.marginTop = 2;
            descriptionLabel.style.color = new Color(0.67f, 0.69f, 0.73f);
            descriptionLabel.style.fontSize = 10;
            descriptionLabel.style.whiteSpace = WhiteSpace.Normal;
            descriptionLabel.style.minHeight = 0;
            descriptionLabel.style.maxHeight = 24;
            Add(descriptionLabel);

            progressRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 4, minHeight = 0 } };
            progressBar = new VisualElement { style = { flexGrow = 1, height = 5, backgroundColor = new Color(0.25f, 0.26f, 0.29f), borderTopLeftRadius = 3, borderTopRightRadius = 3, borderBottomLeftRadius = 3, borderBottomRightRadius = 3 } };
            progressFill = new VisualElement { style = { height = 5, borderTopLeftRadius = 3, borderTopRightRadius = 3, borderBottomLeftRadius = 3, borderBottomRightRadius = 3 } };
            progressBar.Add(progressFill);
            progressRow.Add(progressBar);
            progressLabel = new Label();
            progressLabel.style.fontSize = 9;
            progressLabel.style.color = new Color(0.65f, 0.67f, 0.7f);
            progressLabel.style.marginLeft = 4;
            progressRow.Add(progressLabel);
            Add(progressRow);

            checklistRoot = new VisualElement { style = { flexDirection = FlexDirection.Column, marginTop = 3, minHeight = 0 } };
            Add(checklistRoot);

            var meta = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 2, minHeight = 0 } };
            priorityLabel = MetaLabel(); meta.Add(priorityLabel);
            typeLabel = MetaLabel(); meta.Add(typeLabel);
            assigneeLabel = MetaLabel(); meta.Add(assigneeLabel);
            estimateLabel = MetaLabel(); meta.Add(estimateLabel);
            attachmentLabel = MetaLabel(); meta.Add(attachmentLabel);
            commentLabel = MetaLabel(); meta.Add(commentLabel);
            blockedLabel = MetaLabel(); meta.Add(blockedLabel);
            Add(meta);

            labelsRoot = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 2, minHeight = 0 } };
            Add(labelsRoot);

            dueLabel = new Label();
            dueLabel.style.fontSize = 9;
            dueLabel.style.marginTop = 2;
            Add(dueLabel);

            timerLabel = new Label();
            timerLabel.style.fontSize = 9;
            timerLabel.style.color = new Color(1f, 0.75f, 0.25f);
            timerLabel.style.marginTop = 2;
            Add(timerLabel);

            RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.ctrlKey || evt.commandKey) { TaskSelectionService.Toggle(card); RefreshVisual(); }
                else { TaskSelectionService.Clear(); window.SelectCard(card); }
            });
            RegisterCallback<ContextClickEvent>(evt => { window.ShowCardContextMenu(card, list, evt); evt.StopPropagation(); });
            this.AddManipulator(new CardDragManipulator(this, card, list, window));
            RegisterCallback<PointerDownEvent>(evt => { if (evt.button == 1) evt.StopPropagation(); });

            RefreshVisual();
            RefreshTimer();
        }

        private static Label MetaLabel()
        {
            return new Label { style = { fontSize = 9, marginRight = 6 } };
        }

        public void RefreshVisual()
        {
            var mode = window.ActiveBoard != null ? window.ActiveBoard.cardDisplayMode : TaskCardDisplayMode.Summary;
            bool detailMode = mode == TaskCardDisplayMode.Detail;
            bool checklistMode = mode == TaskCardDisplayMode.Checklist;
            bool allMode = mode == TaskCardDisplayMode.All;
            var board = window.ActiveBoard;
            var density = board != null ? board.cardDensity : TaskViewDensity.Comfortable;
            // Automatic compaction keeps large lists readable without hiding information.
            if (TaskManagerPreferences.AutoCompact && density == TaskViewDensity.Comfortable && list != null)
            {
                int activeCount = list.cards?.Count(c => c != null && !c.archived) ?? 0;
                if (activeCount >= TaskManagerPreferences.DenseThreshold) density = TaskViewDensity.Dense;
                else if (activeCount >= TaskManagerPreferences.CompactThreshold) density = TaskViewDensity.Compact;
            }
            float vPad = density == TaskViewDensity.Dense ? 4f : density == TaskViewDensity.Compact ? 5f : 6f;
            float hPad = density == TaskViewDensity.Dense ? 6f : density == TaskViewDensity.Compact ? 7f : 8f;
            style.paddingTop = vPad; style.paddingBottom = vPad; style.paddingLeft = hPad; style.paddingRight = hPad;
            thumbnailImage.style.width = density == TaskViewDensity.Dense ? 22 : density == TaskViewDensity.Compact ? 24 : 28;
            thumbnailImage.style.height = thumbnailImage.style.width;
            bool hasChecklist = card.checklist != null && card.checklist.Count > 0;

            style.backgroundColor = window.GetCardBackground(card == window.SelectedCard);
            style.borderLeftColor = window.GetPriorityColor(card.priority);
            typeIcon.text = TypeGlyph(card.type);
            typeIcon.style.color = window.GetPriorityColor(card.priority);
            titleLabel.text = card.title ?? "Untitled Task";
            favoriteLabel.text = card.favorite ? "★" : "";

            Texture2D preview = null;
            if (TaskManagerPreferences.ShowUnityThumbnails && board != null && board.showThumbnails && card.attachments != null)
            {
                foreach (var attachment in card.attachments)
                {
                    if (attachment == null || !attachment.IsValid()) continue;
                    preview = attachment.GetThumbnail();
                    if (preview != null) break;
                }
            }
            thumbnailImage.image = preview;
            thumbnailImage.style.display = preview != null ? DisplayStyle.Flex : DisplayStyle.None;

            string summary = string.IsNullOrWhiteSpace(card.description) ? "" : Summarize(card.description, (detailMode || allMode) ? 180 : 95);
            descriptionLabel.text = summary;
            bool showDescription = TaskManagerPreferences.ShowDescriptions || detailMode || checklistMode || allMode;
            descriptionLabel.style.display = showDescription && !string.IsNullOrEmpty(summary) ? DisplayStyle.Flex : DisplayStyle.None;

            bool showProgress = (checklistMode || allMode) && hasChecklist;
            progressRow.style.display = showProgress ? DisplayStyle.Flex : DisplayStyle.None;
            progressLabel.text = showProgress ? $"{card.ChecklistDoneCount}/{card.checklist.Count}" : "";
            progressLabel.style.display = showProgress ? DisplayStyle.Flex : DisplayStyle.None;
            progressBar.style.display = showProgress ? DisplayStyle.Flex : DisplayStyle.None;
            if (showProgress)
            {
                progressFill.style.width = Length.Percent(card.ChecklistProgress * 100f);
                progressFill.style.backgroundColor = card.IsFullyDone ? new Color(0.25f, 0.75f, 0.4f) : new Color(0.3f, 0.65f, 1f);
            }

            checklistRoot.Clear();
            bool showChecklistText = (checklistMode || allMode) && hasChecklist;
            checklistRoot.style.display = showChecklistText ? DisplayStyle.Flex : DisplayStyle.None;
            if (showChecklistText)
            {
                int maxItems = detailMode ? 8 : 6;
                foreach (var item in card.checklist.Where(x => x != null).Take(maxItems))
                {
                    var itemLabel = new Label((item.isDone ? "✓ " : "□ ") + (item.text ?? ""));
                    itemLabel.style.fontSize = 9;
                    itemLabel.style.color = item.isDone ? new Color(0.48f, 0.72f, 0.56f) : new Color(0.69f, 0.71f, 0.75f);
                    itemLabel.style.whiteSpace = WhiteSpace.NoWrap;
                    itemLabel.style.marginBottom = 1;
                    checklistRoot.Add(itemLabel);
                }
                if (card.checklist.Count > maxItems)
                    checklistRoot.Add(new Label($"+ {card.checklist.Count - maxItems} more") { style = { fontSize = 8, color = new Color(0.48f, 0.51f, 0.55f) } });
            }

            SetMeta(priorityLabel, card.priority.ToString(), window.GetPriorityColor(card.priority));
            SetMeta(typeLabel, (detailMode || allMode) ? card.type.ToString() : "", new Color(0.6f, 0.72f, 0.86f));
            SetMeta(assigneeLabel, board != null && board.showAssignee && !string.IsNullOrWhiteSpace(card.assignee) ? "@" + card.assignee : "", new Color(0.58f, 0.72f, 0.86f));
            SetMeta(estimateLabel, board != null && board.showEstimate && card.estimateMinutes > 0 ? FormatMinutes(card.estimateMinutes) : "", new Color(0.66f, 0.68f, 0.72f));
            SetMeta(attachmentLabel, board != null && board.showReferences && card.attachments != null && card.attachments.Count > 0 ? $"📎 {card.attachments.Count}" : "", new Color(0.66f, 0.68f, 0.72f));
            SetMeta(commentLabel, card.comments != null && card.comments.Count > 0 ? $"💬 {card.comments.Count}" : "", new Color(0.66f, 0.68f, 0.72f));
            SetMeta(blockedLabel, card.blocked ? "BLOCKED" : "", new Color(1f, 0.35f, 0.35f));

            labelsRoot.Clear();
            bool labelsEnabled = TaskManagerPreferences.ShowLabels && (board == null || board.showLabels);
            labelsRoot.style.display = ((checklistMode && !allMode) || !labelsEnabled) ? DisplayStyle.None : DisplayStyle.Flex;
            if (!(checklistMode && !allMode) && labelsEnabled && card.labels != null)
            {
                foreach (var label in card.labels.Take(detailMode ? 8 : 5))
                {
                    if (label == null) continue;
                    var chip = new Label(label.name);
                    chip.style.backgroundColor = label.color;
                    chip.style.color = Readable(label.color);
                    chip.style.fontSize = 9;
                    chip.style.paddingLeft = 5; chip.style.paddingRight = 5;
                    chip.style.paddingTop = 2; chip.style.paddingBottom = 2;
                    chip.style.marginRight = 3; chip.style.marginBottom = 2;
                    chip.style.borderTopLeftRadius = 4; chip.style.borderTopRightRadius = 4;
                    chip.style.borderBottomLeftRadius = 4; chip.style.borderBottomRightRadius = 4;
                    labelsRoot.Add(chip);
                }
            }

            if (TaskManagerPreferences.ShowDueDates && (board == null || board.showDueDate))
            {
            if (!string.IsNullOrWhiteSpace(card.dueDate))
            {
                dueLabel.text = "◷ " + (TaskQueries.IsOverdue(card) ? "Overdue " : TaskQueries.IsDueToday(card) ? "Today" : card.dueDate);
                dueLabel.style.color = TaskQueries.IsOverdue(card) ? new Color(1f, 0.35f, 0.35f) : TaskQueries.IsDueToday(card) ? new Color(1f, 0.75f, 0.25f) : new Color(0.64f, 0.67f, 0.72f);
                dueLabel.style.display = DisplayStyle.Flex;
            }
            else dueLabel.style.display = DisplayStyle.None;
            }
            else dueLabel.style.display = DisplayStyle.None;

            RefreshTimer();
        }

        private static void SetMeta(Label label, string text, Color color)
        {
            label.text = text;
            label.style.color = color;
            label.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public void RefreshTimer()
        {
            timerLabel.text = window.GetTimerText(card.id);
            timerLabel.style.display = string.IsNullOrEmpty(timerLabel.text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static string TypeGlyph(TaskType type) => type switch
        {
            TaskType.Bug => "🐛", TaskType.Feature => "🎮", TaskType.Art => "🎨", TaskType.Animation => "🎞", TaskType.Audio => "🎧",
            TaskType.Code => "💻", TaskType.LevelDesign => "🗺", TaskType.QA => "🧪", TaskType.Optimization => "⚡", TaskType.TechDebt => "🔧", _ => "•"
        };

        private static string FormatMinutes(int m) => m >= 60 ? $"{m / 60}h {m % 60}m" : $"{m}m";
        private static string Summarize(string s, int max) => string.IsNullOrEmpty(s) || s.Length <= max ? s : s.Substring(0, max - 1).TrimEnd() + "…";
        private static Color Readable(Color c) => (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) > 0.58f ? Color.black : Color.white;
    }
}
