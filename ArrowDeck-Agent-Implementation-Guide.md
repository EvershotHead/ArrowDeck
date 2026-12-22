# ArrowDeck：基于 Glyph 改造的《绝地潜兵》式方向指令启动器

> **文档用途：** 本文件是交给本地编程 Agent 的项目实施说明。Agent 应先检查现有代码，再按阶段直接实施、构建、测试和提交 Git，不要只输出方案或伪代码。
>
> **项目代号：** ArrowDeck（暂定，可在项目初始化时调整）  
> **目标平台：** Windows 11 x64，优先兼容 Windows 10 22H2 及以上；如果上游 Glyph 已覆盖 ARM64，不要主动破坏。  
> **上游基础：** `https://github.com/HasNate618/Glyph`  
> **产品定位：** 用四方向序列（W/A/S/D）启动用户自选应用的桌面 HUD。外观参考《HELLDIVERS 2》的 Stratagem（战备指令）列表和箭头符号。

---

## 0. 给 Agent 的执行指令

你是本项目的主要开发 Agent。请把本文件视为产品需求和实施验收标准。

### 必须遵守

1. **先检查仓库，不要盲目重写。** 本项目计划 Fork Glyph，优先复用其键盘监听、动作执行、托盘、配置、日志、发布等已有能力。先阅读源码、项目文件、测试和许可证，再决定具体改动位置。
2. **先建立可验证基线。** 在改代码前，完成 Git 仓库检查、依赖检查、原版构建和原版测试，并记录结果。不要把上游已有错误误报为本项目造成的问题。
3. **不要停留在计划阶段。** 完成检查后，按里程碑实施代码，运行构建与测试，提供实际运行截图和结果。若某个功能受环境限制，说明具体阻塞点并继续完成不依赖它的部分。
4. **不允许偷偷改变核心交互。** 本项目不是通用 Leader Key 工具。正式输入只能是四个方向：W、A、S、D。不能把数字键、字母键、Ctrl/Alt 组合、方向键本身或其他按键纳入指令字母表。
5. **WASD 显示为《绝地潜兵》风格方向箭头。** 界面上不能显示字母 W/A/S/D 作为指令主体。按键与箭头的映射固定为 W→↑、A→←、S→↓、D→→。
6. **HUD 是核心界面，不是 Glyph 原版 Overlay 换主题。** 默认展示右侧纵向应用清单；每一行包含应用图标、应用名称和由原版风格箭头组成的指令序列。视觉布局以用户提供的 Bilibili 截图为主要参考。
7. **保持项目可维护。** 优先采用现有框架和项目依赖；除非经过检查证明确有必要，不要引入第二套 UI 框架或大量第三方依赖。
8. **保持 Git 记录。** 每个可独立验证的里程碑完成后建立一个清晰的 commit。不要把所有改动堆到一个巨大提交中。不得覆盖或改写上游历史。
9. **素材许可必须独立核对。** Glyph 的 MIT 许可证不代表《HELLDIVERS 2》图标、纹理、字体、商标或游戏 UI 素材也采用 MIT。未核实授权的游戏素材不得放入公开发布包或公开仓库。
10. **不要声称没有实际运行过的功能已经通过测试。** 测试记录必须区分自动化测试、手工测试、尚未测试。

### Agent 的工作节奏

每个阶段结束时，简要记录：

- 已完成内容；
- 修改的主要文件；
- 执行过的命令；
- 构建和测试结果；
- 尚存问题；
- 对应 Git commit hash。

如遇到需要用户亲自提供的内容（例如私有素材、GitHub 账户授权或本机特定应用路径），先把其他可完成部分做完，再列出明确的待办项，不要因此停止整个项目。

---

# 1. 产品定义

## 1.1 核心目标

开发一个 Windows 桌面常驻程序。用户可以给任意已安装应用分配一串由四个方向组成的指令。屏幕右侧显示一张类似《HELLDIVERS 2》战备清单的 HUD。用户按下入口键（默认 F12）进入输入状态，再按 W/A/S/D 组成序列。序列匹配成功后启动对应应用。

用户不需要记住快捷键：**所有已配置应用及其序列应当始终能在 HUD 中直接看到。**

## 1.2 视觉目标

外观要求：

- 以用户提供的截图为布局依据：屏幕右侧靠上或靠中位置显示一块纵向列表。
- 整体采用《HELLDIVERS 2》战备 UI 的军事终端 / 科幻战术面板观感：深色半透明底板、低饱和灰黑色、清晰的白色文字、细边框或分隔线、紧凑纵向排列。
- 每一行左边显示目标应用自身图标，中间显示应用名称，右边显示方向箭头序列。
- 箭头图形优先采用可合法使用的《HELLDIVERS 2》战备箭头 SVG，保持原始箭头造型，不要换成普通 Unicode 箭头或 W/A/S/D 字母。
- 箭头按键块应有统一尺寸和间隔；方向图案清楚、对比度足够、缩放后不模糊。
- HUD 不应像普通 Windows 设置窗口，也不要使用 Glyph 原版面包屑导航作为主交互。
- 用户正在输入时，当前已输入的方向应高亮，尚未输入的方向保持默认状态；可匹配的目标行可以同步高亮。
- 匹配成功、输入错误、取消输入时，提供短暂但清晰的视觉反馈。

**注意：** 这是“参考《HELLDIVERS 2》战备 UI 的桌面应用”。不要把 ArrowDeck 宣称为官方工具，不要使用游戏官方 Logo 作为本项目的应用图标，不要将用户的桌面应用伪装成游戏内装备。

## 1.3 输入目标

固定映射：

| 物理按键 | 内部方向 | HUD 符号 |
|---|---|---|
| `W` | `Up` | 上箭头 SVG |
| `A` | `Left` | 左箭头 SVG |
| `S` | `Down` | 下箭头 SVG |
| `D` | `Right` | 右箭头 SVG |

指令字母表仅有四个方向：`Up / Left / Down / Right`。

指令入口键默认 `F12`，但应允许用户在设置中更改为其他单一按键。入口键不是序列的一部分。建议默认交互：

1. 按一下 F12：进入指令输入模式；
2. 再按一下 F12：退出指令输入模式；
3. 输入成功：执行动作并退出输入模式；
4. 按 Esc：取消本次输入并退出输入模式；
5. Backspace：撤销最后一个方向；
6. 输入超时：清空当前序列，仍保持输入模式，等待重新输入；
7. 按键重复事件（Key Repeat）不得重复追加方向。

Esc、Backspace、入口键仅是控制键，不属于指令字母表。除这几个控制键外，序列输入只接受 W/A/S/D。

### WASD 拦截边界

