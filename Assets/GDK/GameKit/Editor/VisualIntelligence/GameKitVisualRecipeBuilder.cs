#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ghomash.GameKit.Visual;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Ghomash.GameKit.Editor
{
    public sealed class GameKitVisualRecipeBuilder : EditorWindow
    {
        const string Catalog="Assets/GDK/Documentation/PackageDocs/VisualIntelligence/Recipes/recipes.json";
        const string Output="Assets/GameKit/AI/VisualRecipes";
        string selection="cross.coin_collected";
        string message="";
        [Serializable] public sealed class AssetRef { public string object_key,guid,local_id,path,kind,source_sha256,meta_sha256; }
        [Serializable] public sealed class FloatValue { public string property; public float value; }
        [Serializable] public sealed class TextureValue { public string property,path,guid,source_sha256,meta_sha256; }
        [Serializable] public sealed class Anim { public string property; public float start,end,seconds; }
        [Serializable] public sealed class Layer { public string name; public AssetRef asset; public float delay,duration,scale; public float[] offset; }
        [Serializable] public sealed class Element { public string name,text,role,binding; public AssetRef asset; public float[] rect; public int font_size;public bool preserve_aspect; }
        [Serializable] public sealed class Recipe
        {
            public int schema_version,reference_width,reference_height;
            public string id,kind,title,status,shader_path,shader_guid,shader_sha256,shader_meta_sha256,ui_recipe,vfx_recipe,shader_recipe,notes,reset;
            public string[] keywords,event_order;
            public FloatValue[] floats;
            public TextureValue[] textures;
            public Anim[] animations;
            public Layer[] layers;
            public Element[] elements;
        }
        [Serializable] public sealed class RecipeFile { public int schema_version; public Recipe[] items; }
        [Serializable] public sealed class Receipt { public string recipeId,status,output,unityVersion,pipeline,message;public string[] assets; }
        [MenuItem("Ghomash/GameKit/AI/Visual Intelligence/Recipe Builder")]
        static void Open(){GetWindow<GameKitVisualRecipeBuilder>("Visual Recipes");}
        void OnGUI()
        {
            EditorGUILayout.LabelField("Build authored visual scaffolds",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("New generated assets only. No gameplay bindings or runtime validation.",MessageType.Info);
            try
            {
                var ids=Load().Keys.OrderBy(x=>x).ToArray();
                var index=Array.IndexOf(ids,selection);
                index=EditorGUILayout.Popup("Recipe",Mathf.Max(0,index),ids);
                if(ids.Length>0)selection=ids[index];
                if(GUILayout.Button("Build new recipe")) { var r=Build(selection);message=r.output; }
            }
            catch(Exception e){message=e.Message;}
            EditorGUILayout.HelpBox(message,MessageType.None);
        }
        public static void BuildBatch()
        {
            try
            {
                string[] args=Environment.GetCommandLineArgs(); int i=Array.IndexOf(args,"-gdkRecipe");
                if(i<0 || i+1>=args.Length)throw new ArgumentException("Supply -gdkRecipe cross.coin_collected");
                Receipt result=Build(args[i+1]);
                Debug.Log(JsonUtility.ToJson(result,true));
                if(Application.isBatchMode)EditorApplication.Exit(0);
            }
            catch(Exception ex){Debug.LogException(ex);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}
        }
        static Dictionary<string,Recipe> Load()
        {
            var f=JsonUtility.FromJson<RecipeFile>(File.ReadAllText(Catalog));
            if(f==null || f.schema_version!=4 || f.items==null)throw new InvalidDataException("recipe catalog invalid");
            return f.items.ToDictionary(r=>r.id);
        }
        static Recipe Get(Dictionary<string,Recipe> all,string id,string kind=null)
        {
            if(!all.TryGetValue(id,out Recipe r) || r.schema_version!=4 || (kind!=null&&r.kind!=kind) ||
                !Regex.IsMatch(id,@"^[a-z]+\.[a-z0-9_]+$"))throw new InvalidDataException("Unknown recipe "+id);
            return r;
        }
        static string Hash(string path)
        {
            using(var sha=System.Security.Cryptography.SHA256.Create())
            using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();
        }
        static void Check(string path,string guid,string sourceHash,string metaHash)
        {
            if(string.IsNullOrEmpty(path)||!path.StartsWith("Assets/GDK/",StringComparison.Ordinal)||
                AssetDatabase.GUIDToAssetPath(guid)!=path || Hash(path)!=sourceHash || Hash(path+".meta")!=metaHash)
                throw new InvalidDataException("Asset identity/hash mismatch: "+path);
        }
        static T Resolve<T>(AssetRef a,string expectedKind) where T:Object
        {
            if(a==null || a.kind!=expectedKind)throw new InvalidDataException("Expected "+expectedKind);
            Check(a.path,a.guid,a.source_sha256,a.meta_sha256);
            return AssetDatabase.LoadAllAssetsAtPath(a.path).OfType<T>().FirstOrDefault(o=>
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string g,out long id) &&
                g==a.guid && id.ToString(CultureInfo.InvariantCulture)==a.local_id)
                ?? throw new InvalidDataException("Local ID unresolved: "+a.object_key);
        }
        static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            string parent=Path.GetDirectoryName(path).Replace('\\','/');
            EnsureFolder(parent);
            if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent,Path.GetFileName(path))))throw new IOException("Folder create failed: "+path);
        }
        // No overwriting: each invocation creates a unique output folder; failure rolls back only this folder.
        public static Receipt Build(string id)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Run in Edit Mode.");
            var all=Load(); Recipe recipe=Get(all,id);
            EnsureFolder(Output);
            string folder=AssetDatabase.GenerateUniqueAssetPath(Output+"/"+id.Replace('.','_'));
            if(AssetDatabase.IsValidFolder(folder))throw new IOException("Output folder already exists");
            if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(Output,Path.GetFileName(folder))))throw new IOException("Cannot create output folder");
            Scene preview=default;
            try
            {
                preview=EditorSceneManager.NewPreviewScene();
                GameObject root=new GameObject(id); SceneManager.MoveGameObjectToScene(root,preview);
                // Keep all constructed content inactive until saved, especially particle prefabs.
                root.SetActive(false);
                var player=root.AddComponent<VisualRecipePlayback>();
                Recipe ui=null,vfx=null,shader=null;
                switch(recipe.kind)
                {
                    case "ui":ui=recipe;break;
                    case "vfx":vfx=recipe;break;
                    case "shader":shader=recipe;break;
                    case "cross":
                        ui=Get(all,recipe.ui_recipe,"ui");vfx=Get(all,recipe.vfx_recipe,"vfx");shader=Get(all,recipe.shader_recipe,"shader");break;
                    default:throw new InvalidDataException("Recipe kind");
                }
                var files=new List<string>();
                if(shader!=null)
                {
                    string matPath=folder+"/Effect.mat";
                    player.shaderTemplate=BuildMaterial(shader,matPath);
                    player.animations=(shader.animations??Array.Empty<Anim>()).Select(a=>new VisualRecipePlayback.FloatAnimation{property=a.property,start=a.start,end=a.end,seconds=a.seconds}).ToArray();
                    files.Add(matPath);
                    // Shader-only scaffold has an explicit empty SpriteRenderer target for user's own sprite.
                    // Cross recipe requires caller to bind a world target, never masked UI.
                    if(recipe.kind=="shader")
                    {
                        var target=new GameObject("Assign World Sprite");
                        target.transform.SetParent(root.transform,false);
                        player.target=target.AddComponent<SpriteRenderer>();
                        player.target.sharedMaterial=player.shaderTemplate;
                    }
                }
                if(ui!=null)BuildUI(root,ui);
                if(vfx!=null)player.layers=BuildVfx(root,vfx);
                root.SetActive(true);
                string prefabPath=folder+"/Presentation.prefab";
                if(PrefabUtility.SaveAsPrefabAsset(root,prefabPath)==null)throw new IOException("Prefab save failed");
                files.Add(prefabPath);
                var receipt=new Receipt{recipeId=id,status="created_not_playtested",output=folder,unityVersion=Application.unityVersion,
                    pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline==null?"Built-in":UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name,
                    message="Bind UI actions/data and appropriate world renderer; invoke VisualRecipePlayback.Play/Stop after real GameKit event. No gameplay or device validation.",assets=files.ToArray()};
                File.WriteAllText(folder+"/BuildReceipt.json",JsonUtility.ToJson(receipt,true));
                AssetDatabase.Refresh();
                return receipt;
            }
            catch
            {
                AssetDatabase.DeleteAsset(folder);
                throw;
            }
            finally{if(preview.IsValid())EditorSceneManager.ClosePreviewScene(preview);}
        }
        static Material BuildMaterial(Recipe r,string path)
        {
            Check(r.shader_path,r.shader_guid,r.shader_sha256,r.shader_meta_sha256);
            Shader shader=AssetDatabase.LoadAssetAtPath<Shader>(r.shader_path);
            if(shader==null||!shader.isSupported)throw new InvalidDataException("Base sprite shader unsupported in current Editor pipeline");
            var m=new Material(shader);
            try
            {
                foreach(string k in r.keywords)
                {
                    var keyword=shader.keywordSpace.FindKeyword(k);
                    if(!keyword.isValid)throw new InvalidDataException("Keyword not declared: "+k);
                    m.EnableKeyword(k);
                }
                foreach(var f in r.floats)
                {
                    if(!m.HasProperty(f.property)||float.IsNaN(f.value)||float.IsInfinity(f.value))throw new InvalidDataException("Float property "+f.property);
                    m.SetFloat(f.property,f.value);
                }
                foreach(var t in r.textures??Array.Empty<TextureValue>())
                {
                    Check(t.path,t.guid,t.source_sha256,t.meta_sha256);
                    Texture2D texture=AssetDatabase.LoadAssetAtPath<Texture2D>(t.path);
                    if(texture==null||!m.HasProperty(t.property))throw new InvalidDataException("Texture "+t.property);
                    m.SetTexture(t.property,texture);
                }
                foreach(var a in r.animations??Array.Empty<Anim>())
                    if(!m.HasProperty(a.property)||a.seconds<=0)throw new InvalidDataException("Animation "+a.property);
                AssetDatabase.CreateAsset(m,path);
                return m;
            }
            catch{if(!AssetDatabase.Contains(m))Object.DestroyImmediate(m);throw;}
        }
        static RectTransform RectChild(Transform parent,string name,float[] rect)
        {
            if(rect==null||rect.Length!=4||!(rect[0]>=0&&rect[1]>=0&&rect[2]<=1&&rect[3]<=1&&rect[0]<rect[2]&&rect[1]<rect[3]))
                throw new InvalidDataException("Invalid anchors "+name);
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);
            var rt=(RectTransform)go.transform;
            rt.anchorMin=new Vector2(rect[0],rect[1]);rt.anchorMax=new Vector2(rect[2],rect[3]);
            rt.offsetMin=Vector2.zero;rt.offsetMax=Vector2.zero;
            return rt;
        }
        static void BuildUI(GameObject root,Recipe r)
        {
            var go=new GameObject("UI Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            go.transform.SetParent(root.transform,false);
            go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(r.reference_width,r.reference_height);scaler.matchWidthOrHeight=.5f;
            var safe=RectChild(go.transform,"Safe Area",new[]{0f,0f,1f,1f});
            safe.gameObject.AddComponent<VisualRecipeSafeArea>();
            Font font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(font==null)throw new InvalidOperationException("Preview font unavailable");
            foreach(var e in r.elements)
            {
                RectTransform rt=RectChild(safe,e.name,e.rect);
                bool hasAsset=e.asset!=null && !string.IsNullOrEmpty(e.asset.object_key);
                if(hasAsset)
                {
                    var img=rt.gameObject.AddComponent<Image>();img.sprite=Resolve<Sprite>(e.asset,"sprite");
                    img.preserveAspect=e.preserve_aspect;
                    if(!e.preserve_aspect&&img.sprite.border.sqrMagnitude>0)img.type=Image.Type.Sliced;
                    img.raycastTarget=e.role=="action";
                    if(e.role=="action"){var b=rt.gameObject.AddComponent<Button>();b.targetGraphic=img;}
                }
                if(!string.IsNullOrEmpty(e.text))
                {
                    var label=RectChild(rt,"Label",new[]{.05f,.04f,.95f,.96f});
                    var t=label.gameObject.AddComponent<Text>();t.font=font;t.text=e.text;t.fontSize=e.font_size;
                    t.alignment=TextAnchor.MiddleCenter;t.resizeTextForBestFit=true;t.resizeTextMinSize=14;t.resizeTextMaxSize=e.font_size;
                    t.color=(e.role=="dark_text"||(e.role=="content"&&hasAsset&&e.asset.path.EndsWith("/common_white_box.png",StringComparison.Ordinal)))?new Color(.12f,.16f,.2f):Color.white;
                    t.raycastTarget=false;
                    var shadow=label.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.4f);shadow.effectDistance=new Vector2(1,-1);
                }
                // Names and recipe bindings are for explicit GameKit integration; no mock purchases or game state.
            }
        }
        static VisualRecipePlayback.Layer[] BuildVfx(GameObject root,Recipe r)
        {
            var result=new List<VisualRecipePlayback.Layer>();
            var group=new GameObject("World VFX");group.transform.SetParent(root.transform,false);
            foreach(var l in r.layers)
            {
                if(l.delay<0||l.duration<=0||l.scale<=0||l.offset==null||l.offset.Length!=3)throw new InvalidDataException("Invalid VFX layer");
                var original=Resolve<GameObject>(l.asset,"vfx_prefab");
                var wrapper=new GameObject(l.name);wrapper.transform.SetParent(group.transform,false);wrapper.SetActive(false);
                wrapper.transform.localPosition=new Vector3(l.offset[0],l.offset[1],l.offset[2]);wrapper.transform.localScale=Vector3.one*l.scale;
                // Instantiate under inactive parent in isolated preview scene; never edit original.
                var clone=Object.Instantiate(original,wrapper.transform,false);
                if(clone.GetComponentsInChildren<ParticleSystem>(true).Length==0)throw new InvalidDataException("No particles: "+l.name);
                foreach(var b in clone.GetComponentsInChildren<MonoBehaviour>(true))if(b!=null)b.enabled=false;
                foreach(var p in clone.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main=p.main;main.playOnAwake=false;
                    p.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                result.Add(new VisualRecipePlayback.Layer{root=wrapper,delay=l.delay,duration=l.duration});
            }
            return result.ToArray();
        }
    }
}
#endif
