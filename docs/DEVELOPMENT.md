# ArrowDeck 开发与调试指南

本文档面向后续维护者，说明构建依赖、测试、隔离运行、诊断桥与发布流程。

## 1. 开发依赖与项目结构

- 操作系统：Windows 11 x64（或 Windows 10 22H2+）。
- .NET SDK：本机验证使用 `9.0.300`（也兼容支持 `net8.0` 的 .NET 8 SDK；仓库无 `global.json`）。
- Git：保留上游完整提交历史；不要改写或强推上游分支。

解决方案 `Glyph.sln` 包含：

| 项目 | TargetFramework | 作用 |
|---|---|---|
| `src/Glyph.Core` | `net8.0` | ArrowDeck 四方向核心模型、序列校验/分配/匹配、输入状态机、配置 JSON 仓库、日志；另保留上游 `Trie` / `SequenceEngine` / `KeyStroke`（上游测试覆盖） |
| `src/Glyph.Win32` | `net8.0` | Win32 互操作：`KeyboardHook`（WH_KEYBOARD_LL）、`NativeMethods`、`MonitorHelper`（含多显示器枚举）等 |
| `src/Glyph.Actions` | `net8.0` | 上游通用宏/媒体动作项目，**保留编译但 ArrowDeck 主程序不再引用**（ArrowDeck 不会发送按键宏或打字） |
| `src/Glyph.App` | `net8.0-windows` | ArrowDeck WPF 应用：`<AssemblyName>ArrowDeck</AssemblyName>` 输出 `ArrowDeck.exe`；包含托盘、设置、编辑对话框、HUD、Shell 图标/快捷方式/启动器、本地化、诊断桥 |
| `tests/Glyph.Core.Tests` | `net8.0` | 纯 C# 核心逻辑单元测试（不依赖 WPF） |
| `tests/ArrowDeck.WinTests` | `net8.0-windows` | Win32 真实 Hook 生命周期与注入过滤、`.lnk` 读写、图标缓存、真实启动器、WPF 编辑对话框冲突校验测试 |

NuGet 依赖（仅 `Glyph.App` 运行时）：
- `WPF-UI 4.2.0`（MIT）
- `SharpVectors.Wpf 1.8.5`（BSD-3-Clause，仅用于用户本地可选 SVG 渲染）

已移除的上游应用侧依赖/引用：`YamlDotNet` 包、`Glyph.Actions` 项目引用、面包屑 `OverlayWindow`、`KeymapEditorPage` / `KeymapBindingEditor`、`ThemeManager`、`AppConfig`、`default_keymaps.yaml`。因此 `ArrowDeck.exe` 运行期完全不读写 `%APPDATA%\Glyph`，也不支持通用键位映射宏。

## 2. 常用构建与测试命令

```powershell
dotnet restore Glyph.sln
dotnet build Glyph.sln -c Debug --no-restore
dotnet test Glyph.sln -c Debug --no-build
```

> 上游基线注意事项（见 `docs/BASELINE.md`）：上游 `Glyph.sln` 原本没有包含 `tests/Glyph.Core.Tests`，且 `SequenceEngineTests.cs` 引用了已改名的 `EngineResult.NextAction` 导致测试编译失败。本项目已把 `.NextAction` 修正为当前的 `.Action` 并把两个测试项目都加入了 `Glyph.sln`，因此现在 `dotnet test Glyph.sln` 会真正编译并执行全部测试（上游 9 个测试保持通过）。

> 当前测试规模（2026-12-25）：**132 个测试全部通过**（`Glyph.Core.Tests` **111** 个 + `ArrowDeck.WinTests` **21** 个）。
>
> **SDK 不在系统默认目录时的运行方式**：若 PATH 上的 `dotnet` 只有运行时没有 SDK（例如 `C:\Program Files\dotnet` 无 `sdk` 目录），而完整 SDK 位于其他目录（如本机 `D:\AIWorkspace\sts2lan-steam\tools\dotnet\dotnet.exe`），请直接调用该完整路径的 `dotnet.exe` 构建；运行 `test` 时把 `DOTNET_ROOT` 和 `DOTNET_ROOT_X64` 设为**装有 .NET 8 运行时的目录**（如 `C:\Program Files\dotnet`），否则 VSTest 会把 `DOTNET_ROOT` 指向无 .NET 8 运行时的 SDK 目录导致 `testhost.exe` 启动失败。自包含发布包不依赖本机运行时。

### 编译警告基线