- 非输入模式：全局键盘 Hook 必须放行所有按键，W/A/S/D 在正常软件中保持原行为。
- 输入模式：只拦截 W/A/S/D，以免用户输入序列时同时向当前应用发送字符或触发游戏移动。
- 输入模式：Esc、Backspace 和入口键根据状态机执行取消、撤销和关闭逻辑。
- 不得在应用整个运行期间永久吞掉 W/A/S/D。
- 忽略由程序或其他软件注入的键盘事件（例如低级 Hook 的 `LLKHF_INJECTED` 标记），避免软件模拟输入误触发启动器。
- 处理按键按下与抬起状态，避免长按产生多次输入。
- Hook 注册失败、程序退出、异常或窗口失焦时，必须能安全释放 Hook 和恢复键盘正常行为。

## 1.4 应用管理目标

用户可以将任意可启动目标添加为一条清单记录：

- `.exe` 程序；
- `.lnk` 快捷方式；
- 可选：Windows Apps / UWP / URI 协议目标（若上游框架和当前实现支持，作为后续增强，不阻塞 MVP）。

自动读取：

- 显示名称；
- 目标路径；
- 程序图标；
- 快捷方式的实际目标、参数、工作目录及图标位置（如果有）。

用户可以编辑名称、路径、启动参数、工作目录、指令序列、启用状态和自定义图标。

## 1.5 MVP 范围

**第一版必须交付：**

1. Fork Glyph 并保留上游 MIT 许可声明；
2. 完整中文界面（简体中文），英文语言包可先保留上游/基础翻译；
3. 纯 WASD 四方向序列输入；
4. 入口键和输入状态机；
5. 右侧纵向战备式 HUD；
6. 使用方向箭头图标而非字母；
7. 应用添加、编辑、删除、启用/禁用；
8. 自动提取 EXE / 快捷方式图标；
9. 自动生成指令，并允许手动修改；
10. 序列冲突和前缀冲突检测；
11. 启动应用；
12. 托盘菜单、开机启动设置（如果 Glyph 已有对应实现则复用）；
13. 配置持久化；
14. 基本自动化测试、可运行构建和发布包。

**MVP 暂不要求：**

- 任意快捷键宏系统；
- 复杂的分层 Keymap；
- 按当前前台应用切换不同按键层；
- 在线账户、云同步；
- 应用市场；
- 网络请求；
- 动作脚本语言；
- 对游戏进程或其他应用进行注入。

---

# 2. 上游项目与技术检查

## 2.1 上游仓库

- Glyph：<https://github.com/HasNate618/Glyph>
- 上游 README：<https://github.com/HasNate618/Glyph#readme>
- 上游许可证：<https://github.com/HasNate618/Glyph/blob/master/LICENSE>
- 上游 Releases：<https://github.com/HasNate618/Glyph/releases>

上游 README 说明 Glyph 已包含 Leader Key Overlay、嵌套序列、动作执行（包括 `exec`）、托盘、GUI Keymap Editor、JSON 主题、自包含 Windows Release 等能力。它也说明源码构建入口为 `Glyph.sln`，通常可用 `dotnet build Glyph.sln -c Debug` 和 `dotnet run --project src/Glyph.App/Glyph.App.csproj -c Debug`。但不要只依赖 README：以实际检出的分支、`.sln`、`.csproj` 和当前源码为准。

上游仓库的根目录包括 `src/`、`tests/Glyph.Core.Tests/`、`Glyph.sln`、`Directory.Build.props`、`LICENSE` 等。不要假定后续版本结构永远不变。

## 2.2 首要任务：阅读源码并做映射

克隆代码后，至少检查：

- `README.md`
- `LICENSE`
- `CONTRIBUTING.md`
- `Glyph.sln`
- `Directory.Build.props`
- 全部 `.csproj`
- `src/` 内的启动流程、Keyboard Hook、输入处理、Overlay、Settings、Keymap、Action Executor、Tray、Theme、Logging 等模块
- `tests/` 下现有测试
- `packaging/`、`.github/workflows/` 等构建发布脚本

使用 `rg` / IDE 搜索以下关键字，确定现有实现：

```powershell
rg -n "SetWindowsHookEx|WH_KEYBOARD_LL|LowLevelKeyboardProc|KeyboardHook|KeyDown|KeyUp" .
rg -n "Overlay|Window|Keymap|Sequence|Binding|ActionExecutor|Process.Start" src tests
rg -n "NotifyIcon|Startup|RunAtStartup|Theme|Localization|CultureInfo" src
```

建立 `docs/UPSTREAM-MAP.md`，记录：

| 本项目需要的能力 | Glyph 原有实现 | 结论 |
|---|---|---|
| 全局键盘监听 | 文件/类/方法 | 原样复用/适配/重写 |
| 序列匹配 | 文件/类/方法 | 原样复用/适配/重写 |
| Overlay 窗口 | 文件/类/方法 | 原样复用/适配/重写 |
| 执行动作 | 文件/类/方法 | 原样复用/适配/重写 |
| 托盘菜单 | 文件/类/方法 | 原样复用/适配/重写 |
| 配置读写 | 文件/类/方法 | 原样复用/适配/重写 |
| 主题 | 文件/类/方法 | 原样复用/适配/重写 |
| 自动更新/打包 | 文件/脚本 | 原样复用/适配/重写 |

原则：尽可能保留成熟的底层设施；把产品体验差异集中在输入映射、应用数据模型和 HUD 层。

## 2.3 不要直接把所有 Glyph 能力删除

Glyph 是通用 Leader Key 工具，而 ArrowDeck 是专用四方向启动器。需要移除或隐藏的功能包括：任意键位映射、Ctrl/Alt/Shift 修饰键、任意文本输入、发送快捷键、复杂动作链、Per-App Keymap 等通用功能入口。

但在完成依赖分析前，不要贸然删除底层代码。某个上游类可能同时承担配置、生命周期或系统托盘职责。先通过新的适配层限制产品能力，再逐步清理不再使用的界面和代码。

---

# 3. Git：Fork、分支和提交流程

## 3.1 推荐仓库关系

推荐使用 GitHub Fork：

- `origin`：用户自己的 ArrowDeck Fork；
- `upstream`：`https://github.com/HasNate618/Glyph.git`。

如果 Agent 没有用户 GitHub 授权，不要尝试绕过认证。可以先从公开上游克隆并在本地创建分支，之后再让用户创建 Fork 并补充 `origin`。

## 3.2 Fork 与 Clone

若已在 GitHub 页面创建 Fork，执行：

