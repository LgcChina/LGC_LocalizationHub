using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace LgcChina.LocalizationHub
{
    internal static class HubStorage
    {
        internal static readonly string Root = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "UserSettings", "LgcChina", "LocalizationHub");
        private static readonly string Scope = Hash(Encoding.UTF8.GetBytes(Root)).Substring(0, 16) + ".";
        internal static string FileFor(string id) => Path.Combine(Root, id + ".zh-Hans.json");
        internal static bool Wants(string key) => EditorPrefs.GetBool(Scope + key, false);
        internal static bool Title(string key) => EditorPrefs.GetBool(Scope + key, true);
        internal static void SetTitle(string key, bool value) => EditorPrefs.SetBool(Scope + key, value);
        internal static string Key(string id) => LocalizationTool.PackageName + "." + id + ".enabled";
        internal static void Enable(string id, bool value) => EditorPrefs.SetBool(Scope + Key(id), value);
        internal static string Hash(byte[] bytes)
        {
            using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
        internal static string PackageRoot()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(HubStorage).Assembly);
            if (package != null) return package.resolvedPath;
            // The .unitypackage distribution contains the same files below Assets.
            var path = AssetDatabase.GUIDToAssetPath("187019cc407d5ba79fb07b7d15fbfed0");
            if (string.IsNullOrEmpty(path)) throw new FileNotFoundException("找不到汉化中心程序集，请重新完整导入。");
            return Directory.GetParent(Path.GetFullPath(path)).Parent.FullName;
        }
        internal static byte[] BuiltIn(string id) => File.ReadAllBytes(Path.Combine(PackageRoot(), "Editor", "Data", id + ".zh-Hans.json"));
        internal static void Write(string file, byte[] data)
        {
            Directory.CreateDirectory(Root);
            var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, data);
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp, file);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
