using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;

using UnityEditor.ShortcutManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public class TaskManagerWindow : EditorWindow
    {
        

        [MenuItem("Window/Task Manager")]
        public static void ShowWindow()
        {
            var w = GetWindow<TaskManagerWindow>("Task Manager");
            w.minSize = new Vector2(980, 580);
            w.Show();
        }

        public static TaskManagerWindow ShowOrGet()
        {
            var w = GetWindow<TaskManagerWindow>("Task Manager");
            w.minSize = new Vector2(980, 580);
            w.Show();
            return w;
        }

        [MenuItem("GameObject/Create Task from Selection", false, 20)]
        private static void CreateTaskFromHierarchy()
        {
            var obj = Selection.activeGameObject;
            if (obj == null) return;
            var w = GetWindow<TaskManagerWindow>("Task Manager");
            w.CreateTaskWithAttachment(obj, TaskType.Task);
        }

        [MenuItem("Assets/Create Task from Selection", false, 20)]
        private static void CreateTaskFromProject()
        {
            var obj = Selection.activeObject;
            if (obj == null) return;
            var w = GetWindow<TaskManagerWindow>("Task Manager");
            w.CreateTaskWithAttachment(obj, TaskType.Task);
        }

        public VisualElement Root => rootVisualElement;
        public TaskBoard ActiveBoard => activeBoard;
        public TaskCard selectedCard;
        public TaskBoard activeBoard;
        public TaskCard SelectedCard => selectedCard;

        private ScrollView boardScroll;
        private ScrollView detailScroll;
        private VisualElement detailHost;
        private ToolbarMenu boardMenu;
        private ToolbarMenu sortMenu;
        private ToolbarMenu displayMenu;
        private ToolbarMenu moreMenu;
        private ToolbarSearchField searchField;
        private Toggle overdueToggle, todayToggle, highToggle, unassignedToggle, favoriteToggle, unityToggle;
        private Label boardStats;
        private Label modeLabel;
        private string searchQuery = "";
        private readonly Dictionary<string, TimerState> timers = new Dictionary<string, TimerState>();
        private readonly Dictionary<string, TaskCardView> cardViews = new Dictionary<string, TaskCardView>();
        private bool detailTimerVisible;
        private Label detailTimerLabel;
        private string selectedLabelId;

        private sealed class TimerState
        {
            public float Remaining;
            public bool Paused;
            public DateTime? EndTime;
        }

        private void OnEnable()
        {
            TaskManagerPreferences.OnChanged -= OnPreferencesChanged;
            TaskManagerPreferences.OnChanged += OnPreferencesChanged;
            TaskDataManager.Load();
            EnsureStarterBoard();
            activeBoard = FindBoard(TaskDataManager.Data.activeBoardId) ?? TaskDataManager.Data.boards[0];
            TaskDataManager.OnChanged += OnTaskChanged;
            EditorApplication.update += EditorTick;
        }

        private void OnDisable()
        {
            TaskManagerPreferences.OnChanged -= OnPreferencesChanged;
            TaskDataManager.OnChanged -= OnTaskChanged;
            EditorApplication.update -= EditorTick;
        }

        private void CreateGUI()
        {
            rootVisualElement.Clear();
            rootVisualElement.style.flexDirection = FlexDirection.Column;
            rootVisualElement.style.backgroundColor = TaskManagerPreferences.WindowBackground;
            BuildToolbar();
            BuildWorkspace();
            RegisterShortcuts();
            RefreshBoard();
        }

        private void BuildToolbar()
        {
            var top = new VisualElement { style = { backgroundColor = TaskManagerPreferences.ToolbarBackground, paddingLeft = 8, paddingRight = 8, paddingTop = 6, paddingBottom = 6 } };

            var row1 = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, minHeight = 26 } };
            boardMenu = new ToolbarMenu { style = { minWidth = 175, marginRight = 4 } };
            row1.Add(boardMenu);
            row1.Add(new ToolbarButton(() => AddCard(GetPreferredList(), TaskType.Task)) { text = "+ Task" });
            row1.Add(new ToolbarButton(() => QuickCaptureWindow.Open(this)) { text = "Quick Capture" });
            row1.Add(new VisualElement { style = { flexGrow = 1 } });
            searchField = new ToolbarSearchField { style = { width = 310 } };
            searchField.tooltip = "Search text or queries: type:bug priority:high due:today favorite:true has:unity";
            searchField.RegisterValueChangedCallback(e => { searchQuery = e.newValue ?? ""; RefreshBoard(); });
            row1.Add(searchField);
            row1.Add(new ToolbarButton(() => TaskManagerSettingsWindow.ShowWindow()) { text = "Settings" });
            top.Add(row1);

            var row2 = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 5 } };
            overdueToggle = new ToolbarToggle { text = "Overdue" };
            todayToggle = new ToolbarToggle { text = "Today" };
            highToggle = new ToolbarToggle { text = "High Risk" };
            unassignedToggle = new ToolbarToggle { text = "Unassigned" };
            favoriteToggle = new ToolbarToggle { text = "★ Favorites" };
            unityToggle = new ToolbarToggle { text = "Unity" };
            overdueToggle.RegisterValueChangedCallback(_ => RefreshBoard());
            todayToggle.RegisterValueChangedCallback(_ => RefreshBoard());
            highToggle.RegisterValueChangedCallback(_ => RefreshBoard());
            unassignedToggle.RegisterValueChangedCallback(_ => RefreshBoard());
            favoriteToggle.RegisterValueChangedCallback(_ => RefreshBoard());
            unityToggle.RegisterValueChangedCallback(_ => RefreshBoard());
            row2.Add(overdueToggle); row2.Add(todayToggle); row2.Add(highToggle); row2.Add(unassignedToggle); row2.Add(favoriteToggle); row2.Add(unityToggle);

            sortMenu = new ToolbarMenu { style = { marginLeft = 6 } };
            displayMenu = new ToolbarMenu { style = { marginLeft = 5, width = 120 } };
            row2.Add(sortMenu);
            row2.Add(displayMenu);
            moreMenu = new ToolbarMenu { text = "More", style = { marginLeft = 5, width = 70 } };
            row2.Add(moreMenu);

            row2.Add(new VisualElement { style = { flexGrow = 1 } });
            boardStats = new Label { style = { color = new Color(0.65f, 0.68f, 0.72f) } };
            row2.Add(boardStats);
            top.Add(row2);
            rootVisualElement.Add(top);
        }

        private void BuildWorkspace()
        {
            boardScroll = new ScrollView(ScrollViewMode.Horizontal)
            {
                style = { flexGrow = 1, paddingLeft = 8, paddingRight = 8, paddingTop = 8, paddingBottom = 8 }
            };

            if (!TaskManagerPreferences.InspectorVisible)
            {
                detailHost = null;
                rootVisualElement.Add(boardScroll);
                return;
            }

            var split = new TwoPaneSplitView(1, TaskManagerPreferences.InspectorWidth, TwoPaneSplitViewOrientation.Horizontal)
            { style = { flexGrow = 1 } };
            detailScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                style = { width = TaskManagerPreferences.InspectorWidth, minWidth = 300, backgroundColor = TaskManagerPreferences.PanelBackground, paddingLeft = 12, paddingRight = 12, paddingTop = 10, paddingBottom = 14 }
            };
            detailHost = detailScroll;
            split.Add(boardScroll);
            split.Add(detailScroll);
            rootVisualElement.Add(split);
            ShowCardDetails(null);
        }

        private void RegisterShortcuts()
        {
            rootVisualElement.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape)
                {
                    SelectCard(null);
                    evt.StopPropagation();
                    return;
                }

                if (evt.keyCode == KeyCode.Return && selectedCard != null && !IsTextEditingTarget(evt.target))
                {
                    ShowCardDetails(selectedCard);
                    evt.StopPropagation();
                }
            }, TrickleDown.TrickleDown);
        }

        private static bool IsTextEditingTarget(IEventHandler target)
        {
            return target is TextField || target is TextElement;
        }

        [Shortcut("Task Manager/New Task", KeyCode.N, ShortcutModifiers.Control | ShortcutModifiers.Alt)]
        private static void ShortcutNewTask()
        {
            var w = GetWindow<TaskManagerWindow>("Task Manager");
            if (w.activeBoard == null) return;
            w.AddCard(w.GetPreferredList(), TaskType.Task);
        }

        [Shortcut("Task Manager/Quick Capture", KeyCode.K, ShortcutModifiers.Control | ShortcutModifiers.Alt)]
        private static void ShortcutQuickCapture()
        {
            QuickCaptureWindow.Open(GetWindow<TaskManagerWindow>("Task Manager"));
        }

        [Shortcut("Task Manager/Focus Search", KeyCode.F, ShortcutModifiers.Control | ShortcutModifiers.Alt)]
        private static void ShortcutFocusSearch()
        {
            var w = GetWindow<TaskManagerWindow>("Task Manager");
            w.FocusSearchField();
        }

        [Shortcut("Task Manager/Undo", KeyCode.Z, ShortcutModifiers.Control | ShortcutModifiers.Alt)]
        private static void ShortcutUndo() => TaskHistory.Undo();

        [Shortcut("Task Manager/Redo", KeyCode.Z, ShortcutModifiers.Control | ShortcutModifiers.Alt | ShortcutModifiers.Shift)]
        private static void ShortcutRedo() => TaskHistory.Redo();

        [Shortcut("Task Manager/Save", KeyCode.S, ShortcutModifiers.Control | ShortcutModifiers.Alt)]
        private static void ShortcutSave() => TaskDataManager.Save();

        [Shortcut("Task Manager/Delete Selected", KeyCode.Delete, ShortcutModifiers.Control | ShortcutModifiers.Alt)]
        private static void ShortcutDelete()
        {
            GetWindow<TaskManagerWindow>("Task Manager").DeleteSelectedCard();
        }

        public void ApplySearchQuery(string query)
        {
            searchQuery = query ?? "";
            if (searchField != null) searchField.SetValueWithoutNotify(searchQuery);
            RefreshBoard();
        }

        public void FocusSearchField()
        {
            if (searchField == null) return;
            searchField.Focus();
            searchField.schedule.Execute(() => searchField.Focus());
        }

        private void OnTaskChanged(TaskChangeEvent evt)
        {
            if (rootVisualElement == null || activeBoard == null) return;
            if (evt.Board != null && evt.Board != activeBoard && evt.Kind != TaskChangeKind.Unknown) return;
            if (evt.Kind == TaskChangeKind.Updated && evt.Card != null)
            {
                RefreshCardView(evt.Card);
                UpdateDetailTimerOnly();
                return;
            }
            RefreshBoard();
            if (selectedCard != null && (evt.Kind == TaskChangeKind.Created || evt.Kind == TaskChangeKind.Moved || evt.Kind == TaskChangeKind.BoardChanged))
                ShowCardDetails(selectedCard);
        }

        private void RefreshCardView(TaskCard card)
        {
            if (card == null) return;
            if (cardViews.TryGetValue(card.id, out var view))
            {
                view.RefreshVisual();
                view.RefreshTimer();
            }
        }

        private void EditorTick()
        {
            bool timerChanged = false;
            foreach (var pair in timers.ToList())
            {
                var t = pair.Value;
                if (t.Paused || !t.EndTime.HasValue) continue;
                var remaining = Mathf.Max(0, (float)(t.EndTime.Value - DateTime.Now).TotalSeconds);
                if (Mathf.Abs(remaining - t.Remaining) >= 0.25f) { t.Remaining = remaining; timerChanged = true; }
                if (t.Remaining <= 0 && t.EndTime.HasValue)
                {
                    t.EndTime = null; t.Paused = false; EditorApplication.Beep(); timerChanged = true;
                }
            }
            if (!timerChanged) return;
            foreach (var view in cardViews.Values) view.RefreshTimer();
            UpdateDetailTimerOnly();
        }

        private void OnPreferencesChanged()
        {
            if (rootVisualElement == null) return;
            bool hasBoard = activeBoard != null;
            if (!hasBoard) return;
            CreateGUI();
        }

        private void UpdateDetailTimerOnly()
        {
            if (!detailTimerVisible || detailTimerLabel == null || selectedCard == null) return;
            detailTimerLabel.text = GetTimerText(selectedCard.id);
        }

        private void EnsureStarterBoard()
        {
            if (TaskDataManager.Data.boards.Count > 0) return;
            var board = CreateGameDevTemplate("Peak Rally");
            TaskDataManager.Data.boards.Add(board);
            TaskDataManager.Data.activeBoardId = board.id;
            TaskDataManager.MarkDirty(false);
        }

        public static TaskBoard CreateGameDevTemplate(string name)
        {
            var board = new TaskBoard { name = name };
            board.lists.Add(new TaskList { name = "Backlog" });
            board.lists.Add(new TaskList { name = "Ready" });
            board.lists.Add(new TaskList { name = "In Progress", wipLimit = 3 });
            board.lists.Add(new TaskList { name = "Review", wipLimit = 3 });
            board.lists.Add(new TaskList { name = "QA" });
            board.lists.Add(new TaskList { name = "Done" });
            LabelPresetLibrary.AddMissingToBoard(board);
            TaskTemplateService.EnsureDefaults(TaskDataManager.Data);
            board.templates = TaskTemplateService.Defaults();
            return board;
        }

        public void SetActiveBoard(TaskBoard board)
        {
            if (board == null || activeBoard == board) return;
            activeBoard = board;
            TaskDataManager.Data.activeBoardId = board.id;
            selectedCard = null;
            TaskDataManager.MarkBoardChanged(board);
        }

        public void SelectCard(TaskCard card)
        {
            selectedCard = card;
            ShowCardDetails(card);
            RefreshBoardSelectionOnly();
        }

        private void CreateNewBoard()
        {
            TaskHistory.CaptureBeforeChange();
            var board = CreateGameDevTemplate("New Board");
            TaskDataManager.Data.boards.Add(board);
            activeBoard = board;
            TaskDataManager.Data.activeBoardId = board.id;
            TaskDataManager.MarkBoardChanged(board);
        }

        private void AddList()
        {
            if (activeBoard == null) return;
            TaskHistory.CaptureBeforeChange();
            var list = new TaskList { name = "New List" };
            activeBoard.lists.Add(list);
            TaskDataManager.MarkListChanged(list);
        }

        private TaskList GetPreferredList() => activeBoard?.lists.FirstOrDefault(l => l.name.IndexOf("progress", StringComparison.OrdinalIgnoreCase) >= 0) ?? activeBoard?.lists.FirstOrDefault();

        private void AddCard(TaskList list, TaskType type)
        {
            if (list == null || activeBoard == null) return;
            var card = TaskRepository.CreateTask(
                activeBoard.id, list.id, "New Task", string.Empty,
                TaskPriority.Medium, type);
            selectedCard = card;
            RefreshBoard();
            ShowCardDetails(card);
        }

        public TaskCard CreateTaskFromTemplateOrType(TaskType type, string titleSeed, UnityEngine.Object context)
        {
            var list = GetPreferredList(); if (list == null) return null;
            TaskTemplate template = null;
            TaskTemplateService.EnsureDefaults(TaskDataManager.Data);
            template = TaskDataManager.Data.templates.FirstOrDefault(t => t != null && t.type == type);
            var card = template != null ? TaskTemplateService.CreateCard(template, TaskContextUtility.ObjectName(context), TaskContextUtility.SceneName(context), TaskContextUtility.ComponentName(context)) : new TaskCard { title = titleSeed ?? "New Task", type = type, priority = type == TaskType.Bug ? TaskPriority.High : TaskPriority.Medium };
            if (!string.IsNullOrWhiteSpace(titleSeed)) card.title = template != null && template.titleFormat != "" && titleSeed != "Console Error" ? card.title : titleSeed;
            if (context != null) { var a = TaskAttachment.FromObject(context); if (a != null) card.attachments.Add(a); }
            TaskRepository.AddTask(activeBoard.id, list.id, card, "Created from Unity context");
            selectedCard = card;
            RefreshBoard(); ShowCardDetails(card);
            return card;
        }

        public void CreateTaskWithAttachment(UnityEngine.Object obj, TaskType type)
        {
            if (obj == null) return;
            var list = GetPreferredList(); if (list == null) return;
            var card = new TaskCard { title = obj.name, type = type };
            var attachment = TaskAttachment.FromObject(obj); if (attachment != null) card.attachments.Add(attachment);
            TaskRepository.AddTask(activeBoard.id, list.id, card, "Created from Unity selection");
            selectedCard = card;
            RefreshBoard();
            ShowCardDetails(card);
        }

        public TaskDropZone FindDropZoneUnderPointer(Vector2 pointer)
        {
            var picked = Root?.panel?.Pick(pointer);
            while (picked != null)
            {
                if (picked.userData is TaskDropZone zone) return zone;
                picked = picked.parent;
            }
            return null;
        }

        public void UpdateDragPreview(TaskDropZone zone, Vector2 pointer, TaskList sourceList, TaskCard card, VisualElement line)
        {
            if (line == null) return;
            if (zone == null || zone.List == null || (sourceList == zone.List && activeBoard.sortMode != BoardSortMode.Manual)) { line.style.display = DisplayStyle.None; return; }
            var container = zoneContainer(zone.List);
            if (container == null) { line.style.display = DisplayStyle.None; return; }
            var cardViews = container.Children()
                .Where(x => x is TaskCardView && ((TaskCardView)x).Card != card)
                .ToList();
            int index = CalculateInsertIndex(container, pointer, card);
            float y = index <= 0 ? container.worldBound.y + 2 : index >= cardViews.Count ? container.worldBound.yMax - 3 : cardViews[index].worldBound.y - 2;
            line.style.display = DisplayStyle.Flex;
            var local = Root.WorldToLocal(new Vector2(container.worldBound.x, y));
            line.style.left = local.x;
            line.style.top = local.y;
            line.style.width = container.resolvedStyle.width;
        }

        public void CommitCardDrop(TaskDropZone zone, Vector2 pointer, TaskList sourceList, TaskCard card)
        {
            if (zone == null || zone.List == null) return;
            var targetList = zone.List;
            if (sourceList == targetList && activeBoard.sortMode != BoardSortMode.Manual) return;
            TaskHistory.CaptureBeforeChange();
            var targetContainer = zoneContainer(targetList);
            int renderedCount = targetContainer == null ? 0 : targetContainer.Children().Count(x => x is TaskCardView && ((TaskCardView)x).Card != card);
            int newIndex = targetContainer == null ? targetList.cards.Count(c => !c.archived && c != card) : CalculateInsertIndex(targetContainer, pointer, card);
            newIndex = Mathf.Clamp(newIndex, 0, renderedCount > 0 ? renderedCount : targetList.cards.Count(c => !c.archived && c != card));
            sourceList.cards.Remove(card);
            if (sourceList == targetList) targetList.cards.Insert(newIndex, card);
            else targetList.cards.Insert(Mathf.Clamp(newIndex, 0, targetList.cards.Count), card);
            NormalizeOrders(sourceList); NormalizeOrders(targetList);
            TaskDataManager.MarkChanged(card, true, TaskChangeKind.Moved);
        }

        private int CalculateInsertIndex(VisualElement container, Vector2 pointer, TaskCard moving)
        {
            if (container == null) return 0;
            var children = container.Children()
                .Where(x => x is TaskCardView && ((TaskCardView)x).Card != moving)
                .ToList();
            for (int i = 0; i < children.Count; i++)
                if (pointer.y < children[i].worldBound.center.y) return i;
            return children.Count;
        }

        private VisualElement zoneContainer(TaskList list) => boardScroll?.Query<VisualElement>().Where(e => e.userData is TaskDropZone).ToList().FirstOrDefault(e => ((TaskDropZone)e.userData).List == list);
        private static void NormalizeOrders(TaskList list) { for (int i = 0; i < list.cards.Count; i++) list.cards[i].order = i; }

        private void RefreshBoard()
        {
            if (boardScroll == null || activeBoard == null) return;
            var horizontal = boardScroll.scrollOffset;
            boardScroll.Clear(); cardViews.Clear();
            BuildMenus();
            var all = TaskQueries.AllCards(activeBoard).ToList();
            var visible = TaskQueries.Filter(activeBoard, searchQuery, overdueToggle?.value == true, todayToggle?.value == true, highToggle?.value == true, unassignedToggle?.value == true)
                .Where(c => favoriteToggle?.value != true || c.favorite)
                .Where(c => unityToggle?.value != true || (c.attachments != null && c.attachments.Count > 0))
                .ToList();
            boardStats.text = $"{all.Count} tasks  •  {all.Count(TaskQueries.IsOverdue)} overdue  •  {all.Count(c => c.priority >= TaskPriority.High)} high-risk  •  {visible.Count} shown";
            foreach (var list in activeBoard.lists) boardScroll.Add(CreateListColumn(list, visible));
            boardScroll.Add(new Button(AddList) { text = "+ Add List", style = { width = TaskManagerPreferences.ColumnWidth, height = 52, marginRight = 8 } });
            boardScroll.schedule.Execute(() => boardScroll.scrollOffset = horizontal);
        }

        private VisualElement CreateListColumn(TaskList list, List<TaskCard> visible)
        {
            var column = new VisualElement { style = { width = TaskManagerPreferences.ColumnWidth, minWidth = TaskManagerPreferences.ColumnWidth, marginRight = 8, backgroundColor = TaskManagerPreferences.PanelBackground, borderTopLeftRadius = 9, borderTopRightRadius = 9, borderBottomLeftRadius = 9, borderBottomRightRadius = 9 } };
            var header = new VisualElement { style = { paddingLeft = 9, paddingRight = 7, paddingTop = 8, paddingBottom = 7 } };
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            row.Add(new Label(list.name) { style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, color = Color.white } });
            var cards = OrderedCards(list, visible).ToList();
            var countText = list.wipLimit > 0 ? $"{cards.Count}/{list.wipLimit}" : cards.Count.ToString();
            row.Add(new Label(countText) { style = { color = list.wipLimit > 0 && cards.Count > list.wipLimit ? new Color(1f, 0.35f, 0.35f) : new Color(0.65f, 0.68f, 0.72f), marginRight = 4 } });
            var menu = new ToolbarMenu { text = "⋮", style = { width = 28 } };
            menu.menu.AppendAction("Rename", _ => RenameList(list));
            menu.menu.AppendAction("Toggle Collapse", _ => { TaskHistory.CaptureBeforeChange(); list.collapsed = !list.collapsed; TaskDataManager.MarkListChanged(list); });
            menu.menu.AppendAction("Set WIP Limit", _ => EditWipLimit(list));
            menu.menu.AppendSeparator(); menu.menu.AppendAction("Delete List", _ => RemoveList(list));
            row.Add(menu); header.Add(row);
            header.Add(new Button(() => AddCard(list, TaskType.Task)) { text = "+ Add task", style = { marginTop = 5, height = 27 } });
            column.Add(header);
            if (!list.collapsed)
            {
                var container = new VisualElement { style = { flexGrow = 1, paddingLeft = 7, paddingRight = 7, paddingBottom = 8, minHeight = 90 }, userData = new TaskDropZone(list) };
                foreach (var card in cards)
                {
                    var view = new TaskCardView(card, list, this);
                    view.style.backgroundColor = GetCardBackground(card == selectedCard);
                    container.Add(view); cardViews[card.id] = view;
                }
                if (cards.Count == 0) container.Add(new Label("Drop tasks here") { style = { unityTextAlign = TextAnchor.MiddleCenter, color = new Color(0.38f, 0.4f, 0.45f), paddingTop = 24, paddingBottom = 24 } });
                column.Add(container);
            }
            return column;
        }

        private IEnumerable<TaskCard> OrderedCards(TaskList list, List<TaskCard> visible)
        {
            var cards = list.cards.Where(visible.Contains);
            return activeBoard.sortMode switch
            {
                BoardSortMode.Priority => cards.OrderByDescending(c => c.priority).ThenBy(c => c.order),
                BoardSortMode.DueDate => cards.OrderBy(c => TaskQueries.ParseDue(c.dueDate)).ThenBy(c => c.order),
                BoardSortMode.Title => cards.OrderBy(c => c.title, StringComparer.OrdinalIgnoreCase),
                BoardSortMode.Updated => cards.OrderByDescending(c => c.updatedAtUtcTicks).ThenBy(c => c.order),
                _ => cards.OrderBy(c => c.order)
            };
        }

        private void RefreshBoardSelectionOnly()
        {
            foreach (var pair in cardViews)
            {
                var c = pair.Value.Card;
                pair.Value.style.backgroundColor = c == selectedCard ? new Color(0.19f, 0.22f, 0.27f) : new Color(0.15f, 0.16f, 0.18f);
            }
        }

        private void BuildMenus()
        {
            boardMenu.menu.MenuItems().Clear();
            boardMenu.text = activeBoard?.name ?? "Board";
            foreach (var board in TaskDataManager.Data.boards)
            {
                var local = board;
                boardMenu.menu.AppendAction(local.name, _ => SetActiveBoard(local), _ => local == activeBoard ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }
            boardMenu.menu.AppendSeparator();
            boardMenu.menu.AppendAction("New Board", _ => CreateNewBoard());
            boardMenu.menu.AppendAction("Rename", _ => RenameBoard());
            boardMenu.menu.AppendAction("Duplicate", _ => DuplicateBoard());
            boardMenu.menu.AppendAction("Delete", _ => DeleteBoard());

            sortMenu.menu.MenuItems().Clear();
            sortMenu.text = "Sort: " + activeBoard.sortMode;
            foreach (BoardSortMode mode in Enum.GetValues(typeof(BoardSortMode)))
            {
                var local = mode;
                sortMenu.menu.AppendAction(local.ToString(), _ =>
                {
                    TaskHistory.CaptureBeforeChange();
                    activeBoard.sortMode = local;
                    TaskDataManager.MarkBoardChanged(activeBoard);
                }, _ => activeBoard.sortMode == local ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }

            displayMenu.menu.MenuItems().Clear();
            displayMenu.text = "View: " + (activeBoard.cardDisplayMode == TaskCardDisplayMode.All ? "All" : activeBoard.cardDisplayMode.ToString());
            foreach (TaskCardDisplayMode mode in Enum.GetValues(typeof(TaskCardDisplayMode)))
            {
                var local = mode;
                displayMenu.menu.AppendAction(local == TaskCardDisplayMode.All ? "All / Full" : local.ToString(), _ =>
                {
                    TaskHistory.CaptureBeforeChange();
                    activeBoard.cardDisplayMode = local;
                    TaskDataManager.MarkBoardChanged(activeBoard);
                    RefreshBoardCardVisuals();
                }, _ => activeBoard.cardDisplayMode == local ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }

            moreMenu.menu.MenuItems().Clear();
            moreMenu.menu.AppendAction("Dashboard", _ => ShowDashboard());
            moreMenu.menu.AppendAction("Timeline", _ => TaskTimelineWindow.ShowWindow());
            moreMenu.menu.AppendAction("List View", _ => TaskListViewWindow.ShowWindow());
            moreMenu.menu.AppendAction("Calendar", _ => TaskCalendarWindow.ShowWindow());
            moreMenu.menu.AppendSeparator();
            moreMenu.menu.AppendAction("Labels", _ => LabelManagerWindow.Open(activeBoard));
            moreMenu.menu.AppendAction("Templates", _ => TaskTemplatesWindow.ShowWindow());
            moreMenu.menu.AppendAction("Workspace Setup", _ => TaskWorkspaceSetupWindow.ShowWindow());
            moreMenu.menu.AppendAction("Filters", _ => TaskFilterPresetsWindow.Open(activeBoard));
            moreMenu.menu.AppendAction("Sprints / Milestones", _ => TaskMilestoneWindow.Open(activeBoard));
            moreMenu.menu.AppendAction("Dependencies", _ => TaskDependencyGraphWindow.ShowWindow());
            moreMenu.menu.AppendAction("Bulk Edit", _ => TaskBulkEditWindow.ShowWindow());
            moreMenu.menu.AppendAction("Project Health", _ => TaskProjectHealthWindow.ShowWindow());
            moreMenu.menu.AppendSeparator();
            moreMenu.menu.AppendAction("Scan TODO", _ => TodoScanner.ScanAndCreateBoard());
            moreMenu.menu.AppendAction("Validate Unity References", _ => ValidateAllAttachments());
            moreMenu.menu.AppendAction("Undo", _ => TaskHistory.Undo());
            moreMenu.menu.AppendAction("Redo", _ => TaskHistory.Redo());
            moreMenu.menu.AppendSeparator();
            moreMenu.menu.AppendAction("Export Markdown", _ => ExportMarkdown());
            moreMenu.menu.AppendAction("Export CSV", _ => ExportCSV());
            moreMenu.menu.AppendSeparator();
            moreMenu.menu.AppendAction("Inspector", _ =>
            {
                TaskManagerPreferences.InspectorVisible = !TaskManagerPreferences.InspectorVisible;
            }, _ => TaskManagerPreferences.InspectorVisible ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            moreMenu.menu.AppendAction("Keyboard Shortcuts", _ => ShortcutHelpWindow.ShowWindow());
            moreMenu.menu.AppendAction("Focus View", _ => FloatingMiniViewWindow.ShowWindow());
            moreMenu.menu.AppendAction("Board View Settings", _ => TaskBoardSettingsWindow.Open(activeBoard));
            moreMenu.menu.AppendAction("Task Manager Settings", _ => TaskManagerSettingsWindow.ShowWindow());
            moreMenu.menu.AppendSeparator();
            moreMenu.menu.AppendAction("Event Queue", _ => TaskEventQueueWindow.OpenWindow());
            moreMenu.menu.AppendAction("AI Settings", _ => TaskAISettingsWindow.OpenWindow());
        }

        private void RenameBoard() => RenamePopup.Open(activeBoard.name, value => { if (!string.IsNullOrWhiteSpace(value)) { TaskHistory.CaptureBeforeChange(); activeBoard.name = value.Trim(); TaskDataManager.MarkBoardChanged(activeBoard); } }, "Board Name");
        private void RenameList(TaskList list) => RenamePopup.Open(list.name, value => { if (!string.IsNullOrWhiteSpace(value)) { TaskHistory.CaptureBeforeChange(); list.name = value.Trim(); TaskDataManager.MarkListChanged(list); } }, "List Name");

        private void DuplicateBoard()
        {
            TaskHistory.CaptureBeforeChange();
            var duplicate = JsonUtility.FromJson<TaskBoard>(JsonUtility.ToJson(activeBoard)); duplicate.id = Guid.NewGuid().ToString("N"); duplicate.name += " Copy";
            foreach (var list in duplicate.lists) { list.id = Guid.NewGuid().ToString("N"); foreach (var card in list.cards) card.id = Guid.NewGuid().ToString("N"); }
            TaskDataManager.Data.boards.Add(duplicate); activeBoard = duplicate; TaskDataManager.Data.activeBoardId = duplicate.id; TaskDataManager.MarkBoardChanged(duplicate);
        }

        private void DeleteBoard()
        {
            if (TaskDataManager.Data.boards.Count <= 1) { EditorUtility.DisplayDialog("Task Manager", "At least one board must remain.", "OK"); return; }
            if (!EditorUtility.DisplayDialog("Delete Board", $"Delete '{activeBoard.name}' and all tasks?", "Delete", "Cancel")) return;
            TaskHistory.CaptureBeforeChange(); TaskDataManager.Data.boards.Remove(activeBoard); activeBoard = TaskDataManager.Data.boards[0]; TaskDataManager.Data.activeBoardId = activeBoard.id; selectedCard = null; TaskDataManager.MarkBoardChanged(activeBoard);
        }

        private void RemoveList(TaskList list)
        {
            if (activeBoard.lists.Count <= 1) { EditorUtility.DisplayDialog("Task Manager", "At least one list must remain.", "OK"); return; }
            if (!EditorUtility.DisplayDialog("Delete List", $"Delete '{list.name}' and its tasks?", "Delete", "Cancel")) return;
            TaskHistory.CaptureBeforeChange(); activeBoard.lists.Remove(list); if (selectedCard != null && FindList(selectedCard) == null) SelectCard(null); TaskDataManager.MarkBoardChanged(activeBoard);
        }

        private void EditWipLimit(TaskList list) => RenamePopup.Open(list.wipLimit.ToString(), value => { if (int.TryParse(value, out var n)) { TaskHistory.CaptureBeforeChange(); list.wipLimit = Mathf.Max(0, n); TaskDataManager.MarkListChanged(list); } }, "WIP (0 = unlimited)");

        public void ShowCardContextMenu(TaskCard card, TaskList sourceList, ContextClickEvent evt)
        {
            var menu = new GenericDropdownMenu();
            menu.AddItem("Open Details", false, () => SelectCard(card));
            menu.AddItem(card.favorite ? "Remove Favorite" : "Favorite", card.favorite, () => { TaskHistory.CaptureBeforeChange(); card.favorite = !card.favorite; TaskActivityService.Add(card, card.favorite ? "Favorite" : "Unfavorite"); TaskDataManager.MarkChanged(card); });
            menu.AddItem(card.pinned ? "Unpin" : "Pin", card.pinned, () => { TaskHistory.CaptureBeforeChange(); card.pinned = !card.pinned; TaskActivityService.Add(card, card.pinned ? "Pinned" : "Unpinned"); TaskDataManager.MarkChanged(card); });
            menu.AddItem("Duplicate", false, () => DuplicateCard(card, sourceList));
            menu.AddItem(card.archived ? "Unarchive" : "Archive", false, () => { TaskHistory.CaptureBeforeChange(); card.archived = !card.archived; TaskDataManager.MarkChanged(card); });
            menu.AddSeparator("");
            foreach (var target in activeBoard.lists.Where(l => l != sourceList)) { var local = target; menu.AddItem("Move → " + local.name, false, () => MoveCard(card, sourceList, local)); }
            menu.AddSeparator("");
            menu.AddItem("Delete", false, () => DeleteCard(card));
            menu.DropDown(new Rect(evt.originalMousePosition, Vector2.zero), Root, DropdownMenuSizeMode.Auto);
        }

        private void DuplicateCard(TaskCard card, TaskList source)
        {
            TaskHistory.CaptureBeforeChange();
            var copy = JsonUtility.FromJson<TaskCard>(JsonUtility.ToJson(card)); copy.id = Guid.NewGuid().ToString("N"); copy.title += " Copy"; copy.createdAtUtcTicks = DateTime.UtcNow.Ticks; copy.updatedAtUtcTicks = DateTime.UtcNow.Ticks; copy.favorite = false;
            foreach (var i in copy.checklist) i.id = Guid.NewGuid().ToString("N"); foreach (var c in copy.comments) c.id = Guid.NewGuid().ToString("N");
            source.cards.Add(copy); copy.order = source.cards.Count - 1; selectedCard = copy; TaskDataManager.MarkChanged(copy, true, TaskChangeKind.Created);
        }

        private void MoveCard(TaskCard card, TaskList source, TaskList target)
        {
            if (card == null || source == null || target == null || source == target || activeBoard == null) return;
            if (!TaskRepository.MoveTask(card.id, activeBoard.id, target.id)) return;
            NormalizeOrders(source);
            NormalizeOrders(target);
        }

        private TaskList FindList(TaskCard card) => TaskDataManager.Data.boards.SelectMany(b => b.lists ?? new List<TaskList>()).FirstOrDefault(l => l.cards.Contains(card));
        private TaskBoard FindBoard(string id) => TaskDataManager.Data.boards.FirstOrDefault(b => b.id == id);

        private void DeleteCard(TaskCard card)
        {
            var list = FindList(card); if (list == null) return;
            if (TaskManagerPreferences.ConfirmDelete && !EditorUtility.DisplayDialog("Delete Task", $"Delete '{card.title}'?", "Delete", "Cancel")) return;
            if (selectedCard == card) selectedCard = null;
            TaskRepository.DeleteTask(card.id);
            NormalizeOrders(list);
        }
        private void DeleteSelectedCard() { if (selectedCard != null) DeleteCard(selectedCard); }

        private void ShowCardDetails(TaskCard card)
        {
            if (detailHost == null) return;
            detailHost.Clear();
            detailTimerLabel = null;
            detailTimerVisible = false;

            if (card == null)
            {
                detailHost.Add(new Label("Select a task") { style = { unityTextAlign = TextAnchor.MiddleCenter, marginTop = 30, color = new Color(0.55f, 0.58f, 0.62f), fontSize = 15 } });
                detailHost.Add(new Label("Create or select a task to inspect its checklist, labels, deadlines, Unity references and activity.") { style = { unityTextAlign = TextAnchor.MiddleCenter, marginTop = 10, whiteSpace = WhiteSpace.Normal, color = new Color(0.45f, 0.48f, 0.52f) } });
                return;
            }

            var list = FindList(card);
            AddSectionTitle(detailHost, $"{TypeGlyph(card.type)}  {card.type}  •  {card.priority}");
            detailHost.Add(new Label(list?.name ?? "No list") { style = { color = new Color(0.52f, 0.56f, 0.62f), fontSize = 10, marginBottom = 8 } });
            AddCoreFields(detailHost, card, list);
            AddChecklist(detailHost, card);
            AddLabels(detailHost, card);
            AddDeadline(detailHost, card);
            AddTimer(detailHost, card);
            AddReferences(detailHost, card);
            AddConversationSection(detailHost, card);
            AddDependencies(detailHost, card);
            AddComments(detailHost, card);
            AddActions(detailHost, card);
        }

        private void AddConversationSection(VisualElement host, TaskCard card)
        {
            var section = Section("AI Conversation & Task Links");
            var description = new Label("Open the dedicated conversation for this task and reference related tasks.");
            description.style.whiteSpace = WhiteSpace.Normal;
            description.style.color = new Color(0.55f, 0.58f, 0.62f);
            section.Add(description);

            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 5 } };
            var open = new Button(() => TaskConversationWindow.Open(card.id)) { text = "Open Conversation" };
            open.style.flexGrow = 1;
            row.Add(open);
            var relatedCount = (card.relatedTaskIds?.Count ?? 0) + (card.dependencyTaskIds?.Count ?? 0);
            row.Add(new Label(relatedCount + " links") { style = { unityTextAlign = TextAnchor.MiddleRight, marginLeft = 8 } });
            section.Add(row);
            host.Add(section);
        }

        private VisualElement Section(string title)
        {
            bool open = title == "Summary" || title == "Checklist" || title == "Unity References";
            var box = new Foldout { text = title, value = open };
            box.style.marginTop = 5;
            box.style.marginBottom = 4;
            box.style.paddingTop = 3;
            box.style.paddingBottom = 5;
            box.style.paddingLeft = 7;
            box.style.paddingRight = 7;
            box.style.backgroundColor = TaskManagerPreferences.PanelBackground;
            box.style.borderTopLeftRadius = 6;
            box.style.borderTopRightRadius = 6;
            box.style.borderBottomLeftRadius = 6;
            box.style.borderBottomRightRadius = 6;
            return box;
        }

        private static void AddSectionTitle(VisualElement root, string text) => root.Add(new Label(text) { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11, color = new Color(0.75f, 0.78f, 0.82f), marginBottom = 6 } });

        private static string TypeGlyph(TaskType type) => type switch
        {
            TaskType.Bug => "🐛", TaskType.Feature => "🎮", TaskType.Art => "🎨", TaskType.Animation => "🎞", TaskType.Audio => "🎧",
            TaskType.Code => "💻", TaskType.LevelDesign => "🗺", TaskType.QA => "🧪", TaskType.Optimization => "⚡", TaskType.TechDebt => "🔧", _ => "•"
        };

        private void AddCoreFields(VisualElement root, TaskCard card, TaskList list)
        {
            var box = Section("Summary");

            var title = new TextField("Title") { value = card.title, style = { minHeight = 24 } };
            title.RegisterValueChangedCallback(e =>
            {
                if (card.title == e.newValue) return;
                card.title = e.newValue ?? "";
                TaskDataManager.MarkChanged(card, false);
                RefreshCardVisual(card);
            });
            box.Add(title);

            var desc = new TextField("Description") { value = card.description ?? "", multiline = true, style = { height = 84, marginTop = 5 } };
            desc.RegisterValueChangedCallback(e =>
            {
                if (card.description == e.newValue) return;
                card.description = e.newValue ?? "";
                TaskDataManager.MarkChanged(card, false);
                RefreshCardVisual(card);
            });
            box.Add(desc);

            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 5 } };
            var type = new EnumField("Type", card.type) { style = { flexGrow = 1 } };
            type.RegisterValueChangedCallback(e =>
            {
                var value = (TaskType)e.newValue;
                if (card.type == value) return;
                TaskHistory.CaptureBeforeChange();
                card.type = value;
                TaskDataManager.MarkChanged(card, false);
                ShowCardDetails(card);
                RefreshCardVisual(card);
            });
            row.Add(type);

            var priority = new EnumField("Priority", card.priority) { style = { flexGrow = 1, marginLeft = 5 } };
            priority.RegisterValueChangedCallback(e =>
            {
                var value = (TaskPriority)e.newValue;
                if (card.priority == value) return;
                TaskHistory.CaptureBeforeChange();
                card.priority = value;
                TaskDataManager.MarkChanged(card, false);
                RefreshCardVisual(card);
                UpdateDetailHeader(card);
            });
            row.Add(priority);
            box.Add(row);

            var row2 = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 5 } };
            var assignee = new TextField("Assignee") { value = card.assignee ?? "", style = { flexGrow = 1 } };
            assignee.RegisterValueChangedCallback(e => { card.assignee = e.newValue ?? ""; TaskDataManager.MarkChanged(card, false); RefreshCardVisual(card); });
            row2.Add(assignee);
            var estimate = new IntegerField("Min") { value = card.estimateMinutes, style = { width = 105, marginLeft = 5 } };
            estimate.RegisterValueChangedCallback(e => { card.estimateMinutes = Mathf.Max(0, e.newValue); TaskDataManager.MarkChanged(card, false); RefreshCardVisual(card); });
            row2.Add(estimate);
            box.Add(row2);

            var blocked = new Toggle("Blocked") { value = card.blocked, style = { marginTop = 5 } };
            blocked.RegisterValueChangedCallback(e => { TaskHistory.CaptureBeforeChange(); card.blocked = e.newValue; TaskDataManager.MarkChanged(card, false); RefreshCardVisual(card); });
            box.Add(blocked);

            var move = new ToolbarMenu { text = list?.name ?? "Move...", style = { flexGrow = 1, marginTop = 5 } };
            foreach (var destination in activeBoard.lists)
            {
                var d = destination;
                move.menu.AppendAction(d.name, _ => MoveCard(card, list, d), _ => d == list ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }
            box.Add(move);
            root.Add(box);
        }

        private void UpdateDetailHeader(TaskCard card)
        {
            if (detailHost == null || card == null) return;
            var header = detailHost.childCount > 0 ? detailHost.ElementAt(0) as Label : null;
            if (header != null) header.text = $"{TypeGlyph(card.type)}  {card.type}  •  {card.priority}";
        }

        private void AddChecklist(VisualElement root, TaskCard card)
        {
            var box = Section("Checklist");
            var progress = new Label { style = { color = new Color(0.55f, 0.67f, 0.76f), marginTop = 3 } };
            box.Add(progress);

            void RefreshProgress()
            {
                progress.text = card.checklist == null || card.checklist.Count == 0 ? "No steps" : $"{card.ChecklistDoneCount}/{card.checklist.Count} complete";
                RefreshCardVisual(card);
            }

            if (card.checklist != null)
            {
                foreach (var item in card.checklist.ToList())
                {
                    if (item == null) continue;
                    var local = item;
                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 3, minHeight = 24 } };
                    var toggle = new Toggle { value = local.isDone, style = { width = 24 } };
                    toggle.RegisterValueChangedCallback(e => { TaskHistory.CaptureBeforeChange(); local.isDone = e.newValue; TaskDataManager.MarkChanged(card, false); RefreshProgress(); });
                    row.Add(toggle);
                    var field = new TextField { value = local.text ?? "", style = { flexGrow = 1, minHeight = 22 } };
                    field.userData = local.id;
                    field.AddToClassList("task-checklist-field");
                    field.RegisterValueChangedCallback(e => { local.text = e.newValue ?? ""; TaskDataManager.MarkChanged(card, false); });
                    row.Add(field);
                    row.Add(new Button(() => { TaskHistory.CaptureBeforeChange(); card.checklist.Remove(local); TaskDataManager.MarkChanged(card, false); ShowCardDetails(card); RefreshCardVisual(card); }) { text = "×" });
                    box.Add(row);
                }
            }

            box.Add(new Button(() =>
            {
                TaskHistory.CaptureBeforeChange();
                if (card.checklist == null) card.checklist = new List<ChecklistItem>();
                var newItem = new ChecklistItem { text = "New step" };
                card.checklist.Add(newItem);
                TaskDataManager.MarkChanged(card, false);
                RefreshCardVisual(card);
                ShowCardDetails(card);
                detailHost.schedule.Execute(() =>
                {
                    var field = detailHost.Query<TextField>(className: "task-checklist-field").ToList().Find(x => Equals(x.userData, newItem.id));
                    if (field != null) { field.Focus(); field.SelectAll(); }
                });
            }) { text = "+ Add step" });
            RefreshProgress();
            root.Add(box);
        }

        private void AddLabels(VisualElement root, TaskCard card)
        {
            var box = Section("Labels");
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            foreach (var label in activeBoard.globalLabels ?? new List<TaskLabel>())
            {
                if (label == null) continue;
                var local = label;
                bool has = card.labels != null && card.labels.Any(x => x != null && x.id == local.id);
                var b = new Button(() =>
                {
                    selectedLabelId = local.id;
                    TaskHistory.CaptureBeforeChange();
                    if (card.labels.Any(x => x != null && x.id == local.id)) card.labels.RemoveAll(x => x != null && x.id == local.id);
                    else card.labels.Add(new TaskLabel { id = local.id, name = local.name, color = local.color });
                    TaskDataManager.MarkChanged(card, false);
                    ShowCardDetails(card);
                    RefreshCardVisual(card);
                }) { text = (has ? "✓ " : "") + local.name };
                b.style.backgroundColor = local.color;
                b.style.color = Readable(local.color);
                b.style.marginRight = 4; b.style.marginBottom = 4;
                row.Add(b);
            }
            box.Add(row);

            box.Add(new Button(() => LabelManagerWindow.Open(activeBoard)) { text = "Manage labels / presets" });
            root.Add(box);
        }

        private void AddDeadline(VisualElement root, TaskCard card)
        {
            var box = Section("Deadline");
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var state = new Label { style = { flexGrow = 1, fontSize = 10, unityFontStyleAndWeight = FontStyle.Bold, color = TaskQueries.IsOverdue(card) ? new Color(1f,0.35f,0.35f) : new Color(0.72f,0.75f,0.8f) } };
            state.text = string.IsNullOrWhiteSpace(card.dueDate) ? "No deadline" : (TaskQueries.IsOverdue(card) ? "Overdue • " : "Due • ") + card.dueDate;
            row.Add(state);
            row.Add(new Button(() => SetDue(card, DateTime.Today)) { text = "Today" });
            row.Add(new Button(() => SetDue(card, DateTime.Today.AddDays(1))) { text = "+1d", style = { marginLeft = 3 } });
            row.Add(new Button(() => { TaskHistory.CaptureBeforeChange(); card.dueDate = ""; TaskDataManager.MarkChanged(card, false); ShowCardDetails(card); RefreshCardVisual(card); }) { text = "×", style = { marginLeft = 3, width = 24 } });
            box.Add(row);
            var field = new TextField { value = card.dueDate ?? "", style = { marginTop = 4, height = 22 } };
            field.RegisterValueChangedCallback(e =>
            {
                var value = e.newValue ?? "";
                if (string.IsNullOrEmpty(value) || DateTime.TryParseExact(value, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out _))
                {
                    card.dueDate = value;
                    TaskDataManager.MarkChanged(card, false);
                    RefreshCardVisual(card);
                }
            });
            box.Add(field);
            root.Add(box);
        }

        private void AddTimer(VisualElement root, TaskCard card)
        {
            var box = Section("Focus");
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            detailTimerVisible = true;
            detailTimerLabel = new Label(GetTimerText(card.id)) { style = { width = 70, fontSize = 14, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(1f,0.74f,0.25f) } };
            row.Add(detailTimerLabel);
            foreach (var min in new[] { 10, 25, 50 }) { var m = min; row.Add(new Button(() => StartTimer(card, m)) { text = m + "m", style = { marginLeft = 3 } }); }
            row.Add(new Button(() => PauseResumeTimer(card)) { text = "Ⅱ/▶", style = { marginLeft = 3 } });
            row.Add(new Button(() => StopTimer(card)) { text = "×", style = { marginLeft = 3, width = 24 } });
            box.Add(row);
            root.Add(box);
        }

        private void AddReferences(VisualElement root, TaskCard card)
        {
            var box = Section("Attachments");
            box.Add(new Label("Attach Project assets or Scene objects. References use Unity GUID / Local File ID or GlobalObjectId so moved assets can still be resolved.")
            {
                style = { fontSize = 10, whiteSpace = WhiteSpace.Normal, color = new Color(0.5f, 0.53f, 0.57f), marginBottom = 5 }
            });

            // ObjectField opens Unity's native object picker (Asset Browser) and also
            // accepts drag-and-drop from the Project and Hierarchy windows.
            var objectField = new ObjectField("Browse / Select")
            {
                objectType = typeof(UnityEngine.Object),
                allowSceneObjects = true,
                style = { marginBottom = 5 }
            };
            objectField.RegisterValueChangedCallback(e =>
            {
                if (e.newValue == null) return;
                AddAttachment(card, e.newValue);
                objectField.value = null;
            });
            box.Add(objectField);

            var actionRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 5 } };
            actionRow.Add(new Button(() =>
            {
                var selected = Selection.objects;
                if (selected == null || selected.Length == 0) return;
                bool changed = false;
                TaskHistory.CaptureBeforeChange();
                foreach (var obj in selected) if (AddAttachmentInternal(card, obj)) changed = true;
                if (changed) { TaskDataManager.MarkChanged(card, false); ShowCardDetails(card); RefreshCardVisual(card); }
            }) { text = "Add Unity Selection" });
            actionRow.Add(new Button(() => ValidateCardAttachments(card)) { text = "Check References", style = { marginLeft = 4 } });
            box.Add(actionRow);

            var drop = new VisualElement
            {
                style =
                {
                    minHeight = 48,
                    backgroundColor = new Color(0.14f, 0.15f, 0.17f),
                    alignItems = Align.Center,
                    justifyContent = Justify.Center,
                    borderTopLeftRadius = 6, borderTopRightRadius = 6,
                    borderBottomLeftRadius = 6, borderBottomRightRadius = 6,
                    borderLeftWidth = 1, borderRightWidth = 1,
                    borderTopWidth = 1, borderBottomWidth = 1,
                    borderLeftColor = new Color(0.25f, 0.48f, 0.72f),
                    borderRightColor = new Color(0.25f, 0.48f, 0.72f),
                    borderTopColor = new Color(0.25f, 0.48f, 0.72f),
                    borderBottomColor = new Color(0.25f, 0.48f, 0.72f)
                }
            };
            drop.Add(new Label("Drop assets from Project or objects from Hierarchy here"));
            drop.RegisterCallback<DragUpdatedEvent>(_ =>
            {
                var objects = DragAndDrop.objectReferences;
                bool valid = objects != null && objects.Any(o => o != null);
                DragAndDrop.visualMode = valid ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            });
            drop.RegisterCallback<DragPerformEvent>(_ =>
            {
                var objects = DragAndDrop.objectReferences;
                if (objects == null) return;
                bool changed = false;
                TaskHistory.CaptureBeforeChange();
                foreach (var obj in objects) if (AddAttachmentInternal(card, obj)) changed = true;
                DragAndDrop.AcceptDrag();
                if (changed) { TaskDataManager.MarkChanged(card, false); ShowCardDetails(card); RefreshCardVisual(card); }
            });
            box.Add(drop);

            var listRoot = new VisualElement();
            foreach (var attachment in (card.attachments ?? new List<TaskAttachment>()).Where(a => a != null).ToList())
            {
                var local = attachment;
                var row = new VisualElement
                {
                    style =
                    {
                        flexDirection = FlexDirection.Row,
                        alignItems = Align.Center,
                        marginTop = 7,
                        minHeight = 30,
                        paddingBottom = 4,
                        borderBottomWidth = 1,
                        borderBottomColor = new Color(0.20f, 0.21f, 0.23f)
                    }
                };

                var thumb = local.GetThumbnail();
                row.Add(new Image
                {
                    image = thumb,
                    scaleMode = ScaleMode.ScaleToFit,
                    style = { width = 28, height = 28, marginRight = 6 }
                });

                var details = new VisualElement { style = { flexGrow = 1, minWidth = 80 } };
                var state = TaskAttachmentResolver.GetState(local);
                string stateText = state == TaskAttachmentState.Valid ? "Ready" :
                    state == TaskAttachmentState.Changed ? "Changed since attachment" :
                    state == TaskAttachmentState.PathMoved ? "Moved (identity resolved)" :
                    state == TaskAttachmentState.Missing ? "Missing / unresolved" : "Unknown";
                var title = new Label((local.displayName ?? "Unnamed resource") + " • " + stateText)
                {
                    style = { fontSize = 10, whiteSpace = WhiteSpace.Normal, color = state == TaskAttachmentState.Valid || state == TaskAttachmentState.PathMoved ? new Color(0.65f, 0.82f, 0.68f) : new Color(1f, 0.68f, 0.35f) }
                };
                details.Add(title);
                details.Add(new Label($"{local.resourceType}  |  {local.assetPath ?? local.scenePath ?? "Scene Object"}")
                {
                    style = { fontSize = 9, whiteSpace = WhiteSpace.Normal, color = new Color(0.48f, 0.53f, 0.59f) }
                });
                row.Add(details);

                row.Add(new Button(() => PingAttachment(local)) { text = "Ping" });
                row.Add(new Button(() => FocusAttachment(local)) { text = "Open", style = { marginLeft = 2 } });
                row.Add(new Button(() =>
                {
                    TaskHistory.CaptureBeforeChange();
                    TaskAttachmentService.Remove(card, local);
                    TaskDataManager.MarkChanged(card, false);
                    ShowCardDetails(card);
                    RefreshCardVisual(card);
                }) { text = "×", style = { marginLeft = 2, width = 24 } });
                listRoot.Add(row);

                var settings = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginLeft = 34, marginTop = 2 } };
                var roleField = new EnumField("Role", local.role) { style = { flexGrow = 1, minWidth = 150 } };
                roleField.RegisterValueChangedCallback(e =>
                {
                    TaskHistory.CaptureBeforeChange();
                    TaskAttachmentService.SetRole(local, (TaskAttachmentRole)e.newValue);
                    TaskDataManager.MarkChanged(card, false);
                });
                settings.Add(roleField);

                var editable = new Toggle("Allow edits") { value = local.permission == TaskAttachmentPermission.Editable };
                editable.style.marginLeft = 8;
                editable.RegisterValueChangedCallback(e =>
                {
                    TaskHistory.CaptureBeforeChange();
                    TaskAttachmentService.SetPermission(local, e.newValue ? TaskAttachmentPermission.Editable : TaskAttachmentPermission.ReadOnly);
                    TaskDataManager.MarkChanged(card, false);
                });
                settings.Add(editable);
                listRoot.Add(settings);

                if (!string.IsNullOrEmpty(local.scenePath) || !string.IsNullOrEmpty(local.hierarchyPath))
                    listRoot.Add(new Label($"Scene: {local.scenePath}\n{local.hierarchyPath}")
                    {
                        style = { marginLeft = 34, fontSize = 9, whiteSpace = WhiteSpace.Normal, color = new Color(0.5f, 0.55f, 0.6f) }
                    });
            }

            if (listRoot.childCount == 0)
                listRoot.Add(new Label("No attachments yet.") { style = { fontSize = 10, color = new Color(0.48f, 0.51f, 0.55f), marginTop = 6 } });

            box.Add(listRoot);
            root.Add(box);
        }

        private bool AddAttachmentInternal(TaskCard card, UnityEngine.Object obj)
        {
            if (obj == null) return false;
            return TaskAttachmentService.TryAdd(card, obj, out _);
        }

        private void AddAttachment(TaskCard card, UnityEngine.Object obj)
        {
            if (obj == null) return;
            TaskHistory.CaptureBeforeChange();
            if (!AddAttachmentInternal(card, obj)) return;
            TaskDataManager.MarkChanged(card, false);
            ShowCardDetails(card);
            RefreshCardVisual(card);
        }

        private void ValidateCardAttachments(TaskCard card)
        {
            int missing = TaskAttachmentService.CountMissing(card.attachments);
            EditorUtility.DisplayDialog("Attachment Check",
                missing == 0 ? "All attachments can be resolved." : $"{missing} attachment(s) could not be resolved. They were kept so references are not silently lost.",
                "OK");
        }

        private void AddComments(VisualElement root, TaskCard card)
        {
            var box = Section("Activity / Notes");
            if (card.comments == null) card.comments = new List<CommentEntry>();
            var history = card.comments.Where(c => c != null).TakeLast(8).ToList();
            if (history.Count == 0)
            {
                box.Add(new Label("No notes yet.") { style = { fontSize = 9, color = new Color(0.48f, 0.51f, 0.55f), marginBottom = 5 } });
            }
            else
            {
                foreach (var c in history)
                {
                    var note = new VisualElement { style = { marginBottom = 6, paddingBottom = 5, borderBottomWidth = 1, borderBottomColor = new Color(0.18f, 0.19f, 0.21f) } };
                    note.Add(new Label($"{c.author} • {c.timestamp}") { style = { fontSize = 9, color = new Color(0.48f, 0.51f, 0.55f) } });
                    note.Add(new Label(c.text ?? "") { style = { whiteSpace = WhiteSpace.Normal, marginTop = 2 } });
                    box.Add(note);
                }
            }
            var input = new TextField { multiline = true, style = { minHeight = 54, marginTop = 2 } };
            input.tooltip = "Write a note, progress update, test result or decision.";
            box.Add(input);
            var noteButtons = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 5 } };
            var addButton = new Button(() =>
            {
                var text = (input.value ?? "").Trim();
                if (string.IsNullOrEmpty(text)) return;
                TaskHistory.CaptureBeforeChange();
                card.comments.Add(new CommentEntry
                {
                    author = string.IsNullOrWhiteSpace(TaskDataManager.Data.activeUser) ? "User" : TaskDataManager.Data.activeUser,
                    text = text,
                    timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
                });
                input.value = "";
                TaskDataManager.MarkChanged(card, false);
                RefreshCardVisual(card);
                ShowCardDetails(card);
            }) { text = "Add note" };
            addButton.style.flexGrow = 1;
            noteButtons.Add(addButton);
            noteButtons.Add(new Button(() => input.value = "") { text = "Clear", style = { marginLeft = 5 } });
            box.Add(noteButtons);
            root.Add(box);
        }

        private void AddActions(VisualElement root, TaskCard card)
        {
            var box = Section("Actions");

            var primary = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            var complete = new Button(() =>
            {
                if (card.checklist == null || card.checklist.Count == 0) return;
                TaskHistory.CaptureBeforeChange();
                foreach (var item in card.checklist) if (item != null) item.isDone = true;
                TaskDataManager.MarkChanged(card, false);
                RefreshCardVisual(card);
                ShowCardDetails(card);
            }) { text = "✓ Complete checklist" };
            complete.style.flexGrow = 1;
            primary.Add(complete);

            var archive = new Button(() =>
            {
                TaskHistory.CaptureBeforeChange();
                card.archived = !card.archived;
                TaskDataManager.MarkChanged(card, false);
                RefreshCardVisual(card);
                RefreshBoard();
            }) { text = card.archived ? "Unarchive" : "Archive" };
            archive.style.marginLeft = 5;
            primary.Add(archive);
            box.Add(primary);

            var secondary = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 5 } };
            secondary.Add(new Button(() => { TaskDataManager.Save(); }) { text = "Save now", style = { flexGrow = 1 } });
            secondary.Add(new Button(() => { SelectCard(null); }) { text = "Close", style = { marginLeft = 5 } });
            box.Add(secondary);

            var danger = new Button(() => DeleteCard(card)) { text = "Delete task permanently" };
            danger.style.marginTop = 7;
            danger.style.backgroundColor = new Color(0.48f, 0.15f, 0.15f);
            danger.style.color = Color.white;
            box.Add(danger);
            root.Add(box);
        }

        private void SetDue(TaskCard card, DateTime date) { TaskHistory.CaptureBeforeChange(); card.dueDate = date.ToString("yyyy-MM-dd"); TaskDataManager.MarkChanged(card, false); ShowCardDetails(card); RefreshCardVisual(card); }

        private void AddDependencies(VisualElement root, TaskCard card)
        {
            var box = Section("Dependencies");
            if (card.dependencyTaskIds == null) card.dependencyTaskIds = new List<string>();

            var dependencies = TaskQueries.AllCards(activeBoard, true)
                .Where(c => c != null && c != card && card.dependencyTaskIds.Contains(c.id))
                .ToList();

            if (dependencies.Count == 0)
            {
                box.Add(new Label("No dependencies.") { style = { fontSize = 9, color = new Color(0.48f, 0.51f, 0.55f), marginBottom = 4 } });
            }
            else
            {
                foreach (var dependency in dependencies)
                {
                    var local = dependency;
                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 3, minHeight = 22 } };
                    row.Add(new Label(local.title ?? "Untitled Task") { style = { flexGrow = 1, fontSize = 10 } });
                    row.Add(new Label(local.priority.ToString()) { style = { fontSize = 9, color = GetPriorityColor(local.priority), marginRight = 5 } });
                    row.Add(new Button(() =>
                    {
                        TaskHistory.CaptureBeforeChange();
                        card.dependencyTaskIds.Remove(local.id);
                        TaskDataManager.MarkChanged(card, false);
                        ShowCardDetails(card);
                        RefreshCardVisual(card);
                    }) { text = "×" });
                    box.Add(row);
                }
            }

            box.Add(new Button(() => PickDependency(card)) { text = "+ Add dependency" });
            root.Add(box);
        }

        private void PickDependency(TaskCard card)
        {
            var menu = new GenericDropdownMenu(); foreach (var other in TaskQueries.AllCards(activeBoard, true).Where(c => c != card && !card.dependencyTaskIds.Contains(c.id)).Take(100)) { var local = other; menu.AddItem(local.title, false, () => { TaskHistory.CaptureBeforeChange(); card.dependencyTaskIds.Add(local.id); TaskDataManager.MarkChanged(card); }); } menu.DropDown(new Rect(position.center, Vector2.zero), rootVisualElement,DropdownMenuSizeMode.Auto);
        }
        private static void PingAttachment(TaskAttachment a) { var obj = a.GetObject(); if (obj != null) EditorGUIUtility.PingObject(obj); }
        private static void FocusAttachment(TaskAttachment a) { var obj = a.GetObject(); if (obj == null) return; if (obj is MonoScript ms && a.lineNumber >= 0) AssetDatabase.OpenAsset(ms, a.lineNumber); else Selection.activeObject = obj; }

        private void ValidateAllAttachments()
        {
            int broken = 0;
            foreach (var list in activeBoard.lists)
            foreach (var card in list.cards)
            foreach (var attachment in card.attachments ?? new List<TaskAttachment>())
                if (attachment == null || TaskAttachmentResolver.GetState(attachment) == TaskAttachmentState.Missing)
                    broken++;

            EditorUtility.DisplayDialog("Reference Validation",
                broken == 0 ? "All references are valid." : $"{broken} reference(s) are missing or unresolved. They were preserved; no attachment was deleted.",
                "OK");
        }

        public string GetTimerText(string cardId)
        {
            if (!timers.TryGetValue(cardId, out var t)) return "";
            if (!t.Paused && t.EndTime.HasValue) t.Remaining = Mathf.Max(0, (float)(t.EndTime.Value - DateTime.Now).TotalSeconds);
            int m = Mathf.FloorToInt(t.Remaining / 60f); int s = Mathf.FloorToInt(t.Remaining % 60f); return t.Paused ? "⏸ " + $"{m}:{s:00}" : "⏱ " + $"{m}:{s:00}";
        }
        private void StartTimer(TaskCard card, int minutes) { timers[card.id] = new TimerState { Remaining = minutes * 60f, EndTime = DateTime.Now.AddMinutes(minutes), Paused = false }; ShowCardDetails(card); foreach (var v in cardViews.Values) v.RefreshTimer(); }
        private void PauseResumeTimer(TaskCard card) { if (!timers.TryGetValue(card.id, out var t)) { StartTimer(card, 25); return; } if (t.Paused) { t.Paused = false; t.EndTime = DateTime.Now.AddSeconds(t.Remaining); } else { t.Remaining = Mathf.Max(0, (float)(t.EndTime.Value - DateTime.Now).TotalSeconds); t.Paused = true; t.EndTime = null; } UpdateDetailTimerOnly(); foreach (var v in cardViews.Values) v.RefreshTimer(); }
        private void StopTimer(TaskCard card) { timers.Remove(card.id); UpdateDetailTimerOnly(); foreach (var v in cardViews.Values) v.RefreshTimer(); }

        private void ShowDashboard() => DashboardWindow.Open(activeBoard);
        [MenuItem("Tools/Task Manager/Views/Focus", false, 120)] private static void MenuFocus() => FloatingMiniViewWindow.ShowWindow();
        [MenuItem("Tools/Task Manager/Views/Board", false, 121)] private static void MenuBoard() => ShowOrGet();
        [MenuItem("Tools/Task Manager/Views/Dashboard", false, 122)] private static void MenuDashboard() => DashboardWindow.Open(GetActiveBoard());
        [MenuItem("Tools/Task Manager/Views/Templates", false, 123)] private static void MenuTemplates() => TaskTemplatesWindow.ShowWindow();
        [MenuItem("Tools/Task Manager/Views/Workspace Setup", false, 124)] private static void MenuWorkspace() => TaskWorkspaceSetupWindow.ShowWindow();
        [MenuItem("Tools/Task Manager/Settings", false, 125)] private static void MenuSettings() => TaskManagerSettingsWindow.ShowWindow();

        public static TaskBoard GetActiveBoard()
        {
            var w = ShowOrGet();
            return w.activeBoard;
        }
        private void SetViewMode(string mode) { if (mode == "Board") RefreshBoard(); }
        private static string Sanitize(string s) { foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_'); return string.IsNullOrWhiteSpace(s) ? "Task" : s; }
        private static Color Readable(Color c) => (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) > 0.58f ? Color.black : Color.white;
        public void RefreshCardVisual(TaskCard card)
        {
            if (card == null) return;
            if (cardViews.TryGetValue(card.id, out var view)) view.RefreshVisual();
        }

        private void RefreshBoardCardVisuals()
        {
            foreach (var view in cardViews.Values) view.RefreshVisual();
        }

        public Color GetCardBackground(bool selected) => selected ? new Color(0.19f, 0.22f, 0.27f) : new Color(0.15f, 0.16f, 0.18f);

        public Color GetPriorityColor(TaskPriority p) => p switch { TaskPriority.Critical => new Color(1f, 0.28f, 0.28f), TaskPriority.High => new Color(1f, 0.64f, 0.22f), TaskPriority.Medium => new Color(0.35f, 0.68f, 1f), _ => new Color(0.52f, 0.55f, 0.6f) };

        private void ExportCSV()
        {
            var path = EditorUtility.SaveFilePanel("Export CSV", "", Sanitize(activeBoard.name) + ".csv", "csv"); if (string.IsNullOrEmpty(path)) return; var sb = new StringBuilder("List,Title,Type,Priority,Assignee,DueDate,EstimateMinutes,Checklist,Labels,Attachments,Description\n");
            foreach (var list in activeBoard.lists) foreach (var c in list.cards.Where(c => !c.archived)) sb.AppendLine(string.Join(",", Csv(list.name), Csv(c.title), c.type, c.priority, Csv(c.assignee), Csv(c.dueDate), c.estimateMinutes, Csv($"{c.ChecklistDoneCount}/{c.checklist.Count}"), Csv(string.Join("; ", c.labels.Select(l => l.name))), Csv(string.Join("; ", c.attachments.Select(a => a.displayName))), Csv(c.description))); File.WriteAllText(path, sb.ToString(), Encoding.UTF8); EditorUtility.RevealInFinder(path);
        }
        private void ExportMarkdown()
        {
            var path = EditorUtility.SaveFilePanel("Export Markdown", "", Sanitize(activeBoard.name) + ".md", "md"); if (string.IsNullOrEmpty(path)) return; var sb = new StringBuilder(); sb.AppendLine($"# {activeBoard.name}"); foreach (var list in activeBoard.lists) { sb.AppendLine(); sb.AppendLine($"## {list.name}"); foreach (var c in list.cards.Where(c => !c.archived)) { sb.AppendLine($"### {c.title}"); sb.AppendLine($"- Type: **{c.type}**"); sb.AppendLine($"- Priority: **{c.priority}**"); if (!string.IsNullOrWhiteSpace(c.assignee)) sb.AppendLine($"- Assignee: {c.assignee}"); if (!string.IsNullOrWhiteSpace(c.dueDate)) sb.AppendLine($"- Due: {c.dueDate}"); if (c.estimateMinutes > 0) sb.AppendLine($"- Estimate: {c.estimateMinutes}m"); if (!string.IsNullOrWhiteSpace(c.description)) sb.AppendLine(c.description); } } File.WriteAllText(path, sb.ToString(), Encoding.UTF8); EditorUtility.RevealInFinder(path);
        }

        private static string Csv(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";

        private sealed class RenamePopup : EditorWindow
        {
            private TextField field; private Action<string> apply;
            public static void Open(string value, Action<string> apply, string label)
            { var w = CreateInstance<RenamePopup>(); w.apply = apply; w.titleContent = new GUIContent(label); w.minSize = new Vector2(320, 95); w.ShowUtility(); w.Setup(value, label); }
            private void Setup(string value, string label) { rootVisualElement.Clear(); rootVisualElement.style.paddingLeft = 10; rootVisualElement.style.paddingRight = 10; rootVisualElement.style.paddingTop = 10; field = new TextField(label) { value = value }; rootVisualElement.Add(field); var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd } }; row.Add(new Button(() => Close()) { text = "Cancel" }); row.Add(new Button(() => { apply?.Invoke(field.value); Close(); }) { text = "OK" }); rootVisualElement.Add(row); field.schedule.Execute(() => field.Focus()); }
        }
    }
}
