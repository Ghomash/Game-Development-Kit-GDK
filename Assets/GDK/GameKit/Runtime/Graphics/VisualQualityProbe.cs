using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Object=UnityEngine.Object;

namespace Ghomash.GameKit.Visual
{
    // Attach transiently in actual Play Mode. No scene/gameplay changes, no automatic fixes.
    public sealed class VisualQualityProbe : MonoBehaviour
    {
        [Serializable] public sealed class Issue
        {
            public string code,severity,objectPath,message;
        }
        [Serializable] public sealed class Frame
        {
            public string file,sha256;
            public int width,height,activeGraphics,activeSelectables,particleCount,activeParticleSystems;
            public float safeX,safeY,safeWidth,safeHeight,timeSeconds;
            public List<Issue> issues=new List<Issue>();
        }
        [Serializable] public sealed class SceneFingerprint {public string path,sha256;}
        [Serializable] public sealed class Capture
        {
            public int schema_version=6,expectedWidth,expectedHeight,sampleCount;
            public string status,runId,unityVersion,platform,pipeline,graphicsDevice,scenePath,scope,message;
            public float frameMedianMs,frameP95Ms,frameMaxMs;
            public long allocatedMemoryBytes;
            public SceneFingerprint[] scenes;
            public List<Frame> frames=new List<Frame>();
            public List<Issue> editorAudit=new List<Issue>();
        }
        public string outputDir,runId;
        public int expectedWidth,expectedHeight,frameCount=3,sampleCount=120;
        public float warmupSeconds=2,intervalSeconds=.5f;
        public SceneFingerprint[] scenes;
        public List<Issue> editorAudit=new List<Issue>();
        bool running;
        public void Begin()
        {
            if(running||!Application.isPlaying)throw new InvalidOperationException("Capture requires Play Mode and one active probe.");
            running=true;
            StartCoroutine(Run());
        }
        IEnumerator Run()
        {
            var r=new Capture{runId=runId,status="running",scope=Application.isEditor?"editor_playmode":"player",
                unityVersion=Application.unityVersion,platform=Application.platform.ToString(),
                pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline==null?"Built-in":UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name,
                graphicsDevice=SystemInfo.graphicsDeviceType.ToString(),scenePath=SceneManager.GetActiveScene().path,
                expectedWidth=expectedWidth,expectedHeight=expectedHeight,scenes=scenes,editorAudit=editorAudit};
            Directory.CreateDirectory(outputDir);
            Write(r);
            yield return new WaitForSecondsRealtime(Mathf.Max(0,warmupSeconds));
            // Measure before encoding screenshots; Editor frame pacing does not prove device CPU/GPU timings.
            var timings=new List<float>();
            for(int i=0;i<Mathf.Clamp(sampleCount,1,1000);i++)
            {
                yield return null;
                if(Time.unscaledDeltaTime>0 && !float.IsInfinity(Time.unscaledDeltaTime))timings.Add(Time.unscaledDeltaTime*1000f);
            }
            timings.Sort();r.sampleCount=timings.Count;
            if(timings.Count>0)
            {
                r.frameMedianMs=timings[(timings.Count-1)/2];r.frameP95Ms=timings[Mathf.Clamp(Mathf.CeilToInt(.95f*timings.Count)-1,0,timings.Count-1)];r.frameMaxMs=timings[timings.Count-1];
            }
            r.allocatedMemoryBytes=Profiler.GetTotalAllocatedMemoryLong();
            for(int i=0;i<Mathf.Clamp(frameCount,1,10);i++)
            {
                if(i>0)yield return new WaitForSecondsRealtime(Mathf.Max(.1f,intervalSeconds));
                yield return new WaitForEndOfFrame();
                Texture2D tex=null;
                try
                {
                    tex=ScreenCapture.CaptureScreenshotAsTexture();
                    if(tex==null)throw new IOException("CaptureScreenshotAsTexture returned null");
                    string filename="frame_"+i.ToString("00")+".png",path=Path.Combine(outputDir,filename);
                    byte[] png=tex.EncodeToPNG();
                    if(png==null||png.Length==0)throw new IOException("Screenshot encoding failed");
                    File.WriteAllBytes(path,png);
                    var f=Inspect(tex.width,tex.height);f.file=filename;f.sha256=Hash(png);r.frames.Add(f);
                    Write(r);
                }
                catch(Exception e)
                {
                    r.status="failed";r.message=e.GetType().Name+": "+e.Message;Write(r);running=false;
                }
                finally{if(tex!=null)Destroy(tex);}
                if(r.status=="failed")yield break;
            }
            r.status="captured";r.message="Rendered Play Mode frames captured; visual review and device validation remain separate.";
            Write(r);running=false;
        }
        void Write(Capture r)
        {
            string path=Path.Combine(outputDir,"capture.json"),tmp=path+".tmp";
            File.WriteAllText(tmp,JsonUtility.ToJson(r,true));
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        }
        static string Hash(byte[] bytes)
        {
            using(var sha=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        static string Hierarchy(Transform t)
        {
            var names=new List<string>();
            while(t!=null){names.Add(t.name+"["+t.GetSiblingIndex()+"]");t=t.parent;}
            names.Reverse();return string.Join("/",names);
        }
        static void Add(Frame f,string code,string severity,Component c,string message)
        {
            if(f.issues.Count>=500)return;
            f.issues.Add(new Issue{code=code,severity=severity,objectPath=c==null?"":Hierarchy(c.transform),message=message});
        }
        static bool Visible(Graphic g)
        {
            if(g==null||!g.isActiveAndEnabled||g.canvasRenderer.cull||g.color.a<=.01f)return false;
            float alpha=1;
            foreach(var group in g.GetComponentsInParent<CanvasGroup>(false))
            {alpha*=group.alpha;if(group.ignoreParentGroups)break;}
            return alpha>.01f;
        }
        static bool Bounds(RectTransform rt,Canvas canvas,out Rect bounds)
        {
            bounds=default;
            if(canvas==null||canvas.renderMode==RenderMode.WorldSpace)return false;
            Camera cam=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            if(canvas.renderMode!=RenderMode.ScreenSpaceOverlay&&cam==null)return false;
            var corners=new Vector3[4];rt.GetWorldCorners(corners);
            Vector2 min=new Vector2(float.PositiveInfinity,float.PositiveInfinity),max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            foreach(var c in corners)
            {
                Vector2 v=RectTransformUtility.WorldToScreenPoint(cam,c);
                min=Vector2.Min(min,v);max=Vector2.Max(max,v);
            }
            bounds=Rect.MinMaxRect(min.x,min.y,max.x,max.y);return bounds.width>0&&bounds.height>0;
        }
        static bool IsOutside(Rect b,Rect area,float epsilon)
        {return b.xMin<area.xMin-epsilon||b.yMin<area.yMin-epsilon||b.xMax>area.xMax+epsilon||b.yMax>area.yMax+epsilon;}
        static float Intersection(Rect a,Rect b)
        {
            return Mathf.Max(0,Mathf.Min(a.xMax,b.xMax)-Mathf.Max(a.xMin,b.xMin))*Mathf.Max(0,Mathf.Min(a.yMax,b.yMax)-Mathf.Max(a.yMin,b.yMin));
        }
        Frame Inspect(int width,int height)
        {
            Rect area=Screen.safeArea,screen=new Rect(0,0,Screen.width,Screen.height);
            var f=new Frame{width=width,height=height,safeX=area.x,safeY=area.y,safeWidth=area.width,safeHeight=area.height,timeSeconds=Time.unscaledTime};
            if(expectedWidth>0&&(width!=expectedWidth||height!=expectedHeight))
                Add(f,"resolution_mismatch","error",null,"Captured resolution differs from requested dimensions.");
            if(width!=Screen.width||height!=Screen.height)
                Add(f,"geometry_resolution_mismatch","warning",null,"Capture pixels differ from screen coordinates; layout geometry approximate.");
            var graphics=Object.FindObjectsByType<Graphic>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Where(Visible).ToArray();
            f.activeGraphics=graphics.Length;
            foreach(var g in graphics)
            {
                if(g is Text t && !string.IsNullOrEmpty(t.text) && !t.resizeTextForBestFit &&
                   ((t.verticalOverflow==VerticalWrapMode.Truncate&&t.preferredHeight>t.rectTransform.rect.height+1)||
                    (t.horizontalOverflow==HorizontalWrapMode.Wrap&&t.preferredWidth>t.rectTransform.rect.width+1&&t.preferredHeight>t.rectTransform.rect.height+1)))
                    Add(f,"legacy_text_overflow","warning",t,"Text preferred size suggests clipping; inspect screenshot.");
                if(g is TMP_Text tmp && tmp.isTextOverflowing)
                    Add(f,"tmp_text_overflow","warning",tmp,"TMP reports overflow; check intentional truncation or layout.");
                if(g.material!=null&&g.material.shader!=null&&(!g.material.shader.isSupported||g.material.shader.name=="Hidden/InternalErrorShader"))
                    Add(f,"unsupported_ui_shader","error",g,"Active UI uses unsupported/error shader.");
            }
            var selectables=Object.FindObjectsByType<Selectable>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
                .Where(s=>s.isActiveAndEnabled&&s.IsInteractable()&&Visible(s.targetGraphic)).ToArray();
            f.activeSelectables=selectables.Length;
            var rects=new List<(Selectable selectable,Rect bounds,Canvas canvas)>();
            foreach(var s in selectables)
            {
                var rt=s.transform as RectTransform;Canvas canvas=s.targetGraphic.canvas;
                if(rt==null||!Bounds(rt,canvas,out Rect b))continue;
                // Masked/scrollable controls can legitimately extend outside viewport; report only unmasked.
                if(s.GetComponentInParent<RectMask2D>()!=null||s.GetComponentInParent<Mask>()!=null)continue;
                if(IsOutside(b,screen,2))Add(f,"interactive_outside_screen","warning",s,"Interactive bounds extend outside current screen.");
                if(IsOutside(b,area,2))Add(f,"interactive_outside_safe_area","warning",s,"Interactive bounds extend outside current safe area.");
                rects.Add((s,b,canvas.rootCanvas));
            }
            for(int i=0;i<rects.Count;i++)for(int j=i+1;j<rects.Count;j++)
            {
                var a=rects[i];var b=rects[j];
                if(a.canvas!=b.canvas||a.selectable.transform.IsChildOf(b.selectable.transform)||b.selectable.transform.IsChildOf(a.selectable.transform))continue;
                float min=Mathf.Min(a.bounds.width*a.bounds.height,b.bounds.width*b.bounds.height);
                if(min>0&&Intersection(a.bounds,b.bounds)/min>.25f)
                    Add(f,"interactive_overlap","warning",a.selectable,"Overlaps "+Hierarchy(b.selectable.transform)+"; inspect intended interaction ordering.");
            }
            foreach(var renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
            {
                if(!renderer.enabled)continue;
                foreach(var m in renderer.sharedMaterials)
                    if(m!=null&&(m.shader==null||!m.shader.isSupported||m.shader.name=="Hidden/InternalErrorShader"))
                        Add(f,"unsupported_renderer_shader","error",renderer,"Active renderer references unsupported/error shader.");
            }
            foreach(var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
            {f.activeParticleSystems++;f.particleCount+=ps.particleCount;}
            return f;
        }
    }
}
