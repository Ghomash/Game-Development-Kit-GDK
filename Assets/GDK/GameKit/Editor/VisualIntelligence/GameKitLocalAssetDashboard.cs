#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Process=System.Diagnostics.Process;
using ProcessStartInfo=System.Diagnostics.ProcessStartInfo;

namespace Ghomash.GameKit.Editor
{
    // All operations use the existing local CLI; no shell and no scene/asset mutations.
    public sealed class GameKitLocalAssetDashboard : EditorWindow
    {
        [Serializable] class Hit {public string key,path,caption,preview,review,category,package_name,asset_type;public string[] tags;public float score;}
        [Serializable] class KnowledgeNode {public string id,label,root,package_type;public int analyzed_count,registered_count,count;}
        [Serializable] class KnowledgeEdge {public string from,to,relation,evidence;}
        [Serializable] class GraphResult {public KnowledgeNode[] nodes;public KnowledgeEdge[] edges;}
        [Serializable] class KnowledgeResult {public KnowledgeNode[] results;}
        [Serializable] class TagPatch {public string[] tags;}
        [Serializable] class SearchResult {public Hit[] results;}
        string python="python",query="",job="",key="",reviewer="",notes="",patch="{}",result="",workResult="";
        string folder="",package="",style="",category="",reviewFilter="",tagEdit="";
        bool includeV3,grid=true;int page=0;const int PageSize=24;
        readonly Dictionary<string,Texture2D> thumbs=new Dictionary<string,Texture2D>();
        static readonly string[] Categories={"","ui","icon","character","creature","environment","prop","item","weapon","vehicle","vfx","texture","material","tileset","background","decal","collection","other","unknown"};
        static readonly string[] Reviews={"","unreviewed","approve","needs_review"};
        int selected=-1,priority=10; Hit[] hits=Array.Empty<Hit>();Texture2D preview;
        Vector2 scroll,outputScroll; Process command,worker;
        readonly object sync=new object();readonly StringBuilder commandLog=new StringBuilder(),workerLog=new StringBuilder();
        bool parseSearch;string knowledgeMode="",pendingKnowledge="",group="";KnowledgeNode[] knowledgeNodes=Array.Empty<KnowledgeNode>();GraphResult graphResult;
        [MenuItem("Ghomash/GameKit/AI/Visual Intelligence/Asset Knowledge Dashboard")]
        static void Open()=>GetWindow<GameKitLocalAssetDashboard>("Asset Knowledge");
        void OnEnable(){python=EditorPrefs.GetString("GDK.LocalAssets."+Application.dataPath+".python","python");}
        static bool Active(Process p){try{return p!=null&&!p.HasExited;}catch{return false;}}
        static string Quote(string s)
        {
            var b=new StringBuilder("\"");int slashes=0;
            foreach(char c in s??""){if(c=='\\'){slashes++;continue;}if(c=='"'){b.Append('\\',slashes*2+1);b.Append('"');}else{b.Append('\\',slashes);b.Append(c);}slashes=0;}
            b.Append('\\',slashes*2);b.Append('"');return b.ToString();
        }
        void Launch(bool background,bool search,params string[] args)
        {
            if(background?Active(worker):Active(command)){result="Process already running";return;}
            try{
                var buffer=background?workerLog:commandLog;lock(sync)buffer.Clear();
                var info=new ProcessStartInfo{FileName=python,Arguments="Tools/VisualIntelligence/local_asset_v2.py "+string.Join(" ",args.Select(Quote)),WorkingDirectory=Directory.GetParent(Application.dataPath).FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
                var process=new Process{StartInfo=info};
                process.OutputDataReceived+=(o,e)=>{if(e.Data!=null)lock(sync)buffer.AppendLine(e.Data);};
                // stderr goes to the same worker status display; search emits stdout JSON only on success.
                process.ErrorDataReceived+=(o,e)=>{if(e.Data!=null)lock(sync)buffer.AppendLine(e.Data);};
                if(!process.Start())throw new InvalidOperationException("Python could not start");
                process.BeginOutputReadLine();process.BeginErrorReadLine();
                if(background){worker?.Dispose();worker=process;}else{command?.Dispose();command=process;parseSearch=search;pendingKnowledge=args.Length>0&&(args[0]=="packages"||args[0]=="groups"||args[0]=="graph")?args[0]:"";}
            }catch(Exception e){result=e.Message;}
        }
        void OnInspectorUpdate()
        {
            lock(sync){if(command!=null)result=commandLog.ToString();if(worker!=null)workResult=workerLog.ToString();}
            if(command!=null&&!Active(command))
            {
                command.WaitForExit();lock(sync)result=commandLog.ToString();
                if(parseSearch&&command.ExitCode==0){try{hits=JsonUtility.FromJson<SearchResult>(result)?.results??Array.Empty<Hit>();selected=-1;ClearThumbs();}catch(Exception e){result+="\n"+e.Message;}}
                if(!string.IsNullOrEmpty(pendingKnowledge)&&command.ExitCode==0){try{if(pendingKnowledge=="graph"){graphResult=JsonUtility.FromJson<GraphResult>(result);}else{knowledgeNodes=JsonUtility.FromJson<KnowledgeResult>(result)?.results??Array.Empty<KnowledgeNode>();knowledgeMode=pendingKnowledge;}}catch(Exception e){result+="\n"+e.Message;}}pendingKnowledge="";parseSearch=false;command.Dispose();command=null;
            }
            if(worker!=null&&!Active(worker)){worker.WaitForExit();lock(sync)workResult=workerLog.ToString();worker.Dispose();worker=null;}
            Repaint();
        }
        void Pick(Hit hit)
        {
            key=hit.key;tagEdit=string.Join(", ",hit.tags??Array.Empty<string>());
            if(preview!=null)DestroyImmediate(preview);preview=null;
            try{
                string prefix=Path.GetFullPath(GameKitVisualExtractor.LocalRoot+"/previews")+Path.DirectorySeparatorChar;
                string path=Path.GetFullPath(hit.preview);
                if(path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&File.Exists(path)&&new FileInfo(path).Length<16*1024*1024){preview=new Texture2D(2,2);if(!preview.LoadImage(File.ReadAllBytes(path))){DestroyImmediate(preview);preview=null;}}
            }catch(Exception e){result=e.Message;}
        }
        void ClearThumbs(){foreach(var t in thumbs.Values)if(t!=null)DestroyImmediate(t);thumbs.Clear();}
        Texture2D Thumb(Hit h)
        {
            if(string.IsNullOrEmpty(h.preview))return null;
            if(thumbs.TryGetValue(h.preview,out var t))return t;
            try{
                string prefix=Path.GetFullPath(GameKitVisualExtractor.LocalRoot+"/previews")+Path.DirectorySeparatorChar;
                string path=Path.GetFullPath(h.preview);
                if(path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&File.Exists(path)&&new FileInfo(path).Length<16*1024*1024)
                {t=new Texture2D(2,2);if(!t.LoadImage(File.ReadAllBytes(path))){DestroyImmediate(t);t=null;}}
            }catch{t=null;}
            thumbs[h.preview]=t;return t;
        }
        void Browse()
        {
            var a=new List<string>{"search","--query",query,"--top",PageSize.ToString(),"--offset",(page*PageSize).ToString()};
            foreach(var pair in new[]{new[]{"--include",folder},new[]{"--package",package},new[]{"--category",category},new[]{"--style",style},new[]{"--review-filter",reviewFilter},new[]{"--group",group}})
                if(!string.IsNullOrWhiteSpace(pair[1])){a.Add(pair[0]);a.Add(pair[1]);}
            if(includeV3)a.Add("--include-v3");Launch(false,true,a.ToArray());
        }
        void OnDisable(){ClearThumbs();if(preview!=null)DestroyImmediate(preview);/* jobs persist independently; never kill worker on domain reload */}
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            python=EditorGUILayout.TextField("Python",python);
            EditorGUILayout.LabelField("Persistent analysis jobs",EditorStyles.boldLabel);
            job=EditorGUILayout.TextField("Job ID (from Status)",job);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Status"))Launch(false,false,"status");
            if(GUILayout.Button("Enqueue last scan"))Launch(false,false,"enqueue","--specialist","--max-frames","6","--model",EditorPrefs.GetString("GDK.LocalAssets."+Application.dataPath+".model","qwen3-vl:4b-instruct"));
            if(GUILayout.Button("Work / recover"))Launch(true,false,"work","--job",job);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            foreach(string action in new[]{"pause","resume","retry","cancel"})if(GUILayout.Button(action))Launch(false,false,action,"--job",job);
            EditorGUILayout.EndHorizontal();
            priority=EditorGUILayout.IntField("Task priority",priority);
            if(GUILayout.Button("Prioritize selected key"))Launch(false,false,"prioritize","--job",job,"--key",key,"--priority",priority.ToString(System.Globalization.CultureInfo.InvariantCulture));
            EditorGUILayout.HelpBox("Pause/cancel take effect between items. After resume, click Work. Job state survives Unity reload.",MessageType.Info);
            EditorGUILayout.LabelField("Global catalog search",EditorStyles.boldLabel);
            query=EditorGUILayout.TextField("Query",query);
            folder=EditorGUILayout.TextField("Folder scope",folder);
            if(GUILayout.Button("Use selected Project folder")&&Selection.activeObject!=null){var p=AssetDatabase.GetAssetPath(Selection.activeObject);if(AssetDatabase.IsValidFolder(p))folder=p;}
            package=EditorGUILayout.TextField("Package",package);style=EditorGUILayout.TextField("Style (snake_case)",style);
            category=Categories[EditorGUILayout.Popup("Category",Math.Max(0,Array.IndexOf(Categories,category)),Categories.Select(x=>x==""?"All":x).ToArray())];
            reviewFilter=Reviews[EditorGUILayout.Popup("Review",Math.Max(0,Array.IndexOf(Reviews,reviewFilter)),Reviews.Select(x=>x==""?"All":x).ToArray())];
            includeV3=EditorGUILayout.Toggle("Include Visual Intelligence V3",includeV3);grid=EditorGUILayout.Toggle("Thumbnail grid",grid);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Search / Browse")){page=0;Browse();}
            EditorGUI.BeginDisabledGroup(page==0);if(GUILayout.Button("Previous")){page--;Browse();}EditorGUI.EndDisabledGroup();
            EditorGUI.BeginDisabledGroup(hits.Length<PageSize);if(GUILayout.Button("Next")){page++;Browse();}EditorGUI.EndDisabledGroup();EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("Page "+(page+1)+" | "+hits.Length+" results");
            int cols=grid?Math.Max(1,Mathf.FloorToInt((position.width-40)/145)):1;
            for(int i=0;i<hits.Length;i+=cols){
                EditorGUILayout.BeginHorizontal();
                for(int j=i;j<Math.Min(i+cols,hits.Length);j++){
                    var h=hits[j];EditorGUILayout.BeginVertical(GUILayout.Width(grid?138:Math.Max(150,position.width-45)));
                    if(grid){var t=Thumb(h);if(t!=null&&GUILayout.Button(t,GUILayout.Width(130),GUILayout.Height(100))){selected=j;Pick(h);}}
                    if(GUILayout.Toggle(selected==j,Path.GetFileName(h.path??h.key),"Button")&&selected!=j){selected=j;Pick(h);}
                    EditorGUILayout.LabelField(h.category??h.asset_type??"",EditorStyles.miniLabel);EditorGUILayout.EndVertical();
                }
                EditorGUILayout.EndHorizontal();
            }
            if(selected>=0&&selected<hits.Length){
                if(GUILayout.Button("Ping asset in Project")){var o=AssetDatabase.LoadMainAssetAtPath(hits[selected].path);if(o!=null){Selection.activeObject=o;EditorGUIUtility.PingObject(o);}}
                tagEdit=EditorGUILayout.TextField("Edit tags (comma separated)",tagEdit);
                if(GUILayout.Button("Prepare tag correction")){patch=JsonUtility.ToJson(new TagPatch{tags=tagEdit.Split(',').Select(t=>t.Trim()).Where(t=>t.Length>0).Distinct().Take(15).ToArray()});}
            }
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Package knowledge"))Launch(false,false,string.IsNullOrWhiteSpace(folder)?new[]{"packages"}:new[]{"packages","--include",folder});
            if(GUILayout.Button("Asset families"))Launch(false,false,string.IsNullOrWhiteSpace(folder)?new[]{"groups"}:new[]{"groups","--include",folder});
            if(GUILayout.Button("Selected relationships")&&!string.IsNullOrEmpty(key))Launch(false,false,string.IsNullOrWhiteSpace(folder)?new[]{"graph","--key",key}:new[]{"graph","--key",key,"--include",folder});
            EditorGUILayout.EndHorizontal();
            if(!string.IsNullOrEmpty(group)&&GUILayout.Button("Clear family filter")){group="";page=0;Browse();}
            foreach(var n in knowledgeNodes)
            {
                string label=knowledgeMode=="packages"?n.label+" ("+n.analyzed_count+"/"+n.registered_count+")":n.label+" ("+n.count+" assets)";
                if(GUILayout.Button(label)){
                    if(knowledgeMode=="packages"){folder=n.root;package=n.label;group="";}
                    else{group=n.id;package="";}
                    query="";category="";style="";reviewFilter="";page=0;Browse();
                }
            }
            if(graphResult!=null){
                EditorGUILayout.LabelField("Relationship graph (inferred)",EditorStyles.boldLabel);
                foreach(var e in (graphResult.edges??Array.Empty<KnowledgeEdge>()).Take(50)){
                    var nodes=graphResult.nodes??Array.Empty<KnowledgeNode>();
                    string left=nodes.FirstOrDefault(n=>n.id==e.from)?.label??e.from;
                    string right=nodes.FirstOrDefault(n=>n.id==e.to)?.label??e.to;
                    EditorGUILayout.HelpBox(left+"  →  "+e.relation+"  →  "+right+"\n"+e.evidence,MessageType.None);
                }
                if(GUILayout.Button("Close relationship view"))graphResult=null;
            }
            if(preview!=null)GUILayout.Label(preview,GUILayout.MaxWidth(220),GUILayout.MaxHeight(220));
            if(selected>=0&&selected<hits.Length)EditorGUILayout.HelpBox(hits[selected].caption+" / "+hits[selected].review,MessageType.None);
            key=EditorGUILayout.TextField("Exact GUID:local ID",key);
            if(GUILayout.Button("Get full record"))Launch(false,false,"get","--key",key);
            EditorGUILayout.LabelField("Explicit review",EditorStyles.boldLabel);
            reviewer=EditorGUILayout.TextField("Reviewer",reviewer);notes=EditorGUILayout.TextField("Notes",notes);
            EditorGUILayout.LabelField("Observation override JSON (optional)");
            patch=EditorGUILayout.TextArea(patch,GUILayout.MinHeight(70));
            foreach(string verdict in new[]{"approve","reject","needs_review"})if(GUILayout.Button(verdict))
            {
                if(!EditorUtility.DisplayDialog("Record human review","Save "+verdict+" for "+key+"? This does not approve Gateway or runtime use.","Save","Cancel"))continue;
                Directory.CreateDirectory(GameKitVisualExtractor.LocalRoot);
                string path=Path.Combine(GameKitVisualExtractor.LocalRoot,"review_patch_"+Guid.NewGuid().ToString("N")+".json");File.WriteAllText(path,patch);
                Launch(false,false,"review","--key",key,"--verdict",verdict,"--reviewer",reviewer,"--notes",notes,"--patch",path);
            }
            if(GUILayout.Button("Export global knowledge"))Launch(false,false,"export");
            EditorGUILayout.LabelField("Result / job progress",EditorStyles.boldLabel);
            outputScroll=EditorGUILayout.BeginScrollView(outputScroll,GUILayout.Height(190));EditorGUILayout.SelectableLabel(result+"\n"+workResult,GUILayout.ExpandHeight(true));EditorGUILayout.EndScrollView();
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
