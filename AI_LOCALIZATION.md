# 给下一个 AI 的 Unity 汉化接入指南

适用于 **LGC 汉化中心**。本文依据 0.5.0 的源码编写。接手新版时，以该版源码和实际安装的原插件为准。

## 给使用者 · 复制一段就能开始

**在同一台电脑上**，告诉能访问本机文件的 AI 现有 Unity 工程的路径和插件名即可。知道插件目录、要翻译的窗口或有漏翻截图时，一起给它。**换电脑或换 AI** 时，可以把含本文的汉化中心源码 ZIP 一并交给它。指南随两种安装包提供。点击 **LGC → 汉化中心 → AI 接入指南** 即可定位根目录的 `AI_LOCALIZATION.md`。对方仍需能查看目标插件的界面或相关代码才能核实接入点。无法访问工程时，应说明哪些步骤尚未实测。

### 第一次汉化一个工具

> 请先读汉化中心里的 AI_LOCALIZATION.md、README.md 和 CHANGELOG.md，给现有 Unity 工程【工程路径】的【插件名或目录】制作简体中文在线补丁，优先覆盖【窗口或功能】。先确认原生中文支持，优先用 ui-v1，只维护补丁 JSON 和 versions.json，不改原插件，不新建工程。生成本地预览，在 Unity 核实实际显示、停用还原和重载。告诉我哪些界面仍需专用适配，保留已有用户译文。先交付测试结果，按我的要求发布。

### 上游更新或某个位置漏翻

> 【插件名】更新后，【窗口 → 区域 → 仍显示的原文，或附截图】没有汉化。请按汉化中心的 AI_LOCALIZATION.md 排查现有模块。先查绘制入口和实际传入的原文，再决定补词典还是修适配器。保留旧版入口和用户译文，在原工程复测漏翻位置与相邻控件。不要改原插件或重置我的词典。

### 已打开工程时的简短说法

> 请先读汉化中心的 `AI_LOCALIZATION.md`，给当前工程中已导入的【插件名】加中文补丁。按文档完成接入和实测，不改原插件。

下文给负责实现的 AI 阅读。

## 1. 先确认要改哪里

从工程的 `Packages/com.lgcchina.localization-hub` 或 `Assets/LGC/LocalizationHub` 找到正在使用的汉化中心。若同时有独立源码，先核对版本和未同步的改动，明确哪份是维护源、哪份用于测试。不要导入第二份。下文的源码路径均相对于汉化中心根目录。

1. 读项目说明和修改记录。记录 Unity 版本、插件版本、目标程序集、窗口或检查器的完整类型名。检查原插件语言选项、翻译加载器和已有汉化。原生中文已满足需求时，说明如何启用即可。部分覆盖时避免重复翻译。
2. 查完整源码 `Patches~/versions.json` 以及 `Editor/Core/LocalizationTool.cs` 中的 `Registered`。运行时 `All` 还包含动态卡片。已有工具优先修补原词典或增加兼容目标。新工具先试下方的通用补丁，只有现有能力确实不足才维护 C#。
3. 从用户看见的文字追到真正绘制它的方法。记录「界面位置、实际英文或语言键、绘制方法及参数、可能混入的数据」。分别检查折叠标题、右侧小按钮、悬停提示、下拉选项和弹窗。一个区域可能有多个入口。

| 看到的实现 | 建议做法 | 先读的源码 |
| --- | --- | --- |
| 插件已有语言键或翻译加载器 | 优先沿用语言键，停用时还原原加载器 | `Editor/Adapters/ModularAvatar/MaLocalization.cs` |
| `OnGUI`、`OnInspectorGUI` 里直接调用 Unity 标准控件 | 先试 `imgui`，特殊入口再用专用适配 | `Editor/Core/OnlineAdapter.cs` |
| 材质面板、私有绘制函数、特殊按钮 | 找到显示参数，在绘制前翻译副本，保留逻辑键 | `Editor/Adapters/Mochie/MochieAdapter.cs` |
| UI Toolkit 的 `VisualElement` 或动态重建的控件树 | 目标窗口优先用 `uitk` 或 `both`，组件树需单独核实 | `Editor/Core/OnlineAdapter.cs` |

