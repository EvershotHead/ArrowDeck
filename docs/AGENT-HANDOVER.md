# ArrowDeck 开发与交接文档（Agent Handover Guide）

> **文档用途**：本文件供下一位接手本项目开发的 AI Agent（或人类开发者）阅读。目标是让你在不重复踩坑、不破坏产品核心规则的前提下，快速理解仓库结构、本机环境约束、代码架构、验证方式和后续计划。
> 最后整理日期：2026-12-23（基于 `main` 分支）。
> 2026-12-25 更新：托盘“暂停/恢复”（游戏侧键冲突场景）、“关于”页删除“方向箭头与素材说明”整段、用户更换电脑后的 SDK/运行时/GitHub 凭据说明。

---

## 0. 30 秒速览（先看这个）

- **项目是什么**：`ArrowDeck` 是从开源项目 **Glyph**（`https://github.com/HasNate618/Glyph`，MIT，作者 Nathan Espejo）Fork 改造来的 Windows 桌面启动器。用户按入口键（默认键盘 `F12`，或鼠标后退/前进侧键 `MouseX1`/`MouseX2`）进入指令输入状态，然后按物理键盘 **`W / A / S / D`** 组成四方向序列，匹配成功后启动对应应用。屏幕右侧显示一张原创军事终端风格的纵向应用清单 HUD。
- **它不是什么**：它不是通用 Leader Key 工具，**绝不支持**数字、其他字母、方向键、Ctrl/Alt 组合、按键宏、发送文本或 YAML 嵌套键位树作为指令。
- **仓库位置**：`D:\AIFiles\ArrowDeck`（本机路径）。
- **技术栈**：C# + WPF（`net8.0-windows`），不使用第二套 UI 框架；设置窗口沿用上游已有的 `WPF-UI 4.2.0`（MIT）；仅当用户使用自定义本地 SVG 箭头时用 `SharpVectors.Wpf 1.8.5`（BSD-3-Clause）矢量渲染。无新增重型 NuGet 依赖。
- **当前可执行产物名**：项目文件仍是 `src/Glyph.App/Glyph.App.csproj`，但 `<AssemblyName>ArrowDeck</AssemblyName>`，所以编译和发布产出的主程序都是 **`ArrowDeck.exe`**。

---

## 1. 仓库、分支与 Remote 状态

### 1.1 分支结构

- `master`：指向纯净上游 Glyph 提交 `0ae2a02ae3e53e268a4461e4ea9bab9bf187c86d`，跟踪 `upstream/master`。**不要在 `master` 上写 ArrowDeck 代码，也不要 rebase 改写它。**
- `main`：ArrowDeck 当前稳定主线（已通过 `--no-ff` 合入全部里程碑成果）。截至本次交接，`main` 与 `feature/arrowdeck-mvp` 内容应保持同步（接手后用 `git log --oneline -5` 核实最新 HEAD）。
- `feature/arrowdeck-mvp`：MVP 各阶段开发分支，已合并回 `main`。

### 1.2 Remote 配置（重要）

执行 `git remote -v` 你会看到：

- `upstream` fetch：`https://github.com/HasNate618/Glyph.git`
- `upstream` push：**`DISABLED`**（用 `git remote set-url --push upstream DISABLED` 设置的，**千万不要改成真实地址**，严禁直接向原作者仓库推送！）
- `origin`：**已配置为 `https://github.com/EvershotHead/ArrowDeck.git`**（2026-12-25 通过 GitHub REST API 在用户 `EvershotHead` 名下创建，默认分支 `main`，非 fork 关联；初始创建时为 private，**随后用户本人已将其改为 public 公开仓库**）。`main` 已推送并跟踪 `origin/main`。
  - **注意**：`.gitignore` 和 `.gitattributes` 已在上游存在；`artifacts/`、`publish/`、`bin/`、`obj/`、`assets/local-only/` 均被 gitignore，不会误提交 zip 包或私有素材（如果用户想发布 Release zip，建议通过 GitHub Releases 上传 `artifacts/*.zip`，不要把 zip 本身提交进 Git 仓库，或者问用户偏好）。

### 1.3 本机网络注意（仅本机直连 GitHub 需要）

> 以下第 40–44 行是**旧电脑**（用户 `SweptE`）当时的环境记录。新电脑（用户 `22160`，2026-12-25）实测 `github.com`（HTTPS HEAD 200）、`api.github.com`、`api.nuget.org` **直连均正常**，无需 DoH 代理。

旧机当时位于中国大陆网络环境，`github.com` 的 UDP DNS 曾被污染（解析到虚假 IP `20.6.7.17`），直连 `git clone https://github.com/...` 会报 `Connection was reset`。
开发期间临时用了一个位于 `%TEMP%\arrowdeck-tools\doh_proxy.py` 的本地 DoH CONNECT 代理（监听 `127.0.0.1:17890`），通过 `git -c http.proxy=http://127.0.0.1:17890 ...` 单次传参拉取上游，**结束时已停止该进程，未修改系统代理、hosts 或全局 git 配置**。

- `api.github.com` 和 `api.nuget.org` 直连正常；`helldivers.wiki.gg` 直连正常。
- 以后如果需要 `git push` 到用户的 `origin`（GitHub）：本机装有 FlClash（`0.0.0.0:7890` 监听中，但代理 HTTP 连接偶发丢包；若 `git push` 失败，先询问用户当前可用代理或让用户自己在终端 push）。**不要为了 push 去改全局 git proxy 配置。**

---

## 2. 本机环境雷区与铁律（下一个 Agent 必读，能省几小时）

### 2.1 Avast Antivirus 误报（用户已明确要求处理规则）

- 本机安装并运行着 **Avast Antivirus**（`AvastSvc` 服务，Windows Defender 被第三方杀软接管处于停止状态）。
- 曾发生：Avast 启发式检测把 SDK 编译的未签名原生 apphost（`ArrowDeck.exe`，148,992 字节）判为 **`IDP.Generic`** 并移入隔离区，同时对原路径 `src/Glyph.App/bin/Debug/net8.0-windows/ArrowDeck.exe` 加了阻止写入的锁（复制别的文件名能成功，唯独该精确路径拒绝写入）。
- **用户已亲自在 Avast 中给项目文件夹添加了例外**，此后标准 `dotnet build`、直接运行 `ArrowDeck.exe` 以及自包含单文件 `ArrowDeck.exe` 都未再被拦截。
- **用户的明确指令（必须遵守）**：
  > 如果遇到 Avast 拦截，**立刻停下并告知用户**，让用户自己去处理杀软设置；**绝对不要想着用别的方式绕过**（例如不要改 `UseAppHost=false` 偷偷换成 `dotnet exec` 绕过，不要关闭/修改 Avast 进程或设置，不要手动改 Avast `chest` 文件，不要加混淆/加壳躲避检测）。
- 面向用户的解释：未签名代码含全局键盘钩子（`WH_KEYBOARD_LL`）和鼠标钩子（`WH_MOUSE_LL`）容易触发杀软启发式行为检测，属常见误报；长期解决方案是用户代码签名证书或对 Avast 提交误报。

### 2.2 CUA（Computer Use）授权与版本差异

