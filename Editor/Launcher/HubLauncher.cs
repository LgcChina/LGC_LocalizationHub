using UnityEditor;
using UnityEngine;

namespace LgcChina.LocalizationHub
{
    public static class HubLauncher
    {
        [MenuItem("LGC/汉化中心")]
        public static void Open()
        {
            var window = System.Type.GetType("LgcChina.LocalizationHub.HubWindow, LgcChina.LocalizationHub");
            if (window == null)
            {
                EditorUtility.DisplayDialog("LGC 汉化中心", "请先通过 VCC 安装 VRChat SDK Base。若已经安装，请等待脚本编译完成，并检查控制台。", "知道了");
                return;
            }
            EditorWindow.GetWindow(window, false, "LGC 汉化中心", true).Show();
        }
    }
}