混合界面逐块选择。外部程序和原生 DLL 窗口需要单独确认能否接入。无法验证的部分明确列为未覆盖。

## 2. 首选方案 · 用两份 JSON 添加在线补丁

先取得完整源码。Unity 安装包内有本文，但不含 `Patches~` 和 `Tools~`。无需改 C#、包版本、Release 或 VPM。下例工具和名称均为示例，请使用实际程序集名（不带 .dll）、含命名空间的完整类型名和包 ID。没有 asmdef 时也要从实际加载的类型确认程序集，不能使用脚本文件名代替。

**文件一**　在 `Patches~/versions.json` 的顶层对象中增加一个属性，保留其他模块。这里展示单个属性所在的示例对象。

```json
{
  "exampletools": {
    "adapter": "ui-v1",
    "name": "Example Tools",
    "kind": "工具",
    "description": "设置窗口与预览",
    "package": "com.example.tools",
    "version": "1.0.0",
    "minHub": "0.5.0"
  }
}
```

**文件二**　新建 `Patches~/exampletools.zh-Hans.json`。文件名前缀、ID 和配置键一致。

```json
{
  "id": "exampletools",
  "targets": [
    {"assembly": "Example.Editor", "type": "Example.Tools.SettingsWindow", "mode": "imgui"}
  ],
  "entries": [
    {"key": "Output Folder", "value": "输出文件夹"},
    {"key": "Refresh Preview", "value": "刷新预览"}
  ]
}
```

- ID 用小写英文字母开头，可含小写字母、数字、下划线、连字符，共 2 至 48 位，避开设备名和已有模块。ID 决定用户词典路径与开关，升级时保持不变。分类填 `工具` 或 `着色器`。Assets 插件的 package 填 `assets`，安装后依据实际类型识别。
- `imgui` 支持 EditorWindow、Editor、ShaderGUI、PropertyDrawer 和 MaterialPropertyDrawer。仅在目标类型自身声明的 OnGUI 或 OnInspectorGUI 及 Draw 开头的匹配方法中处理标准显示参数。每个类型最多检查 64 个符合条件的方法。会跳过泛型、特殊签名、非 void/bool 返回值等，其他辅助类不会自动覆盖。
- `uitk` 限 EditorWindow。扫描匹配窗口内的 Label、Button、Foldout、HelpBox 和提示，跳过输入区和带 bindingPath 的元素。每约 0.7 秒复查。停用时只还原仍为本补丁译文的内容。先确认原工具没有把显示文本当作逻辑键。混合窗口填 `both`。
- 同一工具可列 1 至 32 个不同程序集与类型组合，兼顾新旧版本。保留仍在使用的旧目标，找不到的类型会跳过。没有匹配时等待原插件。只允许已加载的具体编辑器类型，不开放任意方法、脚本、下载链接或系统程序集。不能直接覆盖自绘逻辑、系统弹窗、枚举值转换、语言加载器和动态格式化。
- 词条按完整原文精确匹配。保留空格、换行和占位符。不要把路径、用户名、密码、对象名等实际数据作为词条。目录保持 schema 1，最多 256 项和 96 KiB，单补丁最大 4 MiB。0.4.0 客户端忽略新 ID，Mochie 与 Bakery 要保留原格式。

### 预览、验证与独立发布

1. 从源码根目录运行以下命令。Python 3.10 或更高版本即可。测试脚本使用临时目录，无需 Unity 或网络。

   ```sh
   python -B Tools~/test_patches.py
   python -B Tools~/patches.py --out ../preview
   ```
