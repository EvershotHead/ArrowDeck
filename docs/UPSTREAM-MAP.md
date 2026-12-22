# Glyph 上游代码与 ArrowDeck 能力映射（Milestone 0）

> 基线版本：`0ae2a02ae3e53e268a4461e4ea9bab9bf187c86d`
> 原则：保留上游成熟底层设施（Win32 低级键盘 Hook 封装、Win32 互操作、托盘 NotifyIcon 生命周期、自启动注册表封装、异步 Channel 日志、WPF-UI 设置窗口控件、SharpVectors SVG 渲染依赖、NuGet/.NET SDK 与 GitHub Actions 发布链路）；把产品差异集中在四方向输入、应用数据模型、冲突/分配算法与右侧战备式 HUD。

## 1. 核心能力映射表

| 本项目需要的能力 | Glyph 原有实现（文件 / 类 / 方法） | 结论与具体策略 |
|---|---|---|
| 全局键盘监听（WH_KEYBOARD_LL、注入过滤、Suppress） | `src/Glyph.Win32/Hooks/KeyboardHook.cs`：`KeyboardHook.Start/Stop/Dispose/HookCallback`；已过滤 `LLKHF_INJECTED` 与 `LLKHF_LOWER_IL_INJECTED`，通过 `KeyboardHookEventArgs.Suppress` 返回 `1` 吞键；`src/Glyph.Win32/Interop/NativeMethods.cs`：`SetWindowsHookEx`、`UnhookWindowsHookEx`、`CallNextHookEx`、`KbdLlHookStruct` | **原样复用底层 `KeyboardHook`**，在其上层新增适配层（`KeyboardHookAdapter` / `LeaderKeyController`）与 `DirectionInputController`。状态机在 Hook 回调内只做内存计算返回 `Suppress`，所有 UI 更新与进程启动投递到 WPF Dispatcher / 后台任务。 |
| 长按去重与按键抬起配对 | `src/Glyph.App/GlyphHost.cs`：`_currentlyDown`（仅用于计算修饰键状态，**未做普通键 repeat 去重**） | **适配/重写**。在 `DirectionInputController` 中维护按下键集合与“已吞 DOWN 待吞 UP”集合：长按 repeat 只吞键不追加方向；只有对应 DOWN 被我们吞掉时才吞 UP，防止前台应用出现“卡住按键”或孤儿 keyup。 |
| 序列匹配（仅方向、无前缀冲突即输即中） | `src/Glyph.Core/Engine/SequenceEngine.cs`、`Trie.cs`（`Trie<TValue>` 泛型）、`EngineResult.cs`；基于 `char` 序列 + PUA 命名键 token，含 Per-App 合并、消歧延迟、超时禁用逻辑（代码注释 `Removed session timeout logic`） | **保留 `Trie<T>` 与 `SequenceEngine` 源码不破坏（上游测试继续通过），但 ArrowDeck 运行期不复用 `SequenceEngine`**。新写纯 `Direction` 域的 `SequenceMatcher`（基于字典前缀集/Trie，输出 `NoMatch` / `PartialMatch` / `ExactMatch`）与 `SequenceValidator`、`SequenceGenerator`，全部放入 `Glyph.Core`（`net8.0`）便于单元测试。 |
| 物理键 → 方向唯一映射 | `src/Glyph.Core/Input/KeyStroke.cs`（`FromVkCode` 将 A–Z 映射为大小写 char，支持数字/标点/修饰键） | **新写唯一映射 `DirectionKeyMap`**：固定 `W(0x57)→Up`、`A(0x41)→Left`、`S(0x53)→Down`、`D(0x44)→Right`；提供入口键名称/VK 解析工具。UI、Hook、配置、测试统一调用，不各自实现。 |
| 主界面：右侧纵向应用清单 HUD | `src/Glyph.App/Overlay/OverlayWindow.xaml(.cs)` + `src/Glyph.App/Services/OverlayWindowPresenter.cs` + `src/Glyph.Core/Overlay/*` | **重写为独立 `StratagemHudWindow`**（`UI/Hud/`）。原 Overlay 是“面包屑标题 + 下一步按键 KeyCap 列表”（`OverlayBuilder` 生成 `key → label`），与产品形态不符。仅借鉴其窗口属性经验：`WindowStyle=None`、`AllowsTransparency=True`、`Background=Transparent`、`ShowActivated=False`、`Focusable=False`、`ShowInTaskbar=False`，以及设备像素↔DIP 转换方式。HUD 额外加 `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW` 确保绝不抢焦点，主面板自绘深色战术风格，不依赖面包屑模型。 |
| 动作执行 / 启动应用 | `src/Glyph.Core/Actions/ActionRequest.cs`；`src/Glyph.Actions/ActionRuntime.cs`：`LaunchWithCwdAsync`（`UseShellExecute=true`、分离 `FileName`/`Arguments`/`WorkingDirectory`）、`LaunchAsync`（`WindowStyle=Hidden`）；`src/Glyph.App/Services/ActionRuntimeExecutor.cs` | **适配思路、新写 `ApplicationLauncher`**。上游启动器混合了 `type`/`send`/`steps`/媒体控制等通用宏能力，吞掉异常只写日志无返回值，`LaunchAsync` 还设了隐藏窗口。ArrowDeck 只保留“启动应用”：`FileName` 与 `Arguments` 分离；`.exe` 用 `UseShellExecute=false`，`.lnk`/URI 用 `UseShellExecute=true`；预检 `File.Exists` 与 `WorkingDirectory` 有效性；返回结构化 `LaunchResult` 供 HUD 和设置界面显示成功/失败。不在 Hook 回调中调用 `Process.Start`。 |
| `.exe` / `.lnk` 解析与应用图标 | 上游**无快捷方式解析与图标服务**（仅 `ActionRuntime.FindChrome` 猜测 Chrome 安装路径，`WindowManager` 操作前台窗口） | **新写**：`IShellLinkW` + `IPersistFile` COM P/Invoke 解析 `.lnk` 的 Target/Arguments/WorkingDirectory/IconLocation（不新增 NuGet）；`IShellItemImageFactory`（首选，高 DPI 清晰）+ `SHGetFileInfo`（兜底）提取图标并缓存为 PNG 到 `%APPDATA%\ArrowDeck\icons\`；支持 Start Menu `.lnk` 扫描挑选、自定义 PNG/ICO 复制到用户数据目录。 |
| 托盘菜单 | `src/Glyph.App/Tray/TrayIconService.cs`（`NotifyIcon` + 双击打开 GUI + 右键自定义菜单窗口）、`TrayMenuWindow.xaml(.cs)` | **适配复用**：保留 `NotifyIcon` 生命周期、避免重复创建窗口、光标附近弹出并夹取到工作区逻辑。重写 `TrayMenuWindow` 为中文化菜单：打开设置、显示/隐藏指令面板、进入/退出指令输入、开机启动开关、打开配置目录、打开日志目录、关于、退出。`Text = "ArrowDeck"`。 |
| 开机启动 | `src/Glyph.App/Startup/StartupManager.cs`（`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`） | **适配复用**：`ValueName` 改为常量 `"ArrowDeck"`（**不读写 `"Glyph"` 注册表值**，不影响用户机器上原有的 Glyph 配置），公开接口支持返回操作结果/异常日志以便设置页提示。 |
| 配置持久化 | `src/Glyph.App/Config/AppConfig.cs`（`%APPDATA%\Glyph\config.json`，无 schemaVersion、无原子写入、catch 吞错）、`Config/KeymapYamlLoader.cs`（`%APPDATA%\Glyph\keymaps.yaml`，YamlDotNet） | **新写 `ApplicationRepository` / `ArrowDeckConfig`**：统一写入 `%APPDATA%\ArrowDeck\config.json`（`schemaVersion: 1` + `settings` + `applications`），`JsonStringEnumConverter` 序列化方向名，原子写入（临时文件 + 覆盖移动），缺失字段自动补默认值，未知更高 `schemaVersion` 提示并备份，损坏 JSON 自动改名备份为 `.corrupt-<时间>.json` 后恢复默认配置。不读写 `%APPDATA%\Glyph`，MVP 不再使用 YAML。上游 `AppConfig`/`YamlKeymapProvider` 不再由 ArrowDeck 入口调用。 |
| 日志 | `src/Glyph.Core/Logging/Logger.cs`（`System.Threading.Channels` 单消费者后台写盘，进程退出 `Shutdown`） | **适配复用**：增加可配置初始化方法（设置子目录名/文件名前缀，默认 ArrowDeck 使用 `ArrowDeck\logs\arrowdeck_yyyy-MM-dd.log`），保留不抛异常的安全写入和 `ProcessExit` 关闭；增加单文件大小上限/旧日志清理，日志只记状态切换、匹配结果名称、Hook 注册/释放、启动结果，**不记录普通按键流**。 |
| 主题 / 视觉参数 | `src/Glyph.App/Overlay/Theming/ThemeManager.cs` + `ThemesJson/*.json`（释放到 `%APPDATA%\Glyph\themes`、FileSystemWatcher 热更新、写入 `Glyph.Overlay.*` 资源键） | **主 HUD 不复用 `ThemeManager`**（避免继续写 `%APPDATA%\Glyph` 和面包屑 KeyCap 主题）。ArrowDeck HUD 使用自身主题资源字典 + 设置中可选战术配色（深灰战术默认 / 暗夜蓝 / 高对比），透明度、缩放、字号、箭头大小、行距、图标大小、锚点、偏移等直接绑定到 HUD 参数。设置窗口继续用 WPF-UI `FluentWindow`（上游已有依赖，不引入第二套 UI 框架）。 |
| 中文 / 英文本地化 | 上游**无本地化框架**，UI 文本硬编码于 XAML 与 `.cs` | **新写 `Localization/`**：`Strings.zh-CN.json`（默认）与 `Strings.en-US.json` 作为 EmbeddedResource，配 `Localizer`（支持实时切换通知与格式化字符串）+ XAML 标记扩展。所有按钮、标签、提示、对话框、托盘、HUD 状态文字集中读取，不在 ViewModel/逻辑里散落中文硬编码。 |
| 多显示器 / DPI / 不抢焦点 | `src/Glyph.Win32/Windowing/MonitorHelper.cs`（仅光标所在或主屏工作区）、`WindowEffects.cs`（DWM 背景/圆角）、`WindowManager.cs`（`SetWindowTopmost`） | **扩展 `MonitorHelper`**：增加 `EnumDisplayMonitors` 枚举全部显示器及工作区（物理像素）与设备名；HUD 按设置的显示器索引选择，找不到时回退主屏；用 `TransformFromDevice` 换算 DIP，`LayoutTransform` 做缩放，监听 `SystemEvents.DisplaySettingsChanged` 与 `WM_DPICHANGED` 重新定位并夹取到可见工作区。默认不强制 `Topmost`（设置提供置顶开关）。 |
| 单实例运行 | 上游**无**（实测可重复启动） | **新写**：`App.OnStartup` 使用命名 `Mutex`（`Local\ArrowDeck.SingleInstance`），重复启动时直接退出（或通知已有实例打开设置），避免重复注册全局 Hook。 |
| 通用 Keymap Editor / Per-App 分层 / 动作宏入口 | `src/Glyph.App/UI/KeymapEditorPage.xaml(.cs)`、`KeymapBindingEditor.xaml(.cs)`；`SettingsWindow` 的 “Open Keymap Editor” 按钮；`default_keymaps.yaml`（227 条默认绑定）；`MainWindow.xaml`（早期原型窗口） | **隐藏/移除用户入口**：重写 `SettingsWindow` 为“应用管理 / 指令面板 / 行为 / 外观 / 关于”五个标签页，不再创建 `KeymapEditorPage`；新 `ArrowDeckHost` 取代 `GlyphHost` 成为唯一运行宿主，不再加载 `keymaps.yaml` 和 `SequenceEngine`；移除不再使用的 `MainWindow` 原型窗口与 `GlyphHost`（已完成依赖分析：仅 `App.xaml.cs` 引用 `GlyphHost`），保留 `SequenceEngine`/`Trie`/`KeyStroke` 等 Core 底层类型并通过其测试。 |
| 自动更新 / 打包 / CI 发布 | `.github/workflows/ci-dotnet.yml`、`.github/workflows/release.yml`（`win-x64`/`win-arm64` self-contained single-file zip + `SHA256SUMS` + `softprops/action-gh-release@v2`）、`packaging/winget`、`packaging/scoop`、`fix-winget-hashes.ps1` | **适配复用 GitHub Actions 发布机制**：CI 测试步骤显式改为 `dotnet test Glyph.sln`；release 产物改名 `ArrowDeck-<rid>-<tag>.zip`，zip 内顶层为 `ArrowDeck/`，包含 `ArrowDeck.exe`（通过 `<AssemblyName>ArrowDeck</AssemblyName>` 输出，不改项目文件夹/命名空间 GUID 以免无谓破坏上游 diff）、`LICENSE`、`THIRD-PARTY-NOTICES.md`、`README.txt` 及第三方许可文件。明确不打包 `assets/local-only/` 与 Wiki 箭头。`packaging/winget` 与 `scoop` 属上游 `HasNate618.Glyph` 历史清单，不用于本分支发布。新增 `scripts/publish.ps1` 供本地一键发布并生成哈希。 |

## 2. 项目命名空间与目录落位说明

为减少上游文件移动带来的无意义 diff、便于将来 `git fetch upstream` 合并修复，保留上游 4 个项目路径与项目名（`Glyph.Core`、`Glyph.Win32`、`Glyph.Actions`、`Glyph.App`）：

- `src/Glyph.App/Glyph.App.csproj` 设置 `<AssemblyName>ArrowDeck</AssemblyName>`，最终可执行文件为 `ArrowDeck.exe`（输出目录中主程序集为 `ArrowDeck.dll`，pack URI 使用 `pack://application:,,,/ArrowDeck;component/...`）。
- 新增代码按职责放入现有项目子目录，命名空间使用 `ArrowDeck.*`：
  - `src/Glyph.Core/Directions/`（`ArrowDeck.Core`）：`Direction`、`DirectionKeyMap`、`DirectionSequence`、`SequenceValidator`、`SequenceGenerator`、`SequenceMatcher`。
  - `src/Glyph.Core/Applications/`（`ArrowDeck.Core.Applications`）：`ApplicationEntry`、`ArrowDeckSettings`、`ArrowDeckConfig`、`ApplicationRepository`（纯 C# + `System.Text.Json`，可跨平台单测）。
  - `src/Glyph.Core/Input/` 下新增（`ArrowDeck.Input`）：`DirectionKeyEvent`、`InputEffect`、`DirectionInputController`（纯 C# 输入状态机，不依赖 WPF/Win32，可单测）。
  - `src/Glyph.App/Input/`（`ArrowDeck.Input`）：`KeyboardHookAdapter` / `LeaderKeyController`（桥接 `Glyph.Win32.Hooks.KeyboardHook` 到核心状态机）、本地测试桥（默认关闭）。
  - `src/Glyph.App/Applications/`（`ArrowDeck.Applications`）：`ShellLinkReader`、`ApplicationDiscovery`、`ShellIconProvider`、`ApplicationLauncher`。
  - `src/Glyph.App/UI/Hud/`（`ArrowDeck.UI.Hud`）：`StratagemHudWindow`、`DirectionGlyph`、行视图模型。
  - `src/Glyph.App/UI/Settings/`（或改造 `UI/SettingsWindow.xaml`）：中文应用管理设置界面 + 应用编辑对话框。
  - `src/Glyph.App/Localization/`（`ArrowDeck.Localization`）：资源 JSON 与 `Localizer`。

这样既不破坏上游项目引用结构，又满足指南第 4 节“优先把逻辑放进上游现有、职责相同的项目/命名空间中”的要求。