```powershell
# 将下面的 YOUR_GITHUB_NAME 替换为用户自己的 GitHub 用户名
$repo = "https://github.com/YOUR_GITHUB_NAME/ArrowDeck.git"
git clone $repo
cd ArrowDeck

git remote add upstream https://github.com/HasNate618/Glyph.git
git remote -v
```

如果尚未创建 Fork，可先克隆上游：

```powershell
git clone https://github.com/HasNate618/Glyph.git ArrowDeck
cd ArrowDeck
git remote rename origin upstream
git remote -v
```

之后用户创建 GitHub Fork，再添加：

```powershell
git remote add origin https://github.com/YOUR_GITHUB_NAME/ArrowDeck.git
git remote -v
```

不要在上游仓库直接推送。

## 3.3 建立基线分支

```powershell
git status --short
git branch --show-current
git log -5 --oneline

git switch -c feature/arrowdeck-mvp
```

在任何修改前，确认工作区没有用户未提交的改动。若有改动，先保护它们，不要擅自丢弃。

推荐分支：

- `main`：可构建的稳定版本；
- `feature/arrowdeck-mvp`：第一阶段主开发分支；
- 后续可用 `feature/hud-polish`、`feature/app-manager` 等分支。

小型个人项目也可只用 `main + feature/arrowdeck-mvp`，但不要直接在 `main` 上进行所有实验。

## 3.4 基线构建与测试

先检查工具：

```powershell
git --version
dotnet --info
dotnet --list-sdks
```

根据 `global.json`、项目文件和 README 确定 SDK 版本。若没有明确约束，选择项目目标框架兼容的已安装稳定 SDK，不要未经评估就升级 TargetFramework。

执行：

```powershell
dotnet restore Glyph.sln
dotnet build Glyph.sln -c Debug --no-restore
dotnet test Glyph.sln -c Debug --no-build
```

若解决方案当前没有可由 `dotnet test Glyph.sln` 运行的测试项目，则单独运行实际测试项目，例如：

```powershell
dotnet test tests/Glyph.Core.Tests/Glyph.Core.Tests.csproj -c Debug
```

记录所有警告和错误。至少尝试启动原版程序一次，确认托盘、设置和原 Overlay 的基本工作情况。

建立 `docs/BASELINE.md`，记录：

- 上游 commit SHA；
- Windows 版本；
- .NET SDK 版本；
- 构建命令与退出码；
- 测试数量、通过数量、失败数量；
- 原版运行结果；
- 已存在的 warning/error。

建议提交：

```powershell
git add docs/BASELINE.md docs/UPSTREAM-MAP.md
git commit -m "docs: record Glyph baseline and architecture map"
```

## 3.5 Git 提交约定

使用清晰的 Conventional Commit 风格：

```text
chore: fork Glyph and establish baseline
feat: add four-direction sequence model
feat: restrict active input to WASD
feat: add stratagem-style HUD list
feat: add application manager
feat: extract application icons
feat: add Chinese localization
fix: prevent repeated keydown sequence input
test: cover sequence validation and matcher
docs: add setup and asset attribution notes
```

每个 commit 应能解释一项完整变化。提交前执行：

```powershell
git status --short
dotnet build Glyph.sln -c Debug --no-restore
dotnet test Glyph.sln -c Debug
```

不要在 commit 中放入：

- 用户个人应用路径、个人配置、访问令牌；
- 未经许可的游戏资源；
- 本机编译缓存、`bin/`、`obj/`；
- 私有密钥或日志。

## 3.6 同步上游

如果后续上游有更新：

```powershell
git fetch upstream
git log --oneline HEAD..upstream/master
```

先检查变更，再决定是否合并。不要盲目 rebase 已经推送且被其他人使用的分支。不要为了同步上游而破坏已经完成的自定义 HUD。

---

# 4. 目标软件结构

以下是目标职责划分，不要求必须按这些名字创建目录。优先把逻辑放进上游现有、职责相同的项目/命名空间中。

```text
ArrowDeck/
├─ src/
│  ├─ ...上游 Glyph 项目...
│  ├─ Core/
│  │  ├─ Direction.cs
│  │  ├─ DirectionSequence.cs
│  │  ├─ SequenceMatcher.cs
│  │  └─ SequenceValidator.cs
│  ├─ Input/
│  │  ├─ LeaderKeyController.cs
│  │  ├─ WasdInputAdapter.cs
│  │  └─ KeyboardHookAdapter.cs
│  ├─ Applications/
│  │  ├─ ApplicationEntry.cs
│  │  ├─ ApplicationRepository.cs
│  │  ├─ ApplicationDiscovery.cs
│  │  ├─ ShellIconProvider.cs
│  │  └─ ApplicationLauncher.cs
│  ├─ UI/
│  │  ├─ Hud/
│  │  │  ├─ StratagemHudWindow.xaml
│  │  │  ├─ ApplicationRow.xaml
│  │  │  └─ DirectionGlyph.xaml
│  │  ├─ Settings/
│  │  └─ Tray/
│  └─ Localization/
├─ assets/
│  ├─ arrows/                 # 只放许可已核实的箭头资源
│  ├─ app/                    # ArrowDeck 自身图标等
│  └─ fonts/                  # 仅放许可清晰的字体
├─ docs/
│  ├─ BASELINE.md
│  ├─ UPSTREAM-MAP.md
│  ├─ ASSET-SOURCES.md
│  └─ DEVELOPMENT.md
├─ tests/
│  └─ ...上游测试项目与新增测试...
└─ ...上游解决方案、发布文件等...
```

## 4.1 核心模型

定义方向枚举：

```csharp
public enum Direction
{
    Up,
    Left,
    Down,
    Right
}
```

物理按键映射必须集中在唯一位置：

```text
W → Direction.Up
A → Direction.Left
S → Direction.Down
D → Direction.Right
```

不要在 UI、Hook、配置解析等多处各自实现映射，以免出现方向错乱。

推荐数据模型（字段名称可按项目风格调整）：

```csharp
public sealed class ApplicationEntry
{
    public Guid Id { get; init; }
    public string Name { get; set; } = "";
    public string TargetPath { get; set; } = "";
    public string? Arguments { get; set; }
    public string? WorkingDirectory { get; set; }
    public string? IconPath { get; set; }
    public List<Direction> Sequence { get; set; } = new();
    public bool Enabled { get; set; } = true;
    public int SortOrder { get; set; }
}
```

配置应使用稳定 ID，而不是用应用显示名称作为主键。重命名应用时，现有指令不应丢失。

## 4.2 配置文件

建议第一版采用 JSON，位置使用 Windows 的用户级应用数据目录，优先复用 Glyph 的现有配置目录/服务，但注意产品更名后不要继续把新配置写入 Glyph 的专有目录而不说明。

