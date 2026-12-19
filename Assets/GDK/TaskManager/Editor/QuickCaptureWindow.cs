using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public sealed class QuickCaptureWindow : EditorWindow
    {
        private TaskManagerWindow owner;
        private TextField title;
        private EnumField type;
        private EnumField priority;
        private TextField description;
        private DropdownField list;
        private DropdownField template;

        public static void Open(TaskManagerWindow owner)
        {
            var w = CreateInstance<QuickCaptureWindow>();
            w.owner = owner; w.titleContent = new GUIContent("Quick Capture"); w.minSize = new Vector2(470, 360); w.ShowUtility();
        }

        private void CreateGUI()
        {
            TaskTemplateService.EnsureDefaults(TaskDataManager.Data);
            rootVisualElement.style.paddingLeft = 12; rootVisualElement.style.paddingRight = 12; rootVisualElement.style.paddingTop = 12;
            rootVisualElement.Add(new Label("Quick Task Capture") { style = { fontSize = 15, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 8 } });
            template = new DropdownField("Template", TaskDataManager.Data.templates.Select(t => t.name).ToList(), 0); rootVisualElement.Add(template);
            template.RegisterValueChangedCallback(_ => ApplyTemplate());
            title = new TextField("Task") { value = "" }; rootVisualElement.Add(title);
            type = new EnumField("Type", TaskType.Task); rootVisualElement.Add(type);
            priority = new EnumField("Priority", TaskPriority.Medium); rootVisualElement.Add(priority);
            list = new DropdownField("List"); RefreshLists(); rootVisualElement.Add(list);
            description = new TextField("Description") { multiline = true, style = { height = 85 } }; rootVisualElement.Add(description);
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, marginTop = 8 } };
            row.Add(new Button(Cancel) { text = "Cancel" }); row.Add(new Button(Create) { text = "Create Task" }); rootVisualElement.Add(row);
            rootVisualElement.schedule.Execute(() => title.Focus());
            if (template.choices.Count > 0) ApplyTemplate();
        }

        private void ApplyTemplate()
        {
            if (template == null || string.IsNullOrEmpty(template.value)) return;
            var t = TaskDataManager.Data.templates.FirstOrDefault(x => x.name == template.value); if (t == null) return;
            type.SetValueWithoutNotify(t.type); priority.SetValueWithoutNotify(t.priority); title.SetValueWithoutNotify(t.titleFormat.Replace("{ObjectName}", "New Task")); description.SetValueWithoutNotify(t.descriptionFormat ?? "");
            RefreshLists();
        }

        private void RefreshLists()
        {
            if (owner?.ActiveBoard == null || list == null) return;
            list.choices.Clear(); foreach (var l in owner.ActiveBoard.lists) list.choices.Add(l.name);
            if (list.choices.Count > 0) list.value = list.choices[0];
            var t = TaskDataManager.Data.templates.FirstOrDefault(x => x.name == template?.value);
            if (t != null && list.choices.Contains(t.defaultListName)) list.value = t.defaultListName;
        }

        private void Create()
        {
            if (owner?.ActiveBoard == null || string.IsNullOrWhiteSpace(title.value)) return;
            var selectedName = list.value; var target = owner.ActiveBoard.lists.Find(l => l.name == selectedName) ?? owner.ActiveBoard.lists[0];
            TaskHistory.CaptureBeforeChange();
            var t = TaskDataManager.Data.templates.FirstOrDefault(x => x.name == template.value);
            var card = t != null ? TaskTemplateService.CreateCard(t, "New Task", "", "") : new TaskCard();
            card.title = title.value.Trim(); card.description = description.value ?? ""; card.type = (TaskType)type.value; card.priority = (TaskPriority)priority.value; card.order = target.cards.Count;
            target.cards.Add(card); TaskActivityService.Add(card, "Created", "Quick Capture"); TaskDataManager.MarkChanged(card, true, TaskChangeKind.Created); owner.SelectCard(card); Close();
        }

        private void Cancel() => Close();
    }
}