2. 在 **LGC → 汉化中心 → 本地预览** 选择生成的 `../preview/index.json`，搜索卡片，点 **本地安装**。无需重新编译。选择目录本身不安装。安装、更新和卸载操作使用真实工程的用户文件。测试新工具用独立 ID，已有工具先备份用户词典及 .source。修改目标时重新生成和安装，用户词典的重载只刷新译文。
3. 验证中英文切换、未安装原版、窗口重建、用户输入和用户自定义译文。测试更新时提高补丁的 version，再生成同一目录。已发布的同一版本不允许换内容或改卡片。测试完成可卸载样例，点 **刷新补丁列表** 成功后切回线上。预览的高版本不会自动降级。
4. 按下文「维护现有在线补丁」第 2 至 4 步，对最新的 `patches` 分支独立目录生成正式文件。确保索引及新增的哈希文件在同一次提交中，保留历史文件，确认不含临时样例。仅提交主分支的源 JSON 不会改变用户看到的目录。发布后在普通客户端实际刷新、下载并核对版本。整个过程不要求用户导入新脚本。
5. 点刷新时只有卡片数据进入目录缓存。安装时下载并核对原件，目标配置从 .source 的原始 JSON 读取。用户编辑的 .zh-Hans.json 只有译文。哈希检查不等于发行者签名，不要试装不可信的目录。只要目标类型和绘制入口没变，上游改文案一般只需补字典。

## 2.1 备选方案 · 需要专用代码时如何接入

只有在通用模式无法覆盖所需界面时再看本节。例如显示逻辑位于单独的静态辅助类或特殊枚举中。下例用于说明 C# 接入结构，不要给同一 ID 同时添加通用补丁和专用注册项。

以下用虚构的 **Example Tools** 演示三个相互对应的改动。示例假设窗口在 `Example.Editor` 程序集中，类名为 `Example.Tools.SettingsWindow`，并在无参 `OnGUI()` 内直接绘制按钮和标签。先从实际插件核实这些名字。稳定 ID `exampletools` 要在三处保持一致，不能和现有模块重名。

### 第一步 · 建内置词典

创建 `Editor/Data/exampletools.zh-Hans.json`，使用 UTF-8。先放入能打开窗口验证的少量词条，验证成功后再扩大覆盖。

```json
{
  "entries": [
    { "key": "Output Folder", "value": "输出文件夹" },
    { "key": "Refresh Preview", "value": "刷新预览" }
  ]
}
```

### 第二步 · 限定绘制入口

创建 `Editor/Adapters/ExampleTools/ExampleToolsAdapter.cs`。通过类型名查找可选插件，避免把原插件设为汉化中心的编译依赖。

```csharp
using System;
using UnityEditor;

namespace LgcChina.LocalizationHub
{
    internal static class ExampleToolsAdapter
    {
        internal const string Id = "exampletools";
        internal static readonly UiCatalog Catalog = new UiCatalog(Id);
        internal static readonly ScopedImGui Ui = new ScopedImGui(Id, Catalog);

        private static Type FindWindow()
        {
            var type = Type.GetType("Example.Tools.SettingsWindow, Example.Editor", false);
            return type != null && typeof(EditorWindow).IsAssignableFrom(type) ? type : null;
        }

        internal static bool Detect() => FindWindow() != null;

        internal static void Start()
        {
            Stop();
            var window = FindWindow();
            if (window == null) return;
            Ui.Attach(window.Assembly, window.FullName, "OnGUI");
        }

        internal static void Stop() => Ui.Stop();
    }
}
```

`Attach` 匹配指定类型自己声明的方法和准确的参数列表。比如实际绘制发生在 `DrawPanel(string filter)`，就接入 `Ui.Attach(window.Assembly, window.FullName, "DrawPanel", typeof(string))`。如果窗口只是调用辅助类，需找到该辅助类及其所属程序集。外层 `OnGUI` 不会自动覆盖被调用的方法。

