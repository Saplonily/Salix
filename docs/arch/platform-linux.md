# 平台后端：Linux

`Salix.Platform.Linux` 仅引用 `Salix`，直接使用 Xlib 管理 X11 窗口与非阻塞事件泵，使用 GLX 创建 OpenGL 上下文。

## 窗口与 GLX 上下文

OpenGL 图形后端经由 `IPlatformWindow.GetFeature<IOpenGLPlatformContext>()` 获取上下文，不直接引用本程序集。原生句柄类型为 `NativePlatformKind.X11`，携带 XID 与 `Display*`。

GLX 要求在创建 X11 窗口前确定 FBConfig 与 visual，因此原生窗口在初始化 OpenGL 上下文时创建。经由宿主运行时，`OnLoad` 阶段窗口已就绪；直接调用平台 SPI 时，须先初始化上下文再读取句柄与客户区尺寸。`XInitThreads` 在进程内初始化一次，独立后端实例可并行运行。

`FBConfig` 按颜色、双缓冲、depth、模板与可选 sRGB 属性选择首个匹配项。交换间隔按当前屏幕的扩展与入口点依次选择 EXT、MESA、SGI；仅当同时具备 `GLX_EXT_swap_control` 与 `GLX_EXT_swap_control_tear` 时允许 `Adaptive` 请求负间隔，否则请求 `1`。缺失控制接口时保留驱动默认值。

## 标题与窗口模式

`Title` 可在原生窗口创建前设置，创建后同时更新 `WM_NAME` 与 UTF-8 编码的 `_NET_WM_NAME`。

根窗口的 `_NET_SUPPORTED` 同时列出 `_NET_WM_STATE` 和 `_NET_WM_STATE_FULLSCREEN` 时，`CanChangeMode` 为 `true`。事件泵跟踪该属性的变化。不支持全屏时，窗口以 `Windowed` 启动，`TrySetMode` 对不支持的模式切换返回 `false`。

`WindowOptions.Mode` 指定启动偏好。首次映射前（例如在 `OnLoad` 中或 `StartVisible = false` 时），`TrySetMode` 可更改这一偏好，不会显示窗口。若支持且请求了 `BorderlessFullscreen`，后端在首次调用 `XMapWindow` 前写入全屏提示。此后，`TrySetMode` 向根窗口发送 `_NET_WM_STATE` 客户端消息，异步请求切换。返回 `true` 不保证窗口管理器执行了切换。

`Mode` 在首次映射前为 `Windowed`，事件泵在 `MapNotify` 和相关 `PropertyNotify` 时读取窗口的 `_NET_WM_STATE`，也能反映窗口管理器主动发起的切换。全屏期间，`Resize` 仍要求宽高为正，但不调整窗口尺寸。退出全屏时由窗口管理器恢复位置与尺寸，客户区尺寸变化仍由 `ConfigureNotify` 上报。

## 输入时间戳

X 服务器的计时原点不一定与本机相同。窗口首次映射前写入 `WM_PROTOCOLS`，以这次写入到 `XGetInputFocus` 返回的时间中点估算 `PropertyNotify.Time` 对应的本机 `Stopwatch` 时间。绝对时间精度受往返延迟和服务器时钟漂移影响。

键盘、鼠标输入按事件顺序入队，按当前估算的服务器时间还原 `Time` 的 32 位毫秒值，换算为 `Stopwatch` 时间轴上的秒数。同一批事件保留原始间隔；按键与派生文本、按钮或滚轮与其附带的位置分别共用时间戳。没有原生时间的事件（如退出鼠标捕获时主动上报的位置）由核心按接收时间记录。

## 限制

- 窗口尺寸与鼠标坐标均以 X11 窗口像素为单位，`DpiScale` 固定为 `1.0`。
- 不支持原生 Wayland、EGL、IME、剪贴板、光标形状与拖放。
- `SALIX_GRAPHICS` 在 Linux 上仅支持 `OpenGL33`。