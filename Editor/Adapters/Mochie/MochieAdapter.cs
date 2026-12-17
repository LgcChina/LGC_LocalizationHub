using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Linq;
using HarmonyLib;
using UnityEditor;
using UnityEngine;

namespace LgcChina.LocalizationHub
{
    // Only visible captions. Never replace the key passed to DoFoldout,
    // IndexOf, the clipboard or the documentation system. No global UnityEngine GUI patch.
    internal static class MochieAdapter
    {
        private const string Owner = LocalizationTool.PackageName + ".mochie";
        private static readonly Harmony Harmony = new Harmony(Owner);
        private static Assembly shaderEditors;
        internal static readonly UiCatalog Catalog=new UiCatalog("mochie");
        private static readonly List<string> notes = new List<string>();
        private static readonly HashSet<string> helpers = new HashSet<string>(StringComparer.Ordinal)
        {
            "DisplayError","DisplayWarning","DisplayInfo","DisplayText","DummyProperty","SimpleButton",
            "LinkButton","PropertyButton","TabButton","MedTabButton","EnumPopup","ShaderPropertyBold",
            "ToggleSlider","ToggleIntSlider","CustomToggleSlider","ToggleFloat","ToggleFloatBold","PopupFloat",
            "Vector3FieldToggle","Vector3FieldToggleW","Vector3Field","Vector3FieldRGB","Vector2Field",
            "SliderMinMax","SliderMinMax01","CenteredText","TexPropLabel","PropLabel","ErrorBox","BoldLabel","Label"
        };
        internal static int Hooks { get; private set; }
        internal static bool IsApplied => Hooks>0;
        internal static string Status => IsApplied ? "已接入 " + Hooks + " 个绘制方法" : "没有找到兼容的绘制入口";
        internal static string Details => string.Join("\n",notes);
        internal static string Text(string source)=>Catalog.Text(source);
        internal static GUIContent Caption(GUIContent source)=>Catalog.Caption(source);
        private static string[] Choices(string[] items)=>Catalog.CopyOptions(items,Catalog.Text);

        // Typed argument slots avoid __args boxing and avoid touching MaterialProperty instances.
        private static void S0(ref string __0) => __0=Text(__0);
        private static void S1(ref string __1) => __1=Text(__1);
        private static void S2(ref string __2) => __2=Text(__2);
        private static void S4(ref string __4) => __4=Text(__4);
        private static void G0(ref GUIContent __0) => __0=Caption(__0);
        private static void G1(ref GUIContent __1) => __1=Caption(__1);
        private static void G2(ref GUIContent __2) => __2=Caption(__2);
        private static void G4(ref GUIContent __4) => __4=Caption(__4);
        private static void Help(ref GUIContent __0, ref GUIContent __1) { __0=Caption(__0); __1=Caption(__1); }
        private static void EnumNames(ref GUIContent __1, ref string[] __2) { __1=Caption(__1); __2=Choices(__2); }
        private static void Popup(ref GUIContent __1, ref string[] __4) { __1=Caption(__1); __4=Choices(__4); }

        private static string PrefixFor(MethodInfo method)
        {
            if(method.IsGenericMethod || method.ContainsGenericParameters || method.IsAbstract) return null;
            var type=method.DeclaringType.Name;
            var p=method.GetParameters();
            string n=method.Name;
            if(type=="Foldouts")
            {
                if(n=="DoFoldoutButton" && p.Length==3 && p[0].ParameterType==typeof(GUIContent)) return nameof(G0);
                if(!n.StartsWith("Foldout",StringComparison.Ordinal) || method.ReturnType!=typeof(bool) ||
                    p.Length<2 || p[0].ParameterType!=typeof(string) || p[1].ParameterType!=typeof(bool)) return null;
                return nameof(S0);
            }
            if(type=="TabMaterialEditor")
            {
                if(n=="HelpBoxWithButton" && p.Length==2 && p.All(a=>a.ParameterType==typeof(GUIContent))) return nameof(Help);
                if(n!="ShaderProperty" && n!="TexturePropertySingleLine") return null;
            }
            else if(type!="MGUI" || !helpers.Contains(n)) return null;
            if(n=="EnumPopup" && p.Length==5 && p[1].ParameterType==typeof(GUIContent) && p[2].ParameterType==typeof(string[])) return nameof(EnumNames);
            if(n=="PopupFloat" && p.Length==5 && p[1].ParameterType==typeof(GUIContent) && p[4].ParameterType==typeof(string[])) return nameof(Popup);
            for(int i=0;i<p.Length;i++)
            {
                if(i!=0 && i!=1 && i!=2 && i!=4) continue;
                if(p[i].ParameterType==typeof(GUIContent)) return "G"+i;
                if(p[i].ParameterType==typeof(string) && (p[i].Name=="label" || p[i].Name=="text" || p[i].Name=="message")) return "S"+i;
            }
            return null;
        }

