# ArrowDeck 测试与验证报告

> 记录日期：2026-12-23（Asia/Shanghai）
> 2026-12-25 更新：托盘“暂停/恢复”（游戏侧键冲突场景）、“关于”页删除“方向箭头与素材说明”整段；在更换后的新电脑（用户 `22160`）重新执行全部 Debug/Release 测试与自包含打包实测。
> 原则（指南第 0、10 条）：严格区分 **自动化测试**、**真机进程集成测试（非人工键鼠）** 与 **尚未手工执行的测试**，绝不声称没有实际运行过的功能已通过测试。

## 1. 自动化测试（已实际执行并通过）

### 1.1 执行命令

```powershell
dotnet restore Glyph.sln
dotnet build Glyph.sln -c Debug --no-restore
dotnet test Glyph.sln -c Debug --no-build

dotnet build Glyph.sln -c Release
dotnet test Glyph.sln -c Release --no-build
```

### 1.2 测试项目与数量

| 测试项目 | 目标框架 | 测试数 | 通过 | 失败 | 跳过 |
|---|---|---|---|---|---|
| `tests/Glyph.Core.Tests` | `net8.0` | **111** | 111 | 0 | 0 |
| `tests/ArrowDeck.WinTests` | `net8.0-windows` | **21** | 21 | 0 | 0 |
| **合计** | | **132** | **132** | **0** | **0** |

2026-12-25 在新电脑实际执行：Debug 与 Release 均为 **132 通过 / 0 失败 / 0 跳过**，编译保持 **9 个上游既有警告**、`Glyph.App` **0 警告**。（本机 PATH 默认 `dotnet` 无 SDK，使用 `D:\AIWorkspace\sts2lan-steam\tools\dotnet\dotnet.exe` SDK 9.0.319 构建，测试时 `DOTNET_ROOT` 设为含 .NET 8.0.25 运行时的 `C:\Program Files\dotnet`；详见 `docs/DEVELOPMENT.md`。）

其中 `Glyph.Core.Tests` 的 109 个包含（含新增鼠标侧键入口与配置持久化测试）：
- **上游原有测试 9 个**（全部保留并通过；仅将测试源码里过时的属性名 `.NextAction` 机械同步为上游现有的 `.Action` 并把测试项目加入 `Glyph.sln`，修复了上游基线无法编译测试的问题）。
- ArrowDeck 新增单元测试 **86 个**，覆盖：
  - `Direction` 与 `W/A/S/D` 唯一映射（W→Up、A→Left、S→Down、D→Right；物理方向键、数字、Q/E、Esc、Backspace、F12 均不能映射为方向）；
  - 入口键校验（默认 F12、F9/CapsLock/字母可设；W/A/S/D、Esc、Backspace、Space、Ctrl/Alt/Shift/Win 拒绝作为入口键）；
  - 序列校验（空、1–2 位过短、7+ 位过长、3–6 位合法；完全相同冲突；双向前缀冲突；同长不同序不冲突；禁用应用不参与阻塞冲突但记录警告；排除自身 Id 不误判自冲突）；
  - 自动分配（默认长度 4、确定性、全同方向如 `↑↑↑↑` 排在低优先级、添加 20 个应用逐一验证旧应用序列完全不变且两两无前缀冲突、空间受限回退长度 5、手动冲突保存拒绝并返回冲突应用名、禁用项启用冲突拦截、`AutoAssignSequence` 只改目标项）；
  - 匹配器（PartialMatch、ExactMatch、NoMatch、Backspace 后候选更新、超时清空、禁用应用不参与运行匹配、根节点候选列表）；
  - 输入状态机（Idle 全放行 WASD；F12 进入 Listening 吞 DOWN 与配对 UP；Ctrl+F12 组合放行不触发；自定义入口键 F9；Listening 内 WASD 吞键不入前台；Shift+W 仍为 Up、Ctrl+W/Alt+S 组合放行不追加；非方向键不追加不拦截；长按 W repeat ×10 只追加一次且持续吞 repeat；**先按 W 再按 F12 的孤儿 keyup 放行防卡键** 与 **Listening 内按 W 后按 Esc 再松开 W 的 keyup 仍吞防孤儿事件**；Esc 取消、再按入口键退出、Backspace 撤销与空缓冲不退出；超时清空保持 Listening 且只触发一次；错误清空保持 Listening 且无需重按 F12 即可立即重输有效序列；ExactMatch 只触发一次后立刻回 Idle 后续 WASD 直达新启动应用；`AutoExitOnSuccess=false` 保持 Listening；3 位序列立即匹配无消歧延迟；禁用应用序列无法启动；注入事件在 Idle 和 Listening 下均完全忽略；`ModifierStateTracker` 忽略注入修饰键变化）；
  - 配置仓库（JSON 保存读取、方向序列化为 `"Up"` 等字符串、`schemaVersion`、缺失字段默认值、损坏 JSON 自动备份恢复、更高 schemaVersion 备份、重命名保持 Guid 与序列不变、排序/启停/删除持久化、失败修改不碰磁盘、坏入口键设置拒绝保存）。

