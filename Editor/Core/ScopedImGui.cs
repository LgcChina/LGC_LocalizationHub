using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEditor;
using UnityEngine;

namespace LgcChina.LocalizationHub
{
    // Rewrite display arguments at the caller, never the shared Unity APIs or arbitrary literals.
    internal sealed class ScopedImGui
    {
        private static readonly Dictionary<MethodBase,ScopedImGui> Owners=new Dictionary<MethodBase,ScopedImGui>();
        private static readonly Dictionary<string,ScopedImGui> Active=new Dictionary<string,ScopedImGui>();
        private static readonly HashSet<string> TextControls=new HashSet<string>
            {"Button","RepeatButton","Label","LabelField","Toggle","ToggleLeft","BeginGroup","Box","Foldout","HelpBox","ProgressBar"};
        private static readonly HashSet<string> Dialogs=new HashSet<string>
            {"DisplayDialog","DisplayDialogComplex","OpenFolderPanel","OpenFilePanel","SaveFilePanel","SaveFilePanelInProject"};
        private readonly Dictionary<MethodBase,int> sites=new Dictionary<MethodBase,int>();
        private readonly Dictionary<Type,EnumTable> enums=new Dictionary<Type,EnumTable>();
        private readonly List<string> notes=new List<string>();
        private readonly UiCatalog catalog;
        private readonly string id;
        private readonly Harmony harmony;
        private readonly HashSet<string> enumTypes;
        private readonly HashSet<string> enumFields;
        private const BindingFlags Declared=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
        private readonly bool online;
        internal ScopedImGui(string id,UiCatalog catalog,string[] enumTypes=null,string[] enumFields=null,bool online=false)
        {
            this.online=online;
            this.id=id;
            this.catalog=catalog;
            this.enumTypes=new HashSet<string>(enumTypes??Array.Empty<string>());
            this.enumFields=new HashSet<string>(enumFields??Array.Empty<string>());
            harmony=new Harmony(LocalizationTool.PackageName+"."+id);
        }
        internal bool Applied=>sites.Values.Any(v=>v>0);
        internal string Status=>Applied ? $"已接入 {sites.Count(x=>x.Value>0)} 个方法，{sites.Values.Sum()} 处显示调用" : "未找到兼容的绘制入口。"+Details;
        internal string Details=>string.Join("\n",notes);
        internal void Stop()
        {
            if(sites.Count>0) harmony.UnpatchAll(harmony.Id);
            foreach(var method in sites.Keys) Owners.Remove(method);
            Active.Remove(id);
            sites.Clear();
            enums.Clear();
            notes.Clear();
        }
        internal void Attach(Assembly assembly,string typeName,string name,params Type[] args)
        {
            var key=typeName+"."+name;
            MethodInfo m=null;
            try
            {
                m=assembly.GetType(typeName)?.GetMethod(name,Declared,null,args,null);
                if(m==null||m.ContainsGenericParameters||m.GetMethodBody()==null)
                { notes.Add(key+" 未找到，已跳过。"); return; }
                if(Owners.ContainsKey(m)) { notes.Add(key+" 已有显示补丁。"); return; }
                Active[id]=this;
                Owners.Add(m,this);
                sites.Add(m,0);
                harmony.Patch(m,transpiler:new HarmonyMethod(typeof(ScopedImGui),nameof(Translate)));
                if(sites[m]==0)
                {
                    harmony.Unpatch(m,HarmonyPatchType.Transpiler,harmony.Id);
                    sites.Remove(m);
                    Owners.Remove(m);
                    notes.Add(key+" 没有匹配的显示调用。");
                }
            }
            catch(Exception ex)
            {
                if(m!=null && sites.ContainsKey(m))
                {
                    harmony.Unpatch(m,HarmonyPatchType.Transpiler,harmony.Id);
                    sites.Remove(m);
                    Owners.Remove(m);
                }
                notes.Add(key+" 已跳过。"+ex.GetBaseException().Message);
            }
            finally
            {
                if(sites.Count==0 && Active.TryGetValue(id,out var owner) && owner==this)
                    Active.Remove(id);
            }
        }

