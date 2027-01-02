# Salix 架构文档

本文档集面向框架维护者，说明各程序集的职责边界、内部实现与全局不变量。框架使用方式见 [使用文档](../README.md)。

## 目录

| 文档 | 内容 |
| --- | --- |
| [总体架构](overview.md) | 程序集分层、依赖方向、启停流程与全局不变量 |
| [核心库 `Salix`](core.md) | 宿主帧循环、输入双窗口、`RenderingDevice` 门面、共享顶点布局、SR 异常文本 |
| [平台后端：Win32](platform-win32.md) | 窗口、非阻塞消息泵、DPI、WGL 上下文与已知约束 |
| [平台后端：Linux](platform-linux.md) | X11 窗口、事件泵、GLX 上下文与限制 |
| [Android 平台与宿主](platform-android.md) | Surface 生命周期、EGL、物理键盘、多点触摸、游戏线程和显示节拍 |
| [浏览器平台与宿主](platform-browser.md) | Canvas、DOM 事件、页面生命周期和显示节拍 |
| [图形后端：OpenGL 3.3](graphics-opengl33.md) | 共享原生绑定、VAO、Uniform 映射、深度与 Y 翻转、帧缓冲 |
| [图形后端：OpenGL ES 3.0](graphics-opengles30.md) | 平台上下文、表面编码、可选能力与多采样 renderbuffer |
| [图形后端：WebGL 2](graphics-webgl2.md) | Canvas 特性、同步互操作、后备缓冲编码与呈现 |
| [图形后端：DirectX 11](graphics-directx11.md) | 设备与交换链、COM 所有权、输入布局、Uniform 槽位、回读 |
| [资源层与素材管线](resources.md) | `ContentManager`、blob 源、图集/字体格式、Audio 包头、MSBuild 集成 |
| [2D 绘制 `Salix.Rendering`](rendering.md) | `Renderer2D`、`Canvas2D`、流式合批、材质快照、字体排版 |
| [场景与实体组件](ec.md) | `ECGame` 驱动、结构变更缓冲、`Tracker` 索引、二维绘制通道 |
| [二维碰撞](collision.md) | `Shape2` 联合体、接触区域、扫掠落点二分、场景接入 |
| [语义输入 `Salix.Actions`](input-actions.md) | 指针归属、窗口同步、事件求值、组合与冲突仲裁 |
| [音频 `Salix.Audio`](audio.md) | `AudioServer`、句柄代数、Cue、MiniAudio 后端与流式 VFS |
| [测试](tests.md) | 测试项目、fake 宿主、离线音频测试、视觉测试与属性断言 |
| [已知边界与后续计划](roadmap.md) | 宿主重构、Android 与浏览器 WebAssembly 路线图，当前图形、平台与资源限制 |

## 仓库约定

- 目标框架默认 `net10.0`，Android 平台、宿主和应用使用 `net11.0-android`，浏览器平台与宿主使用 `net11.0`。启用 `Nullable`、`ImplicitUsings`、`AllowUnsafeBlocks` 和 `UseArtifactsOutput=true`。
- 测试框架：MSTest + Microsoft.Testing.Platform（根目录 `global.json` 配置）。
- 原生绑定版本：Silk.NET Direct3D11 / DXGI / Direct3D.Compilers / SPIRV.Cross `2.23.0`；`StbImageSharp` `2.30.16`；`StbImageWriteSharp` `1.16.7`；`StbTrueTypeSharp` `1.26.13`；`Miniaudio-CS` `1.0.4`；`Microsoft.Extensions.FileSystemGlobbing` `10.0.1`。平台层使用源生成 `[LibraryImport]`。
- 异常文本：所有框架程序集设置 `<NeutralLanguage>en</NeutralLanguage>`，异常消息经由各程序集的 `Properties/Resources.resx` 与 `SR` 访问器提供。
- 注释语言：XML 文档注释与代码注释统一英文；用户文档使用中文。
- API 命名：公开成员使用完整英文单词，避免 `Desc`、`Attrib`、`Tex`、`Src`、`Dst`、`Rid` 等缩写（`OpenGL`、`Win32`、`Srgb`、`Dpi` 除外）。