using System;
using System.Linq;
using UnityEditor;

namespace LgcChina.LocalizationHub
{
    internal static class BakeryAdapter
    {
        internal static readonly UiCatalog Catalog=new UiCatalog("bakery"){Format=Dynamic};
        private static readonly ScopedImGui Ui=new ScopedImGui("bakery",Catalog,new[]{
            "ftRenderLightmap+SettingsMode","ftRenderLightmap+RenderMode","ftRenderLightmap+RenderDirMode",
            "ftRenderLightmap+LightProbeMode","ftGlobalStorage+AtlasPacker","ftGlobalStorage+Unwrapper",
            "ftGlobalStorage+DenoiserType","BakeryLightmapGroup+ftLMGroupMode","BakeryLightmapGroup+RenderMode",
            "BakeryLightmapGroup+RenderDirMode","BakeryLightmapGroup+AtlasPacker","BakeryLightmapGroup+HoleFilling",
            "BakeryPointLight+ftLightProjectionMode","BakeryPointLight+Direction","BakerySector+CaptureMode"
        },new[]{
            "BakeryLightmapGroup.mode","BakeryLightmapGroup.renderMode","BakeryLightmapGroup.renderDirMode",
            "BakeryLightmapGroup.atlasPacker","BakeryLightmapGroup.holeFilling","BakeryPointLight.projMode",
            "BakeryPointLight.directionMode","BakerySector.captureMode"
        });
        internal static bool IsApplied=>Ui.Applied;
        internal static string Status=>Ui.Status;
        internal static string Details=>Ui.Details;
        private static Type Window()
        {
            var t=Type.GetType("ftRenderLightmap, BakeryEditorAssembly",false) ??
                TypeCache.GetTypesDerivedFrom<EditorWindow>().FirstOrDefault(x=>x.FullName=="ftRenderLightmap");
            return t!=null && typeof(EditorWindow).IsAssignableFrom(t) && t.Assembly.GetType("ftBuildGraphics")!=null &&
                t.GetNestedType("SettingsMode")!=null ? t : null;
        }
        internal static bool Detect()=>Window()!=null;
        internal static void Start()
        {
            Stop();
            var type=Window();
            if(type==null) return;
            var assembly=type.Assembly;
            foreach(var w in new[]{"ftRenderLightmap","ftAtlasPreview","ftClearMenu","ftShaderTweaks","ftUpdater"})
                Ui.Attach(assembly,w,"OnGUI");
            Ui.Attach(assembly,"ftRenderLightmap","TestNeedsBenchmark");
            Ui.Attach(assembly,"ftRenderLightmap","TestSystemSpecs");
            Ui.Attach(assembly,"ftSaveSettingsMenu","SaveSettings");
            Ui.Attach(assembly,"ftSaveSettingsMenu","LoadSettings");
            Ui.Attach(assembly,"ftClearCache","ClearCache");
            Ui.Attach(assembly,"ftRestorePaddingMenu","RestorePadding");
            Ui.Attach(assembly,"ftSettingsProvider","GUIHandler",typeof(string));
            foreach(var inspector in new[]{"ftDirectLightInspector","ftPointLightInspector","ftSkyLightInspector",
                "ftLightMeshInspector","ftLMGroupInspector","ftLMGroupSelectorInspector","ftLightmappedPrefabInspector",
                "ftLightmapsStorageInspector","BakerySectorInspector","BakeryVolumeInspector","ftExtendLightmapParameters"})
                Ui.Attach(assembly,inspector,"OnInspectorGUI");
        }
        internal static void Stop()=>Ui.Stop();