        private static MethodInfo Helper(string name)=>typeof(ScopedImGui).GetMethod(name,Declared);
        private static string Label(string text,string id)=>Active.TryGetValue(id,out var ui)?ui.catalog.Text(text):text;
        private static GUIContent Content(GUIContent value,string id)=>Active.TryGetValue(id,out var ui)?ui.catalog.Caption(value):value;
        private static string[] Options(string[] items,string id)=>Active.TryGetValue(id,out var ui)?ui.catalog.CopyOptions(items,ui.catalog.Text):items;
        private static GUIContent[] Captions(GUIContent[] items,string id)=>Active.TryGetValue(id,out var ui)?ui.catalog.CopyOptions(items,ui.catalog.Caption):items;

        private static MethodInfo DisplaySlot(MethodInfo call,ParameterInfo arg)
        {
            var type=arg.ParameterType;
            var name=arg.Name;
            if(call.DeclaringType==typeof(EditorUtility))
            {
                if(type==typeof(string)&&Dialogs.Contains(call.Name)&&
                    (name=="message"||name=="title"||name=="ok"||name=="cancel"||name=="alt")) return Helper(nameof(Label));
                return null;
            }
            if(type==typeof(string[])||type==typeof(GUIContent[]))
            {
                if(call.Name=="Popup"||call.Name=="IntPopup"||call.Name=="SelectionGrid"||call.Name=="Toolbar")
                    return Helper(type==typeof(string[])?nameof(Options):nameof(Captions));
                return null;
            }
            // The 'text' of an editable field is user data. Only its label is a caption.
            if(name!="label" && !(TextControls.Contains(call.Name)&&(name=="text"||name=="content"||name=="message"||name=="info"))) return null;
            if(type==typeof(GUIContent)) return Helper(nameof(Content));
            return type==typeof(string) ? Helper(nameof(Label)) : null;
        }
        private MethodInfo Special(MethodInfo call,Type[] types)
        {
            if(call.DeclaringType!=typeof(EditorGUILayout)) return null;
            if(call.Name=="EnumPopup" && enumTypes.Count>0)
            {
                if(types.SequenceEqual(new[]{typeof(Enum),typeof(GUILayoutOption[])})) return Helper(nameof(DrawEnum));
                if(types.SequenceEqual(new[]{typeof(GUIContent),typeof(Enum),typeof(GUILayoutOption[])})) return Helper(nameof(DrawLabeledEnum));
            }
            if(call.Name=="PropertyField"&&enumFields.Count>0&&types.SequenceEqual(
                new[]{typeof(SerializedProperty),typeof(GUIContent),typeof(GUILayoutOption[])})) return Helper(nameof(DrawProperty));
            return null;
        }
        private static IEnumerable<CodeInstruction> Translate(IEnumerable<CodeInstruction> instructions,ILGenerator generator,MethodBase original)
        {
            if(!Owners.TryGetValue(original,out var ui)) return instructions;
            var result=new List<CodeInstruction>();
            var locals=new Dictionary<(Type,int),LocalBuilder>();
            int count=0;
            foreach(var op in instructions)
            {
                if(!(op.operand is MethodInfo call)) { result.Add(op); continue; }
                var material=ui.online && call.DeclaringType==typeof(MaterialEditor) && !call.IsStatic &&
                    (op.opcode==OpCodes.Callvirt || op.opcode==OpCodes.Call) &&
                    (call.Name=="ShaderProperty" || call.Name=="TexturePropertySingleLine" ||
                     call.Name=="TextureProperty" || call.Name=="ColorProperty" || call.Name=="FloatProperty" ||
                     call.Name=="VectorProperty" || call.Name=="RangeProperty" || call.Name=="TexturePropertyTwoLines");
                if(!material && (op.opcode!=OpCodes.Call || !call.IsStatic ||
                   (call.DeclaringType!=typeof(GUI)&&call.DeclaringType!=typeof(GUILayout)&&call.DeclaringType!=typeof(EditorGUI)&&
                    call.DeclaringType!=typeof(EditorGUILayout)&&(ui.online||call.DeclaringType!=typeof(EditorUtility)))))
                { result.Add(op); continue; }
                var args=call.GetParameters();
                var types=args.Select(x=>x.ParameterType).ToArray();
                var replacement=ui.Special(call,types);
                if(replacement!=null)
                {
                    result.Add(new CodeInstruction(OpCodes.Ldstr,ui.id).MoveLabelsFrom(op).MoveBlocksFrom(op));
                    result.Add(new CodeInstruction(OpCodes.Call,replacement));
                    count++;
                    continue;
                }
                var slots=args.Select(a=>material && a.ParameterType==typeof(GUIContent) ?
                    Helper(nameof(Content)) : DisplaySlot(call,a)).ToArray();
                int first=Array.FindIndex(slots,m=>m!=null);
                if(first<0||types.Any(t=>t.IsByRef||t.IsPointer)) { result.Add(op); continue; }
                // Preserve evaluation order. Reuse typed locals for trailing arguments, including styles and layout options.
                int start=result.Count;
                for(int i=args.Length-1;i>first;i--)
                {
                    var key=(types[i],i);
                    if(!locals.TryGetValue(key,out var temp)) locals.Add(key,temp=generator.DeclareLocal(types[i]));
                    result.Add(new CodeInstruction(OpCodes.Stloc,temp));
                }
                for(int i=first;i<args.Length;i++)
                {
                    if(i!=first) result.Add(new CodeInstruction(OpCodes.Ldloc,locals[(types[i],i)]));
                    if(slots[i]==null) continue;
                    result.Add(new CodeInstruction(OpCodes.Ldstr,ui.id));
                    result.Add(new CodeInstruction(OpCodes.Call,slots[i]));
                }
                result[start].MoveLabelsFrom(op).MoveBlocksFrom(op);
                result.Add(op);
                count++;
            }
            ui.sites[original]=count;
            return result;
        }