`ArrowDeck.WinTests` 的 17 个新增包含鼠标 Hook 解码与真实 `WH_MOUSE_LL` 挂载/卸载生命周期测试（2 个），其余包含：
- `KeyboardHookAdapter` 修饰键组合与注入标志适配（2 个）；
- **真实 Win32 `WH_KEYBOARD_LL` Hook 注册、`SendInput` 注入 F24 过滤（`LLKHF_INJECTED` 在操作系统钩子层被忽略，`observed` 中 0 个 `0x87`）、Stop 后无回调**（1 个）；
- `.lnk` 快捷方式写入读取往返（含参数、工作目录、IconLocation 与图标索引）及缺失文件不抛异常（2 个）；
- 图标提取（EXE 与 `.lnk`、PNG 磁盘缓存生成、内存缓存同一实例复用、缺失目标返回占位图标不崩溃、自定义 PNG/ICO 复制到用户目录后删除原文件仍可用）（1 个）；
- 多显示器枚举主屏优先与工作区有效性（1 个）；
- **真实进程启动器**：`.exe` 分离 `Arguments` 与 `WorkingDirectory` 启动 `cmd.exe` 并验证子进程实际写出内容与当前目录完全一致、无效 `WorkingDirectory` 自动回退目标目录不报错、目标文件不存在返回 `TargetNotFound` 不崩溃、`.lnk` 经 ShellExecute 正常启动快捷方式目标（4 个）；
- 应用发现（EXE 名称/路径/目录读取、`.lnk` 目标/参数/目录/自定义图标 PNG 预提取、开始菜单快捷方式枚举真实存在）（3 个）；
- **真实 WPF `ApplicationEditDialog` 对话框验证**：前缀冲突与长度不足时“确定”按钮禁用并显示冲突应用名（中文 `指令冲突` 文案），调用自动分配后恢复有效并重新允许“确定”（1 个）。

2026-12-25 新增 6 个测试（Core +2，WinTests +4）：
- `InputResetTests`：`ResetTracking` 在 Listening/Idle 下清空缓冲区、`_downKeys` 与 `_suppressedDownKeys`，卸载钩子期间未收到 keyup 的键在恢复后不会被误判为长按 repeat，也不会吞掉迟到 keyup（2 个）；
- `Adapter_ResetModifierState_ClearsHeldCtrlSoActivationWorksAgain`：卸载钩子前按住的 Ctrl 在重置修饰键跟踪后不再错误阻塞后续 F12 呼出（1 个）；
- `HostPause_UnhooksKeyboardAndMouse_StopsSuppressionAcrossSettingsChange_AndResumesCleanly`：真实 `ArrowDeckHost` 挂载键盘+鼠标钩子后，`SetPaused(true)` 使 `IsHookRunning=false`、`IsMouseHookRunning=false`、会话回 Idle、所有测试键与侧键 DOWN/UP 均 `Suppress=false`；暂停中改入口键为 MouseX1 也不重挂钩子；恢复后按新设置挂载钩子且旧键无残留（1 个）；
- `TrayMenu_PauseItem_TogglesLabelDisablesInputTogglesAndInvokesCallback`：托盘菜单“暂停/恢复”文案切换、暂停时禁用显示面板与进入输入项、点击回调正确触发（1 个）；
- `Localization_RemovesAboutAssetSection_KeepsExactKeyParity_AndDefinesPauseStrings`：内嵌中英文 JSON 键集合完全相等，`AboutAssetsTitle`/`AboutAssetsText`/`BtnOpenAssetsDoc` 均已移除，暂停相关键中英文文案完整正确（1 个）。

### 1.3 编译警告

