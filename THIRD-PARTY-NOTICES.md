# Third-Party Notices / 第三方许可声明

ArrowDeck 包含或基于以下开源软件构建。发布包中保留本文件以满足各许可证的再分发与署名要求。

## 1. Glyph（上游项目）

- 项目地址：https://github.com/HasNate618/Glyph
- 许可证：MIT License
- 用途：键盘低级 Hook 封装、托盘与设置窗口基础设施、自启动注册、异步日志、项目骨架。

```text
MIT License

Copyright (c) 2026 Nathan Espejo

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## 2. WPF UI (`WPF-UI` 4.2.0)

- 项目地址：https://github.com/lepoco/wpfui
- 许可证：MIT License（依据 NuGet 包 nuspec `license` 与包内 `LICENSE.md` 核实）

```text
MIT License

Copyright (c) 2021-2025 Leszek Pomianowski and WPF UI Contributors. https://lepo.co/

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## 3. SharpVectors (`SharpVectors.Wpf` 1.8.5)

- 项目地址：https://github.com/ElinamLLC/SharpVectors
- 许可证：**BSD 3-Clause License**（注意：不是 MIT；依据 NuGet 包 `lib/License.txt` 与 nuspec 核实）
- 用途：可选的本地用户 SVG 方向箭头矢量渲染。
- 说明：ArrowDeck 内置方向箭头为自绘原创 `StreamGeometry`，本库在用户放置自定义本地 SVG 时负责解析渲染。

```text
BSD 3-Clause License

Copyright (c) 2010 - 2024, Elinam LLC
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are met:

* Redistributions of source code must retain the above copyright notice, this
  list of conditions and the following disclaimer.

* Redistributions in binary form must reproduce the above copyright notice,
  this list of conditions and the following disclaimer in the documentation
  and/or other materials provided with the distribution.

* Neither the name of the copyright holder nor the names of its
  contributors may be used to endorse or promote products derived from
  this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## 4. YamlDotNet（上游历史依赖，ArrowDeck 已移除，不随发布包分发）

- 项目地址：https://github.com/aaubry/YamlDotNet
- 许可证：MIT License（依据 NuGet 包内 `LICENSE.txt` 核实）
- 说明：上游 Glyph 使用 `YamlDotNet 13.1.1` 加载 YAML 键位映射。ArrowDeck 改为 JSON 应用/序列管理后，已在 `Glyph.App.csproj` 中移除该 `PackageReference` 与 YAML 加载代码；**ArrowDeck 运行目录与发布包不包含 `YamlDotNet.dll`**。以下声明保留作上游致谢记录。

```text
Copyright (c) 2008, 2009, 2010, 2011, 2012, 2013, 2014 Antoine Aubry and contributors

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies
of the Software, and to permit persons to whom the Software is furnished to do
so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## 5. 测试专用包（不随运行发布包分发）

以下包仅在开发与测试阶段使用，不包含在 self-contained 运行时发布文件中：

- `xunit` / `xunit.runner.visualstudio` 2.4.2 / 2.4.5 — Apache License 2.0（Copyright .NET Foundation 等）。项目地址：https://github.com/xunit/xunit
- `Microsoft.NET.Test.Sdk` 18.0.1 — MIT License（Copyright Microsoft Corporation）。项目地址：https://github.com/microsoft/vstest
- `coverlet.collector` 3.2.0 — MIT License。项目地址：https://github.com/coverlet-coverage/coverlet

## 6. 游戏相关素材声明

ArrowDeck 是独立的第三方工具，**不是**《HELLDIVERS 2》官方软件，与 Arrowhead Game Studios、Sony Interactive Entertainment 无隶属或背书关系。`HELLDIVERS` 及相关商标归其各自权利人所有。

Helldivers Wiki 上的四个方向箭头 SVG（`Stratagem Arrow Up/Down/Left/Right.svg`）标注为 `IN COPYRIGHT`（Arrowhead Game Studios and its licensors, HELLDIVERS™ EULA），且上传者 Dogo314 声明仅限该 Wiki 使用、转载须获许可。因此这些文件**未包含在本仓库或发布包中**。发布包内的默认方向箭头与图标均为本项目原创设计（MIT）。