建议路径：

```text
%APPDATA%\ArrowDeck\config.json
%APPDATA%\ArrowDeck\applications.json
%APPDATA%\ArrowDeck\logs\
```

一个示意配置：

```json
{
  "schemaVersion": 1,
  "settings": {
    "activationKey": "F12",
    "startWithWindows": false,
    "hudVisible": true,
    "hudMode": "AlwaysVisible",
    "hudScreen": 0,
    "hudAnchor": "RightCenter",
    "hudOffsetX": 24,
    "hudOffsetY": 0,
    "hudOpacity": 0.92,
    "inputTimeoutMs": 1200,
    "showInputFeedback": true,
    "language": "zh-CN"
  },
  "applications": [
    {
      "id": "7f7d5e3a-3d8c-4ad2-8e6d-ff74f3b48001",
      "name": "Google Chrome",
      "targetPath": "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe",
      "arguments": "",
      "workingDirectory": "C:\\Program Files\\Google\\Chrome\\Application",
      "iconPath": null,
      "sequence": ["Up", "Down", "Left", "Right"],
      "enabled": true,
      "sortOrder": 0
    }
  ]
}
```

这是格式示例，不要把示例路径当成真实安装路径。程序首次启动时创建默认配置；配置升级时必须支持 schemaVersion 迁移或至少给出备份/恢复提示。

---

# 5. 指令算法与交互状态机

## 5.1 方向序列

一个序列是 3–6 个方向组成的有序数组，例如：

```text
Up, Down, Left, Right
```

显示为：

```text
↑  ↓  ←  →
```

输入为：

```text
W  S  A  D
```

默认自动分配长度建议 4 个方向。保留用户手动设置 3–6 个方向的能力，以接近《HELLDIVERS 2》指令长度变化的感觉。

## 5.2 前缀冲突

必须避免以下情况：

- Chrome：`↑ ↓ ←`
- VS Code：`↑ ↓ ← →`

用户输入前三个方向时，程序无法确定应该启动 Chrome 还是继续等待 VS Code。

**MVP 采用严格无前缀冲突规则：** 任意两个启用中的应用序列，不能完全相同，也不能有一个序列是另一个序列的前缀。

验证示例：

- `↑ ↓ ←` 与 `↑ ↓ ← →`：冲突；
- `↑ ↓ ← →` 与 `↑ ↓ → ←`：不冲突；
- 相同序列：冲突；
- 禁用应用的序列：不参与运行期匹配，但仍建议在设置中提示其占用状态。

用户手动修改序列时，实时检查；有冲突时禁止保存，并显示冲突应用名称。

## 5.3 自动分配

自动分配必须满足：

1. 不与任何启用应用的序列相同；
2. 不产生前缀冲突；
3. 添加新应用时，不能悄悄更改已有应用的指令；
4. 优先分配长度为 4 的序列；只有长度为 4 的可分配空间不足时才考虑 5 位；
5. 生成顺序应确定、可复现，不能每次启动程序就随机重排；
6. 给用户保留手动修改能力。

生成器可以遍历 4^4 个四位组合，但排序需要考虑易读、易输入和避免过度重复（例如全部同方向 `↑↑↑↑` 可以保留但不要作为高优先级）。不必复杂到实现密码学随机数。

## 5.4 匹配器

可使用 Trie（前缀树）或经过验证的字典结构。由于配置禁止前缀冲突，输入到叶节点即可立即执行，不需要猜测用户是否还想继续输入。

匹配结果至少包含：

```text
NoMatch
PartialMatch
ExactMatch(ApplicationEntry)
```

行为：

- `PartialMatch`：记录当前输入，更新 HUD 高亮；
- `ExactMatch`：执行启动动作、显示成功反馈、清空输入、退出输入模式；
- `NoMatch`：显示错误反馈，清空当前序列；建议暂时保持输入模式，允许立刻重新输入；
- 超时：清空当前序列，不启动任何应用；
- Backspace：删除最后一个输入方向并重新计算匹配状态。

## 5.5 输入状态机

建议状态：

```text
Idle
  └─ ActivationKey → Listening

Listening
  ├─ W/A/S/D → AppendDirection
  ├─ Backspace → RemoveLastDirection
  ├─ Esc → Idle
  ├─ ActivationKey → Idle
  ├─ Timeout → ClearSequence, remain Listening
  ├─ ExactMatch → Launch, then Idle
  └─ InvalidSequence → ErrorFeedback, ClearSequence, remain Listening
```

实现时确保状态切换发生在 UI Dispatcher / 合适的线程上下文中，避免低级键盘 Hook 回调里直接操作 UI。

## 5.6 键盘 Hook 的安全性

- 继续复用 Glyph 现有 Hook 的注册/释放实现，但通过适配层只输出允许的事件。
- Hook 回调保持短小，不执行磁盘读写、图标提取、进程启动、同步 Dispatcher 等耗时逻辑。
- Hook 线程只做：识别入口键 / W / A / S / D / Esc / Backspace → 判断当前状态 → 将消息投递到内部队列或 Dispatcher。
- 不要在 Hook 回调里直接 `Process.Start`。
- 需要处理按键重复：记录按下键集合或 keydown/keyup 状态，只在一次有效的 keydown 边沿追加一次。
- 不接受注入键盘事件，防止应用自动化输入误触发。
- 程序结束时解除 Hook；发生异常时也必须在 `finally` 或生命周期回调中释放。
- 增加 Hook 状态日志，但不要记录用户每一次普通按键。
- 入口键被其他程序占用或 Hook 失败时，给出设置界面的错误提示，而不是静默失效。

---

# 6. HUD 界面规格

## 6.1 主 HUD 布局

主 HUD 是一个独立、无边框、透明背景的桌面窗口，默认定位在主显示器右侧。其内容是一张纵向列表，不是居中搜索框。

建议层次：

```text
┌─────────────────────────────────────────────┐
│  [小型标识]  ARROWDECK / APPLICATIONS       │
├─────────────────────────────────────────────┤
│  [应用图标]  Visual Studio Code  [↑][↓][←][→]│
│  [应用图标]  Google Chrome       [↑][↑][←][→]│
│  [应用图标]  Screen Studio        [↓][↑][→][←]│
│  [应用图标]  Transmit             [↑][↓][↓][→]│
│  [应用图标]  Navicat Premium      [←][↑][→][↓]│
│  [应用图标]  Music                [↑][←][↓][→]│
├─────────────────────────────────────────────┤
│  READY                                      │
└─────────────────────────────────────────────┘
```

以上是布局占位图，不是最终素材或最终精确比例。不要把示例程序序列硬编码为默认应用。