        // The depth icon and popup use GUI.Label/Button directly. Translate the values
        // on the evaluation stack only, leaving Tips, the feature list and prefab link intact.
        private static string FeatureLine(string line)
        {
            const string bullet="• ";
            return line!=null && line.StartsWith(bullet,StringComparison.Ordinal)
                ? bullet+Text(line.Substring(bullet.Length)) : line;
        }
        private static IEnumerable<CodeInstruction> LocalizeInline(IEnumerable<CodeInstruction> instructions)
        {
            var text=AccessTools.Method(typeof(MochieAdapter),nameof(Text));
            var feature=AccessTools.Method(typeof(MochieAdapter),nameof(FeatureLine));
            var caption=AccessTools.Method(typeof(MochieAdapter),nameof(Caption));
            var concat=typeof(string).GetMethod(nameof(string.Concat),new[]{typeof(string),typeof(string)});
            foreach(var op in instructions)
            {
                yield return op;
                if(op.opcode==OpCodes.Ldsfld && op.operand is FieldInfo field &&
                    field.DeclaringType?.FullName=="Mochie.Tips" && field.FieldType==typeof(string) &&
                    (field.Name=="depthLightTip" || field.Name=="depthLightShaderNotice" || field.Name=="depthLightFeaturesNotice"))
                    yield return new CodeInstruction(OpCodes.Call,text);
                else if(op.opcode==OpCodes.Ldsfld && op.operand is FieldInfo icon && icon.FieldType==typeof(GUIContent)
                    && icon.Name=="docsIcon" && icon.DeclaringType?.FullName=="Mochie.Foldouts")
                    yield return new CodeInstruction(OpCodes.Call,caption);
                else if(op.opcode==OpCodes.Ldstr && op.operand is string label &&
                    (label=="Depth Light" || label=="Found in:" || label=="Copy" || label=="Paste" || label=="Reset"))
                    yield return new CodeInstruction(OpCodes.Call,text);
                else if(op.opcode==OpCodes.Call && concat.Equals(op.operand))
                    yield return new CodeInstruction(OpCodes.Call,feature);
            }
        }
        private static string MapDetails(string source)
        {
            if(string.IsNullOrEmpty(source)) return source;
            if(source=="No map yet") return Text(source);
            // Keep the original resolution, units and locale-specific numbers intact.
            var parts=source.Split(new[]{" · "},StringSplitOptions.None);
            const string texels=" cm texels", time="baked in ", seconds=" s";
            for(int i=0;i<parts.Length;i++)
            {
                string s=parts[i];
                if(s.EndsWith(texels,StringComparison.Ordinal))
                    parts[i]=Text("{0} cm texels").Replace("{0}",s.Substring(0,s.Length-texels.Length));
                else if(s.StartsWith(time,StringComparison.Ordinal) && s.EndsWith(seconds,StringComparison.Ordinal) &&
                    s.Length>time.Length+seconds.Length)
                    parts[i]=Text("baked in {0} s").Replace("{0}",s.Substring(time.Length,s.Length-time.Length-seconds.Length));
            }
            return string.Join(" · ",parts);
        }
        // Patch reads during drawing. Never change Auto Bake's Undo label, the water
        // material names, the state enum, the bake jobs or the asset ping target.
        private static IEnumerable<CodeInstruction> LocalizeWater(IEnumerable<CodeInstruction> instructions)
        {
            var text=AccessTools.Method(typeof(MochieAdapter),nameof(Text));
            var caption=AccessTools.Method(typeof(MochieAdapter),nameof(Caption));
            var details=AccessTools.Method(typeof(MochieAdapter),nameof(MapDetails));
            foreach(var op in instructions)
            {
                yield return op;
                if(op.opcode==OpCodes.Ldsfld && op.operand is FieldInfo button &&
                    button.DeclaringType?.FullName=="Mochie.WaterMaps" && button.FieldType==typeof(GUIContent) &&
                    (button.Name=="autoRebakeLabel" || button.Name=="bakeLabel" || button.Name=="clearLabel"))
                    yield return new CodeInstruction(OpCodes.Call,caption);
                else if(op.opcode==OpCodes.Ldstr && op.operand is string s &&
                    (s=="What the baked maps hold" || s=="Baked Maps" || s=="None"))
                    yield return new CodeInstruction(OpCodes.Call,text);
                else if(op.opcode==OpCodes.Ldfld && op.operand is FieldInfo map && map.FieldType==typeof(string) &&
                    map.DeclaringType?.FullName=="Mochie.WaterMaps+Map" &&
                    (map.Name=="name" || map.Name=="state" || map.Name=="details"))
                    yield return new CodeInstruction(OpCodes.Call,map.Name=="details" ? details : text);
            }
        }
        private static void PatchWater(Assembly assembly)
        {
            var maps=assembly.GetType("Mochie.WaterMaps");
            PatchInline(maps,"DrawHeader",new[]{typeof(Rect),typeof(Material[])},nameof(LocalizeWater));
            PatchInline(maps?.GetNestedType("InfoPopup",BindingFlags.Public|BindingFlags.NonPublic),
                "OnGUI",new[]{typeof(Rect)},nameof(LocalizeWater));
            PatchInline(assembly.GetType("Mochie.WaterGUI"),"DrawMapSize",
                new[]{typeof(MaterialProperty),typeof(GUIContent),typeof(GUIContent[]),typeof(int[])},null,nameof(G1));
            PatchInline(assembly.GetType("Mochie.WetnessMap"),"DrawWaterField",
                new[]{typeof(Material[]),typeof(GUIContent)},nameof(LocalizeWater),nameof(G1));
        }
        // Unity caches enum drawers. Only return a translated array to Mochie's own
        // material inspectors, without changing the cached labels, values or selection.
        private static GUIContent[] EnumLabels(GUIContent[] options,MaterialEditor editor)
        {
            if(options==null || editor==null || shaderEditors==null || editor.customShaderGUI?.GetType().Assembly!=shaderEditors)
                return options;
            var targets=editor.targets;
            if(targets==null || targets.Length==0) return options;
            foreach(var target in targets)
                if(!(target is Material m) || !m || !m.shader || !m.shader.name.StartsWith("Mochie/",StringComparison.Ordinal))
                    return options;
            GUIContent[] translated=null;
            for(int i=0;i<options.Length;i++)
            {
                var item=Caption(options[i]);
                if(ReferenceEquals(item,options[i])) continue;
                if(translated==null) translated=(GUIContent[])options.Clone();
                translated[i]=item;
            }
            return translated??options;
        }
        private static IEnumerable<CodeInstruction> LocalizeEnums(IEnumerable<CodeInstruction> instructions)
        {
            var labels=AccessTools.Method(typeof(MochieAdapter),nameof(EnumLabels));
            foreach(var op in instructions)
            {
                yield return op;
                if(op.opcode!=OpCodes.Ldfld || !(op.operand is FieldInfo f) ||
                    f.Name!="names" || f.FieldType!=typeof(GUIContent[]) || f.DeclaringType?.FullName!="UnityEditor.MaterialEnumDrawer") continue;
                yield return new CodeInstruction(OpCodes.Ldarg_S,(byte)4);
                yield return new CodeInstruction(OpCodes.Call,labels);
            }
        }
        private static void PatchInline(Type type,string methodName,Type[] parameters,string patch=nameof(LocalizeInline),string prefix=null)
        {
            try
            {
                const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly;
                var method=type?.GetMethod(methodName,flags,null,parameters,null);
                if(method==null || (patch==nameof(LocalizeEnums) && method.IsStatic))
                { notes.Add("未找到兼容的 "+type?.Name+"."+methodName+"，已跳过。"); return; }
                Harmony.Patch(method,prefix:prefix==null?null:new HarmonyMethod(typeof(MochieAdapter),prefix),
                    transpiler:patch==null?null:new HarmonyMethod(typeof(MochieAdapter),patch));
                Hooks++;
            }
            catch(Exception ex) { notes.Add(type?.Name+"."+methodName+" 已跳过。"+ex.GetBaseException().Message); }
        }
        internal static void Start()
        {
            Stop();
            notes.Clear();
            foreach(var name in new[]{"TabMaterialEditor","Foldouts","MGUI"})
            {
                var type=Type.GetType("Mochie."+name+", Mochie.Editor",false);
                if(type==null) { notes.Add(name+" 不存在，已跳过。"); continue; }
                if(name=="MGUI")
                {
                    shaderEditors=type.Assembly;
                    PatchWater(shaderEditors);
                    PatchInline(type,"DrawDepthLightButton",new[]{typeof(Rect),typeof(List<string>)});
                    PatchInline(type.GetNestedType("DepthLightPopup",BindingFlags.NonPublic|BindingFlags.Public),"OnGUI",new[]{typeof(Rect)});
                    var toggles=shaderEditors.GetType("Mochie.Toggles");
                    if(toggles!=null) PatchInline(shaderEditors.GetType("Mochie.TabClipboard"),"ShowMenu",new[]{toggles,typeof(int),typeof(Material),typeof(string)});
                    var drawer=typeof(MaterialEditor).Assembly.GetType("UnityEditor.MaterialEnumDrawer");
                    PatchInline(drawer,"OnGUI",new[]{typeof(Rect),typeof(MaterialProperty),typeof(GUIContent),typeof(MaterialEditor)},nameof(LocalizeEnums));
                }
                if(name=="Foldouts") PatchInline(type,"DoDocsButton",new[]{typeof(Rect)});
                foreach(var method in type.GetMethods(BindingFlags.Public|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly))
                {
                    var prefix=PrefixFor(method);
                    if(prefix==null) continue;
                    try
                    {
                        Harmony.Patch(method,prefix:new HarmonyMethod(typeof(MochieAdapter),prefix));
                        Hooks++;
                    }
                    catch(Exception ex) { notes.Add(name+"."+method.Name+" 已跳过。"+ex.GetBaseException().Message); }
                }
            }
        }
        internal static void Stop()
        {
            if(Hooks>0) Harmony.UnpatchAll(Owner);
            Hooks=0;
            shaderEditors=null;
        }
    }
}
