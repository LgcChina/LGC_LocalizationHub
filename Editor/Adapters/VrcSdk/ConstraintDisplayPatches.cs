// LGC 汉化中心 — safe shared VRC Constraint display adapter
// Translate only known constraint captions at Unity GUI call sites; never patch the shared generic inspector body.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using UnityEditor;
using UnityEngine;

namespace LgcChina.LocalizationHub.VrcSdk
{
    internal static class ConstraintDisplayPatches
    {
        private const string HarmonyId = LocalizationTool.PackageName + ".vrcsdk.constraint-display";
        private const string ConstraintEditorPrefix = "VRC.SDK3.Dynamics.Constraint.VRCConstraintEditor`1";
        private static readonly Harmony Harmony = new Harmony(HarmonyId);
        private static readonly PropertyInfo CurrentGuiView = typeof(Editor).Assembly
            .GetType("UnityEditor.GUIView", false)?.GetProperty("current",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly HashSet<string> KnownTexts = new HashSet<string>(StringComparer.Ordinal)
        {
            "Activate",
            "Zero",
            "Advanced Settings",
            "Constraint Settings",
            "Sources",
            "\"Execute VRChat Constraints in Edit Mode\" is disabled in the SDK Control Panel. Constraints will only run during Play mode.",
            "One or more of the selected constraints have Freeze To World enabled but are not configured to affect any axes under Constraint Settings. Freezing to the world won't have any affect unless at least one axis is affected.",
            "Freeze To World is enabled, but this constraint is not configured to affect any axes under Constraint Settings. Freezing to the world won't have any affect unless at least one axis is affected."
        };
        private static object cachedConstraintView;
        private static double cachedConstraintUntil;

        internal static bool IsApplied { get; private set; }

        internal static bool Apply()
        {
            SetOff();
            try
            {
                Patch(AccessTools.Method(typeof(GUILayout), nameof(GUILayout.Button),
                    new[] { typeof(string), typeof(GUILayoutOption[]) }), nameof(FirstStringPrefix));
                Patch(AccessTools.Method(typeof(EditorGUILayout), nameof(EditorGUILayout.Foldout),
                    new[] { typeof(bool), typeof(string), typeof(bool) }), nameof(SecondStringPrefix));
                Patch(AccessTools.Method(typeof(EditorGUILayout), nameof(EditorGUILayout.HelpBox),
                    new[] { typeof(string), typeof(MessageType) }), nameof(FirstStringPrefix));
                IsApplied = true;
                return true;
            }
            catch (Exception e)
            {
                SetOff();
                VrcSdkLocalization.Note("约束固定文字显示入口不兼容，已保留原文：" + e.GetBaseException().Message);
                return false;
            }
        }

        private static void Patch(System.Reflection.MethodBase method, string prefix)
        {
            if (method == null) throw new MissingMethodException(prefix);
            Harmony.Patch(method, prefix: new HarmonyMethod(typeof(ConstraintDisplayPatches), prefix));
        }

        private static void FirstStringPrefix(ref string __0)
        {
            if (ShouldTranslate(__0)) Translate(ref __0);
        }

        private static void SecondStringPrefix(ref string __1)
        {
            if (ShouldTranslate(__1)) Translate(ref __1);
        }

        private static void Translate(ref string text)
        {
            text = TranslationCatalog.ComponentText(text);
        }

        private static bool ShouldTranslate(string text)
        {
            if (!VrcSdkLocalization.IsApplied || text == null || !KnownTexts.Contains(text)) return false;
            try
            {
                var view = CurrentGuiView?.GetValue(null, null);
                var now = EditorApplication.timeSinceStartup;
                if (now <= cachedConstraintUntil && ReferenceEquals(view, cachedConstraintView)) return true;
                var stack = new StackTrace(2, false);
                var count = Math.Min(stack.FrameCount, 24);
                for (var i = 0; i < count; i++)
                {
                    var name = stack.GetFrame(i)?.GetMethod()?.DeclaringType?.FullName;
                    if (name == null || !name.StartsWith(ConstraintEditorPrefix, StringComparison.Ordinal)) continue;
                    cachedConstraintView = view;
                    cachedConstraintUntil = now + 0.005;
                    return true;
                }
            }
            catch { }
            return false;
        }

        internal static void SetOff()
        {
            IsApplied = false;
            cachedConstraintView = null;
            cachedConstraintUntil = 0;
            try { Harmony.UnpatchAll(HarmonyId); } catch { }
        }
    }
}

