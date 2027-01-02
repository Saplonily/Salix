# Salix

又一个基于 .NET 10 的类 XNA 的玩具游戏框架 :)  
提供接近 XNA 的 code-first 体验，并同时尽可能改进 XNA 的一些痛点与提升开发体验  
框架几乎所有设计由我完成，大部分实现则由 AI 完成。  
~~由于大部分图形后端是在很早期完成的，可以预见存在不少 bug，希望你不会遇到。（虽然我个人也不算非常了解）~~  
项目当然仍处于极早期的开发中，可以预见有很多 bug 以及未来不确定的大面积破坏性更改。

## 支持平台

| 平台 | 窗口与输入后端 | 图形后端 | 说明 |
| --- | --- | --- | --- |
| Windows | `Salix.Platform.Win32` | `DirectX11`（默认）、`OpenGL33` | Win32 + WGL / Direct3D 11 |
| Linux | `Salix.Platform.Linux` | `OpenGL33` | X11 + GLX |
| Android 7.0+ | `Salix.Platform.Android` | `OpenGLES30` | [Android 宿主](docs/guide/android.md) + SurfaceView / EGL，物理键盘和[多点触摸](docs/guide/input.md#多点触摸) |
| 浏览器（实验性） | `Salix.Platform.Browser` | `WebGL2` | [浏览器宿主](docs/guide/browser.md) 使用 .NET 11 WebAssembly、HTML Canvas 和页面显示节拍，见 [Skytrail 示例](docs/guide/browser.md#运行-skytrail) |
| 无头模式 | `Salix.Platform.Dummy` | `Dummy` | 通过 `SALIX_HEADLESS=1` 启用，用于无窗口运行与测试 |

Android 示例单独使用 .NET 11 SDK 和 Android 工作负载，不参与桌面解决方案构建。见 [HelloQuad 最小入口](samples/Salix.Sample.HelloQuad.Android/MainActivity.cs)、[Pointer Lab 多点触摸示例](docs/guide/android.md#运行-pointers) 和 [2048 跨平台资源示例](docs/guide/android.md#运行-2048)。

音频由可选的 `Salix.Audio.MiniAudio`（miniaudio）和 `Salix.Audio.Dummy` 提供。

## 依赖

OpenGL 和 OpenGL ES 使用框架自带的原生绑定，DirectX 11 使用 `Silk.NET`。着色器统一用 HLSL 编写，资源管线在构建时生成[多目标程序包](docs/modules/resources.md#着色器输出目标)，运行时按设备选择对应的源码和绑定。默认构建需要 `PATH` 中的 `dxc` 和 `glslangValidator`，应用运行时不依赖这两个工具或 SPIRV-Cross。

音频库则依赖 `miniaudio` 本机库。

## 构建与运行

桌面解决方案使用 .NET 10 SDK，构建产物统一输出到 `artifacts/`。

```powershell
dotnet build Salix.slnx
dotnet run --project samples/Salix.Sample.HelloQuad
```

环境变量、测试、截图及发布说明见 [构建与运行](docs/build-and-run.md)。

## 文档

- [文档总览](docs/README.md)
- [快速上手](docs/guide/getting-started.md)
- [构建与运行](docs/build-and-run.md)
- [示例导览](docs/samples.md)
- [架构文档](docs/arch/README.md)

## LICENSE

项目采用 [MIT](./LICENSE) 许可证，其设计与 API 受到了 [Godot](https://github.com/godotengine/godot)、Monocle（[Mirror](https://github.com/shortgecko/MonocleEngineMirror)）、[Foster](https://github.com/FosterFramework/Foster)、[Nez](https://github.com/prime31/Nez) 等开源项目的启发，特此感谢。