        private static readonly string[] Prefixes={"Temp path:\n","Baked texture: ","Cubemap angles: ","Min: ","Max: ",
            "Downloading: ","Error: ","Real-time light doesn't match lightmap: ","Area light doesn't match lightmap: ",
            "Skylight doesn't match skybox: "};
        // Dynamic paths, names and numbers are kept verbatim and never submitted as missing keys.
        private static readonly string[] Templates={
            "Version {0}. Click to go to Bakery Wiki","Clear cache from '{0}'?",
            "Can't find Unity include at path: \n{0}.","Server: Busy ({0})","Failed to get data from server ({0})"
        };
        private const string TempMissing="Chosen temp path cannot be found:\n\n";
        private const string DefaultPrompt="\n\nYou can cancel and set a different path in Advanced Settings or just use the default one:\n\n";
        private static string ServerLine(string line)
        {
            const string scene="Scene: ", download="Downloading: ";
            if(line.StartsWith(scene,StringComparison.Ordinal)) return Catalog.Lookup(scene)+line.Substring(scene.Length);
            if(line.StartsWith(download,StringComparison.Ordinal)) return Catalog.Lookup(download)+line.Substring(download.Length);
            return Catalog.Lookup(line);
        }
        private static string Dynamic(string s)
        {
            if(s.Length<2 || (s[0]>='0' && s[0]<='9')) return null;
            const string last="Last bake: ", maps=" maps require special shader", atlas="Showing atlas ";
            if(s.StartsWith(last,StringComparison.Ordinal))
                return Catalog.Lookup(last+"{0}").Replace("{0}",s.Substring(last.Length)
                    .Replace("h ",":").Replace("m ",":").TrimEnd('s'));
            if(s.EndsWith(maps,StringComparison.Ordinal))
                return Catalog.Lookup("{0}"+maps).Replace("{0}",Catalog.Lookup(s.Substring(0,s.Length-maps.Length)));
            if(s.StartsWith(atlas,StringComparison.Ordinal))
            {
                int split=s.IndexOf(" of ",atlas.Length,StringComparison.Ordinal);
                if(split>0) return Catalog.Lookup("Showing atlas {0} of {1}").Replace("{0}",s.Substring(atlas.Length,split-atlas.Length)).Replace("{1}",s.Substring(split+4));
            }
            const string resolution="Resolution: ", marker=" (atlas: ";
            if(s.StartsWith(resolution,StringComparison.Ordinal))
            {
                int split=s.IndexOf(marker,StringComparison.Ordinal);
                if(split>0 && s.EndsWith(")",StringComparison.Ordinal))
                    return Catalog.Lookup("Resolution: {0} (atlas: {1})").Replace("{0}",s.Substring(resolution.Length,split-resolution.Length))
                        .Replace("{1}",Catalog.Lookup(s.Substring(split+marker.Length,s.Length-split-marker.Length-1)));
                return Catalog.Lookup(resolution)+Catalog.Lookup(s.Substring(resolution.Length));
            }
            if(s.StartsWith(TempMissing,StringComparison.Ordinal) && s.EndsWith("\n",StringComparison.Ordinal))
            {
                int split=s.IndexOf(DefaultPrompt,StringComparison.Ordinal);
                if(split>=TempMissing.Length && split+DefaultPrompt.Length<s.Length)
                    return Catalog.Lookup(TempMissing+"{0}"+DefaultPrompt+"{1}\n")
                        .Replace("{0}",s.Substring(TempMissing.Length,split-TempMissing.Length))
                        .Replace("{1}",s.Substring(split+DefaultPrompt.Length,s.Length-split-DefaultPrompt.Length-1));
            }
            if((s.StartsWith("Server",StringComparison.Ordinal)||s.StartsWith("Connecting",StringComparison.Ordinal)||
                s.StartsWith("Failed to get data",StringComparison.Ordinal))&&(s.Contains("\nScene: ")||s.Contains("\nDownloading: ")))
            {
                var lines=s.Split('\n');
                lines[0]=Catalog.Text(lines[0]);
                for(int i=1;i<lines.Length;i++) lines[i]=ServerLine(lines[i]);
                return string.Join("\n",lines);
            }
            foreach(var key in Templates)
            {
                if(s[0]!=key[0] || s.Length<key.Length-3) continue;
                int start=key.IndexOf("{0}",StringComparison.Ordinal);
                int length=s.Length-key.Length+3;
                if(string.CompareOrdinal(s,0,key,0,start)==0 &&
                   string.CompareOrdinal(s,start+length,key,start+3,key.Length-start-3)==0)
                    return Catalog.Lookup(key).Replace("{0}",s.Substring(start,length));
            }
            if(s.StartsWith("VRAM: ",StringComparison.Ordinal))
                return Catalog.Lookup("VRAM: ")+s.Substring(6).Replace("(compressed color)",Catalog.Lookup("(compressed color)"))
                    .Replace("(color)",Catalog.Lookup("(color)")).Replace(" MB (mask)",Catalog.Lookup(" MB (mask)"));
            foreach(var prefix in Prefixes)
            {
                if(!s.StartsWith(prefix,StringComparison.Ordinal)) continue;
                var suffix=s.Substring(prefix.Length);
                return Catalog.Lookup(prefix)+(prefix.Contains("doesn't match")?Catalog.Lookup(suffix):suffix);
            }
            return null;
        }
    }
}
