using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace LgcChina.LocalizationHub
{
    [Serializable]
    internal sealed class PatchInfo
    {
        public string id, version, minHub, sha256;
        public int bytes;
        internal const int MaxBytes=4*1024*1024;
        private static Version Parse(string s)
        {
            if(s==null || !Regex.IsMatch(s,@"\A(0|[1-9][0-9]{0,5})(\.(0|[1-9][0-9]{0,5})){2}\z"))
                throw new InvalidDataException("无效的补丁版本。");
            return new Version(s);
        }
        internal bool Compatible(string moduleId)
        {
            if(id!=moduleId || !Regex.IsMatch(id??"", @"\A[a-z0-9_-]{1,48}\z") ||
                !Regex.IsMatch(sha256??"", @"\A[a-f0-9]{64}\z") || bytes<10 || bytes>MaxBytes)
                throw new InvalidDataException("补丁标识、文件大小或 SHA-256 格式不正确。");
            Parse(version);
            return Parse(minHub)<=new Version(LocalizationTool.Version);
        }
        internal void Verify(string moduleId,byte[] data)
        {
            if(!Compatible(moduleId)) throw new InvalidDataException("请先升级汉化中心。");
            if(data==null || data.Length!=bytes || HubStorage.Hash(data)!=sha256)
                throw new InvalidDataException("词典长度或 SHA-256 不匹配，请使用对应补丁的原始 JSON。");
        }
    }

    [Serializable]
    internal sealed class PatchReceipt
    {
        public PatchInfo patch;
        public string data;
    }

    // Only registered adapters can receive a dictionary. The feed does not supply
    // URLs, executable code, types, file paths or method names.
    internal static class PatchFeed
    {
        private const string Origin="https://raw.githubusercontent.com/LgcChina/LGC_LocalizationHub/";
        private const string Channel=Origin+"patches/";
        private const string Initial=Origin+"c5c5065f7dab2af41509be6cfb9f56965063a728/Editor/Data/";
        private const int IndexLimit=96*1024;
        [Serializable] private sealed class Index { public int schema=0; public PatchInfo[] patches=null; }
        internal static PatchInfo Seed(string id)
        {
            // The starting dictionaries are also reachable before the first feed publication.
            switch(id)
            {
                case "mochie": return new PatchInfo{id=id,version="1.0.0",minHub="0.4.0",bytes=129621,
                    sha256="20b8aa20bab13901087585512c3eaf48488d91c6509422b031392f204423accf"};
                case "bakery": return new PatchInfo{id=id,version="1.0.0",minHub="0.4.0",bytes=70316,
                    sha256="c072d66da1b7eccf988ee7c1f11b733906bbc5bc4d0ed94a258a629440cc337f"};
                default: throw new InvalidDataException("未配置在线补丁。");
            }
        }
        internal static string ApplyIndex(byte[] data)
        {
            if(data==null || data.Length==0 || data.Length>IndexLimit)
                throw new InvalidDataException("索引为空或过大。");
            var index=JsonUtility.FromJson<Index>(new UTF8Encoding(false,true).GetString(data).TrimStart('\uFEFF'));
            if(index==null || index.schema!=1 || index.patches==null || index.patches.Length>256)
                throw new InvalidDataException("不支持的补丁索引。");
            var updates=new Dictionary<HubModule,PatchInfo>();
            var seen=new HashSet<string>(StringComparer.Ordinal);
            int incompatible=0;
            foreach(var p in index.patches)
            {
                if(p==null || !seen.Add(p.id)) throw new InvalidDataException("索引包含空项或重复模块。");
                var m=LocalizationTool.All.FirstOrDefault(x=>x.Online && x.Id==p.id);
                if(m==null) continue;
                if(!p.Compatible(m.Id)) { incompatible++; continue; }
                var order=new Version(p.version).CompareTo(new Version(m.Available.version));
                if(order==0 && (p.sha256!=m.Available.sha256 || p.bytes!=m.Available.bytes))
                    throw new InvalidDataException(m.Name+" 同版本校验值不同，已拒绝本次索引。");
                if(order>=0) updates.Add(m,p);
            }
            if(LocalizationTool.All.Any(m=>m.Online && !seen.Contains(m.Id)))
                throw new InvalidDataException("索引缺少当前版本所需的补丁。");
            foreach(var item in updates) item.Key.Available=item.Value;
            var count=LocalizationTool.All.Count(m=>m.HasUpdate);
            return (count==0 ? "已检查在线词典，暂无可用更新。" : count+" 个词典可更新或合并。")+
                (incompatible==0 ? "" : " 另有 "+incompatible+" 个补丁需要更新汉化中心。");
        }

        private static UnityWebRequest request;
        private static bool retried;
        private static PatchInfo downloading;
        internal static HubModule Pending {get; private set;}
        internal static bool Busy=>request!=null;
        internal static bool Checking=>Busy && Pending==null;
        internal static float Progress=>request==null ? 0 : Mathf.Clamp01(request.downloadProgress);
        internal static string Message {get; private set;}
        internal static bool Failed {get; private set;}
        internal static void Check()
        {
            if(!Busy) Start(null,Channel+"index.json");
        }
        internal static void Download(HubModule module)
        {
            if(Busy || !module.Online || module.Conflict) return;
            var info=module.Available;
            if(!info.Compatible(module.Id)) throw new InvalidDataException("请先升级汉化中心。");
            var url=(module.Id=="bakery" || module.Id=="mochie") && info.sha256==Seed(module.Id).sha256 ? Initial+module.Id+".zh-Hans.json"
                : Channel+module.Id+"/"+info.sha256+".json";
            Start(module,url);
        }
        private static void Start(HubModule module,string url)
        {
            Pending=module;
            downloading=module?.Available;
            if(module!=null) module.Note=module.Error=null;
            Failed=false; Message=null;
            retried=false;
            try
            {
                Send(url);
                EditorApplication.update+=Tick;
            }
            catch(Exception ex) { Fail(ex); Finish(); }
        }
        private static void Send(string url)
        {
            request=UnityWebRequest.Get(url);
            request.timeout=20;
            request.redirectLimit=0;
            request.SendWebRequest();
        }
        private static void Tick()
        {
            try
            {
                int max=downloading?.bytes??IndexLimit;
                if(request.result!=UnityWebRequest.Result.ProtocolError && request.downloadedBytes>(ulong)max)
                    throw new InvalidDataException("文件超出预期大小。");
                if(!request.isDone) return;
                if(!retried && (request.result==UnityWebRequest.Result.ConnectionError || request.responseCode>=500))
                {
                    retried=true;
                    var url=request.url;
                    request.Dispose();
                    request=null;
                    Send(url);
                    return;
                }
                if(Pending==null && request.responseCode==404)
                    throw new IOException("此版本的在线索引尚未发布。");
                if(request.result!=UnityWebRequest.Result.Success)
                    throw new IOException(request.error);
                var data=request.downloadHandler.data;
                if(Pending==null) Message=ApplyIndex(data);
                else Pending.InstallOnline(downloading,data);
            }
            catch(Exception ex) { Fail(ex); }
            Finish();
        }
        private static void Fail(Exception ex)
        {
            var error=ex.GetBaseException().Message;
            if(Pending==null)
            {
                Failed=true;
                Message="无法更新索引，仍可使用已有版本。"+error;
            }
            else Pending.Error="下载或安装失败。"+error+" 可在详情导入配套的离线 JSON。";
        }
        internal static void Cancel()
        {
            if(!Busy) return;
            if(Pending==null) Message="已取消检查。";
            else Pending.Note="下载已取消。";
            Finish();
        }
        private static void Finish()
        {
            EditorApplication.update-=Tick;
            var active=request;
            request=null; Pending=null; downloading=null;
            if(active!=null)
            {
                if(!active.isDone) active.Abort();
                active.Dispose();
            }
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
    }
}
