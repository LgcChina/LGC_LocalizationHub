using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LgcChina.LocalizationHub
{
    // Per-plugin dictionaries. A failed reload leaves the last complete table intact.
    internal sealed class UiCatalog
    {
        [Serializable] private sealed class Data { public Entry[] entries=null; }
        [Serializable] private sealed class Entry { public string key=null,value=null; }
        private readonly string id;
        private readonly HashSet<string> missing=new HashSet<string>(StringComparer.Ordinal);
        private Dictionary<string,string> words=new Dictionary<string,string>(StringComparer.Ordinal);
        private static readonly char[] Excluded={'/','\\',':','{','}'};
        private static readonly Regex Slots=new Regex(@"\{\d+\}");
        internal Func<string,string> Format;
        internal bool Collect;
        internal int Count=>words.Count;
        internal int MissingCount=>missing.Count;
        internal UiCatalog(string id) { this.id=id; }
        internal void ClearMissing()=>missing.Clear();
        internal void Export(string path)
        {
            var entries=missing.OrderBy(k=>k,StringComparer.Ordinal).Select(k=>new Entry{key=k,value=""}).ToArray();
            File.WriteAllText(path,JsonUtility.ToJson(new Data{entries=entries},true));
        }
        private static IEnumerable<string> Placeholders(string s) =>
            Slots.Matches(s).Cast<Match>().Select(x=>x.Value).OrderBy(x=>x,StringComparer.Ordinal);
        internal static Dictionary<string,string> Parse(byte[] bytes)
        {
            HubModule.Inspect(bytes);
            var local=JsonUtility.FromJson<Data>(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
            var next=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var e in local.entries)
            {
                if(string.IsNullOrWhiteSpace(e.key)||string.IsNullOrWhiteSpace(e.value))
                    throw new InvalidDataException("词条的英文和中文都不能为空。");
                if(next.ContainsKey(e.key)) throw new InvalidDataException("重复词条 "+e.key);
                if((e.key.Contains("{")||e.value.Contains("{"))&&!Placeholders(e.key).SequenceEqual(Placeholders(e.value)))
                    throw new InvalidDataException("译文占位符不一致 "+e.key);
                next.Add(e.key,e.value);
            }
            if(next.Count==0) throw new InvalidDataException("词典为空。");
            return next;
        }
        // Compare against the last verified original, so an upstream correction can
        // replace an untouched caption without replacing a user's translation.
        internal static byte[] Merge(byte[] incoming,byte[] user,byte[] baseline)
        {
            var next=Parse(incoming);
            if(user==null || user.SequenceEqual(incoming) || (baseline!=null && user.SequenceEqual(baseline)))
                return incoming;
            var local=Parse(user);
            var before=baseline==null ? null : Parse(baseline);
            foreach(var pair in local)
                if(before==null || !before.TryGetValue(pair.Key,out var original) || original!=pair.Value)
                    next[pair.Key]=pair.Value;
            var entries=next.Select(p=>new Entry{key=p.Key,value=p.Value}).ToArray();
            return Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Data{entries=entries},true));
        }
        internal static byte[] WordsOnly(byte[] source)
        {
            var pairs=Parse(source);
            var entries=pairs.Select(p=>new Entry{key=p.Key,value=p.Value}).ToArray();
            return Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Data{entries=entries},true));
        }
        internal void Read()
        {
            var next=Parse(File.ReadAllBytes(HubStorage.FileFor(id)));
            var module=LocalizationTool.All.First(m=>m.Id==id);
            var defaults=module.Online ? module.Baseline : HubStorage.BuiltIn(id);
            if(defaults!=null)
                foreach(var e in Parse(defaults)) if(!next.ContainsKey(e.Key)) next.Add(e.Key,e.Value);
            words=next;
            missing.RemoveWhere(next.ContainsKey);
        }
        internal string Lookup(string source) =>
            source!=null && words.TryGetValue(source,out var value) ? value : source;
        internal string Text(string source)
        {
            if(string.IsNullOrEmpty(source)) return source;
            if(words.TryGetValue(source,out var result)) return result;
            var formatted=Format?.Invoke(source);
            if(formatted!=null) return formatted;
            if(Collect && missing.Count<2000 && source.Length<=400 && source.Length>1 &&
                source[0]>='A' && source[0]<='Z' && source.IndexOfAny(Excluded)<0 &&
                source.All(c=>c>=32&&c<=126)) missing.Add(source);
            return source;
        }
        internal GUIContent Caption(GUIContent source)
        {
            if(source==null) return null;
            var label=Text(source.text);
            var tip=Text(source.tooltip);
            return label==source.text && tip==source.tooltip ? source : new GUIContent(source){text=label,tooltip=tip};
        }
        internal T[] CopyOptions<T>(T[] input,Func<T,T> translate) where T:class
        {
            if(input==null) return null;
            T[] copy=null;
            for(int i=0;i<input.Length;i++)
            {
                var item=translate(input[i]);
                if(ReferenceEquals(item,input[i])) continue;
                if(copy==null) copy=(T[])input.Clone();
                copy[i]=item;
            }
            return copy??input;
        }
    }
}