### 每一行的布局

- 最左：应用图标；
- 中间：应用名称；
- 最右：方向图标序列；
- 行高一致；
- 箭头间距一致；
- 图标区域大小一致；
- 长名称截断并可通过设置界面查看完整名称；
- 禁用应用默认不显示在运行 HUD，可在设置的应用管理页面显示；
- 应用太多时，HUD 允许滚动或限制高度。不能无限向下覆盖整屏。

### 建议可配置项

- HUD 显示 / 隐藏；
- 常驻模式 / 入口键呼出模式；
- 左 / 右侧；
- 垂直位置：上 / 中 / 下；
- 水平和垂直偏移；
- 缩放比例；
- 透明度；
- 行间距；
- 应用图标大小；
- 名称文字大小；
- 箭头图标大小；
- 是否显示标题栏；
- 是否显示 READY / LISTENING 状态；
- 输入成功、输入错误反馈时长。

默认预设应优先复刻用户截图：右侧纵向面板、紧凑排列、深色透明底。不要为了“更现代”而改成圆角卡片网格或居中大弹窗。

## 6.2 显示状态

至少有以下状态：

| 状态 | HUD 表现 |
|---|---|
| Idle / READY | 应用清单正常显示，底部或标题处显示 READY |
| Listening | 面板边框或状态指示变化，表示开始接收指令 |
| Partial Input | 当前输入过的箭头高亮；匹配行可轻微高亮 |
| Success | 对应行短暂显示成功状态，随后关闭输入模式 |
| Invalid | 当前输入短暂变红 / 闪动，随后清空输入 |
| Disabled | 不可用应用不进入运行期列表 |

切勿采用大面积闪烁、持续动画或高频透明度变化。HUD 是桌面常驻 UI，必须低干扰。

## 6.3 屏幕与窗口行为

- 支持 Windows 缩放（100%、125%、150%、200%）和 DPI 变化。
- 支持多显示器：默认主屏，设置中可选目标屏幕。
- 显示器拔插、分辨率变化时，窗口位置应回退到可见区域。
- HUD 默认不抢键盘焦点，键盘 Hook 负责接收输入。
- HUD 不应在点击或应用启动时意外将焦点带离当前应用，除非必须进入设置窗口。
- 游戏全屏、独占全屏、UAC 安全桌面等场景可能有限制，应在文档中如实注明，不得承诺所有全屏环境均可覆盖。
- 可提供“置顶”开关；不要强制在所有窗口之上置顶。
- 托盘菜单可控制 HUD 显示、进入/退出输入模式、打开设置、退出程序。

---

# 7. 方向箭头与 Helldivers 素材

## 7.1 方向箭头素材来源

首选方向箭头来源：Helldivers Wiki 的 Stratagem Arrows 分类页面，其中列出四个 512×512 SVG：

- `Stratagem Arrow Up.svg`
- `Stratagem Arrow Down.svg`
- `Stratagem Arrow Left.svg`
- `Stratagem Arrow Right.svg`

来源页：

<https://helldivers.wiki.gg/wiki/Category:Stratagem_Arrows>

可逐个查看文件页（如页面路径有变化，以分类页中的文件链接为准）：

- <https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Up.svg>
- <https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Down.svg>
- <https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Left.svg>
- <https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Right.svg>

这些素材是当前需求最贴近的方向符号，不建议用 Unicode `↑ ↓ ← →` 替代。优先以原始 SVG 渲染，避免反复转换 PNG 后产生锯齿。

### 下载与核验流程

不要仅凭分类页的总许可就直接认为所有媒体文件均能自由使用。Agent 必须逐个打开文件详情页或查询 MediaWiki API，核实每一个 SVG 的：

- 文件作者 / 上传者；
- 来源；
- 单独的许可名称与链接；
- 是否有额外使用限制；
- 是否要求署名、相同方式共享或非商业使用；
- 文件原始下载 URL。

如果 Wiki 提供 MediaWiki API，可尝试以下查询（若 API 参数或站点配置变化，以站点实际返回为准）：

```text
https://helldivers.wiki.gg/api.php?action=query&titles=File:Stratagem_Arrow_Up.svg&prop=imageinfo&iiprop=url%7Cextmetadata&format=json
```

分别查询另外三个文件。优先保存原始 SVG，不要截图、重绘或拉伸成低分辨率位图。

### 许可隔离原则（非常重要）

- Glyph 源码的 MIT License 只适用于 Glyph 对应的开源代码，不自动覆盖游戏素材。
- Helldivers Wiki 页面默认可能采用 CC BY-NC-SA 4.0，但**每一个文件可能有单独许可或额外限制**。必须以具体文件页面为准。
- 如果箭头文件确实是 CC BY-NC-SA 4.0，必须遵守署名、非商业、相同方式共享等要求；不要把它们标成 MIT 或与 MIT 代码混为一个统一许可。
- 若某素材的许可要求不符合计划中的公开发布方式，则该素材只能作为用户本机自行放置的可选资源，不能由 Agent 自动打包、上传到公开 GitHub、发布到 Winget 或随安装包分发。
- 若素材许可不明确，先在 `docs/ASSET-SOURCES.md` 标记为 `UNVERIFIED / DO NOT REDISTRIBUTE`，程序应使用自制占位箭头，直到得到清晰许可。
- 公开代码仓库必须保留对第三方素材的来源、作者、许可和使用方式记录。

## 7.2 HUD 面板素材

用户希望面板尽量接近《HELLDIVERS 2》显示战备清单时的 UI。请按以下优先级处理：

1. **先使用用户提供的截图作为视觉参考**，观察面板相对位置、底色、文字、行距、图标布局和箭头大小。
2. 先用 WPF/现有 UI 框架绘制原创面板：深色半透明底、细边框、行分隔、紧凑排版、状态标识等。通过样式参数接近游戏观感。
3. 若找到官方 UI 纹理或游戏内面板素材，先查明素材来源和使用许可。没有明确许可时，不要放入公开仓库或发布包。
4. 用户可在自己本机的 `assets/local-only/` 放置自行取得、仅供个人测试的素材；该目录必须加入 `.gitignore`，不得上传到远端仓库。
5. 不要下载或使用来历不明的“全套游戏资源包”、可执行文件或脚本。不要为获取 UI 纹理而运行未知解包器。

不要求第一版完全复制游戏全部光效或纹理。优先还原布局、箭头造型、比例、对比度和信息层级。HUD 的核心识别点是箭头与列表结构。

## 7.3 可参考的素材仓库

### Stratagem SVG 图标合集

<https://github.com/nvigneux/Helldivers-2-Stratagems-icons-svg>