完整 `clean` 后重建约有 **9 个上游既有警告**（全部位于未修改的上游 `Glyph.Win32` 和 `Glyph.Actions` 源码中：`CS0219` 1 个、`CA1416` 7 个、`CS1998` 1 个）；`Glyph.App`（ArrowDeck 自身代码）为 **0 警告**。

Debug 与 Release 均会正常生成原生启动器 `src/Glyph.App/bin/<配置>/net8.0-windows/ArrowDeck.exe`，可直接运行该 exe 或使用 `dotnet run --project src/Glyph.App/Glyph.App.csproj -c Debug`。

> 杀毒软件提示：如果本机杀毒软件（例如 Avast 的行为启发式 `IDP.Generic`）将新编译的未签名 `ArrowDeck.exe` 误判并隔离，请先在你使用的杀毒软件中将项目目录（或隔离区中的 `ArrowDeck.exe`）恢复并加入信任/例外后再构建运行；不要用其他方式掩盖 Hook 特征。

## 3. 隔离配置目录运行（保护用户真实配置）

ArrowDeck 所有路径经 `AppPaths` 解析：

- 默认配置目录：`%APPDATA%\ArrowDeck`
- 如果设置了进程级环境变量 **`ARROWDECK_CONFIG_DIR`**，配置、日志、图标缓存、本地 `arrows/` 目录全部改到该目录下。自动化测试与开发调试**必须设置该环境变量**以免污染你的正式配置：

```powershell
$env:ARROWDECK_CONFIG_DIR = "D:\Temp\arrowdeck-dev-config"
$env:ARROWDECK_TEST_BRIDGE = "1"   # 可选：开启本地诊断管道（见下节）
dotnet run --project src/Glyph.App/Glyph.App.csproj -c Debug
```

两个测试项目（`Glyph.Core.Tests` 与 `ArrowDeck.WinTests`）都在各自的 `TestIsolationInitializer` 模块初始化器中自动设置了独立的临时 `ARROWDECK_CONFIG_DIR`，因此单元测试日志不会写进真实用户目录。

## 4. 本地诊断桥（仅测试开启，正常用户默认关闭）

- **开启条件**：进程启动前环境变量 **`ARROWDECK_TEST_BRIDGE=1`**。正常双击运行永远不会开启。
- **传输方式**：本机命名管道 `\\.\pipe\ArrowDeck.TestBridge.<当前用户 SID>`，仅监听本机字节流（默认 DACL 仅创建者/SYSTEM 完全控制）。服务端为 4 个独立工作循环，每个请求完成后直接 `Dispose` 句柄（不调用 `Disconnect`），杜绝连续请求间的句柄重连竞态。
- **客户端脚本**：`scripts/Invoke-DiagnosticCommand.ps1`（在当前 PowerShell 会话内用 `&` 调用，避免 `powershell.exe -File` 转义 JSON 引号问题）。

### 支持的命令（白名单，无任意代码执行）

| `cmd` | 主要参数 | 用途 |
|---|---|---|
| `ping` | 无 | 返回键盘/鼠标 Hook 状态与错误（`hookRunning`、`hookError`、`mouseHookRunning`、`mouseHookError`）、暂停状态 `paused`、托盘提示 `trayTooltip`、输入状态、当前 buffer、最近效果、设置、应用列表、HUD 可见性/位置/状态/行数/`WS_EX_NOACTIVATE` 样式、当前前台窗口句柄 |
| `key` | `vk`, `isDown`, `injected` | 通过 `ProcessExternalKeyForTest` 送入与真实 Hook **完全相同的 `KeyboardHookAdapter`** 入口（`injected=true` 时设置 `LLKHF_INJECTED` 测试过滤）并同步在 UI 线程处理效果，返回 `suppress`、`state`、`buffer`、`effects` |
| `setPaused` | `paused` (`true`/`false`) | 调用 `App.SetPaused(paused)` 直接设置暂停/恢复状态（卸载/恢复键盘与鼠标钩子、隐藏/还原 HUD、重置输入跟踪、更新托盘提示）并返回状态快照 |
| `togglePauseFromTrayMenu` | 无 | 打开真实 `TrayMenuWindow` 并调用其暂停菜单项动作 `PerformPauseToggle()`（模拟用户点击右键菜单的“暂停/恢复”，走完整 `TrayIconService -> App -> ArrowDeckHost` 链路），返回状态快照 |
| `tick` | 无 | 触发超时检查（用于超时状态测试） |
| `saveSettings` | `settings` | 调用 `Repository.SaveSettings` 并立即应用到运行时/HUD |
| `addFromFile` | `path`, `autoAssignSequence` | 走 `ApplicationDiscovery.InspectTarget` + `Repo.AddApplication`（与设置界面添加按钮同一核心流程） |
| `addApplication` / `updateApplication` / `removeApplication` | 字段同 `ApplicationEntry` | 直接对仓库 CRUD 做进程内验证 |
| `setEnabled` | `id`, `enabled` | 测试启用冲突拦截 |
| `openSettings` | `tab`（可选） | 打开中文设置窗口并切到指定标签页 |
| `startRecording` | 无 | 打开设置“指令面板”页并开始录制入口键，返回 `recording` 状态 |
| `recordMouseButton` | `button`（`XButton1`/`XButton2`/`Left`/`Middle`/`Right`） | 对真实 `SettingsWindow` 调用 `TryRecordMouseButton` 测试录制逻辑，返回 `accepted`/`recording`/`keyText`/`friendly` |
| `openEditDialog` | `id` 或 `targetPath`（可选） | 非模态打开编辑对话框并标记 `Tag="DiagEditDialog"` 以便截图 |
| `captureWindow` | `window` (`"hud"` / `"settings"` / `"editDialog"` / `"trayMenu"`)，`path`（`.png`），`mode`（settings 时指定 tab 索引） | 在进程内用 `RenderTargetBitmap` 导出真实窗口当前视觉树 PNG（实色底合成以避免 alpha 棋盘格），托盘菜单截图后自动收起 |
| `shutdown` | 无 | **先写完响应并关闭管道**，再调用 `Application.Shutdown()` 走完整 `OnExit`（验证 Hook 释放） |

