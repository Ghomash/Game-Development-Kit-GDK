#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ghomash.GameKit.Editor
{
    // Sidecar extraction: never modifies vendor imports, AssetCatalog, scenes or materials on disk.
    public static partial class GameKitVisualExtractor
    {
        const string Catalog = "Assets/GDK/Documentation/PackageDocs/VisualIntelligence";
        const string Output = "Library/GDKVisualIntelligence/unity";
        const string Profile = "v3-512-fixed-seed-2-fingerprints";
        const int Size = 512;
        static readonly Color Background = new Color(.13f, .16f, .20f, 1f);

        [Serializable] public class Entry
        {
            public string package, object_key, guid, local_id, path, kind, keyword, sweep_property;
            public string[] required_keywords;
            public float[] sweep_values;
        }
        [Serializable] public class Frame
        {
            public string file, view, parameter;
            public float seconds, value, nonBackgroundFraction;
            public int particleCount;
        }
        [Serializable] public class DependencyFile { public string path, sha256; }
        [Serializable] public class Result
        {
            public string object_key, path, kind, dependencyHash, catalogHash, profile, unityVersion, pipeline, status, evidence, message;
            public string sourceSha256, sourceMetaSha256;
            public List<DependencyFile> dependencyFiles = new List<DependencyFile>();
            public bool loop, horizonCapped;
            public float sampledHorizonSeconds;
            public int particleSystems, maxParticlesConfigured;
            public List<Frame> frames = new List<Frame>();
        }
        [Serializable] public class RunSummary
        {
            public int requested, succeeded, partial, failed, cached, canceled;
            public string status, output, profile;
        }

        [MenuItem("Ghomash/GameKit/AI/Visual Intelligence/Extract Pilot")]
        public static void Pilot() { Run("all", 0, 3, false, false); }
        [MenuItem("Ghomash/GameKit/AI/Visual Intelligence/Extract All")]
        public static void All() { Run("all", 0, int.MaxValue, false, false); }

        // Unity -batchmode -projectPath ... -executeMethod
        // Ghomash.GameKit.Editor.GameKitVisualExtractor.RunBatch -gdkVisualPackage all -gdkVisualLimit 10
        public static void RunBatch()
        {
            try
            {
                string pkg = Arg("-gdkVisualPackage", "all");
                int offset = int.Parse(Arg("-gdkVisualOffset", "0"));
                int limit = int.Parse(Arg("-gdkVisualLimit", "10"));
                RunSummary result = Run(pkg, offset, limit, Arg("-gdkVisualForce", "false") == "true", true);
                if (Application.isBatchMode) EditorApplication.Exit(result.failed > 0 || result.partial > 0 || result.canceled > 0 ? 2 : 0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        static string Arg(string name, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        // Callable from Unity CLI/Editor code. Offset/limit apply PER catalog for predictable shards.
        public static RunSummary Run(string package, int offset, int limit, bool force, bool batch)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run in Edit Mode.");
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("A graphics device is required; do not use -nographics.");
            if (offset < 0 || limit < 1) throw new ArgumentOutOfRangeException("offset/limit");
            var catalogs = new Dictionary<string, string> {
                {"gui_kit", "gui_kit.jsonl"}, {"epic_toon_fx", "epic_toon_fx.jsonl"}, {"allin1", "shader_effects.jsonl"} };
            if (package != "all" && !catalogs.ContainsKey(package)) throw new ArgumentException("Unknown package: " + package);
            var entries = new List<Entry>();
            foreach (var pair in catalogs.Where(x => package == "all" || x.Key == package))
                entries.AddRange(File.ReadLines(Path.Combine(Catalog,pair.Value)).Where(l => !string.IsNullOrWhiteSpace(l))
                    .Select(l => JsonUtility.FromJson<Entry>(l)).Skip(offset).Take(limit));
            Directory.CreateDirectory(Output);
            var summary = new RunSummary { requested = entries.Count, output = Output, profile = Profile };
            try
            {
                foreach (Entry e in entries)
                {
                    if (!batch && EditorUtility.DisplayCancelableProgressBar("GDK Visual Extraction", e.path,
                        (summary.succeeded + summary.partial + summary.failed + summary.cached) / (float)Math.Max(1, entries.Count)))
                    { summary.canceled = entries.Count - summary.succeeded - summary.partial - summary.failed - summary.cached; break; }
                    string dir = Path.Combine(Output, e.package, SafeKey(e.object_key));
                    Directory.CreateDirectory(dir);
                    string recordPath = Path.Combine(dir, "record.json");
                    var result = new Result { object_key=e.object_key, path=e.path, kind=e.kind, profile=Profile,
                        unityVersion=Application.unityVersion, pipeline=GraphicsSettings.currentRenderPipeline == null ? "Built-in" : GraphicsSettings.currentRenderPipeline.name,
                        status="failed", evidence="none" };
                    using(var sha=System.Security.Cryptography.SHA256.Create())
                        result.catalogHash=BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(e))));
                    try
                    {
                        if (AssetDatabase.GUIDToAssetPath(e.guid) != e.path)
                            throw new InvalidOperationException("Asset GUID/path changed; rebuild catalog.");
                        result.dependencyHash = AssetDatabase.GetAssetDependencyHash(e.path).ToString();
                        result.sourceSha256=FileHash(e.path);
                        result.sourceMetaSha256=FileHash(e.path+".meta");
                        foreach(string dependency in AssetDatabase.GetDependencies(e.path,true).Concat(new[]{e.path}).Distinct().OrderBy(x=>x))
                        {
                            if(File.Exists(dependency)) result.dependencyFiles.Add(new DependencyFile{path=dependency,sha256=FileHash(dependency)});
                            if(File.Exists(dependency+".meta")) result.dependencyFiles.Add(new DependencyFile{path=dependency+".meta",sha256=FileHash(dependency+".meta")});
                        }
                        var pipelineAsset = GraphicsSettings.currentRenderPipeline;
                        if (pipelineAsset != null)
                            {
                            string pipePath=AssetDatabase.GetAssetPath(pipelineAsset);
                            result.dependencyHash += ":" + AssetDatabase.GetAssetDependencyHash(pipePath);
                            foreach(string dependency in AssetDatabase.GetDependencies(pipePath,true).Concat(new[]{pipePath}).Distinct())
                            {
                                if(File.Exists(dependency) && !result.dependencyFiles.Any(d=>d.path==dependency))
                                    result.dependencyFiles.Add(new DependencyFile{path=dependency,sha256=FileHash(dependency)});
                                if(File.Exists(dependency+".meta") && !result.dependencyFiles.Any(d=>d.path==dependency+".meta"))
                                    result.dependencyFiles.Add(new DependencyFile{path=dependency+".meta",sha256=FileHash(dependency+".meta")});
                            }
                        }
                        if (!force && File.Exists(recordPath))
                        {
                            var previous=JsonUtility.FromJson<Result>(File.ReadAllText(recordPath));
                            if (previous != null && previous.status=="success" && previous.profile==Profile &&
                                previous.unityVersion==result.unityVersion && previous.pipeline==result.pipeline &&
                                previous.dependencyHash==result.dependencyHash && previous.catalogHash==result.catalogHash &&
                                previous.sourceSha256==result.sourceSha256 && previous.sourceMetaSha256==result.sourceMetaSha256 &&
                                previous.dependencyFiles.Count==result.dependencyFiles.Count && previous.dependencyFiles.All(d=>result.dependencyFiles.Any(n=>n.path==d.path && n.sha256==d.sha256)) && previous.frames.Count>0 &&
                                previous.frames.All(f=>File.Exists(Path.Combine(dir,f.file))))
                            { summary.cached++; continue; }
                        }
                        // Invalidate prior success before writing any new frames.
                        WriteRecord(recordPath,result);
                        if (e.kind=="shader_keyword") CaptureShader(e,dir,result);
                        else
                        {
                            Object asset=AssetDatabase.LoadAllAssetsAtPath(e.path).FirstOrDefault(a=>
                                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(a,out string g,out long id) &&
                                g==e.guid && id.ToString(System.Globalization.CultureInfo.InvariantCulture)==e.local_id);
                            if (asset==null) throw new InvalidOperationException("Exact local ID unavailable; rescan in Gateway, do not substitute.");
                            if (asset is Sprite sprite) { CaptureSprite(sprite,dir,result); if(e.kind=="preview_reference") result.evidence="E3_reference_image_render_not_production"; }
                            else if (e.kind=="preview_reference" && asset is Texture2D texture) CaptureTexture(texture,dir,result);
                            else if (asset is GameObject prefab) CapturePrefab(prefab, e.kind=="vfx_prefab",dir,result);
                            else throw new InvalidOperationException("Unsupported imported object: "+asset.GetType().Name);
                        }
                        if (result.frames.Count==0) throw new InvalidOperationException("No frame was rendered.");
                        // Blank frames are expected at start/end of particles; whole sample blank is not success.
                        result.status=result.frames.Any(f=>f.nonBackgroundFraction>.001f) ? "success" : "partial";
                        if (result.status=="partial") result.message="All sampled frames appear blank; inspect render pipeline/camera.";
                    }
                    catch (Exception ex)
                    {
                        result.status=result.frames.Count>0 ? "partial" : "failed";
                        result.message=ex.GetType().Name+": "+ex.Message;
                    }
                    WriteRecord(recordPath,result);
                    if (result.status=="success") summary.succeeded++;
                    else if (result.status=="partial") summary.partial++;
                    else summary.failed++;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                summary.status=summary.failed>0 || summary.partial>0 || summary.canceled>0 ? "partial" : "success";
                WriteRecord(Path.Combine(Output,"last_run.json"),summary);
                Debug.Log("GDK Visual Intelligence: "+JsonUtility.ToJson(summary));
            }
            return summary;
        }

        static string FileHash(string path)
        {
            using(var sha=System.Security.Cryptography.SHA256.Create())
            using(var file=File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
        }
        static string SafeKey(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Any(c=>!(char.IsLetterOrDigit(c)||c==':'||c=='_'||c=='-')))
                throw new InvalidDataException("Invalid object key");
            return key.Replace(':','_');
        }
        static void WriteRecord(string path,object value)
        {
            string temp=path+".tmp";
            File.WriteAllText(temp,JsonUtility.ToJson(value,true));
            if (File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        }

        sealed class Preview : IDisposable
        {
            public readonly PreviewRenderUtility util = new PreviewRenderUtility();
            public Camera Cam => util.camera;
            public Preview()
            {
                Cam.clearFlags=CameraClearFlags.SolidColor;
                Cam.backgroundColor=Background;
                Cam.orthographic=true;
                Cam.nearClipPlane=.01f;
                Cam.farClipPlane=10000;
                Cam.allowHDR=false;
                Cam.allowMSAA=false;
                util.ambientColor=Color.gray;
            }
            public void Add(GameObject go) => util.AddSingleGO(go);
            public void FrameBounds(Bounds b,Vector3 direction)
            {
                float extent=Mathf.Max(.1f,b.extents.magnitude);
                Cam.transform.position=b.center+direction.normalized*(extent*3+2);
                Cam.transform.LookAt(b.center);
                Cam.orthographicSize=extent*1.12f;
            }
            // Local analysis only: project all bounds corners into the camera plane.
            // Legacy Phase 1-6 callers retain FrameBounds unchanged.
            public void FrameBoundsTight(Bounds b,Vector3 direction)
            {
                FrameBounds(b,direction);
                float extent=0f;
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                {
                    Vector3 corner=b.center+Vector3.Scale(b.extents,new Vector3(x,y,z));
                    Vector3 local=Cam.transform.InverseTransformPoint(corner);
                    extent=Mathf.Max(extent,Mathf.Abs(local.y),Mathf.Abs(local.x));
                }
                Cam.orthographicSize=Mathf.Max(.001f,extent*1.16f);
            }
            public Frame Render(string dir,string name,string view,float time=0,int particles=0,string parameter="",float value=0)
            {
                Texture2D tex=null;
                bool begun=false;
                try
                {
                    util.BeginStaticPreview(new Rect(0,0,Size,Size));
                    begun=true;
                    util.Render(true,false);
                    tex=util.EndStaticPreview();
                    begun=false;
                    if (tex==null) throw new InvalidOperationException("Preview returned no texture.");
                    Color32[] pixels=tex.GetPixels32();
                    // Compare with corner majority; heuristic only, not a visual quality verdict.
                    Color32 bg=pixels[0];
                    int diff=pixels.Count(c=>Math.Abs(c.r-bg.r)+Math.Abs(c.g-bg.g)+Math.Abs(c.b-bg.b)>30);
                    string file=name+".png";
                    File.WriteAllBytes(Path.Combine(dir,file),tex.EncodeToPNG());
                    return new Frame{file=file,view=view,seconds=time,particleCount=particles,parameter=parameter,value=value,
                        nonBackgroundFraction=(float)diff/pixels.Length};
                }
                finally
                {
                    if (begun) { var abandoned=util.EndStaticPreview(); if(abandoned!=null) Object.DestroyImmediate(abandoned); }
                    if(tex!=null) Object.DestroyImmediate(tex);
                }
            }
            public void Dispose() => util.Cleanup();
        }
        static void CaptureSprite(Sprite sprite,string dir,Result r)
        {
            using(var preview=new Preview())
            {
                var go=new GameObject("Sprite preview"); preview.Add(go);
                var sr=go.AddComponent<SpriteRenderer>(); sr.sprite=sprite;
                preview.FrameBounds(sr.bounds,Vector3.back);
                r.evidence="E3_editor_sprite_render";
                r.frames.Add(preview.Render(dir,"sprite","front"));
            }
        }
        static void CaptureTexture(Texture2D tex,string dir,Result r)
        {
            Sprite spr=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f));
            try { CaptureSprite(spr,dir,r); r.evidence="E3_reference_image_render_not_production"; }
            finally { Object.DestroyImmediate(spr); }
        }
        static GameObject Clone(Preview preview,GameObject prefab)
        {
            var holder=new GameObject("GDK isolated preview");
            holder.SetActive(false); preview.Add(holder);
            GameObject go=Object.Instantiate(prefab,holder.transform,false);
            // Do not invoke user gameplay scripts to simulate an editor preview.
            foreach(var behaviour in go.GetComponentsInChildren<Behaviour>(true))
            {
                if (behaviour==null) continue;
                string ns=behaviour.GetType().Namespace ?? "";
                bool ui=behaviour is Canvas || ns=="UnityEngine.UI" || ns=="TMPro";
                if(!ui) behaviour.enabled=false;
            }
            holder.SetActive(true);
            return go;
        }
        static void CapturePrefab(GameObject prefab,bool isVfx,string dir,Result r)
        {
            using(var preview=new Preview())
            {
                GameObject clone=Clone(preview,prefab);
                var systems=clone.GetComponentsInChildren<ParticleSystem>(false);
                if(isVfx || (systems.Length>0 && clone.GetComponent<RectTransform>()==null))
                {
                    if(systems.Length==0) throw new InvalidOperationException("No active ParticleSystem; scripted effect not simulated.");
                    CaptureParticles(preview,clone,systems,dir,r);
                    return;
                }
                if(clone.GetComponent<RectTransform>() is RectTransform rect)
                {
                    // Render static UI at authored root size; do not claim interactive layout test.
                    Canvas canvas=clone.GetComponent<Canvas>();
                    if(canvas==null) canvas=clone.AddComponent<Canvas>();
                    foreach(Canvas c in clone.GetComponentsInChildren<Canvas>(true))
                    { c.renderMode=RenderMode.WorldSpace; c.worldCamera=preview.Cam; }
                    foreach(CanvasScaler scaler in clone.GetComponentsInChildren<CanvasScaler>(true)) scaler.enabled=false;
                    float w=rect.rect.width>1?rect.rect.width:1080;
                    float h=rect.rect.height>1?rect.rect.height:1920;
                    rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,w);
                    rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,h);
                    rect.localScale=Vector3.one/Mathf.Max(w,h);
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                    Canvas.ForceUpdateCanvases();
                    var corners=new Vector3[4]; rect.GetWorldCorners(corners);
                    Bounds bounds=new Bounds(corners[0],Vector3.zero);
                    foreach(var corner in corners) bounds.Encapsulate(corner);
                    preview.FrameBounds(bounds,Vector3.back);
                    r.evidence="E3_static_ui_prefab_preview";
                    r.frames.Add(preview.Render(dir,"ui","front"));
                    r.message="Static preview; gameplay scripts/UI particles and responsive states not validated.";
                }
                else throw new InvalidOperationException("GUI prefab has no RectTransform; not treated as UI.");
            }
        }
        static float CurveMax(ParticleSystem.MinMaxCurve c)
        {
            if(c.mode==ParticleSystemCurveMode.Constant) return Mathf.Max(0,c.constant);
            if(c.mode==ParticleSystemCurveMode.TwoConstants) return Mathf.Max(0,c.constantMax);
            float max=0;
            for(int i=0;i<=32;i++) max=Mathf.Max(max,c.Evaluate(i/32f,0f),c.Evaluate(i/32f,1f));
            return max;
        }
        static void CaptureParticles(Preview preview,GameObject clone,ParticleSystem[] systems,string dir,Result r)
        {
            var roots=systems.Where(p=>!p.transform.GetComponentsInParent<ParticleSystem>(false).Any(a=>a!=p)).ToArray();
            if(roots.Length==0) throw new InvalidOperationException("No independent particle root.");
            r.particleSystems=systems.Length;
            r.maxParticlesConfigured=systems.Sum(p=>p.main.maxParticles);
            r.loop=systems.Any(p=>p.main.loop);
            float horizon=systems.Max(p=>p.main.duration + (p.main.loop ? 0 : CurveMax(p.main.startLifetime)) + CurveMax(p.main.startDelay));
            r.horizonCapped=horizon>8;
            horizon=Mathf.Clamp(horizon,.1f,8);
            r.sampledHorizonSeconds=horizon;
            for(int i=0;i<systems.Length;i++) { systems[i].useAutoRandomSeed=false; systems[i].randomSeed=(uint)(101+i); }
            float[] times=new[]{0f,.05f,.15f,.35f,.65f,.9f,1f}.Select(t=>t*horizon).ToArray();
            var renderers=clone.GetComponentsInChildren<ParticleSystemRenderer>(false);
            Bounds bounds=new Bounds(clone.transform.position,Vector3.one*.1f);
            foreach(float t in times)
            {
                foreach(var p in roots) p.Simulate(t,true,true,true);
                foreach(var rr in renderers)
                    if(rr.enabled && rr.GetComponent<ParticleSystem>().particleCount>0) bounds.Encapsulate(rr.bounds);
            }
            r.evidence="E4_editor_particle_simulation";
            foreach(var view in new[]{Vector3.back,new Vector3(1,.6f,-1)})
            {
                preview.FrameBounds(bounds,view);
                string name=view==Vector3.back?"front":"oblique";
                for(int i=0;i<times.Length;i++)
                {
                    foreach(var p in roots) p.Simulate(times[i],true,true,true);
                    r.frames.Add(preview.Render(dir,name+"_"+i.ToString("D2"),name,times[i],systems.Sum(p=>p.particleCount)));
                }
            }
            r.message="Fixed seeds and view bounds; sampled Edit Mode particle systems only, no gameplay/camera scripts. Horizon inferred and capped at 8s.";
        }
        static void CaptureShader(Entry e,string dir,Result r)
        {
            Shader shader=AssetDatabase.LoadAssetAtPath<Shader>(e.path);
            if(shader==null || !shader.isSupported) throw new InvalidOperationException("Shader missing or unsupported in active pipeline.");
            Texture2D test=new Texture2D(128,128,TextureFormat.RGBA32,false);
            Texture2D noise=new Texture2D(128,128,TextureFormat.RGBA32,false);
            Material mat=null; Sprite sprite=null;
            try
            {
                var pixels=new Color32[128*128]; var noisePixels=new Color32[pixels.Length];
                var rng=new System.Random(101);
                for(int y=0;y<128;y++) for(int x=0;x<128;x++)
                {
                    int i=y*128+x;
                    float dx=(x-64)/48f,dy=(y-64)/48f;
                    pixels[i]=Mathf.Abs(dx)+Mathf.Abs(dy)<1.25f && Mathf.Abs(dx)<1 && Mathf.Abs(dy)<1
                        ? (Color32)Color.Lerp(new Color(.1f,.5f,.9f),new Color(.95f,.6f,.2f),y/127f) : new Color32(0,0,0,0);
                    byte v=(byte)rng.Next(256); noisePixels[i]=new Color32(v,v,v,255);
                }
                test.SetPixels32(pixels); test.Apply(); noise.SetPixels32(noisePixels); noise.Apply();
                sprite=Sprite.Create(test,new Rect(0,0,128,128),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                mat=new Material(shader);
                if(mat.HasProperty("_FadeTex")) mat.SetTexture("_FadeTex",noise);
                using(var preview=new Preview())
                {
                    var go=new GameObject("Shader calibration sprite"); preview.Add(go);
                    var sr=go.AddComponent<SpriteRenderer>(); sr.sprite=sprite; sr.sharedMaterial=mat;
                    preview.FrameBounds(sr.bounds,Vector3.back);
                    r.evidence="E3_shader_editor_render";
                    r.frames.Add(preview.Render(dir,"baseline","front"));
                    foreach(string k in e.required_keywords ?? new string[0]) mat.EnableKeyword(k);
                    mat.EnableKeyword(e.keyword);
                    r.frames.Add(preview.Render(dir,"enabled_default","front",parameter:e.keyword));
                    if(!string.IsNullOrEmpty(e.sweep_property))
                    {
                        if(!mat.HasProperty(e.sweep_property)) throw new InvalidOperationException("Sweep property missing.");
                        for(int i=0;i<(e.sweep_values?.Length??0);i++)
                        {
                            mat.SetFloat(e.sweep_property,e.sweep_values[i]);
                            r.frames.Add(preview.Render(dir,"sweep_"+i.ToString("D2"),"front",parameter:e.sweep_property,value:e.sweep_values[i]));
                        }
                    }
                    r.message="Synthetic calibration sprite; keyword default + declared-range samples, not recommended safe values. Time-dependent effects not animated in this pass.";
                }
            }
            finally
            {
                if(mat!=null) Object.DestroyImmediate(mat);
                if(sprite!=null) Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(test); Object.DestroyImmediate(noise);
            }
        }
    }
}
#endif
