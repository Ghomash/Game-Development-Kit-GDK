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
        [Serializable] class Hit {public string key,path,caption,preview,review;public float score;}
        [Serializable] class SearchResult {public Hit[] results;}
        string python="python",query="",job="",key="",reviewer="",notes="",patch="{}",result="",workResult="";
        int selected=-1,priority=10; Hit[] hits=Array.Empty<Hit>();Texture2D preview;
        Vector2 scroll,outputScroll; Process command,worker;
        readonly object sync=new object();readonly StringBuilder commandLog=new StringBuilder(),workerLog=new StringBuilder();
        bool parseSearch;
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
                if(background){worker?.Dispose();worker=process;}else{command?.Dispose();command=process;parseSearch=search;}
            }catch(Exception e){result=e.Message;}
        }
        void OnInspectorUpdate()
        {
            lock(sync){if(command!=null)result=commandLog.ToString();if(worker!=null)workResult=workerLog.ToString();}
            if(command!=null&&!Active(command))
            {
                command.WaitForExit();lock(sync)result=commandLog.ToString();
                if(parseSearch&&command.ExitCode==0){try{hits=JsonUtility.FromJson<SearchResult>(result)?.results??Array.Empty<Hit>();selected=-1;}catch(Exception e){result+="\n"+e.Message;}}
                parseSearch=false;command.Dispose();command=null;
            }
            if(worker!=null&&!Active(worker)){worker.WaitForExit();lock(sync)workResult=workerLog.ToString();worker.Dispose();worker=null;}
            Repaint();
        }
        void Pick(Hit hit)
        {
            key=hit.key;
            if(preview!=null)DestroyImmediate(preview);preview=null;
            try{
                string prefix=Path.GetFullPath(GameKitVisualExtractor.LocalRoot+"/previews")+Path.DirectorySeparatorChar;
                string path=Path.GetFullPath(hit.preview);
                if(path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&File.Exists(path)&&new FileInfo(path).Length<16*1024*1024){preview=new Texture2D(2,2);if(!preview.LoadImage(File.ReadAllBytes(path))){DestroyImmediate(preview);preview=null;}}
            }catch(Exception e){result=e.Message;}
        }
        void OnDisable(){if(preview!=null)DestroyImmediate(preview);/* jobs persist independently; never kill worker on domain reload */}
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            python=EditorGUILayout.TextField("Python",python);
            EditorGUILayout.LabelField("Persistent analysis jobs",EditorStyles.boldLabel);
            job=EditorGUILayout.TextField("Job ID (from Status)",job);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Status"))Launch(false,false,"status");
            if(GUILayout.Button("Enqueue last scan"))Launch(false,false,"enqueue");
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
            if(GUILayout.Button("Search"))Launch(false,true,"search","--query",query,"--top","20");
            for(int i=0;i<hits.Length;i++){var h=hits[i];if(GUILayout.Toggle(selected==i,h.path+"  |  "+h.score.ToString("F2"),"Button")&&selected!=i){selected=i;Pick(h);}}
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
