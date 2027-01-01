# 平台后端：Win32

`Salix.Platform.Win32` 仅引用 `Salix`，使用源生成 `[LibraryImport]` 以及可缺失入口的函数指针回退调用 Win32/WGL API。

| 文件 | 职责 |
| --- | --- |
| `Win32PlatformBackend.cs` | DPI 感知、窗口类注册、单窗口管理、`PeekMessageW` 消息泵 |
| `Win32Window.cs` | 窗口状态、消息映射、鼠标捕获、`GetFeature<TFeature>()` |
| `Win32OpenGLContext.cs` | WGL 扩展探测、像素格式、上下文创建与交换间隔控制 |
| `Win32NativeMethods.cs` | 常量、blittable 结构体、`[LibraryImport]` 与动态导出 |
| `Win32KeyMap.cs` | Win32 虚拟键码 → `KeyCode` |

## 初始化与窗口创建

`Win32PlatformBackend.Initialize()` 依次尝试 `SetProcessDpiAwarenessContext(-4)`、`shcore!SetProcessDpiAwareness(2)`、`SetProcessDPIAware()`，通过 `NativeLibrary.TryGetExport` 探测可用入口。随后注册唯一窗口类，样式包含 `CS_OWNDC`（OpenGL 需要稳定 DC）与 `CS_HREDRAW | CS_VREDRAW`。`WndProc` 委托保存在静态字段中，窗口类名经 `Marshal.StringToHGlobalUni` 维持至 `Dispose`。

`CreateWindow` 使用 `AdjustWindowRectExForDpi`（回退 `AdjustWindowRectEx`）由客户区尺寸反推窗口外框；创建后若 `GetDpiForWindow` 与估算 DPI 不同，再调用 `SetWindowPos` 校正。实例指针通过 `GWLP_USERDATA` + `GCHandle` 关联。因使用 `CS_OWNDC`，仅调用一次 `GetDC`，不配对 `ReleaseDC`。当前限定单窗口，重复创建抛出 `SR.SingleWindowOnly`。

## 窗口模式

`Win32Window.TrySetMode` 在原有 HWND 上切换窗口样式，不重建设备或 WGL 上下文。进入无边框全屏时保存 `WINDOWPLACEMENT`，移除窗口边框和标题栏，按 `MonitorFromWindow` 选择的显示器完整矩形定位。退出时恢复创建时的窗口样式（包括 `Resizable`）、窗口位置与显示状态。启动偏好在初始化图形设备前应用。加载期间若触发同步的 `WM_SIZE`，首次事件泵会把最新客户区尺寸交给宿主。运行期间的尺寸和模式请求在下一次事件泵开始时应用，避免帧内客户区与后备缓冲尺寸不一致。

## 消息泵与事件映射

`PumpEvents` 通过 `PeekMessageW(..., PM_REMOVE)` 非阻塞抽空消息队列（禁止改用阻塞的 `GetMessageW`）：

- `WM_SIZE`：最小化发送 `OnWindowMinimized(true)`；否则宽高均为正时发送 `OnWindowResized(w, h)`。
- `WM_CLOSE`：仅置 `IsClosing = true` 并回调，不调用 `DestroyWindow`。
- `WM_KEYDOWN/UP`：映射键码，以 `lParam` bit 30 作为 `isRepeat`，返回 `0`；未映射键码直接丢弃。
- `WM_SYSKEYDOWN/UP`：分发后转交 `DefWindowProc`，以保持 `Alt+F4` 等系统快捷键可用。
- `WM_CHAR`：合并 UTF-16 代理对后以 UTF-32 上报；`WM_SYSCHAR` 直接返回 `0` 屏蔽系统提示音。
- 鼠标按钮：维护位掩码，首个按钮按下时 `SetCapture`，全部松开时 `ReleaseCapture`。
- `WM_CAPTURECHANGED`：按压捕获被意外夺走时，逐个为仍按住的按钮发送 `OnMouseButtonCancel`。主动 `ReleaseCapture` 前已清空位掩码，不会重复取消正常松开或失焦清空的按钮。
- `WM_MOUSEMOVE` / `WM_MOUSEWHEEL`：符号扩展解析坐标与滚轮增量。

### 输入时间戳

消息泵按出队顺序分发输入。窗口创建时用 `GetTickCount64()` 对齐 `Stopwatch` 的时间原点，分发时按当前系统计时还原 `MSG.time` 的 32 位毫秒值，得到 `Stopwatch` 时间轴上的秒数。同一批事件保留原始间隔，按钮消息附带的坐标和按钮状态共用时间戳。同步发送的消息和退出鼠标捕获时主动上报的位置没有对应的队列时间，由核心按接收时间记录。

## WGL 上下文

`Win32OpenGLContext.Initialize` 先创建 1×1 隐藏 `WS_POPUP` 探测窗口与 legacy 上下文，解析 `wglChoosePixelFormatARB` 和 `wglCreateContextAttribsARB`，并在 `finally` 中销毁探测窗口（缺失 `wglCreateContextAttribsARB` 时返回 `false`，不回退 legacy）。随后在真实窗口 DC 上选择像素格式（优先 ARB，回退 `ChoosePixelFormat`），创建指定版本的上下文并 `wglMakeCurrent`。

`SetSwapInterval` 在真实上下文激活后解析 `wglSwapIntervalEXT`，仅在声明 `WGL_EXT_swap_control_tear` 时请求负间隔，否则退回 `1`。`GetProcedureAddress` 优先调用 `wglGetProcAddress`，结果为 `0/1/2/3/-1` 时回退 `NativeLibrary.GetExport(opengl32, name)`。`opengl32` 模块句柄保持进程生命周期，避免函数指针悬空。

## 已知限制

- 未处理 `WM_DPICHANGED`（跨显示器拖动不调整客户区尺寸，`DpiScale` 仍实时读取 `GetDpiForWindow`）。
- 不支持 IME、剪贴板、光标形状与拖放。
- `GetWindowLongPtrW` / `SetWindowLongPtrW` 仅针对 64 位导出。