- DSH 的 CUA 对未授权应用调用 `cua.getApp(...)` 会触发授权卡片。**审批卡片出现在 DeepSeek Harness 聊天窗口内部的工具调用区域（不在 Windows 桌面上）**。
- 若用户没点卡片，会等约 10 分钟超时报 `APP_ACCESS_TIMED_OUT`，错误文本要求“不要自行重试访问该应用”。遇到超时后停下来告诉用户在聊天卡片里点允许，不要擅自重试或改 `cua_permissions_*.json` / profile `allowedApps`。
- 本机 CUA 桥 API 与系统提示里的签名略有出入（实测得出）：
  - `cua.getApp(id)` 返回 `app`，其 `getWindows()` 返回窗口信息数组；`await app.getWindow(windowId)` **必须 `await`**（不加 `await` 拿到的是 Promise）。
  - `await window.getAccessibilityTree(...)` 在**已 `await` 的 window 对象**上调用（`app` 级 `getAccessibilityTree` 会报 `Application-level accessibility is not supported`）。
  - `window.invoke(elementId)` 对 WPF 按钮/标签页 `TabItem` 有效（无障碍 `Invoke` 后台点击，不移动系统鼠标），执行后用新的 `getAccessibilityTree` 验证 `selected=true` / 文字变化。
  - `window.getScreenshot()` 可截取指定窗口原生图像。
  - CUA 的 `pressKey` / `typeText`（含 `useSystemInput: true` 的 `SendInput`）生成的按键在 Windows 低级钩子中**都带 `LLKHF_INJECTED` 标志**，因此**会被 ArrowDeck 按需求忽略，不能用来测物理 F12/WASD 拦截**。测物理按键要么让用户亲手按，要么用内置测试桥 `DiagnosticBridge` 在适配器层注入。
  - **不要用 `SendInput` 发送鼠标 `XButton1/XButton2` 到操作系统做测试**——如果被放行会直接触发前台浏览器/资源管理器的“后退/前进”。`MouseHook` 的注入过滤用纯解码单测验证（见测试文件），无需发真实模拟侧键。

### 2.3 PowerShell 5.1 与 Windows 工具链坑

1. **编码坑（已踩过 3 次，别再犯）**：
   - PowerShell 5.1 的 `Get-Content -Raw` 默认按系统 ANSI（GBK）读无 BOM 的 UTF-8，再 `Set-Content` 写回会把中文、`✓` 等字符弄坏。**改源码优先用内置 `edit`/`write`/`apply_patch` 工具**。必须用 PS 写文件时用 `[System.IO.File]::WriteAllText($path, $text, [System.Text.UTF8Encoding]::new($false))`。
   - 若把**含中文的 `.ps1` 脚本文件**交给 `powershell.exe -File` 运行，**必须保存为带 UTF-8 BOM**（`New-Object System.Text.UTF8Encoding $true`），否则中文会被当 GBK 解码导致引号错位的语法错误。提交到仓库里的 `scripts/*.ps1` 已全部保持纯 ASCII 内容，避免此问题。
   - 在当前会话里调 `scripts/Invoke-DiagnosticCommand.ps1` 用 `& .\scripts\Invoke-DiagnosticCommand.ps1 -Command $json`；不要套一层 `powershell.exe -File ... -Command '{"cmd":"ping"}'`，后者会被剥掉 JSON 双引号。
2. **命令缺失**：本机 PATH 中没有独立的 `rg`（ripgrep）命令，也没有 `gh` CLI。搜索文件内容请用工具自带的 `grep` 或 PowerShell `Select-String`。
3. **MSBuild 本地化资源陷阱**：如果把 EmbeddedResource JSON 命名为 `Strings.zh-CN.json`（带连字符区域代码），MSBuild 的 `AssignCulture` 会把它当成卫星资源拆进 `zh-CN/ArrowDeck.resources.dll` 且两个语言同名冲突，导致主程序集里只有 `ArrowDeck.g.resources`、运行时界面全部显示资源 Key。当前正确做法（已在 `Glyph.App.csproj` 配好）：文件名用 `Strings.zhCN.json` / `Strings.enUS.json`，并显式写 `<LogicalName>Localization.Strings.zh-CN.json</LogicalName>`，同时 `<None Remove="Localization\*.json" />`。
4. **WPF + WinForms 类型歧义**：`Glyph.App.csproj` 同时开了 `<UseWPF>true</UseWPF>` 与 `<UseWindowsForms>true</UseWindowsForms>`（托盘 `NotifyIcon` 用 WinForms），且隐式 `using` 包含 `System.Windows.Forms` 和 `System.Drawing`——写 `Brush`、`Color`、`Button`、`UserControl`、`MouseEventArgs`、`Point`、`Size`、`DragEventArgs`、`MessageBox`、`ComboBox`、`KeyEventArgs` 时会报 `CS0104` 二义性，记得加显式类型别名（参考现有文件顶部写法）。另外该项目下隐式 `using` 不一定含 `System.IO`，用 `File`/`Path` 时显式写 `using System.IO;`。
5. **WPF `Dispatcher` 优先级死锁**：在 UI 线程回调里执行 `Dispatcher.Invoke(() => {}, DispatcherPriority.Render)` 会死锁（`Render` 优先级值低于 `Normal`，同步等待更低的优先级永远排不到）。截图时只需 `target.UpdateLayout()` 后直接 `RenderTargetBitmap.Render(target)`。
6. **命名管道断连竞态**：`NamedPipeServerStream` 调 `pipe.Disconnect()` 会让句柄重回 LISTENING 状态，紧接着 `pipe.Dispose()` 之间几毫秒间隙里新客户端可能连上即将销毁的句柄，导致“成功一次、下一次收到 EOF 断管”交替出现。当前 `DiagnosticBridge` 正确做法：多个独立 worker 循环，每次写完响应 `Flush()` 后**直接 `pipe.Dispose()` 不调用 `Disconnect()`**；`shutdown` 命令在响应发完关闭管道后再调 `app.Shutdown()`；`Dispose()` 绝不在 UI 线程等待服务任务本身。
7. **`.NET 8` 内置 COM 手写 v-table 偏移坑**：对 `IShellLinkW` / `IPersistFile` 手写 `[ComImport]` 时出现 `Load` 后全空、`Save` 报 `0x80070002`。最终改为通过 Windows 官方 `WScript.Shell`（`IWshShell3`）COM 对象用 **`Type.InvokeMember`（`IDispatch`）** 读写 `.lnk`（`ShellLinkReader.cs`），稳定可靠，且无需 `dynamic` 运行时绑定器。
8. **Shell `IShellItemImageFactory` 并发不稳 + `.tmp` 同名撞车**：5 个 `Task.Run` 并发提取图标偶发返回空占位图标，同时写 `cache.png.tmp` 报“文件被另一个进程使用”。修复方式：内存缓存用 `ConcurrentDictionary<string, Lazy<ImageSource>>` 保证单 key 只提取一次，临时文件名加 GUID，且 HUD/设置列表在后台**单线程顺序提取图标**再逐个投递回 UI 更新。

### 2.4 用户真实配置数据保护

- 用户机器上 **`C:\Users\SweptE\AppData\Roaming\Glyph` 在接手前就存在**（含用户的 `config.json`、227 条 `keymaps.yaml` 和 `HasShownInitialGui: true`）。**绝不能删除、覆盖或修改它**，也不要把测试用的 `Glyph` 进程留在后台占用 `F12`（基线测试时曾启动原版 Glyph PID 并手工关闭了）。
- ArrowDeck 自己的正式数据目录是 `%APPDATA%\ArrowDeck`。
- **所有测试/真机脚本必须用环境变量 `ARROWDECK_CONFIG_DIR` 指向 `%TEMP%` 下的独立目录**，让 ArrowDeck 的日志和配置完全隔离。两个测试项目的 `TestIsolationInitializer.cs` 已通过 `[ModuleInitializer]` 自动设置隔离目录。

### 2.5 2026-12-25 更换电脑后的新本机环境（重要差异）

当前机器用户名为 `C:\Users\22160`（不再是旧机的 `SweptE`），交接文档其余部分若提到旧机桌面/分辨率/Avast 路径，以本节实测为准：

