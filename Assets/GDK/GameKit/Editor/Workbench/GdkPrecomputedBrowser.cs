#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ghomash.GameKit.Editor.Workbench
{
    // Read-only precomputed data browser. A row is a discovery candidate, never approval.
    public sealed class GdkPrecomputedBrowser : EditorWindow
    {
        const string Dataset="Assets/GDK/Documentation/PackageDocs/VisualIntelligence/Precomputed/assets.jsonl";
        [Serializable] sealed class Record
        {
            public string object_key,guid,local_file_id,name,path,package,kind,evidence,source_sha256,meta_sha256;
            public bool reference_only;
            public Observation observation;
        }
        [Serializable] sealed class Observation
        {
            public string caption,subject,primary_category,subcategory,primary_use;
            public string[] tags,art_styles,dominant_colors;
        }
        readonly List<Record> records=new List<Record>(), shown=new List<Record>();
        StreamReader reader; int skipped;
        ListView list; Label stats; VisualElement details; TextField query; PopupField<string> package,kind,evidence,category;
        Toggle references; Record selected; UnityEngine.Object resolved; Image preview; Label verification; double previewDeadline;
        static string Root => Directory.GetParent(Application.dataPath).FullName;
        [MenuItem("Ghomash/GDK/Assets/Knowledge/Precomputed Asset Browser", false, 12)]
        public static void Open()
        {
            var w=GetWindow<GdkPrecomputedBrowser>();w.titleContent=new GUIContent("Precomputed Assets");w.minSize=new Vector2(700,440);w.Show();
        }
        static Label LabelText(string s,bool bold=false,int size=12)
        {
            var l=new Label(s);l.style.whiteSpace=WhiteSpace.Normal;l.style.fontSize=size;if(bold)l.style.unityFontStyleAndWeight=FontStyle.Bold;return l;
        }
        static Button ButtonText(string s,Action a){var b=new Button(a){text=s};b.style.height=27;return b;}
        public void CreateGUI()
        {
            var root=rootVisualElement;root.Clear();root.style.paddingTop=10;root.style.paddingLeft=10;root.style.paddingRight=10;
            root.Add(LabelText("Precomputed Asset Browser",true,20));root.Add(LabelText("Source observations, inferred metadata and exact Unity object keys. Read-only discovery.",false,11));
            var top=new VisualElement();top.style.flexDirection=FlexDirection.Row;root.Add(top);
            query=new TextField("Search");query.style.flexGrow=1;query.RegisterValueChangedCallback(_=>Filter());top.Add(query);top.Add(ButtonText("Reload dataset",Reload));
            var filters=new VisualElement();filters.style.flexDirection=FlexDirection.Row;filters.style.flexWrap=Wrap.Wrap;root.Add(filters);
            package=new PopupField<string>("Package",new List<string>{"All"},0);kind=new PopupField<string>("Kind",new List<string>{"All"},0);
            category=new PopupField<string>("Category",new List<string>{"All"},0);
            evidence=new PopupField<string>("Evidence",new List<string>{"All","Observed source image","Other evidence"},0);references=new Toggle("Include references"){value=false};
            foreach(var p in new[]{package,kind,category,evidence}){p.style.minWidth=180;p.style.flexGrow=1;p.RegisterValueChangedCallback(_=>Filter());filters.Add(p);}
            references.RegisterValueChangedCallback(_=>Filter());filters.Add(references);
            stats=LabelText("");root.Add(stats);
            var body=new VisualElement();body.style.flexDirection=FlexDirection.Row;body.style.flexGrow=1;body.style.minHeight=0;root.Add(body);
            list=new ListView{fixedItemHeight=58,virtualizationMethod=CollectionVirtualizationMethod.FixedHeight,selectionType=SelectionType.Single,showAlternatingRowBackgrounds=AlternatingRowBackground.ContentOnly};
            list.style.flexGrow=1;list.style.minWidth=280;list.makeItem=()=>{
                var v=new VisualElement();v.style.paddingLeft=6;v.style.paddingTop=5;
                var a=LabelText("",true);a.name="name";v.Add(a);
                var b=LabelText("",false,10);b.name="caption";b.style.maxHeight=31;b.style.overflow=Overflow.Hidden;v.Add(b);return v;
            };
            list.bindItem=(v,i)=>{if(i<0||i>=shown.Count)return;var r=shown[i];v.Q<Label>("name").text=r.name+"  ·  "+r.kind;v.Q<Label>("caption").text=string.IsNullOrEmpty(r.observation?.caption)?r.evidence:r.observation.caption;};
            list.selectionChanged+=items=>{selected=items.OfType<Record>().FirstOrDefault();ShowDetails();};body.Add(list);
            var scroll=new ScrollView();scroll.style.width=300;scroll.style.flexShrink=0;details=new VisualElement();details.style.paddingLeft=10;details.style.paddingRight=4;scroll.Add(details);body.Add(scroll);
            Reload();
        }
        void Reload()
        {
            CloseReader();records.Clear();shown.Clear();selected=null;skipped=0;list.itemsSource=shown;list.Rebuild();ShowDetails();
            string path=Path.Combine(Root,Dataset);
            if(!File.Exists(path)){stats.text="Dataset missing. Install the precomputed visual asset knowledge ZIP first.";return;}
            try{reader=new StreamReader(path);stats.text="Loading local dataset …";EditorApplication.update+=ReadChunk;}
            catch(Exception e){stats.text="Unable to open dataset: "+e.Message;}
        }
        void ReadChunk()
        {
            try{
                for(int i=0;i<200;i++){
                    string line=reader.ReadLine();if(line==null){CloseReader();package.choices=new[]{"All"}.Concat(records.Select(x=>x.package).Where(x=>!string.IsNullOrEmpty(x)).Distinct().OrderBy(x=>x)).ToList();kind.choices=new[]{"All"}.Concat(records.Select(x=>x.kind).Where(x=>!string.IsNullOrEmpty(x)).Distinct().OrderBy(x=>x)).ToList();category.choices=new[]{"All"}.Concat(records.Select(x=>x.observation.primary_category).Where(x=>!string.IsNullOrEmpty(x)).Distinct().OrderBy(x=>x)).ToList();package.SetValueWithoutNotify("All");kind.SetValueWithoutNotify("All");category.SetValueWithoutNotify("All");Filter();return;}
                    try{var r=JsonUtility.FromJson<Record>(line);if(r!=null&&!string.IsNullOrEmpty(r.object_key)&&r.observation!=null)records.Add(r);else skipped++;}catch{skipped++;}
                }
                stats.text="Reading metadata: "+records.Count+" rows …";
            }catch(Exception e){CloseReader();stats.text="Read failed: "+e.Message;}
        }
        void CloseReader(){EditorApplication.update-=ReadChunk;reader?.Dispose();reader=null;}
        void OnDisable(){CloseReader();EditorApplication.update-=RefreshPreview;}
        static string Translate(string word)
        {
            switch(word){case "سکه":return "coin";case "ربات":return "robot";case "قفل":return "padlock";case "دکمه":return "button";case "آبی":return "blue";case "قرمز":return "red";case "بنفش":return "purple";case "سبز":return "green";case "طلایی":return "gold";case "صاعقه":return "lightning";case "آتش":return "fire";case "ستاره":return "star";case "جواهر":return "gem";default:return word;}
        }
        static string Join(string[] x)=>x==null?"":string.Join(", ",x);
        void Filter()
        {
            if(list==null||reader!=null)return;
            var terms=(query.value??"").Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries).Select(Translate).ToArray();
            var prior=selected?.object_key;shown.Clear();
            foreach(var r in records)
            {
                if(!references.value&&r.reference_only||package.value!="All"&&r.package!=package.value||kind.value!="All"&&r.kind!=kind.value||category.value!="All"&&r.observation.primary_category!=category.value)continue;
                bool observed=r.evidence=="assistant_source_image_observation";
                if(evidence.value=="Observed source image"&&!observed||evidence.value=="Other evidence"&&observed)continue;
                var o=r.observation;string hay=r.name+" "+r.path+" "+r.object_key+" "+o.caption+" "+o.subject+" "+o.primary_category+" "+o.subcategory+" "+o.primary_use+" "+Join(o.tags)+" "+Join(o.dominant_colors)+" "+Join(o.art_styles);
                if(terms.All(x=>hay.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0))shown.Add(r);
            }
            list.itemsSource=shown;list.Rebuild();
            int idx=shown.FindIndex(r=>r.object_key==prior);if(idx<0)idx=shown.Count>0?0:-1;
            selected=idx>=0?shown[idx]:null;
            if(idx>=0)list.SetSelectionWithoutNotify(new[]{idx});else list.ClearSelection();
            stats.text=shown.Count+" matches / "+records.Count+" rows"+(skipped>0?" | "+skipped+" malformed rows skipped":"")+" · verify before binding";
            ShowDetails();
        }
        void ShowDetails()
        {
            if(details==null)return;EditorApplication.update-=RefreshPreview;details.Clear();resolved=null;preview=null;verification=null;
            if(selected==null){details.Add(LabelText("Choose an asset.",true));return;}
            var r=selected;var o=r.observation;details.Add(LabelText(r.name,true,17));
            details.Add(LabelText(r.kind+" · "+r.package));
            details.Add(LabelText(r.reference_only?"REFERENCE ONLY":r.evidence,true,11));
            details.Add(LabelText(string.IsNullOrWhiteSpace(o.caption)?"No direct visual caption.":o.caption));
            details.Add(LabelText("Category: "+o.primary_category+" / "+o.subcategory));
            details.Add(LabelText("Suggested use: "+o.primary_use));
            details.Add(LabelText("Tags: "+Join(o.tags)));
            details.Add(LabelText("Colors: "+Join(o.dominant_colors)));
            details.Add(LabelText("Styles: "+Join(o.art_styles)));
            details.Add(ButtonText("Copy object key",()=>EditorGUIUtility.systemCopyBuffer=r.object_key));
            details.Add(ButtonText("Copy asset path",()=>EditorGUIUtility.systemCopyBuffer=r.path));
            details.Add(ButtonText("Verify source & locate",()=>Verify(r)));
            verification=LabelText("Not checked against current project.",false,11);details.Add(verification);
            preview=new Image{scaleMode=ScaleMode.ScaleToFit};preview.style.height=150;details.Add(preview);
            details.Add(LabelText(r.path,false,10));details.Add(LabelText(r.object_key,false,10));
        }
        static string HashFile(string path)
        {
            using(var h=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();
        }
        void RefreshPreview()
        {
            if(resolved==null||preview==null||EditorApplication.timeSinceStartup>previewDeadline){EditorApplication.update-=RefreshPreview;return;}
            var tex=AssetPreview.GetAssetPreview(resolved);
            if(tex!=null){preview.image=tex;EditorApplication.update-=RefreshPreview;}
        }
        void Verify(Record r)
        {
            try{
                if(r!=selected)return;
                string path=Path.GetFullPath(Path.Combine(Root,r.path));
                string assets=Path.GetFullPath(Path.Combine(Root,"Assets"))+Path.DirectorySeparatorChar;
                if(!path.StartsWith(assets,StringComparison.OrdinalIgnoreCase)||!File.Exists(path)||!File.Exists(path+".meta")){verification.text="Source not found or outside Assets.";return;}
                if(!string.Equals(HashFile(path),r.source_sha256,StringComparison.OrdinalIgnoreCase)||!string.Equals(HashFile(path+".meta"),r.meta_sha256,StringComparison.OrdinalIgnoreCase)){verification.text="STALE: source or .meta hash changed. Do not rely on this record.";return;}
                if(AssetDatabase.AssetPathToGUID(r.path)!=r.guid||!long.TryParse(r.local_file_id,out long id)){verification.text="Unity GUID or local ID mismatch.";return;}
                resolved=AssetDatabase.LoadAllAssetsAtPath(r.path).FirstOrDefault(x=>x!=null&&AssetDatabase.TryGetGUIDAndLocalFileIdentifier(x,out string guid,out long local)&&guid==r.guid&&local==id);
                if(resolved==null){verification.text="Exact Unity object not found.";return;}
                Selection.activeObject=resolved;EditorGUIUtility.PingObject(resolved);
                preview.image=AssetPreview.GetAssetPreview(resolved)??AssetPreview.GetMiniThumbnail(resolved);
                previewDeadline=EditorApplication.timeSinceStartup+4;EditorApplication.update-=RefreshPreview;EditorApplication.update+=RefreshPreview;
                verification.text="Source hashes and exact object matched. Role validation and runtime tests still required.";
            }catch(Exception e){verification.text="Verification failed: "+e.Message;}
        }
    }
}
#endif
