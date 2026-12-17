using System;
using UnityEditor;
using UnityEngine;
using MA=LgcChina.LocalizationHub.ModularAvatar.MaLocalization;
using Fury=LgcChina.LocalizationHub.Vrcfury.VrcfuryLocalization;
using SDK=LgcChina.LocalizationHub.VrcSdk.VrcSdkLocalization;

namespace LgcChina.LocalizationHub
{
    [InitializeOnLoad]
    internal static class LocalizationTool
    {
        internal const string Version="0.5.0";
        internal const string PackageName="com.lgcchina.localization-hub";
        internal static readonly HubModule[] Registered =
        {
            new HubModule("mochie","Mochie Shaders","着色器","材质面板、下拉选项、悬停提示、深度光源与水体烘焙界面","com.mochie.shaders",
                MochieAdapter.Start,MochieAdapter.Stop,MochieAdapter.Catalog.Read,()=>MochieAdapter.IsApplied,()=>MochieAdapter.Status,()=>MochieAdapter.Details,
                catalog:MochieAdapter.Catalog,online:true),
            new HubModule("bakery","Bakery GPU Lightmapper","工具","烘焙窗口、光源、光照贴图组、分区、体积和项目设置","Bakery · ftRenderLightmap",
                BakeryAdapter.Start,BakeryAdapter.Stop,BakeryAdapter.Catalog.Read,()=>BakeryAdapter.IsApplied,()=>BakeryAdapter.Status,()=>BakeryAdapter.Details,
                catalog:BakeryAdapter.Catalog,detect:BakeryAdapter.Detect,online:true),
            new HubModule("ma","Modular Avatar","工具","组件标题、参数、提示和菜单","nadena.dev.modular-avatar",
                MA.Initialize,MA.SetOff,()=>ModularAvatar.TranslationCatalog.Load(true),()=>MA.IsApplied,()=>MA.Status,()=>MA.Details,
                ()=>MA.TitleTranslationEnabled,MA.ToggleTitleTranslations),
            new HubModule("vrcfury","VRCFury","工具","组件、动作、SPS、选项和提示","com.vrcfury.vrcfury",
                Fury.Initialize,Fury.SetOff,()=>Vrcfury.TranslationCatalog.Load(true),()=>Fury.IsApplied,()=>Fury.Status,()=>Fury.Details,
                ()=>Fury.TitleTranslationEnabled,Fury.ToggleTitleTranslations),
            new HubModule("vrcsdk","VRChat SDK","工具","人物和世界组件、登录、设置与上传界面","com.vrchat.base",
                SDK.Initialize,SDK.SetOff,()=>VrcSdk.TranslationCatalog.Load(true),()=>SDK.IsApplied,()=>SDK.Status,()=>SDK.Details,
                ()=>SDK.TitleTranslationEnabled,SDK.ToggleTitleTranslations)
        };
        internal static HubModule[] All=Registered;
        static LocalizationTool()
        {
            EditorApplication.delayCall+=Initialize;
            AssemblyReloadEvents.beforeAssemblyReload+=Restore;
            EditorApplication.quitting+=Restore;
        }
        private static void Initialize()
        {
            try { OnlineCatalog.Restore(); }
            catch(Exception ex) { Debug.LogWarning("[LGC 汉化中心] 读取目录失败，请刷新补丁。"+ex.Message); }
            Detect();
        }
        internal static void Detect()
        {
            var packages=UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
            foreach(var m in All)
            {
                try { m.Detect(packages); m.Sync(); }
                catch(Exception ex) { m.Error=ex.GetBaseException().Message; }
            }
        }
        private static void Restore()
        {
            PatchFeed.Cancel();
            foreach(var m in All)
                try { if(m.IsActive()) m.Stop(); } catch(Exception ex){ Debug.LogWarning("[LGC 汉化中心] "+ex.Message); }
        }
    }
}
