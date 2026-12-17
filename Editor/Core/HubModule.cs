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
            Func<bool> titles = null, Action toggle = null, UiCatalog catalog = null, Func<bool> detect = null)
        {
            Id=id; Name=name; Kind=kind; Description=desc; Target=target;
            Start=start; Stop=stop; Read=read; IsActive=applied; Status=status; Details=details;
            HasTitles=titles; ToggleTitles=toggle; Catalog=catalog; detectAssets=detect;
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
                var count=Inspect(File.ReadAllBytes(PathName));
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
            var bytes=HubStorage.BuiltIn(Id);
            Inspect(bytes);
            var original=Installed ? File.ReadAllBytes(PathName) : null;
            var wasEnabled=Enabled;
            if(original!=null && !original.SequenceEqual(bytes)) HubStorage.Write(PathName+".bak",original);
            HubStorage.Write(PathName,bytes);
            try
            {
                HubStorage.Enable(Id,original==null || wasEnabled);
                Sync();
                if(Error!=null) throw new InvalidDataException(Error);
                Note=Conflict ? "已保存词典，旧版汉化仍在管理显示。" :
                    !Detected ? "词典已安装，检测到原插件后自动接入。" : "词典已校验并安装。";
            }
            catch
            {
                if(original!=null) HubStorage.Write(PathName,original); else File.Delete(PathName);
                HubStorage.Enable(Id,wasEnabled);
                Sync(); throw;
            }
        }
        internal void Remove()
        {
            if(!Installed) return;
            var bytes=File.ReadAllBytes(PathName);
            HubStorage.Write(PathName+".bak",bytes);
            SetEnabled(false);
            File.Delete(PathName);
            Count=0; Error=null; Note="已移除，上一份词典备份为 .bak。";
        }
    }
}
