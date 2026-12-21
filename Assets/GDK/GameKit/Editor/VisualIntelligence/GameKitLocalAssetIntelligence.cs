#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Ghomash.GameKit.Editor
{
    public static partial class GameKitVisualExtractor
    {
        public const string LocalRoot="Library/GDKVisualIntelligence/local_assets";
        const string LocalProfile="local-asset-preview-v3";
        [Serializable] public class LocalFrame { public string path,sha256,view; public float seconds,nonBackgroundFraction; }
        [Serializable] public class LocalItem
        {
            public string object_key,guid,local_id,path,file_name,folder_path,asset_name,asset_type,package_name,package_type,package_root,package_evidence,source_sha256,meta_sha256,dependency_hash,profile,unity_version,pipeline,status,message,evidence;
            public int width,height;
            public string[] components;
            public List<DependencyFile> dependencies=new List<DependencyFile>();
            public List<LocalFrame> frames=new List<LocalFrame>();
        }
        [Serializable] public class LocalScan
        {
            public int schema_version=1;
            public string status,created_at;
            public string[] includes,excludes,package_rules;
            public int paths_considered,unsupported,offset;
            public List<LocalItem> items=new List<LocalItem>();
        }
        static bool Within(string path,string folder) => path==folder || path.StartsWith(folder+"/",StringComparison.Ordinal);
        public static string[] FolderLines(string input)
        {
            var a=input.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim().Replace('\\','/').TrimEnd('/')).Where(x=>x.Length>0).Distinct().ToArray();
            foreach(string x in a)
                if(!(x=="Assets"||x.StartsWith("Assets/",StringComparison.Ordinal)) || x.Split('/').Any(s=>s==".."||s=="."||s=="") || !AssetDatabase.IsValidFolder(x))
                    throw new ArgumentException("Select existing Assets folder: "+x);
            return a;
        }
        public static string[] RuleLines(string input)
        {
            var r=input.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
            foreach(string x in r)
            {
                var p=x.Split('|');
                if(p.Length!=3||p.Any(string.IsNullOrWhiteSpace)||p[0]!=p[0].Trim()||FolderLines(p[0]).Length!=1)throw new ArgumentException("Package rule must be existing Assets folder|package name|package type: "+x);
            }
            if(r.Select(x=>x.Split('|')[0]).Distinct().Count()!=r.Length)throw new ArgumentException("Duplicate package roots");
            return r;
        }
        static void PackageContext(LocalItem item,string[] rules)
        {
            var rule=rules.Select(x=>x.Split('|')).Where(x=>Within(item.path,x[0])).OrderByDescending(x=>x[0].Length).FirstOrDefault();
            if(rule!=null){item.package_root=rule[0];item.package_name=rule[1].Trim();item.package_type=rule[2].Trim();item.package_evidence="configured_folder_rule";return;}
            var parts=item.path.Split('/');
            if(parts.Length>=5&&parts[1]=="GDK"&&(parts[2]=="Assets"||parts[2]=="Plugins"))
            {
                item.package_root=string.Join("/",parts.Take(4));item.package_name=parts[3];item.package_type="unknown";item.package_evidence="folder_name_inference";return;
            }
            item.package_root="";item.package_name="unknown";item.package_type="unknown";item.package_evidence="unmapped";
        }
        static string Kind(Object obj)
        {
            if(obj is Sprite)return "sprite";
            if(obj is Texture2D)return "texture";
            if(obj is Material)return "material";
            if(obj is Shader)return "shader_preview";
            if(obj is AnimationClip)return "animation_clip";
            if(obj is GameObject go)
            {
                if(go.GetComponentsInChildren<ParticleSystem>(true).Length>0)return "vfx_prefab";
                if(go.GetComponent<RectTransform>()!=null)return "ui_prefab";
                return "model_or_prefab";
            }
            return "";
        }
        static void RenderLocal(Object obj,string dir,Result r,string kind,GameObject animationTarget=null)
        {
            if(obj is Sprite sprite){CaptureSprite(sprite,dir,r);return;}
            if(obj is AnimationClip clip)
            {
                if(animationTarget==null)throw new InvalidOperationException("Standalone animation needs an explicit compatible rig; no preview fabricated.");
                using(var preview=new Preview())
                {
                    var clone=Clone(preview,animationTarget);
                    var renderers=clone.GetComponentsInChildren<Renderer>(false).Where(x=>x.enabled).ToArray();
                    if(renderers.Length==0)throw new InvalidOperationException("Animation target has no visible renderer");
                    float[] times=new[]{0f,.2f,.4f,.6f,.8f,1f}.Select(x=>x*clip.length).Distinct().ToArray();
                    Bounds bounds=renderers[0].bounds;
                    foreach(float t in times){clip.SampleAnimation(clone,t);foreach(var rr in renderers)bounds.Encapsulate(rr.bounds);}
                    preview.FrameBoundsTight(bounds,new Vector3(1,.6f,-1));
                    for(int i=0;i<times.Length;i++){clip.SampleAnimation(clone,times[i]);r.frames.Add(preview.Render(dir,"pose_"+i.ToString("D2"),"oblique",times[i]));}
                    r.evidence="E3_sampled_imported_animation_same_file_rig_unverified_motion";
                }
                return;
            }
            if(obj is Texture2D tex)
            {
                var rt=RenderTexture.GetTemporary(Mathf.Max(1,Mathf.RoundToInt(tex.width*Mathf.Min(1f,768f/Mathf.Max(tex.width,tex.height)))),Mathf.Max(1,Mathf.RoundToInt(tex.height*Mathf.Min(1f,768f/Mathf.Max(tex.width,tex.height)))),0,RenderTextureFormat.ARGB32);
                var old=RenderTexture.active;Texture2D copy=null;
                try { UnityEngine.Graphics.Blit(tex,rt);RenderTexture.active=rt;copy=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);copy.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);copy.Apply();File.WriteAllBytes(Path.Combine(dir,"texture.png"),copy.EncodeToPNG());r.frames.Add(new Frame{file="texture.png",view="texture",nonBackgroundFraction=1});r.evidence="E3_texture_pixels"; }
                finally{RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);if(copy!=null)Object.DestroyImmediate(copy);}
                return;
            }
            if(obj is GameObject p&&(kind=="vfx_prefab"||kind=="ui_prefab")){CapturePrefab(p,kind=="vfx_prefab",dir,r);return;}
            using(var preview=new Preview())
            {
                GameObject go;
                Material temporary=null;
                try {
                if(obj is Shader sh){if(!sh.isSupported)throw new InvalidOperationException("Unsupported shader");temporary=new Material(sh);go=GameObject.CreatePrimitive(PrimitiveType.Sphere);preview.Add(go);go.GetComponent<Renderer>().sharedMaterial=temporary;r.evidence="E3_default_shader_sphere_not_full_keyword_coverage";}
                else if(obj is Material mat){go=GameObject.CreatePrimitive(PrimitiveType.Sphere);preview.Add(go);go.GetComponent<Renderer>().sharedMaterial=mat;r.evidence="E3_material_sphere";}
                else if(obj is GameObject model){go=Clone(preview,model);r.evidence="E3_static_model_preview";}
                else throw new InvalidOperationException("Unsupported asset type");
                var renderers=go.GetComponentsInChildren<Renderer>(false).Where(x=>x.enabled).ToArray();
                if(renderers.Length==0)throw new InvalidOperationException("No visible renderer");
                var bounds=renderers[0].bounds;foreach(var rr in renderers)bounds.Encapsulate(rr.bounds);
                preview.FrameBoundsTight(bounds,new Vector3(1,.6f,-1));r.frames.Add(preview.Render(dir,"oblique","oblique"));
                if(obj is GameObject){preview.FrameBoundsTight(bounds,Vector3.back);r.frames.Add(preview.Render(dir,"front","front"));preview.FrameBoundsTight(bounds,Vector3.forward);r.frames.Add(preview.Render(dir,"back","back"));preview.FrameBoundsTight(bounds,Vector3.right);r.frames.Add(preview.Render(dir,"side","side"));preview.FrameBoundsTight(bounds,new Vector3(-1,.8f,-1));r.frames.Add(preview.Render(dir,"alternate","alternate"));}
                } finally {if(temporary!=null)Object.DestroyImmediate(temporary);}
            }
        }
        // Unity CLI / executeMethod; paths separated by semicolons. Requires an actual graphics device.
        public static void RunLocalBatch()
        {
            try
            {
                string rulesFile=Arg("-gdkLocalRulesFile","");
                var scan=CaptureSelected(FolderLines(Arg("-gdkLocalInclude","").Replace(';','\n')),FolderLines(Arg("-gdkLocalExclude","").Replace(';','\n')),RuleLines(string.IsNullOrEmpty(rulesFile)?"":File.ReadAllText(rulesFile)),int.Parse(Arg("-gdkLocalLimit","100"),CultureInfo.InvariantCulture),Arg("-gdkLocalForce","false")=="true",int.Parse(Arg("-gdkLocalOffset","0"),CultureInfo.InvariantCulture));
                Debug.Log("Local previews: "+scan.status+" "+scan.items.Count(x=>x.status=="ready")+"/"+scan.items.Count);
                if(Application.isBatchMode)EditorApplication.Exit(scan.status=="failed"||scan.items.Any(x=>x.status!="ready")?2:0);
            }
            catch(Exception e){Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}
        }
        public static LocalScan CaptureSelected(string[] includes,string[] excludes,string[] rules,int limit,bool force,int offset=0)
        {
            includes=FolderLines(string.Join("\n",includes));excludes=FolderLines(string.Join("\n",excludes));rules=RuleLines(string.Join("\n",rules));
            if(includes.Length==0||limit<1||offset<0)throw new ArgumentException("Explicit included folders and positive limit required");
            if(EditorApplication.isPlayingOrWillChangePlaymode || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new InvalidOperationException("Use graphics-enabled Edit Mode.");
            var paths=AssetDatabase.FindAssets("",includes).Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p=>includes.Any(x=>Within(p,x))&&!excludes.Any(x=>Within(p,x))&&!AssetDatabase.IsValidFolder(p)).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
            var scan=new LocalScan{includes=includes,excludes=excludes,package_rules=rules,status="running",created_at=DateTime.UtcNow.ToString("o"),paths_considered=paths.Length,offset=offset};
            Directory.CreateDirectory(LocalRoot);
            // Invalidate prior scan until the new selection is published.
            WriteRecord(Path.Combine(LocalRoot,"scan.json"),scan);
            // Old exports are generated views of the prior selection; retain the database/cache.
            foreach(string generated in new[]{"assets.jsonl","groups.json","export_metadata.json"})
                if(File.Exists(Path.Combine(LocalRoot,generated)))File.Delete(Path.Combine(LocalRoot,generated));
            try
            {
                bool canceled=false;int skipped=0;
                foreach(string path in paths)
                {
                    if(scan.items.Count>=limit){scan.status="limited";break;}
                    if(!Application.isBatchMode&&EditorUtility.DisplayCancelableProgressBar("GDK local asset previews",path,scan.items.Count/(float)Math.Max(1,Math.Min(limit,paths.Length)))){canceled=true;break;}
                    var all=AssetDatabase.LoadAllAssetsAtPath(path);
                    var sprites=all.OfType<Sprite>().Cast<Object>().ToArray();
                    var main=AssetDatabase.LoadMainAssetAtPath(path);
                    var objs=sprites.Length>0?sprites:main is GameObject?new[]{main}.Concat(all.OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__",StringComparison.Ordinal)).Cast<Object>()).ToArray():main!=null?new[]{main}:Array.Empty<Object>();
                    if(objs.Length==0||objs.All(x=>Kind(x)=="")){scan.unsupported++;continue;}
                    foreach(var obj in objs)
                    {
                        if(scan.items.Count>=limit){scan.status="limited";break;}
                        string kind=Kind(obj);if(kind==""||!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj,out string guid,out long id))continue;
                        if(skipped<offset){skipped++;continue;}
                        var item=new LocalItem{object_key=guid+":"+id.ToString(CultureInfo.InvariantCulture),guid=guid,local_id=id.ToString(CultureInfo.InvariantCulture),path=path,file_name=Path.GetFileName(path),folder_path=Path.GetDirectoryName(path).Replace('\\','/'),asset_name=obj.name,asset_type=kind,profile=LocalProfile,unity_version=Application.unityVersion,pipeline=GraphicsSettings.currentRenderPipeline==null?"Built-in":GraphicsSettings.currentRenderPipeline.name,status="failed"};
                        PackageContext(item,rules);
                        scan.items.Add(item);
                        try
                        {
                            item.source_sha256=FileHash(path);item.meta_sha256=FileHash(path+".meta");item.dependency_hash=AssetDatabase.GetAssetDependencyHash(path).ToString();
                            var deps=AssetDatabase.GetDependencies(path,true).Concat(new[]{path});
                            var pipe=GraphicsSettings.currentRenderPipeline;
                            if(pipe!=null){var pp=AssetDatabase.GetAssetPath(pipe);if(!string.IsNullOrEmpty(pp))deps=deps.Concat(AssetDatabase.GetDependencies(pp,true)).Concat(new[]{pp});}
                            foreach(string d in deps.Distinct().OrderBy(x=>x))
                            {
                                if(File.Exists(d))item.dependencies.Add(new DependencyFile{path=d,sha256=FileHash(d)});
                                if(File.Exists(d+".meta"))item.dependencies.Add(new DependencyFile{path=d+".meta",sha256=FileHash(d+".meta")});
                            }
                            if(obj is Sprite s){item.width=Mathf.RoundToInt(s.rect.width);item.height=Mathf.RoundToInt(s.rect.height);}
                            if(obj is Texture2D t){item.width=t.width;item.height=t.height;}
                            if(obj is GameObject go)item.components=go.GetComponentsInChildren<Component>(true).Where(c=>c!=null).Select(c=>c.GetType().Name).Distinct().OrderBy(x=>x).ToArray();
                            string dir=Path.Combine(LocalRoot,"previews",SafeKey(item.object_key));Directory.CreateDirectory(dir);
                            string receipt=Path.Combine(dir,"receipt.json");
                            var old=!force&&File.Exists(receipt)?JsonUtility.FromJson<LocalItem>(File.ReadAllText(receipt)):null;
                            if(old!=null&&old.status=="ready"&&old.profile==item.profile&&old.path==path&&old.dependency_hash==item.dependency_hash&&old.source_sha256==item.source_sha256&&old.meta_sha256==item.meta_sha256&&old.unity_version==item.unity_version&&old.pipeline==item.pipeline&&old.dependencies.Count==item.dependencies.Count&&old.dependencies.All(d=>item.dependencies.Any(n=>n.path==d.path&&n.sha256==d.sha256))&&old.frames.Count>0&&old.frames.All(f=>File.Exists(f.path)&&FileHash(f.path)==f.sha256))
                            {item.frames=old.frames;item.evidence=old.evidence;item.status="ready";}
                            else
                            {
                                WriteRecord(receipt,item);
                                var r=new Result();RenderLocal(obj,dir,r,kind,main as GameObject);
                                item.evidence=r.evidence;
                                foreach(var f in r.frames)item.frames.Add(new LocalFrame{path=Path.Combine(dir,f.file).Replace('\\','/'),sha256=FileHash(Path.Combine(dir,f.file)),view=f.view,seconds=f.seconds,nonBackgroundFraction=f.nonBackgroundFraction});
                                if(item.frames.Count==0||!item.frames.Any(x=>x.nonBackgroundFraction>.001f))throw new InvalidOperationException("No meaningful preview; check renderer/pipeline");
                                item.status="ready";
                            }
                            WriteRecord(receipt,item);
                        }
                        catch(Exception e){item.message=e.GetType().Name+": "+e.Message;}
                    }
                }
                scan.status=canceled?"canceled":scan.status=="limited"?"limited":"complete";
            }
            catch(Exception e){scan.status="failed";Debug.LogException(e);}
            finally
            {
                EditorUtility.ClearProgressBar();WriteRecord(Path.Combine(LocalRoot,"scan.json"),scan);
                if(scan.status=="complete"||scan.status=="limited"||scan.status=="canceled")
                {
                    string history=Path.Combine(LocalRoot,"scan_history");Directory.CreateDirectory(history);
                    WriteRecord(Path.Combine(history,DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fffffff")+"_"+Guid.NewGuid().ToString("N")+".json"),scan);
                }
            }
            return scan;
        }
    }

    public sealed class GdkLocalAssetImportNotice : AssetPostprocessor
    {
        public static int Revision {get;private set;}
        static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] movedFrom)
        {
            if(imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(x=>x.StartsWith("Assets/",StringComparison.Ordinal)))unchecked{Revision++;}
        }
    }

    public sealed class GameKitLocalAssetIntelligence : EditorWindow
    {
        string includes="",excludes="",rules="",python="python",model="qwen3-vl:4b-instruct";
        int limit=100,offset=0; bool force; Vector2 scroll; string message="";
        static System.Diagnostics.Process worker;
        static readonly object LogLock=new object();
        static string LogPath=>Path.Combine(GameKitVisualExtractor.LocalRoot,"ollama_run.log");
        static bool Running{get{try{return worker!=null&&!worker.HasExited;}catch(InvalidOperationException){return false;}}}
        const string Prefix="GDK.LocalAssets.";
        string Key(string field)=>Prefix+Application.dataPath+"."+field;
        [MenuItem("Ghomash/GameKit/AI/Visual Intelligence/Local Asset Analyzer")]
        static void Open()=>GetWindow<GameKitLocalAssetIntelligence>("Local Asset Analyzer");
        void OnEnable()
        {
            includes=EditorPrefs.GetString(Key("includes"),"");excludes=EditorPrefs.GetString(Key("excludes"),"");
            var suggested=new[]{"Assets/GDK/Assets/GUI Kit Casual Game|GUI Kit Casual Game|ui_graphics","Assets/GDK/Assets/Epic Toon FX|Epic Toon FX|visual_effects","Assets/GDK/Plugins/AllIn1SpriteShader|All In 1 Sprite Shader|shader_materials"}.Where(r=>AssetDatabase.IsValidFolder(r.Split('|')[0]));
            rules=EditorPrefs.GetString(Key("rules"),string.Join("\n",suggested));python=EditorPrefs.GetString(Key("python"),"python");model=EditorPrefs.GetString(Key("model"),"qwen3-vl:4b-instruct");limit=EditorPrefs.GetInt(Key("limit"),100);
        }
        void Save(){EditorPrefs.SetString(Key("includes"),includes);EditorPrefs.SetString(Key("excludes"),excludes);EditorPrefs.SetString(Key("rules"),rules);EditorPrefs.SetString(Key("python"),python);EditorPrefs.SetString(Key("model"),model);EditorPrefs.SetInt(Key("limit"),limit);}
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.HelpBox("Only explicitly included folders are scanned. Exclusion wins. Preview generation and Ollama analysis are separate steps. No assets are modified.",MessageType.Info);
            EditorGUILayout.LabelField("Included folders (one per line)",EditorStyles.boldLabel);includes=EditorGUILayout.TextArea(includes,GUILayout.MinHeight(75));
            if(GUILayout.Button("Add selected Project folders to include"))includes=AddSelected(includes);
            EditorGUILayout.LabelField("Excluded folders (one per line)",EditorStyles.boldLabel);excludes=EditorGUILayout.TextArea(excludes,GUILayout.MinHeight(60));
            if(GUILayout.Button("Add selected Project folders to exclude"))excludes=AddSelected(excludes);
            EditorGUILayout.LabelField("Package rules: folder|name|type",EditorStyles.boldLabel);rules=EditorGUILayout.TextArea(rules,GUILayout.MinHeight(75));
            limit=EditorGUILayout.IntField("Maximum assets per scan",limit);offset=EditorGUILayout.IntField("Asset offset (next batch)",offset);force=EditorGUILayout.Toggle("Regenerate previews",force);
            python=EditorGUILayout.TextField("Python executable",python);model=EditorGUILayout.TextField("Local Ollama model",model);
            if(GUILayout.Button("Save settings"))Save();
            bool nextWatch=EditorGUILayout.Toggle("Auto rescan & analyze on asset import (while window open)",watch);
            if(nextWatch&&!watch)
            {
                if(EditorUtility.DisplayDialog("Enable local watch","Asset changes trigger a cached rescan of the explicitly included folders and local Ollama analysis. Keep the scope small; do not run a separate CLI worker. Disable to stop future scans.","Enable","Cancel"))
                {watch=true;seenRevision=GdkLocalAssetImportNotice.Revision;lastWatch=EditorApplication.timeSinceStartup;}
            }
            else if(!nextWatch)watch=false;
            EditorGUI.BeginDisabledGroup(Running);
            if(GUILayout.Button("1. Generate selected previews"))
            {
                try{Save();var s=GameKitVisualExtractor.CaptureSelected(GameKitVisualExtractor.FolderLines(includes),GameKitVisualExtractor.FolderLines(excludes),GameKitVisualExtractor.RuleLines(rules),limit,force,offset);message=s.status+": "+s.items.Count(x=>x.status=="ready")+" previews ready / "+s.items.Count;}
                catch(Exception e){message=e.Message;Debug.LogException(e);}
            }
            if(GUILayout.Button("2. Analyze selected previews with Ollama"))
            {
                try
                {
                    Save();
                    if(string.IsNullOrWhiteSpace(model)||model.Any(c=>!(char.IsLetterOrDigit(c)||c==':'||c=='-'||c=='_'||c=='.'||c=='/')))throw new ArgumentException("Invalid model name");
                    var scanPath=Path.Combine(GameKitVisualExtractor.LocalRoot,"scan.json");
                    if(!File.Exists(scanPath))throw new InvalidOperationException("Generate selected previews first");
                    var scan=JsonUtility.FromJson<GameKitVisualExtractor.LocalScan>(File.ReadAllText(scanPath));
                    if(scan==null||!scan.includes.SequenceEqual(GameKitVisualExtractor.FolderLines(includes))||!scan.excludes.SequenceEqual(GameKitVisualExtractor.FolderLines(excludes))||!scan.package_rules.SequenceEqual(GameKitVisualExtractor.RuleLines(rules)))throw new InvalidOperationException("Scope or package rules changed. Generate previews again.");
                    if(scan.status!="complete"&&scan.status!="limited"&&scan.status!="canceled")throw new InvalidOperationException("Incomplete scan");
                    if(!EditorUtility.DisplayDialog("Analyze local previews","Analyze "+scan.items.Count(x=>x.status=="ready")+" ready previews with local Ollama? Cached observations are reused.","Analyze","Cancel"))throw new OperationCanceledException("Canceled");
                    StartAnalysis();
                }
                catch(Exception e){if(!Running){worker?.Dispose();worker=null;}message=e.Message;Debug.LogException(e);}
            }
            if(GUILayout.Button("Copy CLI analysis command"))
            {
                Save();EditorGUIUtility.systemCopyBuffer="python Tools/VisualIntelligence/local_asset_v2.py analyze --specialist --max-frames 6 --model "+model;message="Command copied. Run from project root.";
            }
            EditorGUI.EndDisabledGroup();
            if(Running)EditorGUILayout.LabelField("Ollama analysis running...");
            else if(worker!=null)EditorGUILayout.LabelField("Python exit code: "+worker.ExitCode);
            if(GUILayout.Button("Open results folder")){Directory.CreateDirectory(GameKitVisualExtractor.LocalRoot);EditorUtility.RevealInFinder(GameKitVisualExtractor.LocalRoot);}
            EditorGUILayout.HelpBox(message,MessageType.None);
            EditorGUILayout.EndScrollView();
        }
        void StartAnalysis()
        {
            if(string.IsNullOrWhiteSpace(model)||model.Any(c=>!(char.IsLetterOrDigit(c)||c==':'||c=='-'||c=='_'||c=='.'||c=='/')))throw new ArgumentException("Invalid model name");
                    string root=Directory.GetParent(Application.dataPath).FullName;
                    string log=Path.GetFullPath(LogPath);
                    File.WriteAllText(log,"");
                    var info=new System.Diagnostics.ProcessStartInfo{FileName=python,Arguments="Tools/VisualIntelligence/local_asset_v2.py analyze --specialist --max-frames 6 --model "+model,WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
                    worker?.Dispose();worker=new System.Diagnostics.Process{StartInfo=info};
                    worker.OutputDataReceived+=(o,e)=>{if(e.Data!=null)lock(LogLock)File.AppendAllText(log,e.Data+Environment.NewLine);};
                    worker.ErrorDataReceived+=(o,e)=>{if(e.Data!=null)lock(LogLock)File.AppendAllText(log,e.Data+Environment.NewLine);};
                    if(!worker.Start())throw new InvalidOperationException("Unable to start Python");
                    worker.BeginOutputReadLine();worker.BeginErrorReadLine();message="Analysis running. See ollama_run.log and Asset Knowledge Dashboard status.";
        }
        bool watch;
        int seenRevision;
        double lastWatch;
        void OnInspectorUpdate()
        {
            Repaint();
            if(!watch||Running||EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(seenRevision==GdkLocalAssetImportNotice.Revision||EditorApplication.timeSinceStartup-lastWatch<5)return;
            lastWatch=EditorApplication.timeSinceStartup;
            try
            {
                seenRevision=GdkLocalAssetImportNotice.Revision;
                var scan=GameKitVisualExtractor.CaptureSelected(GameKitVisualExtractor.FolderLines(includes),GameKitVisualExtractor.FolderLines(excludes),GameKitVisualExtractor.RuleLines(rules),limit,false,0);
                if(scan.status!="complete"){watch=false;message="Watch stopped: scan incomplete or limited. Raise limit and try again.";return;}
                StartAnalysis();
            }
            catch(Exception e){if(!Running){worker?.Dispose();worker=null;}watch=false;message="Watch stopped: "+e.Message;}
        }

        static string AddSelected(string current)
        {
            return string.Join("\n",current.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Concat(Selection.objects.Select(AssetDatabase.GetAssetPath).Where(AssetDatabase.IsValidFolder)).Distinct());
        }
    }
}
#endif