示例：

```powershell
$env:ARROWDECK_CONFIG_DIR = "$env:TEMP\arrowdeck-e2e"
$env:ARROWDECK_TEST_BRIDGE = "1"
Start-Process src\Glyph.App\bin\Debug\net8.0-windows\ArrowDeck.exe
Start-Sleep -Seconds 3
& scripts\Invoke-DiagnosticCommand.ps1 -Command '{"cmd":"ping"}'
& scripts\Invoke-DiagnosticCommand.ps1 -Command '{"cmd":"key","vk":123,"isDown":true}'
& scripts\Invoke-DiagnosticCommand.ps1 -Command '{"cmd":"shutdown"}'
```

> **注意**：PowerShell 5.1 下若把含中文的 `.ps1` 文件交给 `powershell.exe -File` 执行，文件必须保存为 **带 UTF-8 BOM**，否则会被按 ANSI 解码。`edit`/`write` 工具与仓库内脚本本身均为 UTF-8（仓库内 `scripts/*.ps1` 均保持纯 ASCII 内容以避免该问题）。

## 5. 架构职责与唯一修改点

- **方向 ↔ 物理键唯一映射**：`src/Glyph.Core/Directions/DirectionKeyMap.cs`（`W=0x57→Up`、`A=0x41→Left`、`S=0x53→Down`、`D=0x44→Right`）。任何 UI、Hook、测试都从这里取映射，禁止另写映射表。物理方向键（`0x25`–`0x28`）明确不属于字母表。
- **入口键解析与保留键校验**：`ActivationKeyHelper.cs`。
- **序列规则**：`SequenceValidator.cs`（3–6 位、无前缀/重复、启用状态判定）、`SequenceGenerator.cs`（确定性排序、长度优先 4、全同向低优先级）、`SequenceMatcher.cs`（仅匹配启用应用）。
- **输入状态机**：`src/Glyph.Core/Input/DirectionInputController.cs`（纯内存无 UI/无 IO，维护 `_downKeys` 与 `_suppressedDownKeys` 配对）。修饰键跟踪在 `ModifierStateTracker.cs`。
- **Hook 适配**：`src/Glyph.App/Input/KeyboardHookAdapter.cs` 与 `ArrowDeckHost.cs`（Hook 回调只计算 `Suppress` 并 `Dispatcher.BeginInvoke` 投递效果；UI 效果处理与 `ApplicationLaunchRequested` 在 UI 线程触发，真正 `Process.Start` 在 `Task.Run` 后台线程执行）。键盘入口用 `Glyph.Win32.Hooks.KeyboardHook`（`WH_KEYBOARD_LL`）；当入口键为鼠标侧键 `MouseX1`/`MouseX2`（VK `0x05`/`0x06`）时 `ArrowDeckHost.SyncMouseHook()` 动态挂载 `Glyph.Win32.Hooks.MouseHook`（`WH_MOUSE_LL`，过滤 `LLMHF_INJECTED`），改回键盘键自动卸载。
- **HUD**：`UI/Hud/StratagemHudWindow.xaml(.cs)` + `HudViewModel.cs` + `UI/Common/DirectionGlyph.xaml`（内置原创 `DirectionGlyphs` 矢量几何或用户本地 SVG）。行视图模型在列表不变时原位更新属性，不在每次按键时重建集合容器。
- **图标与快捷方式**：`ShellIconProvider.cs`（`IShellItemImageFactory` -> `SHGetFileInfo` 兜底、`ConcurrentDictionary<string, Lazy<ImageSource>>` 单次提取缓存 + PNG 磁盘缓存、图标顺序加载避免 Shell COM 并发问题）与 `ShellLinkReader.cs`（通过 `WScript.Shell` `IDispatch` `InvokeMember` 读写 `.lnk`，避免手排 COM v-table）。
- **本地化**：`Localization/Strings.zhCN.json` 与 `Strings.enUS.json`（通过 csproj `LogicalName` 固定内嵌到主程序集，避免 `.zh-CN` 文件名被 MSBuild `AssignCulture` 拆成卫星程序集冲突）。**新增任何用户可见文本必须同时加进这两个 JSON 并保持键集合一致**，禁止在代码里硬编码中文 UI 文本。