1. **.NET SDK 不在 PATH 默认 `dotnet` 上**：
   - `PATH` 里的 `C:\Program Files\dotnet\dotnet.exe` **只有运行时、没有 SDK**（直接 `dotnet --version` / `run.bat` 里的 `dotnet build` 会报 `No .NET SDKs were found`）。直接双击根目录 `run.bat` 在这台机器上会失败！
   - 本机完整 SDK 在 **`D:\AIWorkspace\sts2lan-steam\tools\dotnet\dotnet.exe`**（SDK `9.0.319` / `9.0.306`）。
   - 系统目录 **`C:\Program Files\dotnet`** 装有 `.NET 8.0.25` 运行时（含 `Microsoft.WindowsDesktop.App 8.0.25`）；`D:\AIWorkspace\sts2lan-steam\tools\dotnet` 下只有 9.0 运行时。
   - **编译/发布**用完整 SDK 路径调用（或把 `D:\AIWorkspace\sts2lan-steam\tools\dotnet` 放到进程 PATH 最前，并设 `DOTNET_ROOT=D:\AIWorkspace\sts2lan-steam\tools\dotnet`）。
   - **运行 `dotnet test`** 时务必设 `$env:DOTNET_ROOT='C:\Program Files\dotnet'` 和 `$env:DOTNET_ROOT_X64='C:\Program Files\dotnet'`（VSTest 会把 `DOTNET_ROOT` 传给 `testhost.exe`；若指向 D 盘只有 9.0 运行时的目录，`testhost` 会因找不到 8.0.0 直接退出），同时调用完整路径的 `D:\AIWorkspace\sts2lan-steam\tools\dotnet\dotnet.exe`。
2. **杀毒软件**：本机 `Get-Service Avast*` 为空（未装/未运行 Avast）。Debug 编译、直接运行 `ArrowDeck.exe`、自包含单文件运行与测试均正常。仍须遵守原规则：若遇任何杀软拦截立即停下告知用户，绝不绕过。
3. **GitHub 与 Git 配置**：
   - 没有 `gh` CLI；Windows 凭据管理器 `LegacyGeneric:target=git:https://github.com`（GCM `manager`）存有有效 OAuth 令牌（`gho_` 前缀，scopes `gist, repo, workflow`），对应 GitHub 账号 **`EvershotHead`**（Junhua Wu）。调用 API 可用 `git credential fill`（设 `GCM_INTERACTIVE=Never`、`GIT_TERMINAL_PROMPT=0` 防交互弹窗）取 `password` 作 Bearer Token，**绝不要把 token 打印到日志或提交进仓库**。
   - 用户全局 `~/.gitconfig` 中 `[credential] helper = manger` 是用户原有的拼写笔误，但系统级 `C:/Program Files/Git/etc/gitconfig` 的 `helper = manager` 同时生效且 `credential fill` 已验证成功。**不要擅自修改用户全局 `.gitconfig`**（尤其注意里面有 `[url "https://github.com/"] insteadOf = git@github.com:`，所以 HTTPS URL 即可正常走 HTTPS）。
   - 本仓库提交作者与历史保持一致：repo-local `user.name = EvershotHead`、`user.email = 2216055265@qq.com`（不改动全局 git config）。
   - `upstream` 依然指向 `HasNate618/Glyph` 且 push 为 `DISABLED`；`origin` 指向用户自己的仓库。推送时只显式推 `main`（`git push -u origin main`），**不要推 `master` 或 `--tags`**——本地存在上游遗留 `v*` 标签，推标签会触发 `release.yml` 自动发布 Release。

---

## 3. 构建、测试、运行与打包命令

### 3.1 环境版本

- OS：Windows 11 Pro（Build `26300`），x64。
- 主屏：物理 `2560×1600`，DPI 缩放 `150%`（`AppliedDPI=144`），逻辑分辨率约 `1707×1067`，工作区高约 `1019` DIP（仅 1 台显示器在线）。
- .NET SDK：`9.0.300`（仓库无 `global.json`，所有项目 TargetFramework 为 `net8.0` / `net8.0-windows`，未升级框架版本）。

### 3.2 构建与测试

```powershell
cd D:\AIFiles\ArrowDeck
dotnet restore Glyph.sln
dotnet build Glyph.sln -c Debug --no-restore
dotnet test Glyph.sln -c Debug --no-build
```

- 当前预期：**0 错误，9 个上游既有警告**（都在未修改的上游 `Glyph.Win32` / `Glyph.Actions` 里：`CS0219`×1、`CA1416`×7、`CS1998`×1），`Glyph.App` 为 0 警告。
- 当前预期测试：**132 通过 / 0 失败 / 0 跳过**（`Glyph.Core.Tests` **111** 个 + `ArrowDeck.WinTests` **21** 个；其中包含上游原 9 个测试，含新增暂停/跟踪重置/托盘/本地化键移除测试 6 个）。
- 上游基线测试坑已修复：上游原 `SequenceEngineTests.cs` 引用了不存在的 `NextAction`（已按现有 `EngineResult.Action` 修正），且原 `Glyph.sln` 未包含测试项目（现已加入 `Glyph.Core.Tests` 和 `ArrowDeck.WinTests` 两个测试项目）。`Glyph.Actions` 项目也保留在 `Glyph.sln` 中正常编译，只是不被 ArrowDeck 主程序引用。

### 3.3 运行与打包

- 直接运行开发版（默认会在 `%APPDATA%\ArrowDeck` 建正式配置，除非先设了隔离变量）：
  - 双击根目录 `run.bat`（构建 Debug 后启动 `ArrowDeck.exe --open-settings`），或
  - 直接运行 `src\Glyph.App\bin\Debug\net8.0-windows\ArrowDeck.exe`。
- 本地 self-contained 发布打包（win-x64 与 win-arm64）：
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\publish.ps1 -Version "0.1.0-alpha.1" -Runtime win-x64
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\publish.ps1 -Version "0.1.0-alpha.1" -Runtime win-arm64
  ```
  - 发布参数沿用上游 GitHub Actions：`--self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true`。
  - 产物在 `artifacts/`：zip 顶层目录为 `ArrowDeck/`，内含 4 个文件：`ArrowDeck.exe`（单文件自包含，约 170 MB 解压后 / zip 压缩后约 65 MB）、`LICENSE`、`THIRD-PARTY-NOTICES.md`、`README.txt`。同时生成 `SHA256SUMS.txt`。
  - 脚本用显式 `ZipArchive` 以正斜杠 `/` 写 zip 条目，并做白名单/黑名单检查（禁含 `local-only`、任何 `.svg`、`Stratagem_Arrow_*`、`YamlDotNet.dll`、`Glyph.Actions.dll`）。
  - **改完代码或 `packaging/release/README.txt` 后若要交付 zip，记得重新跑 `publish.ps1` 重新打包并同步更新文档里的 SHA256！**

---

## 4. 架构地图与数据流

### 4.1 解决方案项目

| 项目 | 文件路径 | 说明 |
|---|---|---|
| `Glyph.Core` | `src/Glyph.Core/Glyph.Core.csproj` (`net8.0`) | 纯 C# 核心域（无 WPF/Win32 依赖，可单测）：方向、映射、校验、生成、匹配、输入状态机、应用与设置 DTO、JSON 仓库、日志。另保留上游 `Trie`、`SequenceEngine`（仅测试覆盖用，ArrowDeck 运行期不调用） |
| `Glyph.Win32` | `src/Glyph.Win32/Glyph.Win32.csproj` (`net8.0`) | Win32 封装：`KeyboardHook`（`WH_KEYBOARD_LL`）、**新增 `MouseHook`（`WH_MOUSE_LL`）**、`NativeMethods`、`MonitorHelper`（多显示器枚举）等。上游遗留的 `InputSender`/`MicrophoneToggle` 等仅库内存在，ArrowDeck 主程序从不调用 |
| `Glyph.Actions` | `src/Glyph.Actions/Glyph.Actions.csproj` (`net8.0`) | 上游宏动作项目，保留编译但 **ArrowDeck (`Glyph.App`) 不再引用它**（主程序运行时没有发送宏/打字功能） |
| `Glyph.App` | `src/Glyph.App/Glyph.App.csproj` (`net8.0-windows`) | WPF 应用，`<AssemblyName>ArrowDeck</AssemblyName>`、`<RootNamespace>ArrowDeck</RootNamespace>`，引用 `Glyph.Core`、`Glyph.Win32`、`WPF-UI`、`SharpVectors.Wpf` |
| `Glyph.Core.Tests` | `tests/Glyph.Core.Tests/` (`net8.0`) | 纯核心域单元测试（xunit） |
| `ArrowDeck.WinTests` | `tests/ArrowDeck.WinTests/` (`net8.0-windows`) | 引用 `Glyph.App`/`Glyph.Win32` 的 Windows 集成测试（真实 Hook、`.lnk`、图标、真实进程启动、WPF 对话框） |

### 4.2 运行时数据流（一图看懂）

```text
[键盘物理按键] -> KeyboardHook (WH_KEYBOARD_LL, 过滤 LLKHF_INJECTED, fail-open)
[鼠标侧键 X1/X2] -> MouseHook (WH_MOUSE_LL, 过滤 LLMHF_INJECTED, 仅在入口键为侧键时安装)
        |  (KeyboardHookEventArgs.Suppress / MouseHookEventArgs.Suppress)
        v
