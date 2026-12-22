# Glyph 原版基线构建、测试与运行记录（Milestone 0）

> 记录日期：2026-12-23（Asia/Shanghai）
> 本文件只记录**未修改任何上游源码**时的基线状态。基线探查均在独立临时 worktree 或运行进程中完成，未改写上游历史，未改动用户已有 `%APPDATA%\Glyph\config.json`。

## 1. 仓库与上游来源

- 上游仓库：`https://github.com/HasNate318/Glyph`
- 默认分支：`master`（上游 tag 已包含 `v0.3.0`）
- 上游基线 commit SHA：`0ae2a02ae3e53e268a4461e4ea9bab9bf187c86d`
  - 提交标题：`feat: Add new keybindings for Keymap Editor and enhance existing keymaps`
  - 已通过 GitHub 官方 REST API（`https://api.github.com/repos/HasNate618/Glyph/commits/master`）核对一致。
- 本地仓库初始化方式：当前目录 `D:\AIFiles\ArrowDeck` 原本只有 `ArrowDeck-Agent-Implementation-Guide.md`。为保留完整上游提交历史、tag 并避免 `git clone` 非空目录报错，采用：
  - `git init`
  - `git remote add upstream https://github.com/HasNate618/Glyph.git`
  - `git -c http.proxy=http://127.0.0.1:17890 fetch upstream --tags`
  - `git switch -c master --track upstream/master`
- Remote 配置：
  - `upstream`（fetch）：`https://github.com/HasNate618/Glyph.git`
  - `upstream`（push）：`DISABLED`（`git remote set-url --push upstream DISABLED`，防止误推上游）
  - `origin`：暂未配置。原因：本机未安装 `gh` CLI，也没有用户的 GitHub 授权或现成 Fork 地址。按指南 3.1/3.2，后续由用户在 GitHub 创建 ArrowDeck Fork 后再执行 `git remote add origin <用户Fork URL>`，不尝试绕过认证。
- 分支规划：
  - `master`：保留跟踪 `upstream/master` 的干净上游基线（不在其上开发）。
  - `main`：ArrowDeck 稳定集成分支（从 `0ae2a02` 建立）。
  - `feature/arrowdeck-mvp`：MVP 各阶段主开发分支（按里程碑提交，最终合回 `main`）。
- 许可证核查：根目录 `LICENSE` 为 MIT License，版权行 `Copyright (c) 2026 Nathan Espejo`。本项目完整保留该文件与声明。

## 2. 本机软硬件与工具链

- 操作系统：Microsoft Windows 11 Pro，`Version 10.0.26300`（Build `26300`），`64-bit` / x64。
- 显示器：主显示器 `\\.\DISPLAY1`，物理分辨率 2560×1600（逻辑边界 `1707×1067`，工作区 `1707×1019`），`HKCU\Control Panel\Desktop\WindowMetrics\AppliedDPI = 144`（即 **150% DPI 缩放**）。检测时仅 1 台显示器在线。
- Git：`2.54.0.windows.1`；全局 `user.name=EvershotHead`。
- .NET SDK：`9.0.300`（MSBuild `17.14.5`），Host `10.0.12`。
- 已安装 .NET 运行时（x64）：`Microsoft.NETCore.App` 8.0.7 / 9.0.5 / 10.0.12；`Microsoft.WindowsDesktop.App` 8.0.7 / 9.0.5 / 10.0.12。
- 仓库无 `global.json`。上游目标框架：
  - `Glyph.Core` / `Glyph.Win32` / `Glyph.Actions` / `Glyph.Core.Tests`：`net8.0`
  - `Glyph.App`（WPF）：`net8.0-windows`（`UseWPF=true`、`UseWindowsForms=true`）
  - 使用已安装的 SDK 9.0.300 直接构建 `net8.0(-windows)`，未升级 TargetFramework。
- 上游主要 NuGet 依赖：
  - `Glyph.App`：`SharpVectors.Wpf 1.8.5`、`WPF-UI 4.2.0`、`YamlDotNet 13.1.1`
  - `Glyph.Core.Tests`：`Microsoft.NET.Test.Sdk 18.0.1`、`xunit 2.4.2`、`xunit.runner.visualstudio 2.4.5`、`coverlet.collector 3.2.0`