## 6. 本地发布与打包

脚本：`scripts/publish.ps1`（见 Milestone 6 提交）。本地一键打包 `win-x64`：

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1 -Version 0.1.0-alpha.1 -Runtime win-x64
```

脚本使用上游 `release.yml` 同款参数（`--self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true`），在 staging 中组装 `ArrowDeck/` 顶层目录（放入 `ArrowDeck.exe` 单文件、`LICENSE`、`THIRD-PARTY-NOTICES.md`、`README.txt`，去掉 `.pdb`），用显式 `ZipArchive` 以标准正斜杠 `/` 写入 zip 条目，计算 SHA256 输出到 `SHA256SUMS-<runtime>.txt` 与 `SHA256SUMS.txt`，并检查 zip 内不包含 `local-only`、Wiki SVG、任何 `.svg` 或 `YamlDotNet.dll` / `Glyph.Actions.dll`。支持参数 `-Version`（默认 `0.1.0-alpha.1`）、`-Runtime`（`win-x64` 或 `win-arm64`）、`-OutDir`。

## 7. 需要用户本人完成的物理键盘手工验证清单

由于开发期间本机 CUA 按应用授权弹窗在无人值守时超时，以下项目通过单元测试、状态机集成测试与内部按键桥覆盖了逻辑，但仍建议用户在真实物理键盘上过一遍：

| 场景 | 操作与预期 |
|---|---|
| 记事本正常打字 | 不按 F12，在记事本里输入 `wasd` -> 记事本完整显示 `wasd`（ArrowDeck 完全放行） |
| F12 拦截 | 记事本保持前台，按 `F12`（HUD 变 LISTENING）再按 `W S A D` -> 记事本**没有**多出这些字母，HUD 上箭头依次高亮 |
| 长按去重 | 按 F12 后长按 `W` 1 秒 -> 只追加一个 `↑`；松开后再按 `W` -> 再追加一个 `↑` |
| 匹配启动 | 按 F12 输入某应用完整序列 -> 对应程序正常打开且窗口可见（未被隐藏），输入模式自动退出，随后按 W/A/S/D 能正常输入到新打开的窗口 |
| Esc / 再按 F12 | 输入中途按 Esc 或 F12 -> 退出输入，键盘恢复正常 |
| Backspace | 输入 3 个方向后按 Backspace -> 撤销最后 1 个方向；空序列按 Backspace 不退出 |
| 跨应用组合键 | 输入模式按 `Ctrl+W` -> 不追加方向（关闭当前标签/文档行为由前台应用决定）；Esc 仍能取消 |
| 强杀进程 | 任务管理器结束 `ArrowDeck.exe` -> 立即在记事本测试 W/A/S/D 正常输入，无 Hook 残留 |
| 显示器变化 | 拔掉外接显示器或修改缩放比例（100%/125%/150%）-> HUD 自动回到可见屏幕内 |
| 托盘暂停释放鼠标侧键 | 入口设为鼠标侧键后，右键托盘点“暂停”：托盘悬停提示变为 `ArrowDeck（已暂停）`、HUD 隐藏；在浏览器或桌面按侧键恢复原生“后退/前进”（在游戏内恢复游戏内绑定功能），不再呼出 ArrowDeck；暂停时打开设置可正常修改并保存入口键（仍保持暂停），点“恢复”后新设置立即生效 |
