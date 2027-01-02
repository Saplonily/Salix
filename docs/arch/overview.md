# 总体架构

## 程序集分层与依赖方向

```text
应用 / 示例
  ├──> Salix.Desktop ──> Salix + Salix.IO + 桌面与 Dummy 后端
  ├──> Salix.Android ──> Salix + Salix.IO + Salix.Platform.Android + Salix.Graphics.OpenGLES30
  ├──> Salix.Browser ──> Salix + Salix.Platform.Browser
  ├──> Salix.Graphics.WebGL2 ──> Salix
  ├──> Salix.Actions ──> Salix
  ├──> Salix.Gameplay（纯 .NET，无 Salix 依赖）
  ├──> Salix.EC.2D ──> Salix.EC ──> Salix
  │                ├──> Salix.Rendering
  │                └──> Salix.Collision2D（纯 .NET，无 Salix 依赖）
  ├──> Salix.Rendering ──> Salix + Salix.Resource.Graphics
  │                                └──> Salix + Salix.Resource ──> Salix.IO
  └──> Salix.Audio.MiniAudio / Salix.Audio.Dummy ──> Salix.Audio ──> Salix.Resource

src/Tools/Salix.AssetPipeline  （构建期独立 CLI，由 targets 进程调用，不被应用引用）
```

| 层 | 程序集 | 边界约束 |
| --- | --- | --- |
| 核心 | `Salix` | 宿主、输入、平台/图形 SPI、`RenderingDevice` 门面；零文件 IO、零解码、零反射序列化 |
| 桌面入口 | `Salix.Desktop` | 阻塞帧驱动、计时与限帧；静态引用核心与内置后端，按 OS 分支选择默认实现以支持裁剪与 AOT |
| [Android 入口](platform-android.md) | `Salix.Android` | `SalixActivity`、可组合的 `AndroidGameHost`、游戏线程和帧调度 |
| [浏览器入口](platform-browser.md) | `Salix.Browser` | `SalixBrowser.RunAsync`、页面生命周期和帧调度 |
| 平台 | `Salix.Platform.Win32`、`Linux`、`Android`、`Browser`、`Dummy` | 单向引用 `Salix` |
| 图形 | `Salix.Graphics.OpenGL33`、`OpenGLES30`、`WebGL2`、`DirectX11`、`Dummy` | 单向引用 `Salix`；互不引用，不引用平台程序集 |
| 数据访问 | `Salix.IO` | 仅依赖 .NET，提供 Blob 源、可写存储和组合操作；宿主提供默认资源源、用户存储与缓存 |
| 资源 | `Salix.Resource` | 仅引用 `Salix.IO`，负责加载器注册、缓存与所有权管理 |
| 图形资源 | `Salix.Resource.Graphics` | 引用 `Salix`、`Salix.Resource` 和 `StbImageSharp`，提供 PNG 解码与图形资源加载器 |
| 绘制 | `Salix.Rendering` | 可选 2D 层，单向引用 `Salix` 与 `Salix.Resource.Graphics` |
| 语义输入 | `Salix.Actions` | 仅引用 `Salix`，不依赖 EC |
| [计时与缓动](../modules/gameplay.md) | `Salix.Gameplay` | 仅依赖 .NET，调用方持有状态并传入步长，不注册到宿主或 EC |
| 音频 | `Salix.Audio`、`MiniAudio`、`Dummy` | 仅引用 `Salix.Resource`，独立于宿主生命周期 |
| 碰撞 | `Salix.Collision2D` | 纯 .NET 几何库 |
| 场景与 EC | `Salix.EC`、`Salix.EC.2D` | `Salix.EC` 仅引用 `Salix`；`2D` 桥接 Rendering 与 Collision2D |
| 工具 | `Salix.AssetPipeline` | 构建期工具，不被应用程序集引用 |

桌面 GL、GLES 和 WebGL 2 通过 `IPlatformWindow.GetFeature<TFeature>()` 分别获取 `IOpenGLPlatformContext`、`IOpenGLESPlatformContext` 和 `IBrowserCanvas`。DirectX 11 仅读取 `NativeHandle`。图形后端不直接引用平台程序集。

