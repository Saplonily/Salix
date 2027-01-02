# 平台与后端

## 支持矩阵

| 类型 | 程序集 | 说明 |
| --- | --- | --- |
| Win32 平台 | `Salix.Platform.Win32` | DPI 感知窗口、非阻塞消息泵、WGL 上下文 |
| Linux 平台 | `Salix.Platform.Linux` | X11 窗口、事件泵、GLX 上下文 |
| Android 平台 | `Salix.Platform.Android` | [Android 宿主](../guide/android.md) 的 Surface 窗口、物理键盘、多点触摸和 EGL 上下文 |
| 浏览器平台 | `Salix.Platform.Browser` | [浏览器宿主](../guide/browser.md) 的 Canvas、键鼠、多点触摸与笔输入 |
| DirectX 11 图形 | `Salix.Graphics.DirectX11` | 仅 Windows；Flip Discard 双缓冲交换链 |
| OpenGL 3.3 图形 | `Salix.Graphics.OpenGL33` | Core Profile；Windows 使用 WGL，Linux 使用 GLX |
| OpenGL ES 3.0 图形 | `Salix.Graphics.OpenGLES30` | 需由宿主窗口提供 `IOpenGLESPlatformContext`，不参与桌面自动选择 |
| WebGL 2 图形 | `Salix.Graphics.WebGL2` | 需由宿主窗口提供 `IBrowserCanvas`，使用 `WebGL2GraphicsBackend.CreateAsync()` [显式装配](../guide/browser.md#webgl-2) |
| Dummy 平台/图形 | `Salix.Platform.Dummy`、`Salix.Graphics.Dummy` | 无窗口、空操作后端，`SALIX_HEADLESS=1` 时启用 |

## 自动选择与显式配置

引用 `Salix.Desktop` 时，`SalixDesktop.CreateBuilder()` 按当前平台与环境变量配置后端实例：

| 条件 | 平台 | 默认图形 | `SALIX_GRAPHICS` 可选值 |
| --- | --- | --- | --- |
| `SALIX_HEADLESS=1` | Dummy | Dummy | 忽略 `SALIX_GRAPHICS` |
| Windows | Win32 | DirectX11 | `DirectX11`、`OpenGL33` |
| Linux | Linux | OpenGL33 | `OpenGL33` |

后端名不区分大小写；请求不受支持的后端会抛出 `SalixBackendException`，不会回退。

显式装配后端时使用 `SalixApplicationBuilder.Create()`（跨平台项目中需配合 `OperatingSystem.IsWindows()` / `IsLinux()` 消除 CA1416）：

```csharp
using Salix;
using Salix.Graphics.OpenGL33;
using Salix.Platform.Win32;

if (!OperatingSystem.IsWindows())
{
    throw new PlatformNotSupportedException();
}

using SalixApplication application = SalixApplicationBuilder.Create()
    .UsePlatform(new Win32PlatformBackend())
    .UseGraphics(new OpenGL33GraphicsBackend())
    .Build();
```

`Salix.Desktop` 静态引用桌面与 Dummy 后端，裁剪与 Native AOT 编译期可消除非目标平台分支，普通发布、裁剪与 AOT 共用同一入口。桌面阻塞循环 `application.Run(game)` 是该程序集提供的扩展方法；只引用核心库和选定后端时，使用 [Start 与 Tick 手动驱动](../guide/lifecycle-and-loop.md#桌面与手动驱动)。

## OpenGL ES 3.0

引用 `Salix.Graphics.OpenGLES30`，通过 `.UseGraphics(new OpenGLES30GraphicsBackend())` 显式装配。平台窗口必须通过 `GetFeature<IOpenGLESPlatformContext>()` 提供 ES 3.0 或更高版本的上下文。内置 Win32 与 Linux 窗口提供的是桌面 OpenGL 上下文，不能替代此特性。应用着色器须包含 [`GlslEs300` 变体](resources.md#着色器输出目标)。

- 窗口表面必须为单采样 RGBA8，颜色编码须与 `GraphicsOptions.UseSrgbBackbuffer` 一致（默认 sRGB）。初始化或替换表面时编码不符会抛出 `SalixBackendException`，不自动改用线性表面。
- 平台替换表面时须保留原上下文，在图形线程绑定新表面并报告 `OnWindowResized`，即使尺寸不变也要通知。上下文丢失后需重新建立会话和资源。
- 不支持线框模式。深度夹紧、独立混合、边界色寻址和各向异性取决于设备。浮点纹理的线性过滤、颜色附件和混合支持相互独立；使用前按实际用途与采样数[查询设备能力](graphics.md#设备能力与纹理支持)。

## 后端约定差异

各图形后端统一使用左上角原点、`[0, 1]` 深度范围和顶行在前的纹理行序。两个桌面图形后端的主要差异如下：

| 项目 | DirectX 11 | OpenGL 3.3 |
| --- | --- | --- |
| `Capabilities.ShaderFormat` | `Hlsl50`（`vs_5_0` / `ps_5_0`） | `Glsl330` |
| Uniform 缓冲 | `b0/b1...`，顶点与像素阶段共用；不校验漏绑 | 块按绑定表映射到 `bN`，`std140` 布局；未覆盖最高有效槽位时抛出 `InvalidOperationException` |
| 纹理与采样器 | `tN`、`sM` 独立槽位，顶点与像素共用 | 按活动的 `tN/sM` 组合分配纹理单元 |
| 程序创建 | 编译并创建顶点与像素着色器，保留顶点字节码供管线创建输入布局 | 编译并链接两个阶段，释放临时着色器对象 |
| `DepthClampEnabled` | 映射为关闭深度裁剪（D3D11 无原生夹紧） | 原生深度夹紧 |
| `VerticalSyncMode.Off` | 使用间隔 `0`；支持撕裂且非独占全屏时同时使用 `AllowTearing` | 请求交换间隔 `0` |
| `VerticalSyncMode.Adaptive` | 窗口模式且支持撕裂时使用 `AllowTearing`，否则退回 `On` | 支持 `swap_control_tear` 时使用负间隔，否则退回 `On` |

## 窗口模式

`WindowOptions.Mode` 是启动偏好。运行时通过 `Window.CanChangeMode` 查询能力，`Window.TrySetMode(...)` 请求切换，`Window.Mode` 反映已生效的模式。用法见[运行时控制](../guide/lifecycle-and-loop.md#运行时控制)。

| 平台 | 无边框全屏与恢复 |
| --- | --- |
| Win32 | 覆盖窗口所在显示器，退出后恢复原有窗口样式、位置和尺寸；最小化时不接受模式切换 |
| Linux / X11 | 需要窗口管理器声明 EWMH 全屏支持。显示前的请求是首次映射偏好，显示后由窗口管理器异步处理并负责恢复布局 |
| Android | 由 Activity 布局控制，不支持通过 `TrySetMode` 切换 |
| Dummy | 模拟两种模式，保持虚拟客户区大小；窗口化尺寸请求在下一次事件泵通知宿主 |

## 平台约束

- **单窗口、单线程**：每个会话管理一个窗口和一个图形设备，所有 `RenderingDevice` 调用在游戏循环线程执行。Android 的 UI 线程不直接调用图形 API。
- **Linux**：依赖 `libx11-6` 与 `libgl1`；当前不支持原生 Wayland、EGL、IME、剪贴板、光标形状和拖放，`DpiScale` 固定为 `1.0`。
- **Windows**：暂未处理 `WM_DPICHANGED`，不含 IME 和剪贴板。
- `IPlatformWindow.SafeArea` 默认覆盖整个客户区。Android 按可见系统栏与屏幕缺口提供[安全区域](../guide/android.md#安全区域)，不改变后备缓冲大小。
- 平台特定能力通过 `IPlatformWindow.GetFeature<TFeature>()` 扩展，图形后端不直接引用平台程序集。Android 宿主提供可选的 [`IBackNavigation`](../guide/android.md#系统返回)，未提供系统返回能力的平台返回 `null`。

## 扩展新后端

- **平台后端**：新建 `Salix.Platform.{Name}` 引用 `Salix`，实现 `IPlatformBackend` 与 `IPlatformWindow`（如需提供 OpenGL 上下文，同时实现 `IOpenGLPlatformContext`），通过 `UsePlatform` 注入。按原生交付顺序上报鼠标与触摸采样；触摸 ID 在接触期间保持稳定。按钮捕获意外丢失时对仍按住的按钮调用 `OnMouseButtonCancel`，触摸被系统接管时调用 `OnTouchCancel`，不要改报正常松开。
- **图形后端**：新建 `Salix.Graphics.{Name}` 引用 `Salix`，实现 `IGraphicsBackend` 与 `IRenderingDeviceBackend`，通过 `UseGraphics` 注入，并用 `tests/Salix.Tests.Graphics` 对照共用参考图验证。