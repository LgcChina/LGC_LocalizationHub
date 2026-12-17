using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor.PackageManager;
using UnityEngine;

namespace LgcChina.LocalizationHub
{
    internal static class OnlineCatalog
    {
        // 0.4 clients skip new IDs in the same schema. Keep the compact index within their limit.
        internal const int Limit=96*1024;
        [Serializable] private sealed class Index { public int schema=0; public PatchInfo[] patches=null; }
        private static readonly Regex Device=new Regex(@"\A(?:con|prn|aux|nul|com[1-9]|lpt[1-9])\z");
        private static string Cache=>Path.Combine(HubStorage.Root,"catalog-v1.json");
        private static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        internal static void ValidateCard(PatchInfo p)
        {
            bool Caption(string s,int max)=>!string.IsNullOrWhiteSpace(s) && s.Length<=max &&
                !s.Any(c=>char.IsControl(c)||c=='<'||c=='>');
            if(p==null || !p.Compatible(p.id) || new Version(p.minHub)<new Version(0,5,0) ||
                !Regex.IsMatch(p.id,@"\A[a-z][a-z0-9_-]{1,47}\z") || Device.IsMatch(p.id) ||
                LocalizationTool.Registered.Any(m=>m.Id==p.id) || p.adapter!="ui-v1" ||
                !Caption(p.name,60) || !Caption(p.description,180) || (p.kind!="工具" && p.kind!="着色器") ||
                !Regex.IsMatch(p.package??"", @"\A(?:[a-z0-9_-]+\.)+[a-z0-9_-]+\z|\Aassets\z") ||
                p.package.Length>128 || p.package==LocalizationTool.PackageName)
                throw new InvalidDataException("不支持的补丁或卡片信息不完整。");
        }
        private static HubModule Create(PatchInfo p,PackageInfo[] packages)
        {
            ValidateCard(p);
            var words=new UiCatalog(p.id);
            var a=new OnlineAdapter(p.id,words);
            var m=new HubModule(p.id,p.name,p.kind,p.description,p.package,a.Start,a.Stop,words.Read,
                ()=>a.Active,()=>a.Status,()=>a.Details,catalog:words,online:true,adapter:a,initial:p);
            m.Detect(packages);
            return m;
        }
        private static void CheckVersion(PatchInfo before,PatchInfo next)
        {
            if(before.version==next.version && (before.sha256!=next.sha256 || before.bytes!=next.bytes ||
               before.minHub!=next.minHub || (before.adapter??"")!=(next.adapter??"") || next.adapter=="ui-v1" && (before.package!=next.package ||
               before.name!=next.name || before.kind!=next.kind || before.description!=next.description)))
                throw new InvalidDataException(next.id+" 同版本的内容或配置不同，已拒绝本次刷新。");
        }
        private static void Update(HubModule m,PatchInfo p)
        {
            m.Available=p;
            m.Listed=true;
            if(!m.Dynamic) return;
            m.Name=p.name; m.Kind=p.kind; m.Description=p.description; m.Target=p.package;
        }
        internal static void ForgetUnlisted(HubModule module)
        {
            if(module.Dynamic && !module.Listed && !module.Installed)
                LocalizationTool.All=LocalizationTool.All.Where(m=>m!=module).ToArray();
        }
        internal static string Apply(byte[] data,bool save,bool preview=false)
        {
            if(data==null || data.Length==0 || data.Length>Limit) throw new InvalidDataException("索引为空或过大。");
            var index=JsonUtility.FromJson<Index>(Utf8.GetString(data).TrimStart('\uFEFF'));
            if(index==null || index.schema!=1 || index.patches==null || index.patches.Length>256)
                throw new InvalidDataException("不支持的补丁索引。");
            var plan=new Dictionary<HubModule,PatchInfo>();
            var seen=new HashSet<string>(StringComparer.Ordinal);
            var additions=new List<HubModule>();
            PackageInfo[] packages=null;
            int incompatible=0;
            foreach(var entry in index.patches)
            {
                var p=entry;
                if(p==null || !seen.Add(p.id)) throw new InvalidDataException("索引包含空项或重复模块。");
                var m=LocalizationTool.All.FirstOrDefault(x=>x.Id==p.id);
                if(m!=null && !m.Online) throw new InvalidDataException("在线补丁与内置模块重名。");
                if(!p.Compatible(p.id)) { incompatible++; continue; }
                if(m==null || m.Dynamic)
                {
                    ValidateCard(p);
                    if(m==null) { m=Create(p,packages??=PackageInfo.GetAllRegisteredPackages()); additions.Add(m); }
                }
                else if(!string.IsNullOrEmpty(p.adapter)) throw new InvalidDataException("专用模块不能更换适配器。");
                var previous=m.Published;
                if(previous!=null) CheckVersion(previous,p);
                if(previous!=null && new Version(p.version)<new Version(previous.version))
                {
                    if(preview) throw new InvalidDataException(p.id+" 低于已发布版本，请同步最新目录。");
                    p = previous;
                }
                plan.Add(m,p);
            }
            if(LocalizationTool.Registered.Any(m=>m.Online && !seen.Contains(m.Id)))
                throw new InvalidDataException("索引缺少当前版本所需的补丁。");
            var keep=LocalizationTool.All.Where(m=>!m.Dynamic || m.Installed || plan.ContainsKey(m)).Concat(additions).ToArray();
            if(save)
            {
                var snapshot=new Index{schema=1,patches=keep.Where(m=>m.Online && (!m.Dynamic||plan.ContainsKey(m)))
                    .Select(m=>plan.TryGetValue(m,out var item)?item:m.Published).ToArray()};
                var raw=Utf8.GetBytes(JsonUtility.ToJson(snapshot));
                if(raw.Length>Limit) throw new InvalidDataException("补丁目录过大。");
                HubStorage.Write(Cache,raw);
            }
            foreach(var m in keep)
            {
                if(plan.TryGetValue(m,out var info))
                {
                    Update(m,info);
                    if(!preview) m.Published=info;
                }
                else if(m.Dynamic) m.Listed=false;
                else if(m.Online) Update(m,m.Published);
            }
            LocalizationTool.All=keep;
            int count=keep.Count(m=>m.Listed && m.HasUpdate);
            return (additions.Count>0 ? "发现 "+additions.Count+" 个新补丁。":"补丁列表已刷新。")+
                (count==0 ? "暂无可用更新。":count+" 个补丁可更新。")+
                (incompatible==0 ? "" : " 另有 "+incompatible+" 个补丁需要升级汉化中心。");
        }
        internal static void Restore()
        {
            if(File.Exists(Cache))
                try
                {
                    if(new FileInfo(Cache).Length>Limit) throw new InvalidDataException("缓存过大。");
                    Apply(File.ReadAllBytes(Cache),false);
                }
                catch(Exception ex) { Debug.LogWarning("[LGC 汉化中心] 已跳过无效的目录缓存。"+ex.Message); }
            if(!Directory.Exists(HubStorage.Root)) return;
            // A tool removed from the public list stays manageable while installed.
            PackageInfo[] packages=null;
            foreach(var path in Directory.EnumerateFiles(HubStorage.Root,"*.zh-Hans.json.source").Take(256))
            {
                var id=Path.GetFileName(path).Split('.')[0];
                if(LocalizationTool.All.Any(m=>m.Id==id)) continue;
                try
                {
                    if(new FileInfo(path).Length>6*1024*1024) continue;
                    var receipt=JsonUtility.FromJson<PatchReceipt>(File.ReadAllText(path));
                    ValidateCard(receipt.patch);
                    var bytes=Convert.FromBase64String(receipt.data);
                    receipt.patch.Verify(id,bytes);
                    OnlineAdapter.Validate(id,bytes);
                    var m=Create(receipt.patch,packages??=PackageInfo.GetAllRegisteredPackages());
                    if(!m.Installed) continue;
                    m.Listed=false;
                    LocalizationTool.All=LocalizationTool.All.Concat(new[]{m}).ToArray();
                }
                catch(Exception) { /* Never bind an unverifiable local profile. */ }
            }
        }
    }
}