完整清理重建后，仅有基线中记录的 **9 个上游既有警告**（`Glyph.Win32` 的 `CS0219`×1 与 `CA1416`×4，`Glyph.Actions` 的 `CS1998`×1 与 `CA1416`×3）；ArrowDeck 新增/重写的 `Glyph.App` 代码为 **0 编译警告，0 编译错误**。

## 2. 真机进程集成测试（已实际执行，非物理键鼠）

使用真实编译出的 `ArrowDeck.exe`（Debug）以及**解压 win-x64 发布 zip 后直接运行的自包含单文件 `ArrowDeck.exe`** 在独立临时配置目录（`ARROWDECK_CONFIG_DIR` 隔离，`ARROWDECK_TEST_BRIDGE=1` 开启本机命名管道诊断桥）下实际启动运行验证。
测试按键通过诊断桥送入**与真实 `KeyboardHook` 完全相同的 `KeyboardHookAdapter` 入口**（只在适配器输入边界注入，不操作系统键鼠流、不触发 `SendInput`，因此不会干扰用户真实键盘，也不违反 `LLKHF_INJECTED` 过滤规则）。

| 验证场景 | 实际结果 |
|---|---|
| 启动、托盘、Hook 注册 | 正常启动驻留，`Tray icon started`，`Keyboard hook started`；`ping` 返回 `hookRunning=true` |
| 用户已有 `%APPDATA%\Glyph` 隔离 | 全程未改写用户原有 `%APPDATA%\Glyph\config.json`；ArrowDeck 不创建/不写 Glyph 主题或 YAML；隔离测试不写真实 `%APPDATA%\ArrowDeck` |
| 单实例运行 | 启动第二个实例后，第二实例自动退出（不卡模态弹窗），第一实例继续存活 |
| 优雅退出释放 Hook | 诊断桥发送 `shutdown` 后进程在数秒内自行退出（无需强杀），日志记录 `ArrowDeck exiting; releasing keyboard hook` 与 `ArrowDeckHost disposed` |
| 模拟任务管理器强杀 | `Stop-Process -Force` 结束进程后进程立即消失，OS 回收该线程的 `WH_KEYBOARD_LL` Hook（物理键盘复测见第 4 节） |
| Idle 全放行、Listening 拦截边界 | 实测返回 `Suppress`：Idle 下 `W` 为 `False`；按 F12 进入 Listening 为 `True`；Listening 下 `W/S/A/D` 均 `True` 并按顺序进入 buffer；Listening 下按 `Q` 为 `False` 且 buffer 不变 |
| 长按去重 | 连续发送 5 次 `W` keydown（无 keyup）后 buffer 仍为单个 `Up` |
| 匹配成功后立即放行 | 输入完整匹配序列后状态回 `Idle`、buffer 清空、出现 `SequenceMatchedEffect`+`SessionEndedEffect`；紧接着输入 `W` 返回 `Suppress=false`（直达新启动应用） |
| 注入事件忽略 | 桥发送 `injected=true` 的 F12 在 Idle 下返回 `Suppress=false` 且不进入 Listening |
| 错误与超时保持 Listening | 输入无效序列出现 `InvalidSequenceEffect`、buffer 清空、状态保持 `Listening`；1.2s 后超时 tick 出现 `SequenceClearedEffect`、buffer 清空、状态保持 `Listening`；Esc 退出到 `Idle` |
| HUD 布局与禁用项排除 | 6 个应用中 5 个启用 + 1 个禁用：HUD 行数为 **5**（禁用项不显示）；锚点 `RightCenter` 下右边距精确约 24 DIP，垂直居中；150% DPI（`AppliedDPI=144`）下 `RenderTargetBitmap` 物理像素比为 1.5，文字与矢量箭头清晰不模糊 |
| HUD 不抢焦点 | HUD 扩展样式 `WS_EX_NOACTIVATE` 位为真（`NOACTIVATE=True`）；进入 Listening 前后 `GetForegroundWindow` 句柄保持不变（`fgUnchanged=True`） |
| HUD 状态视觉反馈 | 实测 READY / LISTENING / 部分输入（候选行高亮、前 2 箭头琥珀、非候选行淡出）/ SUCCESS（绿行绿键帽 `CONFIRMED · 指令确认`）/ ERROR（红边框 `INVALID · 指令无效` + 红键帽）全部出现并按反馈时长正确恢复 |
| 常驻 / 呼出模式 | `AlwaysVisible` 下 Ready 时保持显示；切换为 `OnInvoke` 后 Idle 时 HUD 隐藏（`hudWindowVisible=false`），按 F12 呼出显示，Esc 后再隐藏 |
| **托盘暂停彻底卸载双钩子（游戏侧键免冲突）** | 2026-12-25 在隔离配置目录（`MouseX2` 入口、2 位/3 位序列测试应用）实测：正常态按 X2（`vk=6`）进入 `Listening` 且 DOWN/UP 均吞、按 W 缓冲为 `["Up"]`；调用真实托盘菜单动作 `togglePauseFromTrayMenu` 后：`paused=true`、`hookRunning=false`（键盘钩子已卸载）、`mouseHookRunning=false`（鼠标钩子已卸载）、`listening=false`、`inputState=Idle`、**`hudWindowVisible=false`（AlwaysVisible 下 HUD 也隐藏）**、`trayTooltip="ArrowDeck（已暂停）"`；随后对 `6/5/123(F12)/87/65/83/68/27` 全部 DOWN/UP 逐一发送均返回 `Suppress=false` 且保持 `Idle`。**暂停中执行 `saveSettings` 修改入口键为 `MouseX1` 并保持 `AlwaysVisible`** 后再次 `ping`：双钩子仍为 `false`、HUD 仍隐藏（不会因保存设置而重挂钩子）。再次 `togglePauseFromTrayMenu` 恢复后：双钩子重新 `true`（鼠标钩子按新 `MouseX1` 挂载）、AlwaysVisible HUD 恢复可见、托盘提示回到 `ArrowDeck`，旧入口 X2 放行、新入口 X1 正常呼出；`OnInvoke` 模式恢复后保持隐藏直到下次呼出。暂停状态**未写入 `config.json`**（settings 中无 `paused`/`isPaused` 字段），原有 `activationKey`/`hudVisible` 设置完整保留 |
| **暂停端到端真实配置零污染与自包含包复核** | 上述测试前后对用户真实 `%APPDATA%\ArrowDeck\config.json` 的 SHA256 与 LastWriteTimeUtc 比对完全一致；另在清除 `DOTNET_ROOT` 环境下直接运行更新后的 `artifacts\win-x64-unpacked\ArrowDeck\ArrowDeck.exe`（自包含单文件）复测：默认 F12 仅挂键盘钩子 → 设 `MouseX2` 自动挂鼠标钩子 → 托盘暂停卸载双钩子并隐藏 HUD → 切 `en-US` 时托盘提示即时变为 `ArrowDeck (Paused)` 且菜单显示英文 `Resume` → 恢复后双钩子与 `ArrowDeck` 提示正常 → `shutdown` 15 秒内优雅退出。截图存于本地未跟踪目录 `artifacts/verification/`（已肉眼复核：About 页无素材说明段、暂停菜单中英布局无截断） |
| **“关于”页移除“方向箭头与素材说明”** | XAML 中对应两个 `TextBlock` 与中英文 3 个相关键全部删除；真实进程 `captureWindow` 截取 `settings` 的 About 页（`mode=4`）确认仅剩版本与描述、上游开源项目（Glyph 链接与 MIT）、开源与第三方许可及三个目录/许可按钮，无“方向箭头与素材说明”标题或版权无法分发说明段落。版权与素材来源核查记录仍保留在仓库 `docs/ASSET-SOURCES.md` 和 `THIRD-PARTY-NOTICES.md` 中 |
| 本机用户 SVG 热覆盖 | 在隔离目录 `arrows\` 放入 4 个 SVG（测试用程序自带的原创几何转存 SVG）后保存设置，HUD `hudUsingLocalArrows=true` 并切换为 SharpVectors 渲染；移除时不混合使用 |
| 本地多语言与文案集中 | `Strings.zhCN.json` 与 `Strings.enUS.json` 键集合完全一致（新增键后再次核对 parity OK）；M1/M3/M4/M5 截图显示全中文标签页、托盘菜单、编辑对话框、关于页（含上游 Glyph 与 MIT 声明），无 Keymap Editor 入口、无英文残留 UI |
| 应用添加与序列稳定性 | 添加 EXE、添加 `.lnk`（解析出目标 EXE、名称与自定义 `IconLocation` 预提取 PNG 落盘）自动分配 4 位序列；添加后续应用时已有应用序列完全不变 |
| 冲突、重命名、启停与排序 | 手动添加与已启用应用成前缀冲突的序列被拒绝（`SequenceConflict` 并返回冲突应用名 `记事本`）；重命名后序列和 `Id` 不变；禁用后 HUD 行数即时减 1，重新启用恢复 |
| 真实序列启动应用 | 在真实运行实例中对测试脚本目标按 F12 + 对应 W/A/S/D 序列：控制器匹配后触发 `ApplicationLauncher`，**目标脚本真实执行并写出预期标记文件**，随后状态回 Idle |
| 匹配成功真实打开记事本 | M5 对 `记事本` 序列匹配时，`ApplicationLauncher` 实际启动了 Windows 记事本（日志记录 PID 与成功信息），验证结束后已正常关闭，桌面上无残留测试记事本 |
| 目标被删除后启动 | 添加目标后删除其文件再输入对应序列：未生成标记文件，HUD 短暂变为 `LaunchError`（状态文本 `启动失败：目标路径不存在：...`），进程保持 `Responding=true` 不崩溃，日志记录具体失败路径 |
| 配置损坏恢复（真进程） | 向隔离 `config.json` 写入非法 JSON 后启动 `ArrowDeck.exe`：进程存活、Hook 正常、自动生成 `config.corrupt-*.json` 备份并写出合法默认 JSON |
| 配置持久化与升级不覆盖 | 正常关闭后再次启动同一配置目录实例：应用数量、`Guid Id`、名称、序列、`enabled`、`sortOrder` 与关闭前完全一致（发布包自包含 exe 重启亦验证 `preserved=True`） |
| 多锚点与超界回退 | `LeftTop` `(30, 36)`、`LeftBottom`、`RightBottom` 位置精确；`hudScreen=999`（不存在显示器）配合 `-9999` 偏移自动回退主屏并夹取在可见工作区 `(6, 6)`；`hudScale=1.3` 放大后右边缘仍在屏幕内 |
| 空闲 CPU | 已优化为仅 `Listening` 且 buffer 非空时才启用 100ms 超时计时器，Idle 完全无定时器唤醒、无每帧重绘；5 秒窗口实测进程累计 CPU 时间增量为 `78.125 ms`（约 `1.56%` 单核均值，Windows 计时量子粒度计数），无明显持续负载 |
| **鼠标侧键入口与动态鼠标钩子** | 默认 `F12` 时 `ping.mouseHookRunning=false`（不挂鼠标钩子）；`saveSettings` 切到 `MouseX1` 后 `mouseHookRunning=true` 且写入 `config.json`；模拟 X1（`vk=5`）在 Idle 按下返回 `Suppress=true` 并进入 `Listening`（抬起也吞），非入口侧键 X2 放行（`Suppress=false`），再按 X1 回 `Idle`；录制流程测试：点左键 `accepted=false` 保持录制，按 `XButton2` 后 `keyText="MouseX2"`、`friendly='鼠标侧键 2（前进键 XButton2）'`；改回 `F12` 后 `mouseHookRunning=false` 自动卸载。另在单元测试中验证 `SendInput` 层面未向 OS 发送任何鼠标侧键避免误触浏览器后退（采用纯解码器 + 真实 Hook 挂载生命周期验证） |
| **CUA 真实界面与物理鼠标侧键验证** | 用户在 DSH 聊天卡片批准 CUA 访问 ArrowDeck 后，实测：① 通过无障碍树读取五个中文标签页与按钮；② 用 `invoke` 依次点击“行为”“应用管理”“指令面板”标签页，`selected=true` 正确切换；③ 点击“录制按键”后按钮文字变为“停止录制”、提示变为“请按键盘按键或鼠标侧键（Esc 取消）…”；④ **用户亲手按下物理鼠标前进侧键（XButton2）**，CUA 读取输入框值为 `"MouseX2"`、友好标签显示 `"鼠标侧键 2（前进键 XButton2）"`、按钮恢复为 `"录制按键"`；⑤ 用 CUA 点击“保存并应用”后，运行配置 `activationKey="MouseX2"`、`mouseHookRunning=true` 立即生效，再次输入 X2 能触发 `Listening` 并吞键。另顺手修复了两处小 UI 同步问题（保存后状态文字同步刷新、原生窗口 `Title` 随语言显示中文） |

## 3. 打包与发布包验证（已实际执行）

执行 `scripts/publish.ps1`（参数与上游 `release.yml` 保持一致：`--self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true`）：

- `artifacts/ArrowDeck-win-x64-v0.1.0-alpha.1.zip`（67.78 MB / 71,067,531 字节，2026-12-25 重新打包）：
  - 解压后顶层 `ArrowDeck/` 目录，仅含 4 个文件：`ArrowDeck.exe`（170,577,993 字节单文件自包含程序）、`LICENSE`、`THIRD-PARTY-NOTICES.md`、`README.txt`；
  - **直接运行解压出的 `ArrowDeck.exe` 实测通过**（在 `DOTNET_ROOT` 清除下自包含运行，含托盘暂停/恢复、中英文案与 About 页核查）；`artifacts/win-x64-unpacked/ArrowDeck/` 内的 4 个文件已与本次新包 staging 完全同步（`ArrowDeck.exe` SHA256 `a7b083bd7721f35fe04f1ed67e8c03e7482efa7be0541bdd47c2e9485b663581`）；
  - SHA256：`b8308278f01802b3101a465abaa955912088d44856d04656ffb42982147947c4`。
- `artifacts/ArrowDeck-win-arm64-v0.1.0-alpha.1.zip`（63.38 MB / 66,458,662 字节，2026-12-25 重新打包）：
  - 交叉编译发布与打包成功，许可与说明文件与哈希已验证；**未在 ARM64 设备上运行**（本机为 x64）。
  - SHA256：`9a234b0babdca79709b227d87869419dab133e0719a23b55ba0b3d0b4815c66b`。
- 两个 zip 均经脚本与人工复查：不含 `assets/local-only/`、不含任何 `.svg`（故绝无 Helldivers Wiki 箭头）、不含 `YamlDotNet.dll` 与 `Glyph.Actions.dll`、包含上游 MIT `LICENSE` 和第三方 BSD-3-Clause/MIT 完整声明 `THIRD-PARTY-NOTICES.md`。

### 3.1 GitHub Actions 云端 Release 与公开下载实测（2026-12-25）

- 用户将 `EvershotHead/ArrowDeck` 仓库可见性改为 **public** 后，在提交 `2cb8507` 上创建带注释标签 **`v0.1.0-alpha.1`**（远端解引用 `refs/tags/v0.1.0-alpha.1^{}` 已核对为该提交）并单独推送该标签（未推送任何上游遗留 tag）。
- `release.yml` 工作流 Run **`51638954092`** 云端运行 **全部成功（conclusion=success，约 3 分钟）**：`build-test`（Release 构建 + 全部 132 测试）、`publish (win-x64)`、`publish (win-arm64)`、`release` 四个 job 全部 `success`。
- 生成的 GitHub Release：<https://github.com/EvershotHead/ArrowDeck/releases/tag/v0.1.0-alpha.1>（`draft=false`、`prerelease=true`），包含 3 个已上传完成的附件：
  - `ArrowDeck-win-x64-v0.1.0-alpha.1.zip`（71,061,600 字节）— 云端 SHA256：`f7ccb56b1b9eebcac75d4496d4c2f4e9c984501d950084ab266f9eff47b58319`
  - `ArrowDeck-win-arm64-v0.1.0-alpha.1.zip`（66,440,028 字节）— 云端 SHA256：`86e58fc069e695ca0d0fbc9892641b05dd7de900f1293ec91d3c14517c8aaae6`
  - `SHA256SUMS.txt`（210 字节，合并上述两条哈希）
  - （注：云端 zip 的 SHA256 与上方本地 `publish.ps1` 打出的 zip 不同属正常现象——两者 zip 内文件时间戳与压缩细节不同；各自与同来源的 `SHA256SUMS.txt` 严格一致。）
- **无令牌公开下载验证（模拟普通访客）**：不带 `Authorization` 头直接从 `browser_download_url` 下载 `win-x64` zip 和 `SHA256SUMS.txt` 成功；实测下载文件 SHA256 与清单完全一致；zip 内恰好 4 个合规文件，`ArrowDeck/README.txt` 包含新“暂停/恢复”和 Helldivers 2 冲突说明；`win-arm64` zip 已由工作流上传并通过 API 确认 `state=uploaded`（未下载到 ARM64 设备运行）。
- **云端产物 exe 启动核查说明**：本机当时已有**用户本人启动的正式实例**（`artifacts\win-x64-unpacked\ArrowDeck\ArrowDeck.exe`，01:54 启动）持有全局单实例 `Mutex`，因此直接启动解压出的云端 `ArrowDeck.exe` 时，它按设计进入单实例分支（向已有实例发“打开设置”信号后自行调用 `Shutdown()` 干净退出，日志记录 `ArrowDeck exiting`，无 Application Error 事件、无 Defender 拦截记录）——验证了云端自包含包的解包、运行时启动与单实例退出路径正常；为避免干扰用户正在运行的程序，**未终止用户进程**做强行抢占测试（同提交代码已在云端 Release 构建前通过全部 132 个 Release 测试，且本地同参数打包的自包含 exe 已完整通过诊断桥暂停/恢复 E2E）。发布后已将自动生成的 Release 正文替换为含下载指引、功能说明、SHA-256 与免责/许可说明的正式说明文档。

## 4. 杀毒软件误报事件记录（已定位并由用户解决）

- 2026-12-23 凌晨测试时，本机 **Avast Antivirus** 的启发式检测（`IDP.Generic`，非传统病毒库命中）曾把 SDK 编译生成的未签名原生启动器 `ArrowDeck.exe`（148,992 字节）移入隔离区（在 `Avast\chest\index.xml` 中核实到唯一对应 `ArrowDeck.exe` 的条目：`Virus=IDP.Generic`、`Restore=yes`），并一度对被隔离路径加写锁导致默认 `bin` 路径下重建该 `.exe` 报 `Access denied`。
- 我们的处理：未修改 Avast 任何安全设置、未添加排除项、未动隔离区文件；如实向用户报告。用户随后亲自在 Avast 中**给项目文件夹添加了特例**，并明确要求恢复正常构建和直接运行 `ArrowDeck.exe`，遇到拦截即停并告知。
- 用户添加特例后：标准 `dotnet build` 正常产出 `ArrowDeck.exe`，多轮直接运行 `ArrowDeck.exe`（包括完整键盘序列启动子进程、托盘/HUD 全流程）与直接运行解压发布的自包含 `ArrowDeck.exe` 均稳定完成，**未再发生任何 Avast 拦截**。

## 5. 尚未手工执行 / 受环境限制未完成的测试（明确列出）

以下项目**没有声称已测试通过**，按用户环境限制如实保留为待人工验证：

1. **物理键盘硬件输入手工矩阵**（需要真人按键，因为 `SendInput` 模拟键带 `LLKHF_INJECTED` 标志，按需求被 ArrowDeck 有意忽略）：
   - 不按 F12 在记事本/浏览器中敲 `wasd` 的观感确认；
   - 物理按 F12 后再敲 WASD 序列（确认键盘硬件链路 100% 触发 Hook 拦截；鼠标侧键物理录制已确认，侧键硬件全链路通过鼠标钩子可同理由用户顺手按一下确认）；
   - 强杀进程后用物理键盘在记事本输入确认无残留；
   - 入口键录制框中用物理键盘按新键。
   - 清单见 `docs/DEVELOPMENT.md` 第 7 节，预计用户 1 分钟即可完成。
2. **CUA 自动鼠标点击验证（部分已完成）**：ArrowDeck 设置窗口已通过 CUA `invoke` 验证了标签页切换、录制按钮点击、“保存并应用”保存以及真实物理鼠标侧键录制；**鼠标拖拽行排序**与“从开始菜单选择器窗口点击多选”的真实拖拽/多选手势未用 CUA 拖拽执行（底层 `MoveApplication` 重排序与批量添加仓库逻辑已有测试覆盖，且用户本人已手动在正式设置中添加了 Edge / WPS / Prism Launcher 多个应用）。
3. **多显示器物理热插拔与 125% DPI 实测**：本机仅一台显示器在线（150% DPI，`AppliedDPI=144`，150% 下渲染与清晰度已实测）。显示器 999 索引越界回退与超界夹取已在运行时验证，125% 缩放与拔插瞬间行为未在物理双屏环境实测。
4. **独占全屏游戏、UAC 安全桌面、管理员权限前台应用场景**：未启动游戏或触发 UAC 弹窗实测（README 已注明该已知限制）。
5. **`win-arm64` 真机运行**：交叉编译通过，但未在 Windows ARM64 硬件上运行。
