using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public sealed class TaskFilterPresetsWindow : EditorWindow
    {
        private TaskBoard board; private ListView list;
        public static void Open(TaskBoard board) { var w=GetWindow<TaskFilterPresetsWindow>("Saved Filters"); w.board=board; w.minSize=new Vector2(560,360); w.Show(); }
        private void CreateGUI()
        {
            rootVisualElement.Clear(); if(board==null){rootVisualElement.Add(new Label("No board."));return;}
            rootVisualElement.Add(new Label("Saved Search & Filter Presets"){style={fontSize=15,unityFontStyleAndWeight=FontStyle.Bold,marginBottom=8}});
            list=new ListView(); list.style.flexGrow=1; rootVisualElement.Add(list); Refresh();
            rootVisualElement.Add(new Button(AddPreset){text="+ Add Preset"});
        }
        private void Refresh(){ if(board.savedFilters==null)board.savedFilters=new System.Collections.Generic.List<TaskSavedFilter>(); list.itemsSource=board.savedFilters; list.makeItem=()=>new VisualElement(); list.bindItem=(e,i)=>{e.Clear();var f=board.savedFilters[i];e.style.flexDirection=FlexDirection.Row;e.Add(new Label(f.name){style={width=160,unityFontStyleAndWeight=FontStyle.Bold}});e.Add(new Label(f.query){style={flexGrow=1}});e.Add(new Button(()=>Rename(f)){text="Edit"});e.Add(new Button(()=>Apply(f)){text="Apply"});e.Add(new Button(()=>{board.savedFilters.Remove(f);TaskDataManager.MarkBoardChanged(board);Refresh();}){text="×"});};list.RefreshItems(); }
        private void AddPreset(){var f=new TaskSavedFilter{name="New Filter",query="type:bug priority:high"};board.savedFilters.Add(f);TaskDataManager.MarkBoardChanged(board);Rename(f);}
        private void Rename(TaskSavedFilter f){TaskInlinePopup.Open(f.name,v=>{f.name=v;TaskDataManager.MarkBoardChanged(board);Refresh();},"Filter Name / Query: "+f.query);}
        private void Apply(TaskSavedFilter f){var w=TaskManagerWindow.ShowOrGet();w.ApplySearchQuery(f.query);Close();}
    }

    public sealed class TaskMilestoneWindow : EditorWindow
    {
        private TaskBoard board; private ListView list;
        public static void Open(TaskBoard board){var w=GetWindow<TaskMilestoneWindow>("Sprints & Milestones");w.board=board;w.minSize=new Vector2(640,380);w.Show();}
        private void CreateGUI(){rootVisualElement.Clear();if(board==null){rootVisualElement.Add(new Label("No board."));return;}rootVisualElement.Add(new Label("Sprints, Releases & Milestones"){style={fontSize=15,unityFontStyleAndWeight=FontStyle.Bold,marginBottom=8}});list=new ListView();list.style.flexGrow=1;rootVisualElement.Add(list);Refresh();rootVisualElement.Add(new Button(Add){text="+ New Milestone"});}
        private void Refresh(){if(board.milestones==null)board.milestones=new System.Collections.Generic.List<TaskMilestone>();list.itemsSource=board.milestones;list.makeItem=()=>new VisualElement();list.bindItem=(e,i)=>{e.Clear();var m=board.milestones[i];e.style.flexDirection=FlexDirection.Row;e.Add(new Label(m.name){style={width=180,unityFontStyleAndWeight=FontStyle.Bold}});e.Add(new Label(m.kind.ToString()){style={width=100}});e.Add(new Label((m.startDate+" → "+m.endDate).Trim(' ','→')){style={flexGrow=1}});e.Add(new Button(()=>Edit(m)){text="Edit"});e.Add(new Button(()=>{m.closed=!m.closed;TaskDataManager.MarkBoardChanged(board);Refresh();}){text=m.closed?"Reopen":"Close"});};list.RefreshItems();}
        private void Add(){var m=new TaskMilestone{name="Sprint "+(board.milestones.Count+1),kind=TaskMilestoneKind.Sprint,startDate=DateTime.Today.ToString("yyyy-MM-dd"),endDate=DateTime.Today.AddDays(7).ToString("yyyy-MM-dd")};board.milestones.Add(m);TaskDataManager.MarkBoardChanged(board);Edit(m);}
        private void Edit(TaskMilestone m){var w=CreateInstance<TaskMilestoneEditorWindow>();w.m=m;w.board=board;w.done=Refresh;w.ShowUtility();}
    }
    public sealed class TaskMilestoneEditorWindow:EditorWindow
    {
        public TaskMilestone m; public TaskBoard board; public Action done;
        private void CreateGUI(){rootVisualElement.Clear();var name=new TextField("Name"){value=m.name};var kind=new EnumField("Kind",m.kind);var start=new TextField("Start"){value=m.startDate};var end=new TextField("End"){value=m.endDate};var ver=new TextField("Version"){value=m.version};rootVisualElement.Add(name);rootVisualElement.Add(kind);rootVisualElement.Add(start);rootVisualElement.Add(end);rootVisualElement.Add(ver);rootVisualElement.Add(new Button(()=>{m.name=name.value;m.kind=(TaskMilestoneKind)kind.value;m.startDate=start.value;m.endDate=end.value;m.version=ver.value;TaskDataManager.MarkBoardChanged(board);done?.Invoke();Close();}){text="Save"});}
    }
    public sealed class TaskInlinePopup:EditorWindow
    {
        private TextField field; private Action<string> apply;
        public static void Open(string value,Action<string> apply,string label){var w=CreateInstance<TaskInlinePopup>();w.apply=apply;w.titleContent=new GUIContent(label);w.minSize=new Vector2(360,100);w.ShowUtility();w.Setup(value,label);}
        private void Setup(string value,string label){rootVisualElement.Clear();field=new TextField(label){value=value};rootVisualElement.Add(field);rootVisualElement.Add(new Button(()=>{apply?.Invoke(field.value);Close();}){text="OK"});field.schedule.Execute(()=>field.Focus());}
    }
}