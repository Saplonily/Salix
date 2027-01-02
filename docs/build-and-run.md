# 构建、运行与测试

本文汇总构建项目、运行示例、测试、截图及发布时常用的命令与环境变量。

## 环境要求

- 桌面解决方案使用 .NET 10 SDK（`net10.0`）。[Android 宿主与示例](guide/android.md) 单独使用 .NET 11 SDK 和 `android` 工作负载，不加入 `Salix.slnx`。
- [浏览器宿主](guide/browser.md) 单独使用 .NET 11 SDK，运行 `dotnet build src\Hosts\Salix.Browser` 构建宿主和平台库。浏览器应用使用 `wasmbrowser` 模板，原生重链接需要 `wasm-tools` 工作负载。
- Windows：内置 Win32 + DirectX 11 / OpenGL 3.3。
- Linux：需要 X11 与 GLX 运行库（Ubuntu/Debian：`sudo apt install libx11-6 libgl1`）。
- 着色器构建需要 `PATH` 中的 `dxc`，生成任一 [GLSL 目标](modules/resources.md#着色器输出目标)还需要 `glslangValidator`。默认桌面构建、`Salix.Rendering` 内置着色器和图形测试都需要这两个工具。

## 构建

```powershell
dotnet build Salix.slnx
```

也可以只构建单个宿主，例如 `dotnet build samples\Games\2048\Desktop`。导入资源管线的项目会在 `dotnet build` 和 `dotnet run` 期间增量加工自身和[显式引用的资源清单](modules/resources.md#跨项目资源)。

仓库开启了 `UseArtifactsOutput=true`，输出统一位于 `artifacts/` 下：

- 编译产物：`artifacts/bin/{项目名}/{配置}`
- 中间文件：`artifacts/obj/{项目名}/{配置}`
- 视觉测试失败图：`artifacts/visual/{后端}`

Linux 下使用相同的 `dotnet` 命令，路径分隔符改为正斜杠。

## 运行示例

```powershell
dotnet run --project samples/Demos/HelloQuad/Desktop
dotnet run --project samples/Games/Gameplay/Desktop
dotnet run --project samples/Games/FlappyBird
dotnet run --project samples/Games/Skytrail/Desktop
dotnet run --project samples/Demos/Text
dotnet run --project samples/Demos/Audio
dotnet run --project samples/Labs/Pointers/Desktop
dotnet run --project samples/Games/2048/Desktop
dotnet run --project samples/Games/CraftGame
```

浏览器版 [Skytrail](guide/browser.md#运行-skytrail) 使用 .NET 11 SDK 单独运行，不加入桌面解决方案：

```powershell
dotnet run --project samples\Games\Skytrail\Browser -c Release --no-launch-profile
```

各示例的玩法、按键和代码结构见 [示例导览](samples.md)。

## 环境变量

| 变量 | 说明 |
| --- | --- |
| `SALIX_GRAPHICS` | 指定图形后端：Windows 支持 `DirectX11`（默认）或 `OpenGL33`；Linux 支持 `OpenGL33` |
| `SALIX_HEADLESS` | 设为 `1` 时启用无窗口的 Dummy 平台和图形后端，并覆盖 `SALIX_GRAPHICS` |
| `SALIX_SAMPLE_FRAMES` | 示例约定：渲染指定帧数后退出，用于快速检查启动与首帧 |
| `SALIX_SCREENSHOT_FRAME` | `FlappyBird`：在指定帧保存截图并退出 |
| `SALIX_SCREENSHOT_PATH` | `FlappyBird`：截图输出路径，默认为当前目录下的 `flappy-<时间戳>.png` |

PowerShell：

```powershell
$env:SALIX_GRAPHICS = "OpenGL33"
$env:SALIX_SAMPLE_FRAMES = "3"
dotnet run --project samples\Games\2048\Desktop
Remove-Item Env:\SALIX_GRAPHICS, Env:\SALIX_SAMPLE_FRAMES
```

bash：

```bash
SALIX_GRAPHICS=OpenGL33 SALIX_SAMPLE_FRAMES=3 dotnet run --project samples/Demos/HelloQuad/Desktop
```

## 截图

`RenderingDevice.CaptureBackbuffer(width, height)` 可读回后备缓冲，返回顶行在前、RGBA8 排列的像素数据，调用时机位于 `DrawListEnd()` 之后、`Present` 之前。

`Salix.Sample.FlappyBird` 内置了 PNG 截图写出（`ScreenshotWriter`）：

- 运行时按 `F12` 保存当前帧。
- 设置 `SALIX_SCREENSHOT_FRAME` 和 `SALIX_SCREENSHOT_PATH` 可在指定帧自动保存并退出。

## 测试

```powershell
dotnet test
```

| 项目 | 运行条件 | 覆盖范围 |
| --- | --- | --- |
| `tests/Salix.Tests` | 无 GPU | 宿主循环、生命周期、输入、设备转发、资源句柄、`Canvas2D` / `BitmapFont` CPU 行为、顶点 ABI |
| `tests/Salix.Tests.Resources` | 无 GPU | blob 源、PNG 解码、纹理/图集/着色器加载、缓存语义 |
| `tests/Salix.Tests.AssetPipeline` | 无 GPU，着色器测试需要 `dxc` 和 `glslangValidator` | 资源声明、自动排版、着色器转译、增量加工、产物列表 |
| `tests/Salix.Tests.Audio` | 无需声卡（原生用例需 Windows 或 Linux x64/arm64） | 音频管理、离线混音、并发限制、生命周期 |
| `tests/Salix.Tests.Graphics` | Windows 或 Linux（X11/GLX），可用驱动、`dxc` 和 `glslangValidator` | 真实后端成像、参考图比对、属性断言 |

运行单个测试项目：

```powershell
dotnet test --project tests\Salix.Tests
dotnet test --project tests\Salix.Tests.Resources
dotnet test --project tests\Salix.Tests.AssetPipeline
dotnet test --project tests\Salix.Tests.Audio
dotnet test --project tests\Salix.Tests.Graphics
```

在 Windows x64 上以 Native AOT 运行音频测试（需保留发布目录中的 `miniaudio.dll`）：

```powershell
dotnet publish tests\Salix.Tests.Audio -c Release -r win-x64 -p:PublishAot=true
.\artifacts\publish\Salix.Tests.Audio\release_win-x64\Salix.Tests.Audio.exe
```

`Salix.Tests.Graphics` 显式选择后端，不受 `SALIX_HEADLESS` 和 `SALIX_GRAPHICS` 影响。桌面测试在隐藏窗口中运行。Linux 上 `DISPLAY` 未设置或为空白时跳过桌面图形测试；已设置 `DISPLAY` 时，连接失败或渲染不符会导致测试失败。

OpenGL ES 原生测试使用独立的 EGL Pbuffer，默认跳过。将支持 ES 3.0 的 `libEGL` 及其依赖加入动态库搜索路径（例如 Windows 上的 ANGLE），设置 `SALIX_TEST_GLES=1` 后运行 `dotnet test --project tests\Salix.Tests.Graphics --filter FullyQualifiedName~OpenGLES30Tests`。这些测试不需要 Android 工作负载。

### 更新视觉测试参考图

所有后端共用同一组参考图，按逐通道容差和差异像素比例比较。参考图固定在 Windows 上通过 DirectX 11 生成：

```powershell
$env:SALIX_UPDATE_REFERENCE = "1"
dotnet test --project tests\Salix.Tests.Graphics
Remove-Item Env:\SALIX_UPDATE_REFERENCE
```

更新后应人工检查图片是否符合预期。比对失败时，`artifacts/visual/{后端}/` 下会输出 `<场景>.actual.png` 和 `<场景>.diff.png`（差异像素标红）。

## 发布

普通发布：

```powershell
dotnet publish samples\Games\2048\Desktop -c Release
```

Salix 运行时程序集均声明了 `IsTrimmable` 和 `IsAotCompatible`，裁剪发布和 Native AOT 可沿用同一 `SalixDesktop.CreateBuilder()` 入口。Native AOT 需安装目标平台的原生工具链（Windows 上为 Visual Studio C++ 桌面开发工具与 Windows SDK）。

```powershell
dotnet publish samples\Demos\HelloQuad\Desktop -c Release -r win-x64 --self-contained true -p:PublishTrimmed=true
dotnet publish samples\Games\Skytrail\Desktop -c Release -r win-x64 -p:PublishAot=true
```

在 Windows x64 上批量发布示例为 Native AOT 时，需为各项目指定独立输出目录，避免同名资源互相覆盖：

```powershell
$solution = [xml](Get-Content .\Salix.slnx -Raw)
$projects = $solution.SelectNodes('/Solution/Folder[starts-with(@Name, "/samples/")]/Project')
foreach ($entry in $projects) {
    $project = Get-Item -LiteralPath $entry.Path
    $definition = [xml](Get-Content -LiteralPath $project.FullName -Raw)
    if ($definition.Project.PropertyGroup.OutputType -notcontains 'Exe' -and $definition.Project.PropertyGroup.OutputType -notcontains 'WinExe') { continue }
    $output = Join-Path '.\artifacts\samples-aot\win-x64' $project.BaseName
    dotnet publish $project.FullName -c Release -r win-x64 -p:PublishAot=true -p:CopyOutputSymbolsToPublishDirectory=false -o $output
    if ($LASTEXITCODE -ne 0) { throw "Publish failed: $project" }
}
```

分发要求：

- 保留发布目录中的原生库（如有）。
- 未开启 `SalixEmbedAssets` 的桌面项目（如 FlappyBird、Skytrail、Text、Audio）需一并分发 `Content/` 目录；Pointers、2048 和 CraftGame 的桌面版已嵌入资源，HelloQuad 无外部素材。
- 裁剪与 AOT 模式下避免未配置 `JsonTypeInfo` 的反射 JSON 序列化、`dynamic`、`Expression.Compile` 以及对关键类型的运行时 `Activator` 调用。