这是战备装备图标合集，主要是各种武器、轨道攻击、炮塔等图形，不是本项目必需的四方向箭头素材。仓库 README 提及可用于 Stratagem Hero Trainer，并写有“Feel free to use them in your own projects”，但如果仓库没有明确 LICENSE 文件，不要把这句话当成完整的正式开源许可。可参考其目录组织和图标呈现，不要默认打包其素材。

### PNG 转换版图标合集

<https://github.com/igromanru/Helldivers-2-Stratagems-icons-png>

这是 SVG 转 PNG 的战备图标集合。对本项目而言不是首选，因为目标应用图标要从 Windows 本机提取；箭头应优先直接使用原始 SVG。

### Stratagem Hero Trainer

<https://stratagem-hero-trainer.vercel.app/>

可用作观察战备序列和方向排列的交互参考。它不是桌面 HUD 组件库，也不能证明其使用的每份游戏素材均可在 ArrowDeck 中再分发。

### 素材整理要求

建立 `docs/ASSET-SOURCES.md`，记录每个非自制素材：

```text
Asset name:
Local path:
Source URL:
Author/uploader:
License:
License URL:
Attribution required:
Redistribution allowed:
Commercial use allowed:
Modification allowed:
Date checked:
Notes:
```

建立 `assets/README.md`，解释哪些目录可提交、哪些目录仅供本地素材。

建议 `.gitignore`：

```gitignore
# Local-only game assets; never commit
assets/local-only/

# Build output
**/bin/
**/obj/
.vs/
```

---

# 8. 应用管理与图标提取

## 8.1 添加应用流程

设置页面的“应用管理”中提供：

- 添加程序；
- 选择 EXE；
- 选择 `.lnk`；
- 从开始菜单应用列表选择（若实现成本合理）；
- 编辑应用名称；
- 修改目标路径；
- 设置启动参数；
- 设置工作目录；
- 更换图标；
- 自动分配序列；
- 手动编辑序列；
- 启用 / 禁用；
- 删除；
- 拖拽排序。

添加成功后，HUD 立即刷新，不需要重启 ArrowDeck。

## 8.2 图标提取

优先使用 Windows Shell API / Shell 图标服务从目标文件或快捷方式获得图标。可考虑：

- `SHGetFileInfo`；
- `IShellItemImageFactory`；
- `.lnk` 的 Shell Link 接口，读取 TargetPath、Arguments、WorkingDirectory、IconLocation；
- 现有 Glyph 依赖中已经使用的图标提取方式（如有且稳定，优先复用）。

注意：

1. 图标读取在添加应用或后台缓存时进行，不要在 HUD 每次刷新时重新读取 EXE。
2. 使用缓存，文件路径或修改时间变化时可刷新缓存。
3. 支持 EXE 中包含多个图标资源时，选择清晰的主图标。
4. 快捷方式自身可以有单独 IconLocation；优先尊重快捷方式设置，再 fallback 到目标 EXE 图标。
5. 图标缺失或提取失败时使用统一占位图标，不能导致应用无法添加。
6. 适配 DPI 和缩放，避免图标拉伸、模糊。
7. 允许用户用 PNG/ICO 覆盖默认图标；自定义图标复制到 ArrowDeck 用户数据目录，而不是引用容易被移动的临时路径。

## 8.3 应用启动

必须使用安全、正确的进程启动 API：

- 使用 `ProcessStartInfo`；
- `FileName` 与 `Arguments` 分离；
- `WorkingDirectory` 可选；
- 不要把整个命令行拼成字符串后直接交给 Shell；
- 目标不存在时明确提示并允许用户重新定位；
- 启动异常写入日志，并在 HUD 上简短提示；
- 不要默认以管理员权限启动应用；
- 不要默认使用 `UseShellExecute=false` 破坏快捷方式 / URI 目标，需根据目标类型选择正确启动策略。

第一版主要支持 EXE 和 `.lnk`。UWP、协议 URI、管理员启动可以放入后续迭代。

---

# 9. 中文化与设置界面

## 9.1 简体中文

必须把用户可见的 UI 文本集中到资源文件，不要将中文散落硬编码在 ViewModel 或代码逻辑中。

至少翻译：

- 设置；
- 应用管理；
- 添加应用；
- 编辑应用；
- 删除；
- 启用 / 禁用；
- 自动分配指令；
- 手动设置指令；
- 指令冲突；
- 入口键；
- HUD 显示模式；
- 常驻 / 呼出；
- 透明度；
- 位置；
- 开机启动；
- 关于；
- 退出；
- 文件路径错误；
- 图标提取失败；
- 启动失败。

翻译应自然简洁，统一术语：

| 英文概念 | 简体中文建议 |
|---|---|
| Stratagem / Sequence | 指令 / 方向序列 |
| HUD | 指令面板 |
| Application | 应用 |
| Activation Key | 呼出键 / 入口键 |
| Listening | 正在输入 |
| Ready | 就绪 |
| Invalid Sequence | 指令无效 |
| Conflict | 指令冲突 |

界面上方向箭头只显示图标，不再显示 `W/A/S/D`。设置页可以在帮助提示中显示物理按键映射。

## 9.2 设置页面建议

分成简单的几个标签页：

1. **应用管理**：添加应用、编辑名称、路径、参数、图标、方向指令、排序；
2. **指令面板**：入口键、常驻 / 呼出、位置、缩放、透明度、箭头尺寸；
3. **行为**：输入超时、错误反馈、成功后是否自动退出、开机启动；
4. **外观**：主题、中文 / 英文、面板大小；
5. **关于**：项目版本、上游 Glyph 来源、开源许可证和第三方素材信息。

设置页面不需要复刻 Glyph 全部的复杂 Keymap Editor。将其替换为应用导向的管理界面。

---

# 10. 实施里程碑

请按以下顺序实施。每一阶段都需要构建和测试，不要一次性做完所有内容才第一次运行。

## Milestone 0：仓库、基线、代码地图

任务：

- 完成 Git Fork / Clone 和 upstream remote；
- 检查许可证；
- 完成本地依赖检测；
- 原版构建和测试；
- 启动原版程序；
- 创建 `docs/BASELINE.md` 与 `docs/UPSTREAM-MAP.md`；
- 识别上游可复用类和需要重写的 UI。

验收：

- 能明确复现原版构建；
- 工作区干净或所有已有改动均有记录；
- `origin` / `upstream` 配置正确；
- 建立第一条文档提交。

## Milestone 1：产品骨架与中文化

任务：