KeyboardHookAdapter (ArrowDeckHost 持有) + ModifierStateTracker
        |  将 vk + 修饰键状态 + 时间戳封装为 DirectionKeyEvent
        v
DirectionInputController (纯 C# 内存状态机 Idle / Listening，线程安全 lock)
        |  同步返回 InputProcessResult { Suppress, Effects[], State, Buffer }
        v
ArrowDeckHost.OnHookKeyDown/OnMouseXButtonDown: 立即设置 e.Suppress (Hook 回调极快，不做 IO/UI)
        |  PostEffectsToDispatcher (Dispatcher.BeginInvoke)
        v
ArrowDeckHost.ApplyEffectsOnUi (UI 线程)
        |---> EffectsReceived 事件 ---> StratagemHudWindow.HandleInputEffects (更新行高亮/箭头进度/底部状态条)
        |---> ApplicationLaunchRequested 事件 ---> App.LaunchApplicationEntry -> Task.Run(ApplicationLauncher.Launch)
        |                                                                   (后台线程 Process.Start，失败回 UI 调 HUD.ShowLaunchFailure)
        |---> SyncTickTimer (只有 Listening 且 buffer 非空时才运行 100ms DispatcherTimer；Idle 完全停止)
        v
ApplicationRepository (config.json 原子写入) --Changed--> App / SettingsWindow / ArrowDeckHost.SetApplications / HUD.RefreshApplications (签名去重)
```

### 4.3 关键文件清单（按目录）

**`src/Glyph.Core`：**
- `AppPaths.cs`：路径唯一来源，支持 `ARROWDECK_CONFIG_DIR` 环境变量覆盖，默认 `%APPDATA%\ArrowDeck`（`ConfigPath`、`LogDirectory`、`IconsDirectory`、`CustomArrowsDirectory`）。
- `Directions/Direction.cs`：`enum Direction { Up = 0, Left = 1, Down = 2, Right = 3 }`（顺序即物理 WASD 顺序，**不要改枚举顺序**，影响自动分配确定性顺序）。
- `Directions/DirectionKeyMap.cs`：**全项目唯一** WASD ↔ Direction 映射位置（`0x57→Up`、`0x41→Left`、`0x53→Down`、`0x44→Right`）。
- `Directions/ActivationKeyHelper.cs`：入口键解析、显示名、合法性校验。默认 `"F12"`（`0x7B`）；鼠标侧键为 **`"MouseX1"`（VK `0x05`）** 和 **`"MouseX2"`（VK `0x06`）**（也接受别名 `XButton1`、`鼠标侧键1` 等输入，保存时规范化为 `MouseX1`/`MouseX2`）。左/中/右键（`0x01/0x02/0x04`）明确禁止作为入口键。
- `Directions/SequenceValidator.cs`：长度 3–6 位（常量 `MinLength=3`, `MaxLength=6`），`SequenceComparison`（Identical / AIsPrefixOfB / BIsPrefixOfA / Unrelated），`ValidateForSave(..., isCandidateEnabled = true)`：
  - 长度不合法一律拦截；
  - `isCandidateEnabled == true` 时与其他启用应用有重复/前缀冲突则拦截（`Conflicts`）；
  - 禁用项或 `isCandidateEnabled == false` 的重叠放进 `DisabledOverlaps` 仅作警告不阻塞。
- `Directions/SequenceGenerator.cs`：纯确定性（无随机数），`GetOrderedCandidates(length)` 按可读性打分排序（全同方向罚 100000 分排最后，连续三同罚分，相邻重复罚分），长度搜索顺序从首选 4 开始 `[4,5,6,4,3]` 去重；先避开全部已有序列（含禁用），不够时再只避开启用序列。
- `Directions/SequenceMatcher.cs`：小型前缀树，只收录 `Enabled == true` 的条目；返回 `MatchKind { NoMatch, PartialMatch, ExactMatch }` 和 `GetCandidates(input)`。
- `Input/InputModels.cs`、`Input/ModifierStateTracker.cs`、`Input/DirectionInputController.cs`：核心状态机（规则细节见 `DirectionInputController` 顶部 XML 注释，非常完整）。`ResetTracking(reason)` 用于卸载全局钩子前彻底结束会话并清空 `_downKeys` 与 `_suppressedDownKeys`（防止暂停期间松开的键在恢复后被误判为长按 repeat 或吞掉迟到 keyup）。
- `Applications/ApplicationEntry.cs`：`Id`（`Guid` 主键，绝不用 Name 当主键）、`Name`、`TargetPath`、`Arguments`、`WorkingDirectory`、`IconPath`、`Sequence: List<Direction>`、`Enabled`、`SortOrder`。
- `Applications/ArrowDeckSettings.cs`：全部设置字段及 `Normalize()` 钳制默认值（`HudModes.AlwaysVisible`/`OnInvoke`，`AppThemePresets.TacticalDark`/`MidnightBlue`/`HighContrast`，语言 `zh-CN`/`en-US`，9 个 anchor 如 `RightCenter` 等，各种滑块上下限）。
- `Applications/ApplicationRepository.cs`：线程安全 JSON 仓库（`LoadFromDisk`、`Mutate`、`AddApplication(entry, out assignedId, autoAssignSequence = true)`、`UpdateApplication`、`RemoveApplication`、`SetEnabled`、`MoveApplication`、`AutoAssignSequence`、`SaveSettings`）。原子写 `.tmp` + `.bak` + 覆盖移动；损坏备份 `config.corrupt-yyyyMMdd-HHmmss.json`；更高 schema 备份 `config.unsupported-*.json`。CRUD 内部调用 `SequenceValidator` 和 `SequenceGenerator` 强制业务约束，UI 无法绕过。操作结果用 `ConfigOperationResult`（`Success` + `ConfigErrorCode` + `Details`）返回，**Core 内不写面向用户的中文字符串**。
- `Logging/Logger.cs`：上游 Channel 异步日志加固版，写 `%APPDATA%\ArrowDeck\logs\arrowdeck_yyyy-MM-dd.log`，单文件 5MB 滚动（每天最多 5 个编号），14 天自动清理，Shutdown 排空队列。

**`src/Glyph.Win32`：**
- `Hooks/KeyboardHook.cs`：上游 Hook 加固版（过滤 `LLKHF_INJECTED`/`LOWER_IL_INJECTED`、回调异常 try/catch fail-open、`IsRunning`、幂等 `Start`/`Stop`/`Dispose`）。
- `Hooks/MouseHook.cs`：**本次新增**。`WH_MOUSE_LL`（ID 14），只处理 `WM_XBUTTONDOWN`（0x020B）/`WM_XBUTTONUP`（0x020C），用 `mouseData >> 16` 判断 XButton1/2，映射为 VK `0x05`/`0x06` 抛出 `XButtonDown`/`XButtonUp` 事件（`Suppress` 返回 `1`）。过滤 `LLMHF_INJECTED = 0x01` 与 `LLMHF_LOWER_IL_INJECTED = 0x02`。静态方法 `TryDecodeMouseEvent(message, mouseData, flags, out vk, out isDown)` 独立可单测。
- `Windowing/MonitorHelper.cs`：上游基础上扩展 `GetAllMonitors()`（`EnumDisplayMonitors` + `GetMonitorInfoW`），返回主屏排第 0 的 `MonitorDescriptor` 列表（`WorkArea` 物理像素 RECT）。

**`src/Glyph.App`：**
- `ArrowDeckHost.cs`：总协调器。持有 `KeyboardHook`、懒加载/动态 `MouseHook`（`SyncMouseHook()`：只有未暂停且 `_controller.ActivationVk` 是 `0x05`/`0x06` 时才 `Start` 鼠标钩子，否则 `DisposeMouseHook` 卸载）、`DirectionInputController`、`KeyboardHookAdapter` 与 `_uiDispatcher`（构造时捕获的宿主 UI Dispatcher，不依赖全局 `Application.Current`，便于测试）。注意鼠标事件传给 `FeedHookEvent` 时 `flags` 传 **`0`**（因为 `MouseHook` 已过滤注入，且键盘的 `LLKHF` 与鼠标 `LLMHF` 位含义不同，别混用 flags）。`ProcessExternalKeyForTest` 供诊断桥同步测试使用（走的是同一个 `_adapter.FeedHookEvent` 入口，但**暂停时直接返回 `Suppress=false` 不喂给适配器**）。`SetPaused(bool)` / `IsPaused`：暂停时结束会话、重置按键与修饰键跟踪、停止键盘钩子并卸载鼠标钩子；恢复时重新挂载键盘钩子并按设置 `SyncMouseHook`；`ApplySettings` 在暂停期间绝不重挂钩子。`IsPaused` 为**内存态（本次运行有效）**，不落盘 `config.json`。
- `Input/KeyboardHookAdapter.cs`：桥接 Hook 与控制器，内部 `ModifierStateTracker` 跟踪物理 Ctrl/Alt/Shift/Win 状态。
- `Applications/ShellLinkReader.cs`：用 `WScript.Shell`（`IDispatch` `InvokeMember`）读写 `.lnk`，解析 `IconLocation` 的 `"路径,索引"`。
- `Applications/ShellIconProvider.cs`：`IShellItemImageFactory`（`SIIGBF_ICONONLY|SIIGBF_BIGGERSIZEOK`）优先 + `SHGetFileInfo` 兜底，所有 GDI/COM 句柄释放，输出 Frozen `BitmapSource`。内存 `Lazy` 缓存 + `%APPDATA%\ArrowDeck\icons\icon-<hash>.png` 磁盘缓存（key 含目标文件最后修改时间）；`CopyCustomIconToUserStore` 把用户自选图标复制为 `custom-<id>.png`；`TryExtractIconToFile` 给 `.lnk` 自定义图标预存 PNG；占位图标用 `DrawingVisual` 自绘（原创 MIT）。
- `Applications/ApplicationDiscovery.cs`：`InspectTarget`（`.lnk` 解析出真实 EXE 目标/参数/工作目录，自定义图标预存；若目标为空或 shell 特殊链接则保留 `.lnk` 路径本身启动）+ `EnumerateStartMenuShortcuts()` 扫描用户与公共 `Programs` 目录 `*.lnk`（过滤卸载/说明类链接、去重）。
- `Applications/ApplicationLauncher.cs`：纯静态 `Launch(entry)` 返回 `LaunchResult`。`.exe` 用 `UseShellExecute = false`（分离 `FileName`/`Arguments`，`WindowStyle = Normal`，`ErrorDialog = false`）；`.lnk`、URI scheme（如 `ms-settings:`）和其他脚本扩展名用 `UseShellExecute = true`。**绝不加 `runas`（不默认管理员启动），绝不隐藏窗口**。`WorkingDirectory` 不存在时自动回退到目标文件所在目录。返回 `LaunchErrorCode` 枚举给上层翻译。
- `App.xaml.cs`：单实例 `Mutex`（`Local\ArrowDeck.SingleInstance.8E3B...`）+ `EventWaitHandle`（二次启动信号让第一实例打开设置后自己退出，无模态弹窗）；`Logger.Configure`；`ApplicationRepository`；`ArrowDeck.UI.Common.ArrowDeckArrowSource.Initialize`；`StratagemHudWindow` 生命周期与订阅；`ArrowDeckHost` 启动与 Hook 失败托盘气泡；全局异常兜底释放 Hook。`ApplyRuntimeSettings` 会热重载语言、箭头来源、控制器参数、鼠标钩子挂载状态与 HUD（并同步 HUD 的暂停隐藏状态）。`SetPaused(bool)` / `TogglePauseFromTray()` 协调 HUD 与 Host 暂停顺序（暂停先隐藏 HUD 再卸钩子，恢复先恢复钩子再还原 HUD）并弹出暂停说明气泡。
- `Tray/TrayIconService.cs` + `TrayMenuWindow.xaml(.cs)`：`NotifyIcon`（默认 `Text="ArrowDeck"`，暂停时 `ArrowDeck（已暂停）`，加载同目录 `ArrowDeck.ico`）+ 自绘深色中文菜单（打开设置、显示指令面板、进入/退出指令输入、**暂停/恢复**、开机启动、打开配置目录、打开日志目录、关于、退出）。暂停时“暂停”变为琥珀色带 `✓` 的“恢复”，同时禁用（置灰 `Opacity=0.45`）“显示指令面板”和“进入/退出指令输入”两项；其余菜单（含退出）保持可用。
- `Startup/StartupManager.cs`：写 `HKCU\...\CurrentVersion\Run` 下的 **`ArrowDeck`** 值（绝不触碰 `Glyph` 值）。
- `UI/Hud/StratagemHudWindow.xaml(.cs)` + `HudViewModel.cs`：右侧战备清单窗口。`SetPaused(true)` 取消反馈计时器、状态复位为 READY 并在 `RefreshVisibility()` 中强制隐藏 HUD（不改写用户 `HudVisible`/`HudMode` 设置），`SetPaused(false)` 后按原设置恢复。关键设计：
  - 窗口属性 `WindowStyle=None`, `AllowsTransparency=True`, `ShowActivated=False`, `Focusable=False`, `IsHitTestVisible=False`, `ShowInTaskbar=False`, `SizeToContent=WidthAndHeight`；代码里加 `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW` 去掉 `WS_EX_APPWINDOW`，并在 `WndProc` 里处理 `WM_MOUSEACTIVATE` 返回 `MA_NOACTIVATE`；所有 `SetWindowPos` 带 `SWP_NOACTIVATE`。
  - 底板透明度 `HudOpacity` 只作用于背景 Brush 的 Alpha，文字与箭头保持 100% 不透明清晰。
  - 列表行与箭头单元用 `HudRowViewModel` / `HudArrowCell`（INPC）原位更新；`_lastAppListSignature` 和 `_loadedIconKeys` 确保改透明度/位置等设置不重新拉图标、不重建列表。
  - `HandleInputEffects` 处理 READY / LISTENING / SUCCESS / ERROR / TIMEOUT / LaunchError 与短暂反馈计时器（`_bannerGeneration` 令牌防旧计时器覆盖新状态）。成功匹配控制器会连续发 `SequenceMatchedEffect` 和 `SessionEndedEffect(Success)`，代码对 `Reason == Success` 的 `SessionEndedEffect` 忽略，交给成功计时器恢复，避免成功高亮被瞬间抹掉。
  - 多显示器/DPI：`MonitorHelper.GetAllMonitors()` 取屏幕，`TransformFromDevice` 转 DIP，找不到 `hudScreen` 回退主屏，`Left`/`Top` 强制夹取在目标工作区内；监听 `DisplaySettingsChanged` 与 `WM_DISPLAYCHANGE`/`WM_DPICHANGED` 重新定位。
- `UI/Common/DirectionGlyphs.cs`、`DirectionGlyph.xaml(.cs)`、`ArrowSequenceView.xaml(.cs)`：
  - `DirectionGlyphs` 内置原创 100×100 视图坐标块箭头 `StreamGeometry`（Up/Left/Down/Right 四段 Path 字符串，MIT）。
  - `ArrowDeckArrowSource`：检查 `%APPDATA%\ArrowDeck\arrows\` 下 `Up.svg`/`Left.svg`/`Down.svg`/`Right.svg` **四个齐全**才启用 SharpVectors `SvgViewbox` 渲染本地 SVG（此时键帽保持深色，状态通过边框颜色表达以适配 SVG 自带填充色）。
- `UI/SettingsWindow.xaml(.cs)`（命名空间 `Glyph.App.UI`）：5 个标签页（应用管理、指令面板、行为、外观、关于）。**“关于”页已按用户要求删除“方向箭头与素材说明”整段**（素材版权核查仍保留在 `docs/ASSET-SOURCES.md` 与 `THIRD-PARTY-NOTICES.md` 文档里，不放软件 About 界面；相关本地化键 `AboutAssetsTitle`/`AboutAssetsText`/`BtnOpenAssetsDoc` 已同步删除）。暂停时“指令面板”页的键盘与鼠标 Hook 状态实时显示“已暂停（钩子已卸载）”（订阅 `host.StateChanged`）。应用列表支持增删改、启停（失败显示冲突原因）、上移下移、拖拽排序（`DragDrop` 按稳定 `Id` 找索引）、双击编辑、自动分配。`录制按键` 支持键盘和鼠标侧键（见下节）。底部统一“保存并应用”按钮。
- `UI/ApplicationEditDialog.xaml(.cs)`（命名空间 `ArrowDeck.UI`）：添加/编辑应用共用。接收 `(ApplicationRepository repo, ApplicationEntry? existing, ApplicationEntry? initialDraft = null)`。内含序列预览框（点击聚焦后按 W/A/S/D 输入方向，所有输入事件 `e.Handled=true` **绝不把字母写进控件**，只显示箭头图标）、4 个纯箭头按钮、自动分配/撤销/清空。`UpdateValidation()` 实时调用 `SequenceValidator` 决定 `OkButton.IsEnabled`；`OkButton_Click` 额外校验目标路径存在（URI 除外）、复制自定义图标到用户目录后调 `Repo.AddApplication` 或 `UpdateApplication`（冲突等失败留在对话框显示错误不关闭）。公开了 `AutoAssignSequenceInEditor()`、`RemoveLastDirectionInEditor()` 供测试调用。
- `UI/StartMenuPickerWindow.xaml(.cs)`：搜索 + 多选（Ctrl 多选或双击）开始菜单应用。
- `Localization/Localizer.cs` + `Strings.zhCN.json` / `Strings.enUS.json`：内嵌 JSON 字典，`Localizer` 实现 `INotifyPropertyChanged` 索引器，`App.xaml` 里注册 `<loc:Localizer x:Key="Loc" />`，XAML 用 `{Binding [Key], Source={StaticResource Loc}}` 绑定，切换语言即时全界面刷新（无需重启）。XAML 创建的 `Localizer` 实例会把 `Instance.PropertyChanged` 转发给自己的绑定。`SettingsWindow` 在语言变化时还会刷新列表状态文本与显示器名称。
- `Diagnostics/DiagnosticBridge.cs`：**默认关闭的本地测试桥**，只有进程启动环境变量 `ARROWDECK_TEST_BRIDGE=1` 时启动命名管道服务 `\\.\pipe\ArrowDeck.TestBridge.<用户SID>`。所有命令都在白名单内（`ping`、`key`、`tick`、`saveSettings`、`setPaused`、`togglePauseFromTrayMenu`、`addFromFile`、`addApplication`、`updateApplication`、`removeApplication`、`setEnabled`、`startRecording`、`recordMouseButton`、`openSettings`、`openEditDialog`、`captureWindow`、`shutdown`）。其中 `togglePauseFromTrayMenu` 会走真实托盘菜单项回调链路测试暂停/恢复。调用方式：`& scripts\Invoke-DiagnosticCommand.ps1 -Command '{"cmd":"ping"}'`。注意 PowerShell 里 `ConvertFrom-Json` 会把**单元素数组转回标量字符串**，断言 `buffer` 时务必先 `@($r.buffer)` 包成数组再取 `[0]`。

---

## 5. 鼠标侧键入口键实现细节（本次新增功能）

### 5.1 工作原理

1. **虚拟键码选择**：直接使用 Windows 预定义的 `VK_XBUTTON1 = 0x05`、`VK_XBUTTON2 = 0x06` 作为内部 `VkCode` 传给 `DirectionInputController`。这两个码位在物理键盘上不存在，因此不会与任何键盘键冲突，控制器无需任何特判分支就能复用 F12 的全部逻辑（进入 Listening、退出、DOWN/UP 配对吞键、长按防重复）。
2. **何时挂鼠标钩子**：只有入口键是 `MouseX1` 或 `MouseX2` 时才启动 `MouseHook`（`WH_MOUSE_LL`），节省资源且默认 F12 用户完全不受鼠标钩子影响。在 `ArrowDeckHost.Start()` 与 `ArrowDeckHost.ApplySettings()`（每次设置保存或加载时触发）里调用 `SyncMouseHook()` 自动挂载/卸载。
3. **吞键行为**：
   - `Idle`：按下入口侧键 -> 进入 `Listening`，DOWN 被吞（`Suppress=true`），`_suppressedDownKeys` 记录该键 -> 对应 UP 也被吞（**防止浏览器/资源管理器触发后退/前进**）。
   - `Listening`：再按一次入口侧键 -> 退出到 `Idle`（`ToggleKey`），DOWN/UP 均吞；若按住不松产生重复 DOWN 不重复切换。
   - 非入口侧键（例如入口是 X1 时按 X2）和其他鼠标键：一律放行（`Suppress=false`），不追加方向。
   - 注入鼠标事件：`MouseHook` 在 Win32 层按 `LLMHF_INJECTED`/`LOWER_IL` 过滤；`DirectionInputController` 也检查 `IsInjected` 忽略。
4. **录制 UI（`SettingsWindow`）**：
   - 点击 `录制按键` -> `StartKeyRecording()` 同时挂 `PreviewKeyDown` 和 `PreviewMouseDown`。
   - 录制期间鼠标在设置窗口内点击任意位置：`PreviewMouseDown` 先判断事件源祖先是否是 `RecordKeyButton`（`ButtonBase`）——如果是（用户想点“停止录制”）则放行不拦截；否则调用 `TryRecordMouseButton(e.ChangedButton)` 并设 `e.Handled = true`。
   - `TryRecordMouseButton`：`MouseButton.XButton1` -> `ActivationKeyBox.Text = "MouseX1"`，`XButton2` -> `"MouseX2"`，然后停止录制并刷新旁边的琥珀色友好标签（`鼠标侧键 1（后退键 XButton1）` / `鼠标侧键 2（前进键 XButton2）`）；左/中/右键则显示红字提示并**保持录制状态**让用户继续按侧键。
   - 因为 `PreviewMouseDown` 在设置窗口根元素上路由，**即使设置窗口不是前台焦点，只要鼠标指针在设置窗口范围内按侧键也能触发并 `Handled` 拦截**，不会落到下层浏览器。

### 5.2 配置文件中的值

`settings.activationKey` 存规范字符串 `"MouseX1"` 或 `"MouseX2"`（默认 `"F12"`）。`ArrowDeckSettings.Normalize()` 调用 `ActivationKeyHelper.NormalizeName` 会把别名自动归一成标准名。这属于向后兼容的字段值扩展，没有改 JSON 结构，因此 **`schemaVersion` 保持 `1`**（旧版没有读侧键需求；若未来加破坏性字段变更再升 `schemaVersion`）。

---

## 6. 绝对不可破坏的产品红线（Invariants）

下一位 Agent 做任何改动前，请确认不会违反以下规则（这些是用户和实施指南反复强调的核心）：

1. **指令字母表只有四方向**：正式输入只能是物理 `W`、`A`、`S`、`D`（固定映射 W→Up、A→Left、S→Down、D→Right）。**绝不能**加入数字、其他字母、方向键（物理 `VK_UP` 等）、Ctrl/Alt/Win 组合作为序列符号。
2. **映射单一事实源**：WASD ↔ Direction 只能定义在 `DirectionKeyMap.cs`，其他地方禁止硬编码映射。
3. **方向显示只用箭头图形，不用字母或 Unicode 箭头**：HUD 行、设置列表、编辑对话框预览都只能用矢量箭头（`DirectionGlyph`）。物理按键映射 `W → 上箭头` 只允许出现在**帮助提示文字**里（指南 9.1 明确允许设置页帮助提示显示物理映射）。
4. **Idle 绝不错误吞 WASD**：非输入模式下 `W/A/S/D` 必须原样到达前台软件（代码里已经做到只吞一次入口键）。
5. **严格无前缀冲突**：任意两个**启用中**的应用序列不能完全相同、也不能互为前缀（保证精确匹配立即执行、无 250ms 消歧延迟）。手动保存冲突必须拦截并显示冲突应用名；自动分配必须确定性、绝不修改已有应用序列。
6. **禁用应用**：禁用项不显示在运行 HUD 中、不参与匹配；启用时若与启用项冲突必须拒绝并提示。启用项之间冲突在保存禁用状态时允许但警告。
7. **Hook 安全与键盘主权**：忽略 `LLKHF_INJECTED`/`LLMHF_INJECTED`；吞 DOWN 才吞配对 UP；Hook 回调内不做磁盘 IO、不启动进程、不更新 UI 控件；进程退出/异常/会话结束必须能 `UnhookWindowsHookEx`；Hook 异常时 fail-open 绝不卡死用户键盘。
   - **暂停不变量**：托盘“暂停”期间 `WH_KEYBOARD_LL` 与 `WH_MOUSE_LL` 必须**完全卸载**（`IsHookRunning=false`、`IsMouseHookRunning=false`），任何按键/侧键 DOWN 与 UP 一律放行（`Suppress=false`），HUD 隐藏，暂停期间保存设置或改入口键不得重挂钩子；恢复时清空按键/修饰键跟踪后再挂回钩子；“暂停”不得写入 `config.json`。
8. **稳定主键**：以 `ApplicationEntry.Id`（Guid）为身份主键，重命名只改 `Name` 不改指令和 Id。
9. **不碰用户 `%APPDATA%\Glyph`**：不读写 Glyph 的配置、主题、YAML、Run 注册表 `Glyph` 值。
10. **UI 文本集中本地化**：用户可见中文/英文必须放在 `Strings.zhCN.json` 与 `Strings.enUS.json`（**两文件键集合必须完全一致**），不要在代码或 ViewModel 里硬编码中文提示。
11. **素材版权隔离**：**绝不**把 Helldivers Wiki 的 4 个箭头 SVG、游戏 Logo、游戏纹理、游戏字体放进 Git 仓库（除明确文档说明外）或 Release zip；`assets/local-only/` 保持 gitignore；原创箭头保留 MIT。保留根目录 `LICENSE` 中 Nathan Espejo 的版权行，保留 `THIRD-PARTY-NOTICES.md`（特别是 SharpVectors 的 BSD-3-Clause 完整条款，二进制分发必须附）。
12. **素材许可优先核实**：以后如果换用任何第三方图标/箭头/纹理，必须先查作者、原页面许可模板（不能只看网站页脚默认 CC 声明！Wiki 页脚写“unless otherwise noted”，单文件可能用 `{{License/Arrowhead}}`），记录到 `docs/ASSET-SOURCES.md`。

---

## 7. 如何测试与验证（含不依赖 CUA 的自测法）

1. **自动化测试**：`dotnet test Glyph.sln -c Debug`（132 个测试；本机运行时设置见 2.5 节）。WinTests 中涉及 WPF 窗口/图像的测试请通过 `StaRunner.Run(...)` 在 STA 线程跑（已在 `ShellIconAndMonitorTests.cs` 实现），运行前若 `Application.Current` 为空需像 `ApplicationEditDialogValidationTests` 里那样初始化带 WPF-UI `ThemesDictionary`/`ControlsDictionary` 和 `Loc` 资源的 `WpfApplication`。注意这些测试类用 `[Collection]` 或注意并行创建 `Application.Current` 的冲突（目前只一处创建所以安全；若以后加多个创建 `Application.Current` 的测试类，请用同一个 xunit Collection 串行运行，防止并行争抢 `Application.Current`）。
2. **真实进程测试（推荐，不用 CUA）**：设好 `$env:ARROWDECK_CONFIG_DIR`（临时目录）和 `$env:ARROWDECK_TEST_BRIDGE=1`，直接 `Start-Process` 运行 `ArrowDeck.exe`，用 `& scripts\Invoke-DiagnosticCommand.ps1 -Command $json` 驱动。
   - 测试 `key` 支持直接发 `vk: 5`（模拟鼠标 X1）或 `vk: 6`（X2），走的是与真实 `MouseHook` 相同的 `FeedHookEvent` 入口，可精确断言 `suppress` 布尔值。
   - 测试 `MouseHook` 真实挂载：改 `settings.activationKey = "MouseX1"` 调 `saveSettings`，然后 `ping` 看 `mouseHookRunning` 变为 `true`（改回 `F12` 变为 `false`）。
   - 测启动子进程副作用：用 `%TEMP%` 下写一个 `.cmd` 脚本（内容 `echo ok > 某个marker文件`）作为目标添加，输入对应序列后检查 marker 文件出现即可证明真实启动成功，**测试结束关掉进程，别在用户桌面留记事本/计算器窗口**（若测试拉起记事本，只关闭测试启动后新出现的进程，用 `CloseMainWindow()`）。
   - 真实窗口截图：用桥 `captureWindow`（`window`: `hud` / `settings` / `editDialog` / `trayMenu`），它会在进程内调 `RenderTargetBitmap` 导出当前真实窗口视觉树（叠实色深底展示半透明 HUD，避免查看器显示透明棋盘格）。**截图前不要调 `ApplySettings` 覆盖高亮状态。**
3. **CUA 测试**：只有用户在线并确认能点审批卡片时再做，先向用户说明卡片在聊天窗口里。CUA 适合做：读取无障碍树确认中文文案、调 `invoke` 点按钮/标签页、截真实桌面窗口图。**无法**用 CUA 模拟物理侧键或物理 F12 键盘钩子链路（原因见 2.2）。

---

## 8. 素材、截图与文档索引

- `LICENSE`：上游 MIT 许可证原文（`Copyright (c) 2026 Nathan Espejo`），未改动。
- `THIRD-PARTY-NOTICES.md`：Glyph (MIT)、WPF-UI (MIT)、SharpVectors (**BSD-3-Clause 完整文本**)、YamlDotNet（注明已移除不再分发）与测试专用包说明。
- `docs/ASSET-SOURCES.md`：4 个 Wiki SVG 的逐文件核查（作者 Dogo314、URL、`{{License/Arrowhead}}` IN COPYRIGHT、上传者仅限 Wiki 使用条款、核查日期）及内置原创箭头声明。**改任何素材必须同步更新此文件**。
- `assets/README.md`：素材目录规则（`assets/app/ArrowDeck.ico` 由 `scripts/New-AppIcon.ps1` 用 `System.Drawing` 几何生成，纯原创）。
- `docs/BASELINE.md`：上游 `0ae2a02` 原版构建/测试/运行基线结果与 9 个警告明细。
- `docs/UPSTREAM-MAP.md`：Glyph 原模块到 ArrowDeck 模块的复用/适配/重写映射（含 M5 删除项的最终状态）。
- `docs/DEVELOPMENT.md`：开发环境、隔离运行、诊断桥命令列表、手工测试清单。
- `docs/TEST-REPORT.md`：自动化测试明细、真机进程验证记录、发布包哈希、未手工执行项清单。
- `packaging/release/README.txt`：打包进 zip 的中文用户说明。`packaging/README.md` 说明了 `winget/`、`scoop/` 是上游旧包 ID 清单，不用于 ArrowDeck 发布。

---

## 9. 已知未完成事项与后续路线图建议

### 9.1 当前明确未完成/待验证事项

1. **物理键盘手工矩阵**：因模拟 `SendInput` 会被 `LLKHF_INJECTED` 过滤，物理 F12/WASD 链路最后一段（硬件按键到 OS 派发）需用户亲测（清单见 `docs/DEVELOPMENT.md` 第 7 节）。
2. **后续 GitHub Release 发布方式**：`v0.1.0-alpha.1` 标签与首个 GitHub Release（prerelease）已于 2026-12-25 发布成功，`release.yml` 四个阶段（`build-test` → `publish (win-x64)` / `publish (win-arm64)` → `release`）已在云端完整跑通（Run `51638954092`），Release 页：<https://github.com/EvershotHead/ArrowDeck/releases/tag/v0.1.0-alpha.1>。后续发新版只需在目标提交上打新 tag（如 `v0.1.0-alpha.2`）并单独 `git push origin refs/tags/<tag>`（**切勿直接 `git push --tags`**，本地 `v0.1.0`–`v0.3.0` 等均为上游 Glyph 遗留标签）。`ci-dotnet.yml` 在每次 push 到 `main` 时会自动运行，首次云端运行 `51636115480` 已通过。
3. **多显示器双屏物理测试**：本机仅单屏在线，多显示器索引选择、999 越界回退已测，真实拔插双屏未测。
4. **独占全屏游戏 / UAC 安全桌面 / 高权限前台应用**：Windows 标准低级 Hook 的固有边界，README 已如实声明；`WindowEffects` / `SetWindowPos` 里上游留有的置顶能力已在 HUD 用于普通置顶。

### 9.2 后续可选增强（用户提到过或自然延伸，供你排优先级）

- **UI 更像《绝地潜兵》战备界面的需求 vs 版权平衡**：
  - 用户喜欢 Helldivers 2 风格，也理解版权原因当前用的是原创战术面板 + 原创箭头。
  - 安全的视觉打磨方向（不碰侵权素材）：增加更多军事终端排版细节（角括号、切角/斜切边框造型、扫描线/网格微纹理用纯 WPF 几何画、等宽技术字体栈 `Consolas`/`Bahnschrift` 标题栏、战备编号标签 `01/02`、可选键帽斜切造型）；设置里增加用户本地主题 JSON/自定义颜色编辑器（存 `%APPDATA%\ArrowDeck`）。
  - 用户如果自己在本机下载了合法来源的战备图标或箭头放进 `%APPDATA%\ArrowDeck\arrows\`，当前箭头覆盖已支持；可扩展“自定义每应用自定义战备小图标”？注意保持“左边显示应用自身图标”的产品定位（指南 1.2 要求显示目标应用自身图标，不要破坏）。
- **把鼠标入口支持扩展为可选左右中键？** 当前用户只要求侧键，左右中键全局吞掉会严重影响系统点击，不建议开放（`ActivationKeyHelper` 已明确拒绝）。
- **UWP / MSIX / WindowsApps 深度支持**：开始菜单扫描目前枚举 `.lnk`（覆盖大部分桌面与传统打包应用）；部分纯 UWP 应用 `.lnk` 的 `TargetPath` 为空（shell namespace 链接），目前回退为保留 `.lnk` 路径用 ShellExecute 启动（图标走 `SHGetFileInfo` 提取）。可增强为通过 `IShellLinkW::GetIDList` + `SHGetNameFromIDList(SIGDN_NORMALDISPLAY)` 解析非文件系统目标显示名。
- **入口键冲突提醒**：若用户把入口键设成 `Tab`/`CapsLock`/`Enter` 等常用键，保存时设置里虽有提示，可再加一个非阻塞确认弹窗提醒“该键日常使用频繁，在非输入模式下按此键也会触发 ArrowDeck”。
- **CI 强化**：`.github/workflows/ci-dotnet.yml` 已改成 `dotnet test Glyph.sln`，可增加 Release 构建验证与 `scripts/publish.ps1` 在 CI 中的试运行检查。
- **代码签名**：为正式 Release 的 exe 做 Authenticode 签名可大幅降低 Avast `IDP.Generic` 等启发式误报概率。

---

## 10. 可直接复制给下一个 Agent 的开场指令（Prompt）

```text
你将接手 Windows 桌面项目 ArrowDeck（基于开源 Glyph 改造的《绝地潜兵》战备风格四方向应用启动器）的后续开发。
仓库根目录是 D:\AIFiles\ArrowDeck（已在 main 分支上）。

请先阅读以下三个文件再动手（非常重要）：
1. D:\AIFiles\ArrowDeck\docs\AGENT-HANDOVER.md（交接总文档：架构、本机环境雷区、红线、测试方法）
2. D:\AIFiles\ArrowDeck\README.md（产品功能与使用说明）
3. D:\AIFiles\ArrowDeck\docs\ASSET-SOURCES.md（素材版权规则，绝不可把游戏/Wiki 受限素材提交或打包）

特别注意：
- 先运行 git status 与 git log -5 --oneline 确认当前分支与 HEAD，保留完整上游历史，不推 upstream（upstream push 已禁用）。
- 测试必须用 ARROWDECK_CONFIG_DIR 指向临时隔离目录运行，绝不触碰用户真实的 %APPDATA%\Glyph 或个人正式配置。
- 本机有 Avast 杀软，若编译或运行 ArrowDeck.exe 遇到 Avast 拦截，立刻停下告知用户处理，绝不绕过或用隐藏手段规避。
- 核心红线：序列只用物理 W/A/S/D 四方向（映射只在 DirectionKeyMap.cs），方向显示只用矢量箭头图标（绝不显示 W/A/S/D 字母或 Unicode 箭头），无前缀冲突，不改旧应用序列，Idle 放行 WASD，忽略 LLKHF/LLMHF 注入事件。
- 改代码后运行 dotnet test Glyph.sln 确认全部测试通过；用户可见文案同步加到 Strings.zhCN.json 和 Strings.enUS.json 并保持键一致。
- 如果我给你新的需求是：【在这里填写你的新需求】
```
