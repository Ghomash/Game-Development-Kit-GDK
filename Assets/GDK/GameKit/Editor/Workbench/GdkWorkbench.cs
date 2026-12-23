#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ghomash.GameKit.Editor.Workbench
{
    // Discovery is driven by actual registered MenuItem attributes, not a fictional list of buttons.
    public sealed class GdkWorkbench : EditorWindow
    {
        const string OldRoot = "Ghomash/GameKit/", NewRoot = "Ghomash/GDK/";
        internal const string DataRoot = "Assets/GDK/GameKit/Editor/Workbench/";
        [Serializable] internal sealed class Route { public string oldPath,newPath,category,risk,description; }
        [Serializable] internal sealed class Routes { public Route[] routes; }
        [Serializable] sealed class Preferences { public List<string> favorites = new List<string>(); public List<string> recent = new List<string>(); }
        internal sealed class Command
        {
            public string path, canonical, category, title, description, risk, source;
            public bool legacy;
        }
        const string StartHere = "Start Here";
        internal static readonly string[] WorkflowPaths =
        {
            NewRoot + "AI & Automation/Export Project Context",
            NewRoot + "Assets/Index/Scan All Assets",
            NewRoot + "Assets/Index/Build Asset Manifest",
            NewRoot + "Assets/Knowledge/Asset Intelligence Studio",
            NewRoot + "Templates/Create Standard Template Library",
            NewRoot + "AI & Automation/Export Template Manifest",
            NewRoot + "Templates/Browse Template Library",
            NewRoot + "Game Builder/Create Bootstrap in Scene",
            NewRoot + "QA & Validation/Project/Validate Active Scene"
        };
        static readonly string[] Categories = {StartHere,"All Tools","Favorites","Recent","AI & Automation","Assets","Templates","Game Builder","Gameplay Systems","Visual Design","QA & Validation","Build & Release","Samples & Demos","Other Tools","Data & Reports"};
        readonly List<Command> all = new List<Command>(), shown = new List<Command>();
        Preferences prefs;
        string category = StartHere, query = "", status = "Select a tool to see its purpose.";
        Command selected;
        ListView list;
        VisualElement navigation, detail, content;
        Label count, footer, heading;
        TextField search;
        bool queued;
        string PrefKey => "GDK.Workbench.V1."+Hash128.Compute(Application.dataPath);
        static Color Accent => new Color(.22f,.53f,.83f);
        static Color Muted => EditorGUIUtility.isProSkin ? new Color(.70f,.73f,.78f) : new Color(.33f,.36f,.40f);
        static Color Panel => EditorGUIUtility.isProSkin ? new Color(.16f,.18f,.21f) : new Color(.91f,.93f,.95f);
        static Color Surface => EditorGUIUtility.isProSkin ? new Color(.20f,.22f,.25f) : new Color(.97f,.98f,.99f);

        [MenuItem("Ghomash/GDK/Open Workbench", false, 0)]
        public static void Open()
        {
            var w=GetWindow<GdkWorkbench>(); w.titleContent=new GUIContent("GDK Workbench");w.minSize=new Vector2(780,480);w.Show();
        }
        void OnEnable()
        {
            try { prefs=JsonUtility.FromJson<Preferences>(EditorPrefs.GetString(PrefKey,"{}")) ?? new Preferences(); }
            catch { prefs=new Preferences(); }
            if(prefs.favorites==null)prefs.favorites=new List<string>();
            if(prefs.recent==null)prefs.recent=new List<string>();
        }
        void SavePrefs() => EditorPrefs.SetString(PrefKey,JsonUtility.ToJson(prefs));
        static string NoShortcut(string p) => Regex.Replace(p??"",@" (?:[%#&]+\S+|_\S+)$","");
        internal static List<Command> Discover()
        {
            var result=new Dictionary<string,Command>(StringComparer.Ordinal);
            Route[] routes=Array.Empty<Route>();
            try { if(File.Exists(Path.Combine(Directory.GetParent(Application.dataPath).FullName,DataRoot+"menu_routes.json")))routes=JsonUtility.FromJson<Routes>(File.ReadAllText(Path.Combine(Directory.GetParent(Application.dataPath).FullName,DataRoot+"menu_routes.json")))?.routes??Array.Empty<Route>(); }
            catch(Exception e){Debug.LogWarning("GDK Workbench route data: "+e.Message);}
            var byOld=new Dictionary<string,Route>(StringComparer.Ordinal);var byNew=new Dictionary<string,Route>(StringComparer.Ordinal);
            foreach(var r in routes){if(r==null||string.IsNullOrEmpty(r.oldPath)||string.IsNullOrEmpty(r.newPath))continue;byOld[r.oldPath]=r;byNew[r.newPath]=r;}
            foreach(var method in TypeCache.GetMethodsWithAttribute<MenuItem>())
            {
                if(!method.IsStatic || method.DeclaringType==typeof(GdkWorkbench))continue;
                foreach(var a in CustomAttributeData.GetCustomAttributes(method))
                {
                    if(a.AttributeType!=typeof(MenuItem)||a.ConstructorArguments.Count==0)continue;
                    var args=a.ConstructorArguments;
                    if(args.Count>1 && args[1].ArgumentType==typeof(bool) && (bool)args[1].Value)continue; // validation attribute
                    string raw=NoShortcut(args[0].Value as string);
                    bool legacy=raw.StartsWith(OldRoot,StringComparison.Ordinal);
                    if(!legacy&&!raw.StartsWith(NewRoot,StringComparison.Ordinal))continue;
                    Route r; if(legacy)byOld.TryGetValue(raw,out r);else byNew.TryGetValue(raw,out r);
                    string canonical=r!=null?r.newPath:raw;
                    string tail=canonical.StartsWith(NewRoot,StringComparison.Ordinal)?canonical.Substring(NewRoot.Length):canonical.Substring(OldRoot.Length);
                    string section=tail.Contains("/")?tail.Split('/')[0]:"Other Tools";
                    if(!Categories.Contains(section)||section=="All Tools"||section=="Favorites"||section=="Recent"||section=="Data & Reports")section="Other Tools";
                    var command=new Command{path=raw,canonical=canonical,category=r!=null?r.category:section,
                        title=tail.Split('/').Last(),description=r!=null?r.description:"Discovered from the installed project's native menu. Review the command's own output and documentation.",
                        risk=r!=null?r.risk:raw==NewRoot+"Assets/Knowledge/Precomputed Asset Browser"?"open":"confirm",source=(method.DeclaringType?.FullName??"")+"."+method.Name,legacy=legacy};
                    // Keep both paths discoverable if an unexpected collision exists; prefer the modern route only for an intentional known mapping.
                    string key=r!=null?canonical:raw;
                    if(!result.TryGetValue(key,out var old)||old.legacy&&!legacy)result[key]=command;
                }
            }
            return result.Values.OrderBy(x=>x.category).ThenBy(x=>x.title,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.path).ToList();
        }
        static VisualElement Box(Color background,int padding=10)
        {
            var e=new VisualElement();e.style.backgroundColor=background;e.style.paddingLeft=padding;e.style.paddingRight=padding;e.style.paddingTop=padding;e.style.paddingBottom=padding;return e;
        }
        static Label Text(string t,int size=12,bool bold=false)
        {
            var l=new Label(t);l.style.fontSize=size;l.style.whiteSpace=WhiteSpace.Normal;if(bold)l.style.unityFontStyleAndWeight=FontStyle.Bold;return l;
        }
        static Button Btn(string label,Action action)
        {
            var b=new Button(action){text=label};b.style.height=29;b.style.marginBottom=4;return b;
        }
        static void Grow(VisualElement e){e.style.flexGrow=1;e.style.flexShrink=1;e.style.minHeight=0;}
        static void Gap(VisualElement e,int n=8){e.style.marginTop=n;}
        public void CreateGUI()
        {
            if(prefs==null)OnEnable();
            var root=rootVisualElement;root.Clear();root.style.flexGrow=1;root.style.backgroundColor=Panel;
            var top=Box(Surface,12);top.style.flexDirection=FlexDirection.Row;top.style.alignItems=Align.Center;
            var brand=new VisualElement();brand.style.flexGrow=1;brand.Add(Text("GDK Workbench",21,true));var sub=Text("Project tools, visual assets and production workflows",11);sub.style.color=Muted;brand.Add(sub);top.Add(brand);
            var refresh=Btn("Refresh tools",Refresh);refresh.style.width=108;top.Add(refresh);
            var report=Btn("Data & reports",()=>SelectCategory("Data & Reports"));report.style.width=116;top.Add(report);root.Add(top);

            var body=new VisualElement();body.style.flexDirection=FlexDirection.Row;Grow(body);root.Add(body);
            var navScroll=new ScrollView();navScroll.style.width=174;navScroll.style.flexShrink=0;navigation=Box(Panel,8);navScroll.Add(navigation);body.Add(navScroll);
            content=Box(Surface,12);Grow(content);body.Add(content);
            heading=Text(category,18,true);content.Add(heading);
            search=new TextField();search.label="Search";search.value=query;search.style.marginTop=8;search.style.marginBottom=7;
            search.RegisterValueChangedCallback(e=>{query=e.newValue;Filter();});content.Add(search);
            count=Text("",11);count.style.color=Muted;content.Add(count);
            list=new ListView{fixedItemHeight=55,virtualizationMethod=CollectionVirtualizationMethod.FixedHeight,selectionType=SelectionType.Single,showAlternatingRowBackgrounds=AlternatingRowBackground.ContentOnly};
            Grow(list);list.style.marginTop=6;list.makeItem=()=>{
                var item=new VisualElement();item.style.paddingLeft=8;item.style.paddingTop=7;
                var a=Text("",13,true);a.name="name";item.Add(a);
                var b=Text("",10);b.name="path";b.style.color=Muted;item.Add(b);return item;
            };
            list.bindItem=(e,i)=>{if(i<0||i>=shown.Count)return;var c=shown[i];e.Q<Label>("name").text=(prefs.favorites.Contains(c.canonical)?"★ ":"")+c.title;e.Q<Label>("path").text=c.canonical.StartsWith(NewRoot)?c.canonical.Substring(NewRoot.Length):c.path.Substring(OldRoot.Length);};
            list.selectionChanged+=items=>{selected=items.OfType<Command>().FirstOrDefault();DrawDetail();};content.Add(list);

            var detailScroll=new ScrollView();detailScroll.style.width=270;detailScroll.style.flexShrink=0;detail=Box(Panel,12);detailScroll.Add(detail);body.Add(detailScroll);
            footer=Text(status,11);footer.style.marginLeft=12;footer.style.marginTop=5;footer.style.marginBottom=6;root.Add(footer);
            Refresh();
        }
        void Refresh()
        {
            all.Clear();all.AddRange(Discover());DrawNavigation();Filter();
        }
        void DrawNavigation()
        {
            if(navigation==null)return;navigation.Clear();
            foreach(var c in Categories)
            {
                string section=c;
                int n=c==StartHere?all.Count(x=>WorkflowPaths.Contains(x.path)):c=="All Tools"?all.Count:c=="Favorites"?all.Count(x=>prefs.favorites.Contains(x.canonical)):c=="Recent"?all.Count(x=>prefs.recent.Contains(x.canonical)):all.Count(x=>x.category==c);
                string label=c=="Data & Reports"?c:c+"  "+n;
                var button=Btn(label,()=>SelectCategory(section));button.style.unityTextAlign=TextAnchor.MiddleLeft;button.style.height=32;
                if(category==c){button.style.backgroundColor=Accent;button.style.color=Color.white;}navigation.Add(button);
            }
        }
        void SelectCategory(string c){category=c;query="";search?.SetValueWithoutNotify("");DrawNavigation();Filter();}
        void Filter()
        {
            if(list==null)return;heading.text=category;
            bool reports=category=="Data & Reports";
            search.style.display=reports?DisplayStyle.None:DisplayStyle.Flex;list.style.display=reports?DisplayStyle.None:DisplayStyle.Flex;
            var old=content.Q<ScrollView>("reports");if(old!=null)old.RemoveFromHierarchy();
            if(reports){count.text="File presence only — not validation or freshness proof.";DrawReports();selected=null;DrawDetail();return;}
            string[] terms=(query??"").Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            IEnumerable<Command> pool = category == StartHere && terms.Length == 0
                ? WorkflowPaths.SelectMany(path => all.Where(command => command.path == path))
                : all.Where(c => category == StartHere || category == "All Tools"
                    || category == "Favorites" && prefs.favorites.Contains(c.canonical)
                    || category == "Recent" && prefs.recent.Contains(c.canonical) || c.category == category);
            if(category=="Recent")pool=pool.OrderBy(c=>prefs.recent.IndexOf(c.canonical));
            shown.Clear();shown.AddRange(pool.Where(c=>terms.All(t=>((c.title+" "+c.description+" "+c.canonical+" "+c.path+" "+c.source).IndexOf(t,StringComparison.OrdinalIgnoreCase)>=0))));
            string previous=selected?.canonical;list.itemsSource=shown;list.Rebuild();int idx=shown.FindIndex(c=>c.canonical==previous);
            if(idx<0)idx=shown.Count>0?0:-1;
            if(idx>=0){selected=shown[idx];list.SetSelectionWithoutNotify(new[]{idx});}else{selected=null;list.ClearSelection();}
            count.text = category == StartHere && terms.Length == 0
                ? "Inspect the project, find assets, choose a template, and validate the scene."
                : shown.Count + " tools";
            DrawDetail();
        }
        void DrawDetail()
        {
            if(detail==null)return;detail.Clear();
            if(selected==null){detail.Add(Text(category=="Data & Reports"?"Project files":"Tool details",16,true));detail.Add(Text(category=="Data & Reports"?"Use Reveal to inspect reports. File existence does not prove a successful check.":"No matching command. Change category or search."));return;}
            var c=selected;detail.Add(Text(c.title,17,true));var cat=Text(c.category,11);cat.style.color=Accent;detail.Add(cat);
            var description=Text(c.description);Gap(description,10);detail.Add(description);
            var policy=Text(c.risk=="open"?"Opens an existing tool or preview.":"Runs an operation. Confirmation required here; the original tool controls its own changes.",11);policy.style.color=Muted;Gap(policy,10);detail.Add(policy);
            var run=Btn("Run / Open",()=>Run(c));run.style.backgroundColor=Accent;run.style.color=Color.white;Gap(run,13);run.SetEnabled(!queued);detail.Add(run);
            detail.Add(Btn(prefs.favorites.Contains(c.canonical)?"Remove favorite":"Add to favorites",()=>{if(!prefs.favorites.Remove(c.canonical))prefs.favorites.Add(c.canonical);SavePrefs();DrawNavigation();Filter();}));
            detail.Add(Btn("Copy menu path",()=>{EditorGUIUtility.systemCopyBuffer=c.path;SetStatus("Copied: "+c.path);}));
            detail.Add(Btn("Copy method identifier",()=>{EditorGUIUtility.systemCopyBuffer=c.source;SetStatus("Copied command method identifier.");}));
            var label=Text("Native menu",11,true);Gap(label,12);detail.Add(label);detail.Add(Text(c.path,11));
            if(c.legacy){var note=Text("Legacy route is still installed. Workbench can run it now; use the optional menu migration for the reorganized native menu.",11);note.style.color=Muted;Gap(note);detail.Add(note);}
        }
        void SetStatus(string s){status=s;if(footer!=null)footer.text=s;}
        void Run(Command c)
        {
            if(queued||EditorApplication.isCompiling||EditorApplication.isUpdating){SetStatus("Unity is busy. Try again after import or compilation.");return;}
            if((c.risk!="open"||EditorApplication.isPlayingOrWillChangePlaymode)&&!EditorUtility.DisplayDialog("Run GDK command",c.title+"\n\n"+(EditorApplication.isPlayingOrWillChangePlaymode?"Unity is in or entering Play Mode. ":"")+"This dispatches the original tool. It may change scenes, assets or settings, start checks, or launch a build. Save work as appropriate.","Continue","Cancel"))return;
            queued=true;DrawDetail();SetStatus("Dispatching "+c.title+" …");
            EditorApplication.delayCall+=()=>{
                try{
                    if(EditorApplication.isCompiling||EditorApplication.isUpdating){SetStatus("Unity became busy before dispatch.");return;}
                    bool dispatched=EditorApplication.ExecuteMenuItem(c.path);
                    if(dispatched){prefs.recent.Remove(c.canonical);prefs.recent.Insert(0,c.canonical);if(prefs.recent.Count>30)prefs.recent.RemoveRange(30,prefs.recent.Count-30);SavePrefs();}
                    SetStatus(dispatched?"Dispatched "+c.title+" — check its own window, Console or report for outcome.":"Menu unavailable or disabled: "+c.path);
                }catch(Exception e){Debug.LogException(e);SetStatus("Dispatch failed: "+e.Message);}
                finally{queued=false;if(this!=null){DrawNavigation();Filter();}}
            };
        }
        void DrawReports()
        {
            var scroll=new ScrollView();scroll.name="reports";Grow(scroll);content.Add(scroll);
            string[][] files={
                new[]{"Asset manifest","Assets/GameKit/AI/AssetManifest.json"},
                new[]{"Asset scan report","Assets/GameKit/AI/AssetScanReport.json"},
                new[]{"Last AI Gateway result","Assets/GameKit/AI/LastAiGatewayResult.json"},
                new[]{"Template play-mode report","Assets/GameKit/AI/TemplatePlayModeReport.json"},
                new[]{"Precomputed visual knowledge","Assets/GDK/Documentation/PackageDocs/VisualIntelligence/Precomputed/summary.json"},
                new[]{"Local asset database","Library/GDKVisualIntelligence/local_assets/catalog_v2.sqlite3"},
                new[]{"Visual Intelligence workspace","Library/GDKVisualIntelligence"},
                new[]{"Visual Intelligence documentation","Assets/GDK/Documentation/PackageDocs/VisualIntelligence"}
            };
            foreach(var f in files)
            {
                string path=Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName,f[1]));bool exists=File.Exists(path)||Directory.Exists(path);
                var card=Box(Panel,8);card.style.marginBottom=7;card.Add(Text(f[0],13,true));
                var state=Text(exists?(File.Exists(path)?"Present · "+File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm"):"Folder present"):"Not found",11);state.style.color=exists?Muted:new Color(.8f,.48f,.15f);card.Add(state);card.Add(Text(f[1],10));
                var open=Btn("Reveal",()=>EditorUtility.RevealInFinder(path));open.SetEnabled(exists);card.Add(open);scroll.Add(card);
            }
        }
    }
}
#endif