- 更改产品显示名称为 ArrowDeck（可配置）；
- 调整窗口标题、托盘菜单、About、日志路径等；
- 建立简体中文资源；
- 保留 Glyph 上游版权和许可证；
- 移除或隐藏面向普通用户的通用 Keymap 复杂入口；
- 确保程序仍能正常启动和退出。

验收：

- 设置和托盘没有明显残留的 Glyph 英文 UI（第三方依赖内部日志不要求全翻译）；
- 原有启动、托盘和退出不回归；
- 有一条独立 commit。

## Milestone 2：四方向核心输入

任务：

- 添加 Direction 模型；
- 建立 WASD 到方向枚举的唯一映射；
- 增加入场 / 退出输入状态机；
- 输入模式只接受 WASD 作为序列方向；
- 处理 Esc、Backspace、超时、按键重复和注入事件；
- 输入模式外完全放行 WASD；
- 新增序列匹配和冲突检查单元测试。

验收：

- 不按 F12 时，记事本、浏览器、游戏中 W/A/S/D 正常工作；
- 按 F12 后，W/A/S/D 被识别为方向输入且不传给前台应用；
- 连续长按一个键只计一次；
- 不允许其他按键进入方向序列；
- Esc、Backspace、超时均符合规则；
- 完整自动化测试通过。

## Milestone 3：战备式 HUD

任务：

- 实现右侧纵向列表 HUD；
- 一行一个应用；
- 每行应用图标、名称、箭头序列；
- 使用实际方向 SVG 或明确标记为占位资源的箭头；
- 加入 READY / LISTENING / SUCCESS / ERROR 状态；
- 支持输入进度高亮；
- HUD 不抢键盘焦点；
- 常驻和呼出两种模式；
- 多显示器和 DPI 适配。

验收：

- 视觉结构明显类似用户截图中的右侧战备列表；
- 箭头是方向图标，不是 W/A/S/D 字母或普通 Unicode 符号；
- 行间距、图标、箭头大小一致；
- HUD 可在不同缩放比例和屏幕位置下保持可读；
- 输入模式下视觉反馈工作；
- HUD 不影响日常键盘输入。

## Milestone 4：应用管理和启动

任务：

- 实现 EXE 和快捷方式添加；
- 读取显示名、路径、启动参数、工作目录；
- 提取图标并缓存；
- 自动分配序列；
- 手动编辑序列；
- 检查重复和前缀冲突；
- 删除、排序、启用、禁用；
- 启动应用并处理错误；
- 配置持久化和实时 HUD 刷新。

验收：

- 用户无需编辑 YAML / JSON 就能添加一个 EXE；
- 应用图标能正确显示；
- 手动设置和自动分配的序列都可触发；
- 添加新应用不会更改旧应用的序列；
- 修改 / 重启程序后配置仍存在；
- 目标路径无效时有可理解的错误提示。

## Milestone 5：外观与使用体验打磨

任务：

- 对照截图调整面板位置、宽高、底色、透明度、边框、字体；
- 增加自定义面板参数；
- 添加默认 ArrowDeck 图标；
- 细化成功 / 错误反馈；
- 托盘菜单中文化；
- 处理多显示器、DPI 变化、窗口位置超界；
- 补足 README、使用说明和素材来源。

验收：

- 至少提供 2 张真实运行截图：常驻 HUD、正在输入状态；
- 在 Windows 11 正常使用；
- 应用启动和指令输入无明显卡顿；
- 用户能理解如何添加 / 删除 / 改指令。

## Milestone 6：打包与 Release

任务：

- 使用上游现有发布脚本或 GitHub Actions；
- 构建 win-x64 self-contained 发布包；
- 如果上游支持且测试可通过，再构建 win-arm64；
- 输出版本号、发布说明和校验哈希；
- 确认发布包不包含 `assets/local-only/` 和未授权素材；
- 保留 MIT License 与第三方 Notices。

验收：

- 在没有单独安装 .NET Runtime 的目标 Windows 环境中可运行（若选用 self-contained）；
- 解压后可正常启动；
- 托盘、HUD、应用管理和配置读写正常；
- 升级版本不会意外覆盖用户配置；
- 公开 Release 仅包含许可清晰的内容。

---

# 11. 测试计划

## 11.1 自动化测试

至少新增以下测试：

### Direction 映射

- W → Up；
- A → Left；
- S → Down；
- D → Right；
- 非 WASD 输入不能转换为 Direction。

### Sequence Validator

- 空序列无效；
- 小于 3 位无效；
- 大于 6 位无效（如果最终允许更长，更新规则与测试）；
- 相同序列冲突；
- 前缀冲突；
- 不同序列有效；
- 禁用应用不会参与运行时冲突检查；
- 添加新记录不会改变既有序列。

### Sequence Matcher

- 部分匹配；
- 精确匹配；
- 无效输入；
- 输入后 Backspace；
- 超时清空；
- 成功匹配只触发一次；
- 错误后可以重新开始。

### Application Repository

- JSON 保存和读取；
- 配置版本迁移；
- 缺失字段默认值；
- 坏 JSON 的恢复 / 备份；
- 删除、编辑、排序和启用 / 禁用。

## 11.2 手工测试矩阵

| 场景 | 预期结果 |
|---|---|
| 桌面空闲时按 W/A/S/D | 正常输入或执行系统默认行为，不被 ArrowDeck 吞掉 |
| 记事本中输入 `wasd` | 完整输入 `wasd` |
| 按 F12 后输入 WASD | 只进入方向序列，不向记事本输入字符 |
| 连续快速输入 4 个方向 | 正确识别一次并启动应用 |
| 长按 W | 仅追加一个 Up |
| 输入错误序列 | 显示错误并清空当前序列 |
| Backspace | 撤销最后方向 |
| Esc | 退出输入模式 |
| 再按入口键 | 退出输入模式 |
| 添加 EXE | 自动显示应用图标和名称 |
| 添加快捷方式 | 能正确解析目标和图标 |
| 目标路径已删除 | 提示错误，不崩溃 |
| 两个序列重复 | 保存被拒绝 |
| 一个序列是另一个的前缀 | 保存被拒绝 |
| 关闭再启动 ArrowDeck | 应用列表、顺序和指令保留 |
| 125% / 150% DPI | HUD 不模糊或裁切 |
| 第二显示器 | HUD 能移动并保持在可见区域 |
| 任务管理器结束程序 | 键盘 Hook 不遗留，WASD 恢复正常 |
| 程序异常退出 | 下次启动可恢复配置；Hook 不残留 |

## 11.3 性能和稳定性

- 空闲状态保持低 CPU 占用；
- 不在每个键盘事件中读取文件、解析 JSON 或重新提取图标；
- HUD 不应每帧无意义刷新；
- 应用列表变更才触发必要 UI 更新；
- 日志需要滚动或限制大小；
- 单实例运行，避免重复注册全局 Hook；
- 程序启动失败或配置损坏时提供恢复路径。

