using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LgcChina.LocalizationHub
{
    // Only a fixed set of UI contracts in already-loaded editor assemblies is supported.
    // A refresh never reads or applies an adapter from the index or the editable dictionary.
    internal sealed class OnlineAdapter
    {
        [Serializable] private class Profile { public string id=null; public Target[] targets=null; }
        [Serializable] private class Target { public string assembly=null, type=null, mode=null; }
        private const BindingFlags Declared=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly;
        private static readonly Regex AssemblyName=new Regex(@"\A[A-Za-z_][A-Za-z0-9_.-]{0,127}\z");
        private static readonly Regex TypeName=new Regex(@"\A[A-Za-z_][A-Za-z0-9_]*(?:[.+][A-Za-z_][A-Za-z0-9_]*)*\z");
        private static readonly Regex Forbidden=new Regex(@"\A(?:Unity|System|Microsoft|Mono\.|Harmony|0Harmony|mscorlib|netstandard|LgcChina\.LocalizationHub|VRC\.|VRCSDK|VRChat\.)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        private readonly ScopedImGui ui;
        private readonly WindowLabels labels;
        private readonly List<(Type type,string mode)> matches=new List<(Type,string)>();
        private string diagnostics;
        internal OnlineAdapter(string id,UiCatalog words)
        {
            ui=new ScopedImGui(id,words,online:true);
            labels=new WindowLabels(words);
        }
        internal bool Active=>ui.Applied || labels.Active;
        internal string Status=>(ui.Applied?ui.Status+"  ":"")+(labels.Active?"UI Toolkit 窗口已接入":Active?"":"未找到兼容的绘制入口。");
        internal string Details=>string.Join("\n",new[]{diagnostics,ui.Details}.Where(s=>!string.IsNullOrEmpty(s)));

        private static Target[] Parse(string id,byte[] source)
        {
            if(source==null) throw new InvalidDataException("缺少原始补丁，请重新下载。");
            var p=JsonUtility.FromJson<Profile>(new UTF8Encoding(false,true).GetString(source).TrimStart('\uFEFF'));
            if(p==null || p.id!=id || p.targets==null || p.targets.Length<1 || p.targets.Length>32)
                throw new InvalidDataException("补丁 ID 不匹配或缺少有效的界面配置。");
            var seen=new HashSet<string>();
            foreach(var t in p.targets)
            {
                if(t==null || !AssemblyName.IsMatch(t.assembly??"") || (t.type??"").Length>220 ||
                    !TypeName.IsMatch(t.type??"") || Forbidden.IsMatch(t.assembly) || Forbidden.IsMatch(t.type) ||
                    (t.mode!="imgui" && t.mode!="uitk" && t.mode!="both") || !seen.Add(t.assembly+"/"+t.type))
                    throw new InvalidDataException("补丁含不支持的程序集、类型、模式或重复目标。");
            }
            return p.targets;
        }
        internal static void Validate(string id,byte[] source) { Parse(id,source); }

        internal bool Resolve(string id,byte[] source)
        {
            matches.Clear();
            var missing=new List<string>();
            var loaded=AppDomain.CurrentDomain.GetAssemblies().Where(a=>!a.IsDynamic && a!=typeof(OnlineAdapter).Assembly)
                .ToLookup(a=>a.FullName.Split(',')[0],StringComparer.Ordinal);
            foreach(var target in Parse(id,source))
            {
                var candidates=loaded[target.assembly].ToArray();
                var t=candidates.Length==1 ? candidates[0].GetType(target.type,false,false) : null;
                if(t==null || t.Assembly!=candidates[0] || t.IsAbstract || t.ContainsGenericParameters ||
                   !(typeof(EditorWindow).IsAssignableFrom(t) || target.mode=="imgui" &&
                     (typeof(Editor).IsAssignableFrom(t) || typeof(ShaderGUI).IsAssignableFrom(t) ||
                      typeof(PropertyDrawer).IsAssignableFrom(t) || typeof(MaterialPropertyDrawer).IsAssignableFrom(t))))
                { missing.Add(target.type); continue; }
                matches.Add((t,target.mode));
            }
            diagnostics=missing.Count>0 ? "未匹配的界面 "+string.Join("、",missing) : "";
            return matches.Count>0;
        }

        internal void Start()
        {
            Stop();
            try
            {
                foreach(var match in matches)
                {
                    var type=match.type;
                    if(match.mode!="imgui") labels.Add(type);
                    if(match.mode=="uitk") continue;
                    var root=typeof(Editor).IsAssignableFrom(type)?"OnInspectorGUI":"OnGUI";
                    var methods=type.GetMethods(Declared).Where(m=>!m.IsAbstract && !m.ContainsGenericParameters && !m.IsSpecialName &&
                        (m.Name==root || m.Name.StartsWith("Draw",StringComparison.Ordinal)) &&
                        (m.ReturnType==typeof(void)||m.ReturnType==typeof(bool)) &&
                        !m.GetParameters().Any(p=>p.ParameterType.IsPointer || p.ParameterType.IsByRef))
                        .OrderByDescending(m=>m.Name==root).ThenBy(m=>m.MetadataToken).Take(64);
                    foreach(var m in methods)
                        ui.Attach(type.Assembly,type.FullName,m.Name,m.GetParameters().Select(p=>p.ParameterType).ToArray());
                }
                labels.Start();
            }
            catch { Stop(); throw; }
        }
        internal void Stop() { labels.Stop(); ui.Stop(); }
    }

    // Only scan matching windows. Do not change bindings, input values, choices or serialized properties.
    internal sealed class WindowLabels
    {
        private sealed class Edit
        {
            internal WeakReference<VisualElement> Element;
            internal string Source,Translation;
            internal bool Tooltip;
        }
        private readonly UiCatalog words;
        private readonly HashSet<Type> types=new HashSet<Type>();
        private readonly List<Edit> edits=new List<Edit>();
        private readonly Dictionary<VisualElement,Edit> text=new Dictionary<VisualElement,Edit>();
        private readonly Dictionary<VisualElement,Edit> tips=new Dictionary<VisualElement,Edit>();
        private static readonly Dictionary<Type,WindowLabels> Owners=new Dictionary<Type,WindowLabels>();
        private double next;
        internal WindowLabels(UiCatalog catalog) { words=catalog; }
        internal bool Active=>types.Count!=0;
        internal void Add(Type t)
        {
            if(Owners.ContainsKey(t)) return;
            Owners.Add(t,this);
            types.Add(t);
        }
        internal void Start()
        {
            if(!Active) return;
            next=0;
            EditorApplication.update+=Tick;
            Tick();
        }
        private static string Get(VisualElement element,bool tip)
        {
            if(tip) return element.tooltip;
            if(element is TextElement label) return label.text;
            if(element is Foldout foldout) return foldout.text;
            return (element as HelpBox)?.text;
        }
        private static void Set(VisualElement element,bool tip,string value)
        {
            if(tip) element.tooltip=value;
            else if(element is TextElement label) label.text=value;
            else if(element is Foldout foldout) foldout.text=value;
            else if(element is HelpBox help) help.text=value;
        }
        private void Visit(VisualElement element,bool tip)
        {
            var raw=Get(element,tip);
            if(string.IsNullOrEmpty(raw)) return;
            var map=tip?tips:text;
            if(map.TryGetValue(element,out var edit) && raw==edit.Translation) return;
            var translated=words.Text(raw);
            if(raw==translated) return;
            if(edit==null)
            {
                edit=new Edit{Element=new WeakReference<VisualElement>(element),Tooltip=tip};
                edits.Add(edit);
                map[element]=edit;
            }
            edit.Source=raw;
            edit.Translation=translated;
            Set(element,tip,translated);
        }
        private void Scan(VisualElement e,int depth)
        {
            if(depth>64 || e is TextField || e is IMGUIContainer ||
                e.ClassListContains("unity-base-field__input") || e.ClassListContains("unity-base-text-field__input") ||
                e.ClassListContains("unity-object-field__input") || e.ClassListContains("unity-base-popup-field__input")) return;
            if(e is IBindable bound && !string.IsNullOrEmpty(bound.bindingPath)) return;
            if(e is Label || e is Button || e is Foldout || e is HelpBox) Visit(e,false);
            Visit(e,true);
            for(int i=0;i<e.childCount;i++) Scan(e[i],depth+1);
        }
        private void Tick()
        {
            if(EditorApplication.timeSinceStartup<next) return;
            next=EditorApplication.timeSinceStartup+0.7;
            try
            {
                for(int i=edits.Count-1;i>=0;i--)
                {
                    var edit=edits[i];
                    if(!edit.Element.TryGetTarget(out var e)) { edits.RemoveAt(i); continue; }
                    (edit.Tooltip?tips:text)[e]=edit;
                }
                foreach(var t in types)
                    foreach(var w in Resources.FindObjectsOfTypeAll(t).OfType<EditorWindow>())
                        if(w && w.GetType()==t) Scan(w.rootVisualElement,0);
            }
            catch(Exception ex) { Stop(); Debug.LogWarning("[LGC 汉化中心] 窗口扫描已停止。"+ex.Message); }
            finally { text.Clear(); tips.Clear(); }
        }
        internal void Stop()
        {
            EditorApplication.update-=Tick;
            foreach(var t in types) Owners.Remove(t);
            types.Clear();
            foreach(var edit in edits)
                try
                {
                    if(edit.Element.TryGetTarget(out var e) && Get(e,edit.Tooltip)==edit.Translation)
                        Set(e,edit.Tooltip,edit.Source);
                }
                catch { }
            edits.Clear();
            text.Clear(); tips.Clear();
        }
    }
}