### 第三步 · 注册卡片

在 `Editor/Core/LocalizationTool.cs` 的 `HubModule[] Registered` 数组中添加以下一项。不要覆盖原数组。着色器模块的分类改用 `"着色器"`。

```csharp
new HubModule("exampletools", "Example Tools", "工具", "设置窗口与预览",
    "Example.Tools.SettingsWindow",
    ExampleToolsAdapter.Start, ExampleToolsAdapter.Stop, ExampleToolsAdapter.Catalog.Read,
    () => ExampleToolsAdapter.Ui.Applied, () => ExampleToolsAdapter.Ui.Status,
    () => ExampleToolsAdapter.Ui.Details,
    catalog: ExampleToolsAdapter.Catalog, detect: ExampleToolsAdapter.Detect),
```

此例通过 `detect` 识别插件，适合 Assets 中安装的工具。当前自定义检测分支会略过默认的包版本和旧版冲突判断。有旧汉化或多个同名类型时需另做限定。默认包检测将旧版 MA/Fury 中文拓展的冲突限制在 MA、VRCFury 和 SDK 三个模块内。

上例使用内置词典。Mochie 与 Bakery 是固定的专用在线模块，词典可独立更新。MA、VRCFury 和 SDK 保留各自的内置词典字段和加载逻辑。

### 维护现有在线补丁

> 请按汉化中心的 AI_LOCALIZATION.md 更新【Mochie 或 Bakery】的在线词典。在已接入的界面中修正【原文或截图】，保留用户修改并在原工程验证。只改词典时提高该补丁自己的版本，生成新索引和按哈希命名的 JSON，检查差异后按我的发布要求处理。

1. 在源码仓库编辑 `Patches~/mochie.zh-Hans.json` 或 `Patches~/bakery.zh-Hans.json`。提高 `Patches~/versions.json` 中对应模块的 `version`。仅当新版词典确实需要更高版本的适配器时提高 `minHub`。两者均为三段数字。
2. 将同一仓库的 `patches` 分支单独检出到源码目录旁边。已有该分支时，在主仓库中执行下列命令。已有检出目录时直接在该目录快进到最新版即可。首次建分支时使用空的独立目录生成后再初始化该分支。

   ```sh
   git fetch origin patches
   git worktree add --detach ../patches origin/patches
   python -B Tools~/patches.py --out ../patches
   git -C ../patches status --short
   ```
3. 生成器先检查模块、键、占位符及版本，再生成 `index.json` 和 `<id>/<sha256>.json`。使用原始字节，避免 Git 自动转换换行。保留历史文件。修改同一版本的内容会被拒绝。请先在 Unity 中验证当前翻译和升级合并。经授权后提交词典源文件及版本配置到源码分支，将生成文件一起提交推送到 `patches` 分支。使用分离 HEAD 检出时，推送目标为 `HEAD:refs/heads/patches`。生成器本身不会联网。
4. 用 **刷新补丁列表** 读取发布的索引，在模块卡片点 **更新补丁**。验证未修改的译文更新、自定义译文保留、旧版不回退，停用状态保持。只有现有词典变化时，无须发主包或刷新 VPM。
5. 新增通用补丁沿用上述独立发布流程。确认需要新的专用适配代码时，另行更新中心，检查注册项、构建校验和首版数据来源。不要把任意脚本、方法名、下载域名或文件路径交给在线索引控制。

## 3. 补词和排查漏翻

对使用 `UiCatalog` 的模块，安装后在 **LGC → 汉化中心 → 详情** 中开启 **本次会话收集未翻译的英文标签**。浏览相关界面并悬停，再点 **导出 JSON**。导出的空值是待办清单，审查并填好后再合并进源码词典。其他模块可能使用自己的语言键和词典结构，先读对应的 `TranslationCatalog.cs`。