---

# 12. 打包与发布要求

优先沿用 Glyph 已有的 self-contained 发布机制和 GitHub Actions。先读 `packaging/`、`.github/workflows/`、`docs/release.md`（若当前分支存在）和发布脚本，不要另起一套互相冲突的打包链。

典型发布命令可能类似：

```powershell
dotnet publish <实际应用项目.csproj> -c Release -r win-x64 --self-contained true
```

但最终参数必须以项目 TargetFramework、RuntimeIdentifier、上游脚本和依赖为准。不要在未检查前写死项目路径。

发布包至少包含：

```text
ArrowDeck/
├─ ArrowDeck.exe
├─ LICENSE
├─ THIRD-PARTY-NOTICES.md
├─ README.txt
└─ 运行所需文件...
```

若需附带许可受限但允许再分发的素材，按素材许可要求附带 attribution 和 license 文本。未获再分发许可的素材不得放入此目录。

版本号从 `0.1.0` 或 `0.1.0-alpha.1` 开始即可。未完成核心输入和 HUD 前不要发布正式 `1.0.0`。

---

# 13. 文档要求

至少维护以下文档：

- `README.md`：项目介绍、截图、安装、基本使用、配置位置、构建方法；
- `LICENSE`：保留 Glyph 原 MIT 声明；如有新增独立代码许可，明确说明；
- `THIRD-PARTY-NOTICES.md`：第三方代码、字体、图标和素材来源；
- `docs/BASELINE.md`：原版基线构建和测试记录；
- `docs/UPSTREAM-MAP.md`：Glyph 原代码与 ArrowDeck 目标能力映射；
- `docs/ASSET-SOURCES.md`：每份素材的作者、链接、许可和使用限制；
- `docs/DEVELOPMENT.md`：开发依赖、构建、测试、调试、发布步骤。

README 至少包括：

1. ArrowDeck 是什么；
2. 截图；
3. 如何按入口键进入输入；
4. WASD 与四方向的映射；
5. 如何添加 EXE / 快捷方式；
6. 如何修改指令；
7. 如何切换常驻 / 呼出 HUD；
8. 配置文件位置；
9. 已知限制；
10. 第三方素材说明。

---

# 14. 风险与明确不做的事情

1. **不做任意按键映射。** 不要因为 Glyph 原本支持更多按键就保留“高级键位模式”。产品目标就是四方向。
2. **不显示 WASD 字母。** 方向主体显示实际箭头素材。
3. **不把 HUD 改成通用搜索框。** 右侧纵向应用清单是产品核心。
4. **不要求用户自己编辑 YAML。** 日常操作通过应用管理 GUI 完成。
5. **不随机重排已有应用序列。** 用户形成肌肉记忆后，指令必须稳定。
6. **不允许序列冲突。** 相同序列和前缀冲突必须在保存时阻止。
7. **不全局屏蔽 WASD。** 只有输入模式才拦截。
8. **不使用来历不明素材包。** 不下载不明 EXE、脚本或解包程序。
9. **不混淆许可证。** Glyph MIT 不意味着 Helldivers 游戏素材也可按 MIT 使用。
10. **不为第一版添加无必要功能。** 不先做动作市场、云同步、插件系统或复杂自动化语言。
11. **不牺牲程序生命周期安全。** Hook 必须可靠释放，避免退出后影响键盘输入。
12. **不忽略用户的真实桌面体验。** HUD 必须在常用分辨率和缩放比下实测，不能只看设计稿。

---

# 15. 最终交付清单

项目完成后，向用户交付：

- [ ] ArrowDeck Git 仓库 / Fork 地址；
- [ ] 上游 Glyph remote 配置说明；
- [ ] 第一版可运行程序（win-x64）；
- [ ] 完整源代码；
- [ ] 保留的 Glyph MIT License；
- [ ] `THIRD-PARTY-NOTICES.md`；
- [ ] `docs/ASSET-SOURCES.md`；
- [ ] 中文 README 和使用说明；
- [ ] 自动化测试结果；
- [ ] 原版基线和 ArrowDeck 构建记录；
- [ ] 至少两张真实运行截图（READY 与 LISTENING 状态）；
- [ ] 已知问题和后续改进建议；
- [ ] 每个里程碑的 Git commit 记录。

最终向用户报告时，使用以下格式：

```text
项目状态：完成 / 部分完成
仓库：<URL 或本地路径>
当前分支：<branch>
当前 commit：<hash>
构建：通过 / 未通过（附命令）
测试：通过 X / 失败 Y / 未执行 Z
运行情况：<已实际验证内容>
素材情况：<许可已核验 / 仅本地素材 / 暂用原创占位图>
发布包：<路径>
未完成事项：<列表>
```

---

# 16. 参考链接

**核心代码与许可证**

- Glyph 源码：<https://github.com/HasNate618/Glyph>
- Glyph MIT License：<https://github.com/HasNate618/Glyph/blob/master/LICENSE>
- Glyph Releases：<https://github.com/HasNate618/Glyph/releases>

**Helldivers 方向箭头**

- Stratagem Arrows 分类：<https://helldivers.wiki.gg/wiki/Category:Stratagem_Arrows>
- Stratagem Arrow Up：<https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Up.svg>
- Stratagem Arrow Down：<https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Down.svg>
- Stratagem Arrow Left：<https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Left.svg>
- Stratagem Arrow Right：<https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Right.svg>
- Stratagem code 模板说明：<https://helldivers.wiki.gg/wiki/Template:Stratagem_code>

**其他视觉 / 素材参考**

- Helldivers 2 Stratagem SVG 图标合集：<https://github.com/nvigneux/Helldivers-2-Stratagems-icons-svg>
- Helldivers 2 Stratagem PNG 图标合集：<https://github.com/igromanru/Helldivers-2-Stratagems-icons-png>
- Stratagem Hero Trainer：<https://stratagem-hero-trainer.vercel.app/>

**重要：** 参考链接是核查和研究入口，不代表每个网站上的文件都拥有可再分发许可。Agent 必须对最终实际使用的每个第三方素材单独记录来源和许可。

---

## 给 Agent 的最后一句话

请从 Milestone 0 开始，先检查并构建原版 Glyph，然后持续实施到至少完成 Milestone 4 的可用 MVP。不要仅输出一份开发计划。核心体验必须始终围绕：**右侧战备清单 HUD + 原版风格四方向箭头 + 仅 WASD 输入 + 应用图标与名称 + 一串方向指令启动一个应用。**
