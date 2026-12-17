using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;

namespace LgcChina.LocalizationHub
{
    internal sealed class HubModule
    {
        internal readonly string Id, Name, Kind, Description, Target;
        internal readonly Action Start, Stop, Read, ToggleTitles;
        internal readonly Func<string> Status, Details;
        internal readonly Func<bool> IsActive, HasTitles;
        internal readonly UiCatalog Catalog;
        internal readonly bool Online;
        internal PatchInfo Available;
        internal string InstalledVersion;
        internal byte[] Baseline;
        internal bool HasUpdate=>Online && Installed && Available!=null &&
            (InstalledVersion==null || new Version(Available.version)>new Version(InstalledVersion));
        private string ReceiptPath=>PathName+".source";
        private readonly Func<bool> detectAssets;
        internal bool Detected, Conflict;
        internal string TargetVersion, Error, Note;
        internal int Count;
        internal string PathName => HubStorage.FileFor(Id);
        internal bool Installed => File.Exists(PathName);
        internal bool Enabled => Installed && HubStorage.Wants(HubStorage.Key(Id));
        internal bool Active => !Conflict && IsActive();
        internal HubModule(string id, string name, string kind, string desc, string target,
            Action start, Action stop, Action read, Func<bool> applied, Func<string> status, Func<string> details,
            Func<bool> titles = null, Action toggle = null, UiCatalog catalog = null, Func<bool> detect = null, bool online = false)
        {
            Id=id; Name=name; Kind=kind; Description=desc; Target=target;
            Start=start; Stop=stop; Read=read; IsActive=applied; Status=status; Details=details;
            HasTitles=titles; ToggleTitles=toggle; Catalog=catalog; detectAssets=detect;
            Online=online;
            if(online) Available=PatchFeed.Seed(id);
        }
        internal void Detect(UnityEditor.PackageManager.PackageInfo[] packages)
        {
            if(detectAssets!=null)
            {
                Detected=detectAssets();
                TargetVersion=null;
                Conflict=false;
                return;
            }
            var info=packages.FirstOrDefault(p=>p.name==Target);
            Detected=info!=null;
            TargetVersion=info?.version;
            Conflict=Id=="mochie" ? packages.Any(p=>p.name=="com.lgcchina.mochies-shaders") :
                (Id=="ma" || Id=="vrcfury" || Id=="vrcsdk") &&
                (packages.Any(p=>p.name=="com.lgcchina.ma-fury-localization") ||
                Type.GetType("LgcChina.MaFuryLocalization.LocalizationTool, LgcChina.MaFuryLocalization.Editor")!=null);
            if(!Detected && Id=="mochie")
                Detected = Type.GetType("Mochie.TabMaterialEditor, Mochie.Editor")!=null;
        }
        [Serializable] private class Probe { public Pair[] entries = null; }
        [Serializable] private class Pair { public string key = null, value = null; }
        internal static int Inspect(byte[] bytes)
        {
            if(bytes==null || bytes.Length<10 || bytes.Length>4*1024*1024)
                throw new InvalidDataException("词典为空或超过 4 MiB。");
            var json=new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');
            var data=JsonUtility.FromJson<Probe>(json);
            if(data?.entries==null || data.entries.Length==0 ||
                data.entries.Any(p=>p==null || string.IsNullOrEmpty(p.key) || p.value==null))
                throw new InvalidDataException("词典缺少有效的 entries 键值对。");
            return data.entries.Length;
        }
        internal void Sync()
        {
            Error=null;
            if(!Installed || Conflict) { if(IsActive()) Stop(); return; }
            try
            {
                var local=File.ReadAllBytes(PathName);
                var count=Inspect(local);
                if(Online) ReadReceipt(local);
                Read(); Count=Catalog?.Count??count;
                if(Enabled && Detected) Start();
                else if(IsActive()) Stop();
            }
            catch(Exception ex) { Error=ex.GetBaseException().Message; }
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
        internal void SetEnabled(bool on)
        {
            Note=null;
            HubStorage.Enable(Id,on);
            if(!on) Stop();
            Sync();
        }
        internal void InstallBuiltIn()
        {
            if(Online) throw new InvalidOperationException("此模块需要下载词典。");
            Install(HubStorage.BuiltIn(Id),null);
        }
        private void ReadReceipt(byte[] local)
        {
            Baseline=null;
            InstalledVersion=null;
            // Existing 0.3 users have an editable JSON only. Recognise the exact
            // published bytes without rewriting them or requiring any network.
            var seed=PatchFeed.Seed(Id);
            if(File.Exists(ReceiptPath))
            {
                try
                {
                    if(new FileInfo(ReceiptPath).Length>6*1024*1024) throw new InvalidDataException();
                    var copy=JsonUtility.FromJson<PatchReceipt>(File.ReadAllText(ReceiptPath));
                    var original=Convert.FromBase64String(copy.data);
                    copy.patch.Verify(Id,original);
                    UiCatalog.Parse(original);
                    Baseline=original;
                    InstalledVersion=copy.patch.version;
                    if(new Version(InstalledVersion)>new Version(Available.version)) Available=copy.patch;
                    return;
                }
                catch(Exception) { Note="词典来源记录不可用，已保留本地译文。"; }
            }
            if(HubStorage.Hash(local)==seed.sha256) { Baseline=local; InstalledVersion=seed.version; }
        }
        internal void InstallOnline(PatchInfo info,byte[] incoming)
        {
            if(!Online || Conflict) throw new InvalidOperationException("当前模块不允许安装在线补丁。");
            info.Verify(Id,incoming);
            var local=Installed ? File.ReadAllBytes(PathName) : null;
            if(local!=null) ReadReceipt(local);
            if(local!=null && InstalledVersion!=null && new Version(info.version)<new Version(InstalledVersion))
                throw new InvalidDataException("已安装较新的词典，已跳过旧版本。");
            var merged=UiCatalog.Merge(incoming,local,local==null ? null : Baseline);
            var receipt=new PatchReceipt{patch=info,data=Convert.ToBase64String(incoming)};
            Install(merged,Encoding.UTF8.GetBytes(JsonUtility.ToJson(receipt)));
        }
        private void Install(byte[] bytes,byte[] receipt)
        {
            Inspect(bytes);
            var original=Installed ? File.ReadAllBytes(PathName) : null;
            var wasEnabled=Enabled;
            var prior=Online && File.Exists(ReceiptPath) ? File.ReadAllBytes(ReceiptPath) : null;
            bool changed=original==null || !original.SequenceEqual(bytes);
            if(changed && original!=null) HubStorage.Write(PathName+".bak",original);
            try
            {
                if(receipt!=null) HubStorage.Write(ReceiptPath,receipt);
                if(changed) HubStorage.Write(PathName,bytes);
                HubStorage.Enable(Id,original==null || wasEnabled);
                Sync();
                if(Error!=null) throw new InvalidDataException(Error);
                Note=Conflict ? "已保存词典，旧版汉化仍在管理显示。" :
                    !Detected ? "词典已安装，检测到原插件后自动接入。" : "词典已校验并安装。";
            }
            catch
            {
                if(changed) RestoreFile(PathName,original);
                if(receipt!=null) RestoreFile(ReceiptPath,prior);
                HubStorage.Enable(Id,wasEnabled);
                Sync(); throw;
            }
        }
        private static void RestoreFile(string path,byte[] bytes)
        {
            if(bytes==null) File.Delete(path);
            else HubStorage.Write(path,bytes);
        }
        internal void Remove()
        {
            if(!Installed) return;
            var bytes=File.ReadAllBytes(PathName);
            HubStorage.Write(PathName+".bak",bytes);
            SetEnabled(false);
            File.Delete(PathName);
            if(Online) File.Delete(ReceiptPath);
            Baseline=null; InstalledVersion=null;
            Count=0; Error=null; Note="已移除，上一份词典备份为 .bak。";
        }
    }
}
