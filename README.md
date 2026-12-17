# LGC 汉化中心

在 Unity 的 **LGC → 汉化中心** 为 Mochie Shaders、Bakery、Modular Avatar、VRCFury 和 VRChat SDK 分别安装简体中文界面。五份词典都在包内，选中某个模块才会安装到当前工程。中心只处理编辑器显示，原插件需另行安装。

[订阅地址](https://lgcchina.github.io/LGC-VRC-Packages/index.json) · [下载发行包](https://github.com/LgcChina/LGC_LocalizationHub/releases/latest) · [AI 接入指南](AI_LOCALIZATION.md) · [更新记录](CHANGELOG.md)

## 安装与升级

需要 Unity 2022.3 及 VRChat SDK Base 提供的 Harmony。同一工程选择一种安装方式。

- **VCC / ALCOM**　添加或刷新 [LGC VRC Packages](https://lgcchina.github.io/LGC-VRC-Packages/index.json) 订阅，搜索 **LGC 汉化中心**（`com.lgcchina.localization-hub`），安装到目标工程。
- **手动安装**　从 Release 下载 `com.lgcchina.localization-hub-*.zip`，解压到工程的 `Packages/com.lgcchina.localization-hub`，目录内应直接包含 `package.json` 和 `Editor`。
- **Unity 导入包**　打开工程，双击 Release 里的 `.unitypackage` 并完整导入到 `Assets/LGC/LocalizationHub`。

编译完成后进入 **LGC → 汉化中心**，在需要的模块上点 **安装并启用**。未安装原插件时会显示“等待原插件”。导入原插件后等待重新编译，必要时点 **重新检测**、重新选中材质或重开窗口。停用只撤销对应模块的显示修改。MA、VRCFury 和 SDK 在启用后还能单独开关中文组件标题。

## 从旧版迁移

包合集订阅地址沿用原地址。汉化中心有独立的包 ID，旧版用户需要手动迁移。下架旧条目不会自动替换工程中的包。

- **旧 MA / VRCFury / SDK 中文拓展**　先备份 `com.lgcchina.ma-fury-localization` 中 `Editor/Localization` 下自行编辑过的 JSON。停用旧模块并移除旧拓展，保留原插件。在中心分别安装需要的模块。若检测到旧拓展，中心会跳过这三个模块，避免重复汉化。需要保留自定义译文时，将修改合并到当前工程的用户词典，点 **重载词典**。
- **旧 Mochie Shaders 中文整包**　旧包 `com.lgcchina.mochies-shaders` 含着色器本体。**请先备份工程，在副本中验证迁移。** 按 [Mochie 官方项目](https://github.com/MochiesCode/Mochies-Unity-Shaders) 的说明迁移到原版，检查材质引用、贴图和实际渲染效果，再启用中心的 Mochie 模块。中心不会卸载旧包、安装着色器或改写材质引用。
- **已有汉化中心**　沿用同一种安装方式升级。保留用户词典和启停设置，原有 MA、VRCFury、SDK 词典可以继续使用。无需另下离线包，也无需清空配置。

## 可选模块

| 模块 | 当前范围 |
| --- | --- |
| Mochie Shaders | 材质属性、折叠标题、提示、部分下拉选项、右键菜单、深度光源、水体湿润度与烘焙面板 |
| Bakery GPU Lightmapper | 烘焙主窗口、灯光、光照贴图组、分区、体积、项目设置、部分工具窗口和提示 |
| Modular Avatar | 翻译加载器、组件标题、菜单、字段和提示。要求 MA 1.10.0 或更高版本 |
| VRCFury | 组件、动作、SPS、选项和提示 |
| VRChat SDK | 支持的 SDK 组件、设置、登录和上传界面 |

开关按用户和工程路径记忆。**卸载** 会先备份当前词典。移除整个工具前可先停用各模块，再通过原安装方式移除，用户词典会保留在工程的 UserSettings 中。

## 维护译文

从窗口底部进入 **词典目录**，或用各卡片的 **详情 → 定位词典**。用户文件存放在工程内的 `UserSettings/LgcChina/LocalizationHub`。编辑已安装的 UTF-8 JSON 后点击 **重载词典**。保留各模块原有结构、格式占位符和换行。替换有改动的词典及卸载时仅保留最近一份同名 `.bak`，重要改动请另行备份。

Mochie 和 Bakery 的 `entries` 按完整英文原文匹配，大小写、空格和换行都需要一致。每个键只能出现一次。Bakery 部分下拉选项使用原枚举成员名作键，动态文本需要保留数字占位符。

```json
{
  "entries": [
    { "key": "Wetness", "value": "湿润度" },
    { "key": "Bake", "value": "烘焙" }
  ]
}
```

更新主包后，Mochie 和 Bakery 自动补用内置词典中新出现的键。已有键以本地译文为准。需要采用所有新版译文时，备份后点击 **恢复内置词典**。MA、VRCFury 和 SDK 使用各自的词典结构，更新后继续使用现有用户文件。要采用新版的整份词典，请先另存自定义修改，再点 **恢复内置词典** 并手动合并改动。

开启 Mochie 或 Bakery 详情中的 **收集未翻译的英文标签**，浏览需要排查的窗口和面板，再导出 JSON。收集只在本次会话的本地内存中进行，每个模块最多 2000 条。它仅覆盖已接入绘制入口中的部分短英文，无法自动发现绕过入口的弹窗和多行帮助文本。先人工排除专名和无关文字，填入译文后再合并到词典。导出文件包含空值，不能直接覆盖现用词典。

## Bakery 使用和兼容性

导入原版 Bakery 后，在 **LGC → 汉化中心 → 工具** 中找到 **Bakery GPU Lightmapper**，点击 **安装并启用**。通过原菜单 **Bakery → Render lightmap...** 打开窗口。启用了 Tools 菜单选项时，入口在 **Tools → Bakery**。切换汉化不需要重新烘焙。用 **详情 → 定位词典** 可编辑当前工程的 `bakery.zh-Hans.json`。

本版依据原版窗口标示的 1.98 制作。保留 Unity 的菜单命令路径、对象类型、资产名、格式名和用户输入。原生进度窗口、控制台日志、外部程序、未接入的烘焙流程弹窗和第三方扩展可能仍显示英文。未验证其他 Bakery 版本。检测按类型与方法签名进行，入口不匹配时查看模块详情。

**测试注意事项**  打开 Bakery 烘焙窗口可能创建隐藏的光照数据对象，窗口绘制时也可能保存设置。验证显示时优先读取已打开的窗口或使用临时对象。检查标签无需点击烘焙、清除、清理缓存、恢复设置或修改内置着色器。

## 维护代码和排错

点击窗口底部的 **AI 接入指南** 可在文件管理器定位 [AI_LOCALIZATION.md](AI_LOCALIZATION.md)。文档附有新工具接入示例、漏翻排查步骤和可直接复制的提示词。

- `Editor/Core/LocalizationTool.cs` 注册模块，`HubModule.cs` 负责检测、校验、安装与还原，`HubStorage.cs` 管理路径、原子写入及配置。`Editor/Adapters` 下每个目标有独立显示适配器。新增工具时使用稳定的模块 ID、目标包名、独立 Harmony ID 和可撤销的启停方法，在注册表中接入检测、状态、词典和入口。内置词典按稳定 ID 存放在 `Editor/Data` 下，安装时只读取本地文件。
- 上游仅增加或调整文案时，优先维护词典。若重命名方法、改变参数签名或改用新的绘制方式，还需调整对应适配器。遇到跳过的入口可展开详情排查。未知文字保留原样。
- 新增 IMGUI 插件可参考 `Editor/Adapters/Bakery/BakeryAdapter.cs`。用 `UiCatalog` 管理词典、显示副本和缺词。通过 `ScopedImGui.Attach` 指明目标类型、方法和参数，只在这些调用点翻译标准控件的显示参数。不能全局改写所有字符串常量、输入框值、路径或 Unity 公共控件。UI Toolkit、自绘控件和特殊动态文本需另行接入。
- Bakery 可以安装在 Assets 下，通过编辑器窗口和辅助类型检测，独立于 MA/Fury 冲突判断。枚举下拉的索引与原值常常不同，例如 MonoSH 为 6、两种 OIDN 分别为 100 和 101，部分 Auto 为 1000。仅为明确列出的枚举和序列化字段映射文字，保留原始值。遇到不支持的类型或未知选中值时回退到原控件。
- Mochie 使用英文标题定位折叠状态、文档和剪贴板。翻译仅作用于绘制时的字符串和 GUIContent 副本。不要翻译材质属性 ID、材质名、贴图名、关键字、路径、预制件 GUID 或枚举数值。原生材质枚举还需校验目标编辑器程序集及所有目标材质，防止误翻其他着色器。
- Water 的贴图尺寸使用独立的整数下拉绘制方法。烘焙按钮和深度光源弹窗也绕开通用材质标签接口。只补词典无法覆盖这些入口。测试烘焙界面时使用临时材质并禁用按钮，原版 **清除** 会删除烘焙贴图文件。深度光源灯泡依据功能开关出现，不能据此判断场景缺少灯光。
- 中文工程路径下，某些 Unity Mono 环境调用 `Assembly.GetName()` 会报告 `Illegal byte sequence`。优先按程序集限定名获取类型，枚举可选插件时读取 `Assembly.FullName`。不要直接修补 SDK 闭合泛型约束检查器，沿用带范围检查的显示调用。
- 两种发行格式共用脚本和资源 GUID。保持 `.meta`、包名、程序集名、工具目录和配置键稳定。若同一工程同时存在两个副本，先备份用户词典，再保留一种安装方式。菜单提示缺少 SDK 时，检查 SDK Base、脚本编译和 Harmony 引用。

## 生成发行包

在源码根目录使用 Python 3.10 及以上版本执行 `python Tools~/build.py --out ../dist`。脚本仅随源码提供，检查模块注册、词典、版本和 GUID，生成 VPM ZIP、Unity 导入包、`package.json` 与 `SHA256SUMS.txt`。发布时将这四个文件放在相同版本的 GitHub Release 下。更新版本时同步修改包清单、下载链接和工具版本常量，保留已有的资源 GUID。

在本次 Unity 2022.3 测试中，带原文件名的 gzip 头会导致导入器显示空列表。脚本使用无文件名的 gzip 头。发布前请预检导入列表，并在未安装另一种发行格式的环境中做首次导入测试。

## 验证范围

0.3.0 在已有的 Unity 2022.3.22f1 Worlds 工程验证了升级、五个模块的检测、指南定位和三份新增内置词典的安装、重载及停用。SDK 已接入并确认 “Raycast Direction” 显示为“射线方向”。工程未安装 MA 或 VRCFury，这两个模块只验证了词典读取及等待状态，尚未验证实际组件界面。

0.2.0 在 Unity 2022.3.22f1 的 Worlds 工程中验证了 Bakery 1.98 的 23 个方法和 414 处显示调用的接入，抽查了主窗口上下半区、悬停提示和临时光照贴图组检查器的实际绘制。核对了 15 组枚举的 61 个值、动态路径与名称保留、重复重载和单独启停。接入数量不代表完整覆盖率。没有运行烘焙、清除、远程服务或更新程序。

首次验证环境为 Windows、Unity 2022.3.22f1、Mochie 2.0.3 和 VRChat SDK Base / Worlds 3.10.7。检查过插件识别、下载、哈希拒绝、启停、Mochie 深度光源和水体控件实际绘制，以及非 Mochie 材质的枚举隔离。验证了 SDK 显示入口的加载，未登录或上传。测试工程未安装 MA 或 VRCFury，两者只验证了词典安装和等待状态。尚未穷举所有着色器、移动平台、付费扩展或第三方插件组合。

本项目许可见 [LICENSE.md](LICENSE.md)，上游素材来源与许可见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