- 网络环境说明（基线环境限制）：
  - 直连 `github.com` 出现 DNS 污染（解析到 `20.6.7.17`）与 TLS 连接重置/超时。
  - 为拉取完整 Git 历史，在 `%TEMP%\arrowdeck-tools\doh_proxy.py` 临时运行本地 CONNECT 代理（监听 `127.0.0.1:17890`，通过 AliDNS DoH 解析并使用经测试可达的 GitHub IP `20.27.177.113`），仅通过单次命令参数 `git -c http.proxy=http://127.0.0.1:17890 ...` 使用，**未修改系统代理、hosts 或全局 Git 配置**。
  - `api.github.com`、`api.nuget.org`（NuGet 还原）、`helldivers.wiki.gg` 直连正常。

## 3. 原版构建与测试命令、退出码与结果

工作目录均为仓库根目录 `D:\AIFiles\ArrowDeck`，均在 `0ae2a02` 未改代码状态下执行：

| 序号 | 命令 | 退出码 | 结果 |
|---|---|---|---|
| 1 | `dotnet restore Glyph.sln` | 0 | 4 个 src 项目全部还原成功（约 5–6 秒） |
| 2 | `dotnet restore tests/Glyph.Core.Tests/Glyph.Core.Tests.csproj` | 0 | 测试项目还原成功（约 10 秒） |
| 3 | `dotnet build Glyph.sln -c Debug --no-restore` | 0 | **构建成功：0 错误，9 个警告**，耗时约 11.5 秒 |
| 4 | `dotnet build tests/Glyph.Core.Tests/Glyph.Core.Tests.csproj -c Debug --no-restore` | **1** | **编译失败：2 个错误，0 个警告**（见下文） |
| 5 | `dotnet test tests/Glyph.Core.Tests/Glyph.Core.Tests.csproj -c Debug --no-build` | 1 | 找不到测试程序集 `Glyph.Core.Tests.dll`（因第 4 步编译失败） |
| 6 | `dotnet test Glyph.sln -c Debug`（等效检查 `.sln` 内容） | — | **`Glyph.sln` 未包含 `tests/Glyph.Core.Tests` 项目**，只包含 4 个 src 项目，因此对方案运行测试不会执行任何测试 |

### 3.1 上游测试项目编译失败（上游既有问题）

`tests/Glyph.Core.Tests/SequenceEngineTests.cs` 第 131、137 行报错：

```text
error CS1061: “EngineResult”未包含“NextAction”的定义，并且找不到可接受第一个“EngineResult”类型参数的可访问扩展方法“NextAction”
```

原因：上游后续将 `EngineResult` 的动作属性命名为 `Action`（见 `src/Glyph.Core/Engine/EngineResult.cs`），但测试仍引用旧名 `NextAction`；同时测试项目未加入 `Glyph.sln`，导致上游 CI 的 `dotnet test "<workspace>"` 未能暴露该编译失败。

**隔离探查（非工作区改动）**：在 `%TEMP%\glyph-baseline-probe` 创建 `0ae2a02` 的临时 detached worktree，仅把测试中的 `.NextAction` 机械替换为 `.Action` 后执行 `dotnet test`：

- 结果：**通过 9 / 失败 0 / 跳过 0 / 总计 9**，退出码 0。
- 结论：上游测试逻辑本身与当前 `SequenceEngine` 行为一致，唯一编译阻塞点是属性重命名未同步 + `.sln` 漏挂测试项目。后续 Milestone 中我们将在正式分支修正该属性名并把测试项目加入 `Glyph.sln`（并在提交说明与 `docs/DEVELOPMENT.md` 中注明），让 `dotnet test Glyph.sln` 真正运行测试。

### 3.2 基线 9 个既有编译警告（均非本项目引入）

- `src/Glyph.Win32/Windowing/WindowManager.cs:49` — `CS0219`：变量 `HWND_NOTOPMOST` 已赋值但从未使用。
- `src/Glyph.Win32/Audio/MicrophoneToggle.cs:23,28,30,31` — `CA1416` × 4：`Marshal.GetObjectForIUnknown` / `ReleaseComObject` 仅在 Windows 受支持。
- `src/Glyph.Actions/ActionRuntime.cs:540` — `CS1998`：异步方法缺少 `await` 运算符。
- `src/Glyph.Actions/ActionRuntime.cs:171,175,180` — `CA1416` × 3：`Registry.GetValue` 仅在 Windows 受支持。

