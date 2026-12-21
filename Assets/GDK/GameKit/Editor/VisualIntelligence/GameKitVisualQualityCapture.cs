#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ghomash.GameKit.Visual;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ghomash.GameKit.Editor
{
    // Interactive Game View only; do not use -nographics or assume end-of-frame capture in batch mode.
    [InitializeOnLoad]
    public sealed class GameKitVisualQualityCapture : EditorWindow
    {
        const string Base="Library/GDKVisualIntelligence/quality/runs";
        const string State="GDK.VisualQualityCapture.active";
        const string Session="GDK.VisualQualityCapture.config";
        [Serializable] sealed class Config
        {
            public string runId,dir,deadlineUtc;
            public bool ownsPlay;
            public int width,height,frames=3,samples=120;
            public float warmup=2,interval=.5f;
            public VisualQualityProbe.SceneFingerprint[] scenes;
            public List<VisualQualityProbe.Issue> audit=new List<VisualQualityProbe.Issue>();
        }
        int width=1080,height=1920,frames=3,samples=120;
        float warmup=2,interval=.5f;
        bool enforceResolution=false;
        static GameKitVisualQualityCapture()
        {
            EditorApplication.playModeStateChanged+=OnPlayState;
            EditorApplication.update+=Poll;
        }
        [MenuItem("Ghomash/GameKit/AI/Visual Intelligence/Quality Capture")]
        static void Open(){GetWindow<GameKitVisualQualityCapture>("Visual Quality");}
        void OnGUI()
        {
            EditorGUILayout.HelpBox("Captures actual Game View in interactive Play Mode. Save scenes first. No scene fixes. Editor timing is not Android profiling.",MessageType.Info);
            enforceResolution=EditorGUILayout.Toggle("Check expected resolution",enforceResolution);
            if(enforceResolution){width=EditorGUILayout.IntField("Width",width);height=EditorGUILayout.IntField("Height",height);}
            frames=EditorGUILayout.IntSlider("Screenshots",frames,1,10);
            samples=EditorGUILayout.IntSlider("Frame timing samples",samples,30,600);
            warmup=EditorGUILayout.FloatField("Warmup (seconds)",warmup);interval=EditorGUILayout.FloatField("Frame interval",interval);
            EditorGUI.BeginDisabledGroup(UnityEditor.SessionState.GetBool(State,false));
            if(GUILayout.Button(EditorApplication.isPlaying?"Capture current Play Mode":"Start Play Mode and capture"))
            {
                try{StartCapture(enforceResolution?width:0,enforceResolution?height:0,frames,samples,warmup,interval);}
                catch(Exception e){Debug.LogException(e);}
            }
            EditorGUI.EndDisabledGroup();
            if(UnityEditor.SessionState.GetBool(State,false)&&GUILayout.Button("Cancel capture"))Finish("canceled","Canceled by user.");
            EditorGUILayout.LabelField("Output",Base);
        }
        static Config Current()=>JsonUtility.FromJson<Config>(UnityEditor.SessionState.GetString(Session,""));
        public static string StartCapture(int width=0,int height=0,int frames=3,int samples=120,float warmup=2,float interval=.5f)
        {
            if(Application.isBatchMode)throw new InvalidOperationException("Use an interactive graphics-enabled Game View.");
            if(UnityEditor.SessionState.GetBool(State,false)||EditorApplication.isCompiling||EditorApplication.isPaused)throw new InvalidOperationException("Capture already running, compiling or paused.");
            if(width<0||height<0||(width==0)!=(height==0)||frames<1||frames>10||samples<30||samples>600||warmup<0||warmup>30||interval<.1f||interval>10)
                throw new ArgumentOutOfRangeException("Capture settings");
            if(!EditorApplication.isPlaying&&EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Wait for Play Mode transition.");
            var scenes=new List<VisualQualityProbe.SceneFingerprint>();
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                Scene s=SceneManager.GetSceneAt(i);
                if(!s.isLoaded)continue;
                if(string.IsNullOrEmpty(s.path)||!File.Exists(s.path)||s.isDirty)throw new InvalidOperationException("Save loaded scenes before capture; unsaved scenes cannot be fingerprinted.");
                scenes.Add(new VisualQualityProbe.SceneFingerprint{path=s.path,sha256=Hash(s.path)});
            }
            if(scenes.Count==0)throw new InvalidOperationException("No saved loaded scene.");
            string id=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N").Substring(0,8);
            var c=new Config{runId=id,dir=Path.Combine(Base,id),deadlineUtc=DateTime.UtcNow.AddMinutes(3).ToString("o"),
                ownsPlay=!EditorApplication.isPlaying,width=width,height=height,frames=frames,samples=samples,warmup=warmup,interval=interval,scenes=scenes.ToArray(),audit=Audit()};
            Directory.CreateDirectory(c.dir);
            File.WriteAllText(Path.Combine(c.dir,"request.json"),JsonUtility.ToJson(c,true));
            UnityEditor.SessionState.SetString(Session,JsonUtility.ToJson(c));UnityEditor.SessionState.SetBool(State,true);
            if(c.ownsPlay)EditorApplication.isPlaying=true;else {try{Attach(c);}catch(Exception e){Finish("failed",e.Message);throw;}}
            return c.dir;
        }
        static string Hash(string path)
        {
            using(var sha=System.Security.Cryptography.SHA256.Create())
            using(var file=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
        }
        static List<VisualQualityProbe.Issue> Audit()
        {
            var list=new List<VisualQualityProbe.Issue>();
            // Missing scripts and serialized broken references in loaded scenes, including inactive objects.
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                Scene s=SceneManager.GetSceneAt(i);if(!s.isLoaded)continue;
                foreach(var root in s.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if(list.Count>=500)return list;
                    int missing=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    if(missing>0)list.Add(new VisualQualityProbe.Issue{code="missing_scripts",severity="error",objectPath=s.path+"/"+t.name,message=missing+" missing MonoBehaviour scripts."});
                    foreach(var component in t.GetComponents<Component>())
                    {
                        if(component==null||list.Count>=500)continue;
                        try
                        {
                            using(var so=new SerializedObject(component))
                            {
                                var p=so.GetIterator();
                                while(p.NextVisible(true))
                                {
                                    if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue == null && p.objectReferenceEntityIdValue != EntityId.None)
                                        list.Add(new VisualQualityProbe.Issue{code="broken_serialized_reference",severity="error",objectPath=s.path+"/"+t.name,message=component.GetType().Name+"."+p.propertyPath});
                                    if(list.Count>=500)return list;
                                }
                            }
                        }
                        catch(Exception e){list.Add(new VisualQualityProbe.Issue{code="audit_property_unavailable",severity="warning",objectPath=t.name,message=e.GetType().Name});}
                    }
                }
            }
            return list;
        }
        static void OnPlayState(PlayModeStateChange state)
        {
            if(!UnityEditor.SessionState.GetBool(State,false))return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                try{Attach(Current());}catch(Exception e){Finish("failed",e.Message);}
            }
            else if(state==PlayModeStateChange.ExitingPlayMode)Finish("aborted","Play Mode ended before capture completed.",false);
        }
        static void Attach(Config c)
        {
            var go=new GameObject("GDK Visual Quality Probe (transient)");
            go.hideFlags=HideFlags.DontSave;
            UnityEngine.Object.DontDestroyOnLoad(go);
            var p=go.AddComponent<VisualQualityProbe>();
            p.outputDir=c.dir;p.runId=c.runId;p.expectedWidth=c.width;p.expectedHeight=c.height;p.frameCount=c.frames;p.sampleCount=c.samples;
            p.warmupSeconds=c.warmup;p.intervalSeconds=c.interval;p.scenes=c.scenes;p.editorAudit=c.audit;p.Begin();
        }
        static void Poll()
        {
            if(!UnityEditor.SessionState.GetBool(State,false))return;
            try
            {
                Config c=Current();
                string path=Path.Combine(c.dir,"capture.json");
                if(File.Exists(path))
                {
                    var r=JsonUtility.FromJson<VisualQualityProbe.Capture>(File.ReadAllText(path));
                    if(r!=null&&(r.status=="captured"||r.status=="failed"))
                    {Finish(r.status,r.message);return;}
                }
                if(DateTime.UtcNow>DateTime.Parse(c.deadlineUtc,null,System.Globalization.DateTimeStyles.RoundtripKind))
                    Finish("timeout","Capture deadline reached. Ensure Game View is visible and Play Mode not paused.");
            }
            catch(Exception e){Finish("failed",e.Message);}
        }
        [Serializable] sealed class Completion {public string status,message,runId,finishedAtUtc;}
        static void Finish(string status,string message,bool canExit=true)
        {
            if(!UnityEditor.SessionState.GetBool(State,false))return;
            Config c=Current();UnityEditor.SessionState.SetBool(State,false);UnityEditor.SessionState.EraseString(Session);
            if(c==null)return;
            File.WriteAllText(Path.Combine(c.dir,"completion.json"),JsonUtility.ToJson(new Completion{status=status,message=message,runId=c.runId,finishedAtUtc=DateTime.UtcNow.ToString("o")},true));
            if(EditorApplication.isPlaying)
                foreach(var p in UnityEngine.Object.FindObjectsByType<VisualQualityProbe>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                    if(p.runId==c.runId)UnityEngine.Object.Destroy(p.gameObject);
            if(canExit&&c.ownsPlay&&EditorApplication.isPlaying)EditorApplication.isPlaying=false;
            Debug.Log("Visual capture "+status+": "+c.dir);
        }
    }
}
#endif
