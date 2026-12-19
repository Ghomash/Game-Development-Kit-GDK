using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public sealed class TaskTemplatesWindow : EditorWindow
    {
        private ListView list;
        [MenuItem("Tools/Task Manager/Workflow/Templates")]
        public static void ShowWindow() { var w = GetWindow<TaskTemplatesWindow>("Task Templates"); w.minSize = new Vector2(720, 480); w.Show(); }
        private void OnEnable() { TaskTemplateService.EnsureDefaults(TaskDataManager.Data); }
        private void CreateGUI()
        {
            rootVisualElement.Clear(); rootVisualElement.style.paddingLeft = 10; rootVisualElement.style.paddingRight = 10; rootVisualElement.style.paddingTop = 8;
            var header = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            header.Add(new Label("Task & Workflow Templates") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 15 } });
            header.Add(new VisualElement { style = { flexGrow = 1 } });
            header.Add(new Button(CreateTemplate) { text = "+ New" }); header.Add(new Button(AddDefaults) { text = "Restore Defaults" }); rootVisualElement.Add(header);
            list = new ListView(); list.style.flexGrow = 1; rootVisualElement.Add(list); Refresh();
        }
        private void Refresh()
        {
            var data = TaskDataManager.Data; list.itemsSource = data.templates; list.makeItem = () => new VisualElement(); list.bindItem = (e, i) => {
                e.Clear(); e.style.flexDirection = FlexDirection.Row; e.style.paddingTop = 4; e.style.paddingBottom = 4; var t = data.templates[i];
                e.Add(new Label(t.name) { style = { width = 170, unityFontStyleAndWeight = FontStyle.Bold } }); e.Add(new Label(t.type + " / " + t.priority) { style = { width = 130, color = new Color(0.6f,0.65f,0.7f) } }); e.Add(new Label(t.titleFormat) { style = { flexGrow = 1 } });
                e.Add(new Button(() => EditTemplate(t)) { text = "Edit" }); e.Add(new Button(() => DuplicateTemplate(t)) { text = "Clone" }); e.Add(new Button(() => DeleteTemplate(t)) { text = "×" });
            }; list.RefreshItems();
        }
        private void AddDefaults() { TaskHistory.CaptureBeforeChange(); TaskTemplateService.EnsureDefaults(TaskDataManager.Data); TaskDataManager.MarkDirty(); Refresh(); }
        private void CreateTemplate() { var t = new TaskTemplate(); TaskDataManager.Data.templates.Add(t); TaskDataManager.MarkDirty(); EditTemplate(t); }
        private void DuplicateTemplate(TaskTemplate t) { var c = JsonUtility.FromJson<TaskTemplate>(JsonUtility.ToJson(t)); c.id = Guid.NewGuid().ToString("N"); c.name += " Copy"; TaskDataManager.Data.templates.Add(c); TaskDataManager.MarkDirty(); Refresh(); }
        private void DeleteTemplate(TaskTemplate t) { if (t == null) return; if (!EditorUtility.DisplayDialog("Delete Template", "Delete '" + t.name + "'?", "Delete", "Cancel")) return; TaskDataManager.Data.templates.Remove(t); TaskDataManager.MarkDirty(); Refresh(); }
        private void EditTemplate(TaskTemplate t)
        {
            var w = CreateInstance<TaskTemplateEditorWindow>(); w.template = t; w.onDone = Refresh; w.ShowUtility(); w.titleContent = new GUIContent("Edit Template"); w.minSize = new Vector2(520, 480);
        }
    }

    public sealed class TaskTemplateEditorWindow : EditorWindow
    {
        public TaskTemplate template; public Action onDone;
        private void CreateGUI()
        {
            rootVisualElement.Clear(); rootVisualElement.style.paddingLeft = 10; rootVisualElement.style.paddingTop = 8;
            var name = new TextField("Name") { value = template.name }; rootVisualElement.Add(name);
            var type = new EnumField("Type", template.type); rootVisualElement.Add(type);
            var pri = new EnumField("Priority", template.priority); rootVisualElement.Add(pri);
            var list = new TextField("Default List") { value = template.defaultListName }; rootVisualElement.Add(list);
            var est = new IntegerField("Estimate (min)") { value = template.estimateMinutes }; rootVisualElement.Add(est);
            var title = new TextField("Title Format") { value = template.titleFormat }; rootVisualElement.Add(title);
            var desc = new TextField("Description Format") { value = template.descriptionFormat, multiline = true, style = { height = 100 } }; rootVisualElement.Add(desc);
            var requiredRef = new Toggle("Require Unity Reference") { value = template.requireUnityReference }; rootVisualElement.Add(requiredRef);
            var steps = new VisualElement(); steps.Add(new Label("Checklist template") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 8 } }); rootVisualElement.Add(steps);
            void RefreshSteps() { steps.Clear(); steps.Add(new Label("Checklist template") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 8 } }); foreach (var item in template.checklist.ToList()) { var local = item; var row = new VisualElement { style = { flexDirection = FlexDirection.Row } }; var tf = new TextField { value = local.text, style = { flexGrow = 1 } }; tf.RegisterValueChangedCallback(e => local.text = e.newValue); row.Add(tf); var req = new Toggle("Required") { value = local.required, style = { width = 90 } }; req.RegisterValueChangedCallback(e => local.required = e.newValue); row.Add(req); row.Add(new Button(() => { template.checklist.Remove(local); RefreshSteps(); }) { text = "×" }); steps.Add(row); } steps.Add(new Button(() => { template.checklist.Add(new TaskTemplateChecklist()); RefreshSteps(); }) { text = "+ Step" }); }
            RefreshSteps();
            rootVisualElement.Add(new Button(() => { template.name = name.value; template.type = (TaskType)type.value; template.priority = (TaskPriority)pri.value; template.defaultListName = list.value; template.estimateMinutes = Mathf.Max(0, est.value); template.titleFormat = title.value; template.descriptionFormat = desc.value; template.requireUnityReference = requiredRef.value; TaskDataManager.MarkDirty(); onDone?.Invoke(); Close(); }) { text = "Save Template" });
        }
    }

    public sealed class TaskWorkspaceSetupWindow : EditorWindow
    {
        private DropdownField profile; private TextField project;
        [MenuItem("Tools/Task Manager/Workflow/New Project Workspace")]
        public static void ShowWindow() { var w = GetWindow<TaskWorkspaceSetupWindow>(true, "Project Workspace"); w.minSize = new Vector2(460, 250); w.ShowUtility(); }
        private void CreateGUI()
        {
            TaskWorkspaceService.EnsureProfiles(TaskDataManager.Data); rootVisualElement.Clear(); rootVisualElement.style.paddingLeft = 12; rootVisualElement.style.paddingTop = 10;
            rootVisualElement.Add(new Label("Create Game Development Workspace") { style = { fontSize = 15, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 10 } });
            project = new TextField("Project / Board Name") { value = "New Game" }; rootVisualElement.Add(project);
            profile = new DropdownField("Profile", TaskDataManager.Data.workspaceProfiles.Select(p => p.name).ToList(), 0); rootVisualElement.Add(profile);
            rootVisualElement.Add(new Label("Creates boards, status lists, templates and default labels.") { style = { color = new Color(0.55f,0.59f,0.64f), marginTop = 8, whiteSpace = WhiteSpace.Normal } });
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, marginTop = 14 } }; row.Add(new Button(Close) { text = "Cancel" }); row.Add(new Button(Create) { text = "Create Workspace" }); rootVisualElement.Add(row);
        }
        private void Create() { var p = TaskDataManager.Data.workspaceProfiles.FirstOrDefault(x => x.name == profile.value); if (p != null) { TaskProjectBootstrapService.CreateWorkspace(p, project.value); Close(); TaskManagerWindow.ShowOrGet(); } }
    }

    public sealed class TaskTimelineWindow : EditorWindow
    {
        [MenuItem("Tools/Task Manager/Views/Timeline")]
        public static void ShowWindow() { var w = GetWindow<TaskTimelineWindow>("Task Timeline"); w.minSize = new Vector2(900, 420); w.Show(); }
        private Vector2 scroll;
        private void OnGUI()
        {
            var board = TaskManagerWindow.GetActiveBoard(); if (board == null) { GUILayout.Label("No board."); return; }
            GUILayout.Label(board.name + " - Timeline", EditorStyles.boldLabel); scroll = GUILayout.BeginScrollView(scroll); foreach (var list in board.lists) { GUILayout.Label(list.name, EditorStyles.boldLabel); foreach (var c in list.cards.Where(x => x != null && !x.archived).OrderBy(c => TaskQueries.ParseDue(c.dueDate))) { GUILayout.BeginHorizontal("box"); GUILayout.Label(c.title, GUILayout.Width(300)); GUILayout.Label(c.priority.ToString(), GUILayout.Width(80)); GUILayout.Label(string.IsNullOrWhiteSpace(c.dueDate) ? "No due date" : c.dueDate, GUILayout.Width(110)); GUILayout.Label(c.estimateMinutes > 0 ? (c.estimateMinutes + "m") : "", GUILayout.Width(60)); GUILayout.EndHorizontal(); } } GUILayout.EndScrollView();
        }
    }

    public sealed class TaskListViewWindow : EditorWindow
    {
        [MenuItem("Tools/Task Manager/Views/List")]
        public static void ShowWindow() { var w = GetWindow<TaskListViewWindow>("Task List"); w.minSize = new Vector2(980, 460); w.Show(); }
        private string q = ""; private Vector2 scroll;
        private void OnGUI()
        {
            var board = TaskManagerWindow.GetActiveBoard(); if (board == null) return; GUILayout.BeginHorizontal(); GUILayout.Label(board.name, EditorStyles.boldLabel); q = GUILayout.TextField(q, GUI.skin.FindStyle("ToolbarSeachTextField") ?? GUI.skin.textField, GUILayout.Width(280)); GUILayout.EndHorizontal(); scroll = GUILayout.BeginScrollView(scroll); GUILayout.BeginHorizontal("box"); GUILayout.Label("Task", GUILayout.Width(260)); GUILayout.Label("Type", GUILayout.Width(90)); GUILayout.Label("Priority", GUILayout.Width(80)); GUILayout.Label("Status", GUILayout.Width(110)); GUILayout.Label("Assignee", GUILayout.Width(110)); GUILayout.Label("Due", GUILayout.Width(95)); GUILayout.Label("Estimate", GUILayout.Width(70)); GUILayout.EndHorizontal(); foreach (var list in board.lists) foreach (var c in list.cards.Where(c=>c!=null&&!c.archived && (string.IsNullOrEmpty(q)||TaskQueries.MatchesQuery(c,q)))) { GUILayout.BeginHorizontal("box"); GUILayout.Label(c.title, GUILayout.Width(260)); GUILayout.Label(c.type.ToString(), GUILayout.Width(90)); GUILayout.Label(c.priority.ToString(), GUILayout.Width(80)); GUILayout.Label(list.name, GUILayout.Width(110)); GUILayout.Label(c.assignee, GUILayout.Width(110)); GUILayout.Label(c.dueDate, GUILayout.Width(95)); GUILayout.Label(c.estimateMinutes>0?c.estimateMinutes+"m":"", GUILayout.Width(70)); GUILayout.EndHorizontal(); } GUILayout.EndScrollView();
        }
    }

    public sealed class TaskDependencyGraphWindow : EditorWindow
    {
        [MenuItem("Tools/Task Manager/Views/Dependencies")]
        public static void ShowWindow() { var w = GetWindow<TaskDependencyGraphWindow>("Dependencies"); w.minSize = new Vector2(720, 420); w.Show(); }
        private void OnGUI()
        {
            var board = TaskManagerWindow.GetActiveBoard(); if (board == null) return; GUILayout.Label("Dependency Graph", EditorStyles.boldLabel); foreach (var c in TaskQueries.AllCards(board)) { if (c.dependencyTaskIds == null || c.dependencyTaskIds.Count == 0) continue; GUILayout.BeginVertical("box"); GUILayout.Label(c.title, EditorStyles.boldLabel); foreach (var id in c.dependencyTaskIds) { var dep = TaskQueries.AllCards(board, true).FirstOrDefault(x=>x.id==id); GUILayout.Label("↳ " + (dep != null ? dep.title : "Missing task")); } GUILayout.EndVertical(); }
        }
    }

    public sealed class TaskCalendarWindow : EditorWindow
    {
        [MenuItem("Tools/Task Manager/Views/Calendar")]
        public static void ShowWindow() { var w = GetWindow<TaskCalendarWindow>("Task Calendar"); w.minSize = new Vector2(720, 420); w.Show(); }
        private DateTime anchor = DateTime.Today;
        private void OnGUI()
        {
            var board = TaskManagerWindow.GetActiveBoard(); if (board == null) return; GUILayout.BeginHorizontal(); if (GUILayout.Button("◀")) anchor=anchor.AddDays(-7); GUILayout.Label(anchor.ToString("yyyy-MM-dd"), EditorStyles.boldLabel); if (GUILayout.Button("▶")) anchor=anchor.AddDays(7); GUILayout.EndHorizontal(); for (int i=0;i<7;i++) { var d=anchor.Date.AddDays(i); GUILayout.BeginVertical("box"); GUILayout.Label(d.ToString("ddd dd MMM"), EditorStyles.boldLabel); foreach (var c in TaskQueries.AllCards(board).Where(c=>DateTime.TryParse(c.dueDate,out var dd)&&dd.Date==d)) GUILayout.Label("• "+c.title); GUILayout.EndVertical(); }
        }
    }

    public sealed class TaskGitWindow : EditorWindow
    {
        [MenuItem("Tools/Task Manager/Developer/Git Info")]
        public static void ShowWindow() { var w = GetWindow<TaskGitWindow>("Git Context"); w.minSize = new Vector2(620, 360); w.Show(); }
        private string output = "";
        private void OnGUI()
        {
            if (GUILayout.Button("Refresh Git")) output = RunGit("status --short --branch"); GUILayout.Label(output, EditorStyles.wordWrappedLabel); if (GUILayout.Button("Copy") && !string.IsNullOrEmpty(output)) EditorGUIUtility.systemCopyBuffer = output;
        }
        private static string RunGit(string args) { try { var p=new Process{StartInfo=new ProcessStartInfo("git",args){WorkingDirectory=Directory.GetParent(Application.dataPath).FullName,CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true}}; p.Start(); var o=p.StandardOutput.ReadToEnd(); var e=p.StandardError.ReadToEnd(); p.WaitForExit(); return string.IsNullOrEmpty(e)?o:o+"\n"+e; } catch(Exception ex){ return ex.Message; } }
    }

    public sealed class TaskBulkEditWindow : EditorWindow
    {
        [MenuItem("Tools/Task Manager/Tools/Bulk Edit Selected Tasks")]
        public static void ShowWindow() { var w = GetWindow<TaskBulkEditWindow>("Bulk Edit"); w.minSize = new Vector2(420, 300); w.ShowUtility(); }
        private void OnGUI()
        {
            GUILayout.Label("Bulk Edit", EditorStyles.boldLabel); GUILayout.Label("Select multiple Task cards with Ctrl/Cmd click first. Current selection: " + TaskSelectionService.Ids.Count);
            var pri = (TaskPriority)EditorGUILayout.EnumPopup("Priority", TaskPriority.Medium); var assignee=EditorGUILayout.TextField("Assignee", ""); if (GUILayout.Button("Apply")) { TaskHistory.CaptureBeforeChange(); var board=TaskManagerWindow.GetActiveBoard(); foreach(var c in TaskQueries.AllCards(board).Where(TaskSelectionService.Contains)){ c.priority=pri; if(!string.IsNullOrWhiteSpace(assignee)) c.assignee=assignee; c.Touch(); TaskActivityService.Add(c,"Bulk Edit"); } TaskDataManager.MarkDirty(); Close(); }
        }
    }

    public sealed class TaskProjectHealthWindow : EditorWindow
    {
        [MenuItem("Tools/Task Manager/Reports/Project Health")]
        public static void ShowWindow() { var w=GetWindow<TaskProjectHealthWindow>("Project Health"); w.minSize=new Vector2(620,360); w.Show(); }
        private void OnGUI()
        {
            var b=TaskManagerWindow.GetActiveBoard(); if(b==null)return; var cards=TaskQueries.AllCards(b).ToList(); var broken=cards.Sum(c=>c.attachments==null?0:c.attachments.Count(a=>a!=null&&!a.IsValid())); var blocked=cards.Count(c=>c.blocked); var overdue=cards.Count(TaskQueries.IsOverdue); var critical=cards.Count(c=>c.priority==TaskPriority.Critical); var estimate=cards.Sum(c=>c.estimateMinutes); GUILayout.Label(b.name+" Health",EditorStyles.boldLabel); GUILayout.Label($"Tasks: {cards.Count}\nCritical: {critical}\nBlocked: {blocked}\nOverdue: {overdue}\nBroken references: {broken}\nEstimated: {estimate/60}h {estimate%60}m"); GUILayout.Space(8); var score=Mathf.Clamp(100-(critical*8)-(blocked*5)-(overdue*3)-(broken*4),0,100); GUILayout.Label("Health Score: "+score+"%",EditorStyles.boldLabel); }
    }

    public sealed class TaskPerformanceWindow : EditorWindow
    {
        [MenuItem("Tools/Task Manager/Developer/Performance Snapshot")]
        public static void ShowWindow() { var w=GetWindow<TaskPerformanceWindow>("Performance Snapshot"); w.minSize=new Vector2(480,260); w.ShowUtility(); }
        private void OnGUI()
        {
            GUILayout.Label("Editor Performance Snapshot",EditorStyles.boldLabel); long total=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(); long reserved=UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong(); GUILayout.Label($"Allocated: {total/1024f/1024f:0.0} MB\nReserved: {reserved/1024f/1024f:0.0} MB\nScene: {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}"); if(GUILayout.Button("Create Performance Task")){ var w=TaskManagerWindow.ShowOrGet(); var c=w.CreateTaskFromTemplateOrType(TaskType.Optimization,"Performance issue in "+UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,Selection.activeObject); if(c!=null){c.description=$"Allocated Memory: {total/1024f/1024f:0.0} MB\nReserved Memory: {reserved/1024f/1024f:0.0} MB"; TaskDataManager.MarkChanged(c);} }
        }
    }
}