## 启动、运行与销毁

`SalixApplicationBuilder.Build()` → `Start(Game)` → `Tick(deltaSeconds)` → `Dispose()`。桌面项目可用 `Salix.Desktop` 提供的 `Run` 扩展方法驱动整个会话。

1. **装配**：`SalixDesktop.CreateBuilder()` 按环境变量与 OS 选择实例，或在 `SalixApplicationBuilder.Create()` 上显式调用 `UsePlatform` / `UseGraphics`。`Build()` 校验两个后端均已设置后将所有权移交宿主。
2. **初始化**：`IPlatformBackend.Initialize()` → `CreateWindow` → `IGraphicsBackend.Initialize` 返回 `RenderingDevice` → 构造 `SalixContext`。
3. **加载**：绑定 `Game.Context` → 执行 `OnLoad()` → `StartVisible` 为真时显示窗口。
4. **运行**：驱动器传入帧间隔，核心负责单帧执行与呈现。暂停与恢复不重新加载游戏，见 [核心库 `Salix`](core.md#帧循环)。
5. **销毁**：`OnUnload` → 解除上下文绑定 → `IGraphicsBackend.Dispose()` → `IPlatformWindow.Dispose()` → `IPlatformBackend.Dispose()`。各阶段依次尝试，不覆盖首个异常。

## 桌面后端选择

`SalixDesktop` 在 `SALIX_HEADLESS=1` 时选择 Dummy 组合（忽略 `SALIX_GRAPHICS`）；否则按 `OperatingSystem.IsWindows()` 与 `OperatingSystem.IsLinux()` 分支：

- Windows：Win32 + DirectX 11（默认）或 OpenGL 3.3。
- Linux：X11 + OpenGL 3.3。

后端类型引用位于对应 OS 分支内，裁剪器与 Native AOT 在目标平台编译时可消除非目标后端。核心库不读取环境变量，也不扫描程序集。

## 运行时数据流

```text
平台消息 ──> IPlatformEventSink(SalixApplication) ──> FrameInput / FixedInput
                                   │
                            窗口尺寸变化 ──> ResizeBackbuffer ──> OnResize

构建期：assets.salix.json ──> Salix.AssetPipeline ──> Content/、APK Assets 或程序集嵌入资源
加载期：OnLoad ──> ContentManager<TKey> ──> Loader + BlobSource ──> Texture2D / Atlas / Font / ...
绘制期：OnRender ──> RenderingDevice（门面） ──> IRenderingDeviceBackend ──> 立即下发 GPU API
```

## 全局不变量

- **`ResourceId` 代数编码**：`RawValue = (generation << 32) | (slotIndex + 1)`，`0` 无效。释放后槽位复用、代数递增，旧句柄失效；重复释放或访问已释放句柄必须抛异常。
- **DrawList 立即执行**：命令按调用顺序进入后端，后端仅做状态镜像去重；`DrawListEnd()` 不做延迟提交。
- **Uniform 绑定**：着色器声明的每个 uniform 块须在绑定的 `UniformSet` 中提供对应 `UniformBuffer`（OpenGL 会校验，DirectX 11 不校验）。
- **坐标系**：视口、裁剪、纹理行序与 UV 原点对外统一左上角；NDC 深度统一 `[0, 1]`。
- **所有权**：`GraphicsResource.Dispose()` 仅释放自身句柄，不级联释放引用对象。`TextureAtlas` 拥有纹理，`BitmapFont` 拥有图集，`RenderTarget2D` 拥有 `Color`。
- **共享顶点 ABI**：`Salix.VertexPositionTextureColor` 为 32 字节公开契约，`Salix` 与 `Salix.Rendering` 共用，修改需同步所有后端与 `VertexPositionTextureColorTests`。
- **单线程**：所有 `RenderingDevice` 调用均位于主循环线程，当前无跨线程保护。