### 3.3 上游仓库结构其他注意点

- `.gitignore` 上游原文忽略了 `docs/` 和 `scripts/`，导致 `README.md` 中提到的 `scripts/publish.ps1`、`docs/release.md`、`docs/README.md`、`plan.md` 实际都不在仓库中。本项目已在 `.gitignore` 中取消忽略 `docs/` 与 `scripts/`，并新增 `assets/local-only/` 忽略规则。
- 上游无单实例锁（`App.xaml.cs` 无 `Mutex`），重复启动会启动多个托盘进程并重复注册 `WH_KEYBOARD_LL` Hook。

## 4. 原版程序实际运行验证

- 启动命令：直接运行编译产物 `src/Glyph.App/bin/Debug/net8.0-windows/Glyph.App.exe`（`Start-Process`）。
- 启动后观察：
  - 进程启动成功：PID `42188`，启动时间 `2026-12-23 01:20:04`，5 秒后检查 `Responding = True`，持续驻留。
  - 日志目录：上游写入 `%APPDATA%\Glyph\logs\glyph_2026-12-23.log`。关键日志：
    - `Working directory set to: ...\src\Glyph.App\bin\Debug\net8.0-windows`
    - `Glyph.App starting (background mode)`
    - `Theme applied (JSON): Light`（注：本机系统主题为浅色，尽管 XAML 默认写 Dark，启动时按系统主题应用并加载了 `Light.json`）
    - `Keymaps loaded: applied=227 unknownAction=0 invalid=1`（加载了本机之前运行 Glyph 遗留的 `%APPDATA%\Glyph\keymaps.yaml`）
    - `Keyboard hook started (background). Default glyph is F12 (configurable in Settings).`（配置里 `GlyphSequence` 为 `VkCode = 123`，即 F12）
    - `Tray icon started`
  - 设置窗口未自动弹出：原因是本机 `%APPDATA%\Glyph\config.json` 预先存在且 `HasShownInitialGui` 已是 `true`（用户此前运行过 Glyph）。我们**没有修改**该用户配置。
  - 全局键盘 Hook / 原版 Overlay 的交互式验证：**受环境限制未完成交互触发**。具体阻塞点：
    - 尝试通过 CUA 向桌面 Explorer 发送 F12 时，`cua.getApp('C:\\Windows\\explorer.exe')` 触发 DSH 按应用授权弹窗，返回 `APP_ACCESS_TIMED_OUT: Approval request for "Windows 资源管理器" timed out without a user response`（当时本机时间约凌晨 01:12–01:22，用户不在电脑前，授权弹窗超时）。
    - 当前 DSH CUA 持久授权列表中仅有 `WeChatAppEx` 和 `Microsoft Edge` 两个应用；我们遵守授权边界，未修改白名单、未重试访问 Explorer。
  - 安全清理：验证完毕后已终止我们启动的 PID `42188` 并确认退出，避免其占用 F12 全局 Hook 并拦截用户后续操作；复查 `%APPDATA%\Glyph\config.json` 内容未被改写（仅上游自身在首次初始化时向 `%APPDATA%\Glyph\themes` 提取了内置主题 JSON，属上游原生行为，保留未删）。

## 5. 基线结论

- 原版主程序构建可稳定复现（`dotnet build Glyph.sln -c Debug --no-restore` → 0 错误 9 警告）。
- 原版进程能启动并驻留托盘、注册全局键盘 Hook、加载 YAML 键位与 JSON 主题。
- 上游测试存在已定位的编译问题（`NextAction` → `Action` + `.sln` 未包含测试项目），已记录根因和隔离验证结果。
- 后续所有 ArrowDeck 新功能与测试均在 `feature/arrowdeck-mvp` 分支进行，使用独立的 `%APPDATA%\ArrowDeck` 配置/日志目录，绝不污染用户已有的 `%APPDATA%\Glyph` 数据。