        private sealed class EnumTable
        {
            internal Enum[] Values;
            internal int[] Numbers;
            internal GUIContent[] Labels;
        }
        private EnumTable Table(Type type)
        {
            if(type==null || !type.IsEnum || !enumTypes.Contains(type.FullName)) return null;
            if(enums.TryGetValue(type,out var known)) return known;
            if(type.IsDefined(typeof(FlagsAttribute),false)||Enum.GetUnderlyingType(type)!=typeof(int)) return null;
            var names=Enum.GetNames(type);
            if(names.Any(n=>type.GetField(n).IsDefined(typeof(ObsoleteAttribute),false))) return null;
            var values=names.Select(n=>(Enum)Enum.Parse(type,n)).ToArray();
            var numbers=values.Select(v=>Convert.ToInt32(v)).ToArray();
            if(numbers.Distinct().Count()!=numbers.Length) return null;
            var labels=names.Select(n=>{
                var text=catalog.Lookup(n);
                return new GUIContent(text==n?ObjectNames.NicifyVariableName(n):text);
            }).ToArray();
            var table=new EnumTable{Values=values,Numbers=numbers,Labels=labels};
            enums.Add(type,table);
            return table;
        }
        private static Enum DrawEnum(Enum selected,GUILayoutOption[] options,string id)=>DrawLabeledEnum(null,selected,options,id);
        private static Enum DrawLabeledEnum(GUIContent label,Enum selected,GUILayoutOption[] options,string id)
        {
            label=Content(label,id);
            var table=Active.TryGetValue(id,out var ui)?ui.Table(selected?.GetType()):null;
            int index=table==null?-1:Array.IndexOf(table.Values,selected);
            if(index<0) return label==null ? EditorGUILayout.EnumPopup(selected,options) : EditorGUILayout.EnumPopup(label,selected,options);
            int next=label==null ? EditorGUILayout.Popup(index,table.Labels,options) : EditorGUILayout.Popup(label,index,table.Labels,options);
            return next>=0&&next<table.Values.Length&&next!=index ? table.Values[next] : selected;
        }
        private static bool DrawProperty(SerializedProperty property,GUIContent label,GUILayoutOption[] options,string id)
        {
            label=Content(label,id);
            if(Active.TryGetValue(id,out var ui) && property!=null && property.propertyType==SerializedPropertyType.Enum)
            {
                var owner=property.serializedObject.targetObject?.GetType();
                var field=property.propertyPath;
                if(owner!=null && ui.enumFields.Contains(owner.FullName+"."+field))
                {
                    var table=ui.Table(owner.GetField(field,Declared)?.FieldType);
                    if(table!=null && Array.IndexOf(table.Numbers,property.intValue)>=0)
                    {
                        // Unity's serialized overload preserves mixed state, prefab overrides and Undo.
                        EditorGUILayout.IntPopup(property,table.Labels,table.Numbers,label,options);
                        return false;
                    }
                }
            }
            return EditorGUILayout.PropertyField(property,label,options);
        }
    }
}