| 现象 | 排查顺序 |
| --- | --- |
| 没有卡片或一直等待原插件 | 核对实际加载的汉化中心副本、编译结果、当前目录版本、补丁 ID、minHub、类型名和程序集。检查 SDK Base 依赖。 |
| 有卡片却显示未找到入口 | 查看模块详情。检查方法是否移到基类或辅助类、签名是否变化、是否换成 UI Toolkit。保留仍有效的旧入口，缺失的入口跳过并记录。 |
| 原文能收集到 | 检查词典键的大小写、空格、换行和标点。添加新键后重载。 |
| 原文收集不到 | 收集器只记部分短英文，最多 2000 条。多行、带冒号或斜杠的文本、枚举和动态文字可能不收录。先查实际控件参数和调用点。 |
| 新增词条生效，原有译文仍是旧的 | 用户词典位于 `UserSettings/LgcChina/LocalizationHub`。在线模块会对照已校验的 `.source` 原件保留用户修改，无法识别来源时优先保留本地同名键。不要为了测试覆盖用户文件。 |

**Mochie 的实际例子**　Water 的「湿润度」区域中，贴图尺寸使用独立整数下拉，标题右边的 `Bake` 另走按钮绘制。即使词典里有 `Bake → 烘焙`，也要确认按钮调用经过翻译。排查这类问题时，先找该按钮的绘制方法，再决定是否要改词典。

**动态文案**　`UiCatalog.Text` 先精确匹配，再调用可选的 `Format`。仅新增 `"Showing atlas {0} of {1}"` 不会自动匹配已经拼好的 `"Showing atlas 2 of 5"`。可参考 `BakeryAdapter.Dynamic`，识别固定句式，用 `Catalog.Lookup` 取模板，保留原始变量，未识别时返回 `null`。不要在格式化回调中对同一原文递归调用 `Text`。词典键唯一，键值不留空。逐一核对占位符、换行和富文本标签。

**下拉选项**　普通选项只翻译显示副本。需要枚举映射时，按 `ScopedImGui.Special` 实际支持的重载填写 `enumTypes` 和必要的 `enumFields`。嵌套类型用 `完整类名+枚举名`，字段用 `完整类名.字段名`，词典键使用枚举成员原名。Bakery 有值为 6、100、101、1000 的选项。不能把下拉索引写回原始字段。未知值或不支持的类型保留原控件。

## 4. 验收与交付

- **范围正确**　只翻译目标插件的显示内容。按钮文字可以翻译，输入框中的同一串文字、路径、对象名、序列化字段、材质属性 ID、关键字、折叠状态键和菜单命令路径保持原样。不要全局替换 Unity 控件或全部字符串常量。
- **实际显示**　检查 Unity 编译和新增报错。打开真实窗口，核对标签、提示、折叠区和下拉框。记录至少一组实际显示的原文与译文。核对一个别的插件窗口和一项原始数据。方法数、调用数、词条数都不能说明完整覆盖率。
- **可撤销**　确认停用恢复原文，重新启用及连续重载不会重复挂接。缺少目标插件时应能编译并等待。使用临时对象或已有窗口，避免保存场景。Bakery 打开窗口可能写入设置，Mochie 的清除按钮会删贴图。显示验证无需执行烘焙、清理、上传或更新。
- **能维护**　保留已有模块 ID、GUID 和用户词典。新增资源带上对应的 `.meta`。源码的 `Tools~/build.py` 会检查注册表、在线源文件和全部内置词典。新模块使用专用词典结构时请补充对应的字段检查。重要更新按项目约定同步版本、说明、变更记录和踩坑经验。发行文件不夹带原插件、用户数据或测试对象。

交付时写明 **插件与已测版本、实际汉化位置、停用和重载结果、未验证项、原插件文件是否变动**。只有静态检查时明确写「未在 Unity 实测」。本次接入若遇到新的特殊绘制方式，请把排查方法记下来，供下次更新复用。
