# 平台后端：Linux

`Salix.Platform.Linux` 仅引用 `Salix`，直接使用 Xlib 管理 X11 窗口与非阻塞事件泵，使用 GLX 创建 OpenGL 上下文。

## 窗口与 GLX 上下文

OpenGL 图形后端经由 `IPlatformWindow.GetFeature<IOpenGLPlatformContext>()` 获取上下文，不直接引用本程序集。原生句柄类型为 `NativePlatformKind.X11`，携带 XID 与 `Display*`。

GLX 要求在创建 X11 窗口前确定 FBConfig 与 visual，因此原生窗口在初始化 OpenGL 上下文时创建。经由宿主运行时，`OnLoad` 阶段窗口已就绪；直接调用平台 SPI 时，须先初始化上下文再读取句柄与客户区尺寸。`XInitThreads` 在进程内初始化一次，独立后端实例可并行运行。

`FBConfig` 按颜色、双缓冲、depth、模板与可选 sRGB 属性选择首个匹配项。交换间隔按当前屏幕的扩展与入口点依次选择 EXT、MESA、SGI；仅当同时具备 `GLX_EXT_swap_control` 与 `GLX_EXT_swap_control_tear` 时允许 `Adaptive` 请求负间隔，否则请求 `1`。缺失控制接口时保留驱动默认值。

## 限制

- 窗口尺寸与鼠标坐标均以 X11 窗口像素为单位，`DpiScale` 固定为 `1.0`。
- 不支持原生 Wayland、EGL、IME、剪贴板、光标形状与拖放。
- `SALIX_GRAPHICS` 在 Linux 上仅支持 `OpenGL33`。