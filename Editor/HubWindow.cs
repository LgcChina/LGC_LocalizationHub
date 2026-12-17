using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;

namespace LgcChina.LocalizationHub
{
    public sealed class HubWindow : EditorWindow
    {
        private Vector2 scroll;
        private int tab;
        private string query="", open;
        private GUIStyle heading, muted, card;
        private bool downloading;
        private int lastCount;
        private void OnInspectorUpdate()
        {
            if(lastCount!=LocalizationTool.All.Length)
            {
                lastCount=LocalizationTool.All.Length;
                Repaint();
            }
            if(downloading || PatchFeed.Busy) Repaint();
            downloading=PatchFeed.Busy;
        }
        private void OnEnable()
        {
            titleContent=new GUIContent("LGC 汉化中心");
            minSize=new Vector2(510,390);
        }
        private void OnGUI()
        {
            if(heading==null)
            {
                heading=new GUIStyle(EditorStyles.boldLabel){fontSize=17};
                muted=new GUIStyle(EditorStyles.miniLabel){wordWrap=true};
                card=new GUIStyle(EditorStyles.helpBox){padding=new RectOffset(12,12,9,10),margin=new RectOffset(3,3,4,4)};
            }
            GUILayout.Space(10);
            using(new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12);
                GUILayout.Label("LGC 汉化中心",heading,GUILayout.Height(26),GUILayout.Width(132));
                GUILayout.Label("v"+LocalizationTool.Version,EditorStyles.centeredGreyMiniLabel,GUILayout.Width(50),GUILayout.Height(25));
                GUILayout.FlexibleSpace();
                using(new EditorGUI.DisabledScope(PatchFeed.Busy && !PatchFeed.Checking))
                    if(GUILayout.Button(PatchFeed.Checking?"取消检查":"刷新补丁列表",GUILayout.Width(106),GUILayout.Height(23)))
                    {
                        if(PatchFeed.Checking) EditorApplication.delayCall+=PatchFeed.Cancel;
                        else EditorApplication.delayCall+=PatchFeed.Check;
                    }
                if(GUILayout.Button("检测本机",GUILayout.Width(82),GUILayout.Height(23)))
                    EditorApplication.delayCall+=LocalizationTool.Detect;
                GUILayout.Space(12);
            }
            var all=LocalizationTool.All;
            if(!string.IsNullOrEmpty(PatchFeed.Message))
                EditorGUILayout.HelpBox(PatchFeed.Message,PatchFeed.Failed?MessageType.Warning:MessageType.Info);
            using(new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12);
                GUILayout.Label($"已检测 {all.Count(x=>x.Detected)} 个目标     已安装 {all.Count(x=>x.Installed)} 个补丁     已启用 {all.Count(x=>x.Active)} 个",muted);
                GUILayout.Space(12);
            }
            GUILayout.Space(8);
            using(new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12);
                tab=GUILayout.Toolbar(tab,new[]{"全部","着色器","工具","已安装"},GUILayout.Width(261));
                GUILayout.Space(12);
                query=EditorGUILayout.TextField(query??"",EditorStyles.toolbarSearchField);
                GUILayout.Space(12);
            }
            GUILayout.Space(5);
            using(var view=new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll=view.scrollPosition;
                using(new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(8);
                    using(new EditorGUILayout.VerticalScope())
                    {
                        var visible=0;
                        foreach(var m in all)
                        {
                            if((tab==1 && m.Kind!="着色器") || (tab==2 && m.Kind!="工具") || (tab==3 && !m.Installed)) continue;
                            if((m.Name+" "+m.Id+" "+m.Description).IndexOf(query.Trim(),StringComparison.OrdinalIgnoreCase)<0) continue;
                            Draw(m); visible++;
                        }
                        if(visible==0) EditorGUILayout.HelpBox("没有符合条件的补丁。可切换到「全部」或清空搜索。",MessageType.Info);
                    }
                    GUILayout.Space(8);
                }
            }
            GUILayout.Space(3);
            using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Space(6);
                GUILayout.Label(PatchFeed.Previewing?"本地预览中 · 刷新返回线上":"仅翻译界面，需另装原插件。",EditorStyles.miniLabel);
                using(new EditorGUI.DisabledScope(PatchFeed.Busy))
                    if(GUILayout.Button(new GUIContent("本地预览","维护者使用。打开生成的本地 index.json 来测试补丁。"),EditorStyles.toolbarButton))
                    {
                        var index=EditorUtility.OpenFilePanel("选择生成的补丁目录 index.json","","json");
                        if(!string.IsNullOrEmpty(index)) EditorApplication.delayCall+=()=>PatchFeed.Preview(index);
                    }
                GUILayout.FlexibleSpace();
                if(GUILayout.Button("AI 接入指南",EditorStyles.toolbarButton))
                {
                    var guide=Path.Combine(HubStorage.PackageRoot(),"AI_LOCALIZATION.md");
                    if(File.Exists(guide)) EditorUtility.RevealInFinder(guide);
                    else ShowNotification(new GUIContent("未找到 AI_LOCALIZATION.md，请完整安装汉化中心。"));
                }
                if(GUILayout.Button("词典目录",EditorStyles.toolbarButton))
                {
                    Directory.CreateDirectory(HubStorage.Root);
                    EditorUtility.RevealInFinder(HubStorage.Root);
                }
            }
        }
        private void Draw(HubModule m)
        {
            bool installed=m.Installed,active=m.Active;
            string state=m.Conflict ? "旧版冲突" : !installed ? "未安装" : !m.Enabled ? "已停用" :
                !m.Detected ? "等待原插件" : active ? "已启用" : "未接入";
            using(new EditorGUILayout.VerticalScope(card))
            {
                using(new EditorGUILayout.HorizontalScope())
                {
                    var rect=GUILayoutUtility.GetRect(4,17,GUILayout.Width(4));
                    EditorGUI.DrawRect(rect,active ? new Color(.18f,.72f,.56f) : new Color(.39f,.52f,.68f));
                    GUILayout.Space(4);
                    GUILayout.Label(m.Name,EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(m.Kind+"  /  "+state,EditorStyles.miniLabel);
                }
                GUILayout.Space(3);
                GUILayout.Label(m.Description,EditorStyles.wordWrappedLabel);
                GUILayout.Space(5);
                using(new EditorGUILayout.HorizontalScope())
                {
                    var target=m.Detected ? "原版 "+(m.TargetVersion??"已检测") :
                        m.Dynamic && !installed && m.Target=="assets" ? "安装后检测" : "未检测到原插件";
                    var source=m.Online ? (m.Dynamic ? "通用补丁 " : "在线 ")+(installed ? m.InstalledVersion??"本地版" : m.Available.version) : "内置";
                    if(installed) source+=" · "+m.Count+" 条";
                    GUILayout.Label(target+"    ·    "+source,muted,GUILayout.Height(22));
                    GUILayout.FlexibleSpace();
                    if(GUILayout.Button(open==m.Id?"收起":"详情",GUILayout.Width(56),GUILayout.Height(22)))
                        open=open==m.Id?null:m.Id;
                    if(PatchFeed.Pending==m)
                    {
                        if(GUILayout.Button("取消下载",GUILayout.Width(94),GUILayout.Height(22))) EditorApplication.delayCall+=PatchFeed.Cancel;
                    }
                    else using(new EditorGUI.DisabledScope(m.Conflict || (!installed && m.Online && PatchFeed.Busy)))
                        if(GUILayout.Button(!installed ? m.Online ? PatchFeed.Previewing ? "本地安装" : "下载并安装" : "安装并启用" : m.Enabled ? "停用" : "启用",
                            GUILayout.Width(94),GUILayout.Height(22)))
                            Later(m,()=>{ if(installed) m.SetEnabled(!m.Enabled);
                                else if(m.Online) PatchFeed.Download(m); else m.InstallBuiltIn(); });
                }
                if(PatchFeed.Pending==m)
                    EditorGUI.ProgressBar(GUILayoutUtility.GetRect(1,17),PatchFeed.Progress,"正在下载并校验词典");
                else if(m.HasUpdate && !m.Conflict && m.CanDownload)
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(m.InstalledVersion==null ? "可合并官方词典，保留已有译文" : "可更新至 "+m.Available.version,muted);
                        using(new EditorGUI.DisabledScope(PatchFeed.Busy))
                            if(GUILayout.Button(PatchFeed.Previewing?"本地更新":"更新补丁",GUILayout.Width(94))) Later(m,()=>PatchFeed.Download(m));
                    }
                if(!m.Listed) EditorGUILayout.HelpBox("当前目录未收录此补丁，已保留本地版本。",MessageType.Info);
                if(m.Conflict) EditorGUILayout.HelpBox(m.Id=="mochie" ? "检测到旧版整包，请先备份并迁移到官方 Mochie。" :
                    "旧版 MA/Fury 中文拓展正在管理这些模块。请先备份自定义词典，再移除旧拓展。",MessageType.Warning);
                if(!string.IsNullOrEmpty(m.Error)) EditorGUILayout.HelpBox(m.Error,MessageType.Warning);
                else if(m.Enabled && m.Detected && !active && !m.Conflict) EditorGUILayout.HelpBox(m.Status(),MessageType.Warning);
                else if(!string.IsNullOrEmpty(m.Note)) GUILayout.Label(m.Note,muted);
                if(open==m.Id) DrawDetails(m);
            }
        }
        private static void Later(HubModule m,Action operation)
        {
            EditorApplication.delayCall+=()=>{
                try { m.Error=m.Note=null; operation(); }
                catch(Exception ex) { m.Error=ex.GetBaseException().Message; }
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            };
        }
        private void DrawDetails(HubModule m)
        {
            GUILayout.Space(6);
            GUILayout.Label(m.Target+"    ·    "+(m.Online?(PatchFeed.Previewing?"本地预览 ":"在线补丁 ")+m.Available.version:"内置词典"),muted);
            if(m.CanDownload && !m.Conflict)
            {
                using(new EditorGUI.DisabledScope(PatchFeed.Busy))
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button("导入离线词典"))
                    {
                        var path=EditorUtility.OpenFilePanel("选择 "+m.Name+" 官方词典","","json");
                        if(!string.IsNullOrEmpty(path)) Later(m,()=>{
                            if(new FileInfo(path).Length!=m.Available.bytes)
                                throw new InvalidDataException("文件大小不匹配，请选择当前在线版本的原始 JSON。");
                            m.InstallOnline(m.Available,File.ReadAllBytes(path));
                        });
                    }
                    if(m.Installed && !m.HasUpdate && GUILayout.Button(PatchFeed.Previewing?"重新本地安装":"重新下载并合并"))
                        Later(m,()=>PatchFeed.Download(m));
                }
                GUILayout.Label("校验原始 JSON，已有自定义译文将保留。",muted);
            }
            if(m.Dynamic && m.Installed && !m.Active && !string.IsNullOrEmpty(m.Details()))
                GUILayout.Label(m.Details(),muted);
            if(m.Active)
            {
                GUILayout.Label(m.Status(),EditorStyles.wordWrappedLabel);
                if(!string.IsNullOrEmpty(m.Details())) GUILayout.Label(m.Details(),muted);
                if(m.HasTitles!=null && EditorGUILayout.ToggleLeft("显示中文组件标题",m.HasTitles())!=m.HasTitles())
                    Later(m,m.ToggleTitles);
            }
            if(m.Installed)
            {
                using(new EditorGUI.DisabledScope(PatchFeed.Pending==m))
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button("定位词典")) EditorUtility.RevealInFinder(m.PathName);
                    if(GUILayout.Button("重载词典")) Later(m,m.Sync);
                    if(!m.Online && GUILayout.Button("恢复内置词典") && EditorUtility.DisplayDialog("重新安装词典","当前改动会备份到同目录的 .bak 文件，并替换更早的备份。","继续","取消"))
                        Later(m,m.InstallBuiltIn);
                    if(GUILayout.Button("卸载") && EditorUtility.DisplayDialog("卸载 "+m.Name+" 汉化","仅移除本工具的词典，保留最近一次 .bak 备份。原插件不受影响。","卸载","取消"))
                        Later(m,()=>{ m.Remove(); OnlineCatalog.ForgetUnlisted(m); });
                }
            }
            if(m.Catalog!=null && m.Active)
            {
                GUILayout.Space(5);
                m.Catalog.Collect=EditorGUILayout.ToggleLeft("本次会话收集未翻译的英文标签（仅保存在内存）",m.Catalog.Collect);
                using(new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("待检查 "+m.Catalog.MissingCount+" 条",muted);
                    if(GUILayout.Button("导出 JSON",GUILayout.Width(100)))
                    {
                        var path=EditorUtility.SaveFilePanel("导出待检查标签",HubStorage.Root,m.Id+".missing","json");
                        if(!string.IsNullOrEmpty(path)) Later(m,()=>m.Catalog.Export(path));
                    }
                    if(GUILayout.Button("清空",GUILayout.Width(60))) m.Catalog.ClearMissing();
                }
            }
        }
    }
}
