# Android 平台与宿主

[Salix.Platform.Android](../../src/Platforms/Salix.Platform.Android/) 仅引用 `Salix`，提供 `AndroidPlatformBackend`、`AndroidWindow` 和 `IOpenGLESPlatformContext` 的 EGL 实现。[Salix.Android](../../src/Hosts/Salix.Android/) 负责装配平台和 [OpenGL ES 3.0](graphics-opengles30.md)、控制线程与调度游戏会话。两个项目均为 `net11.0-android`，不进入桌面解决方案。接入方式见 [Android 宿主](../guide/android.md)。

## 线程和事件

`SalixActivity` 将 `AndroidGameHost` 的视图作为 Activity 内容。`GameSurfaceView` 在 UI 线程接收 Surface、焦点、键盘和触摸事件，提取事件值并通过 `Handler` 投递到 `HandlerThread`。`AndroidGameLoop` 在该线程获取 `Choreographer`、驱动 `SalixApplication` 并处理退出。游戏线程不等待 UI 线程。`SurfaceDestroyed` 同步等待游戏线程释放借用的窗口表面；释放宿主时先移除视图回调，再停止游戏会话并退出线程。

`AndroidPlatformBackend` 在游戏线程更新窗口状态。`PumpEvents` 发送最后一次有效尺寸以及排队的焦点、键盘和触摸事件。按键值由 `AndroidKeyboard` 转换。输入时间由 Android 的 uptime 映射到 `Stopwatch` 时钟，API 34 起触摸采样使用纳秒时间。暂停清空待投递输入，不丢弃待处理尺寸。窗口不暴露 JNI 引用或原生窗口地址。

`GameSurfaceView` 不跨线程保留 `KeyEvent` 或 `MotionEvent`。每个触摸事件的历史采样和当前采样按时间先后写入同一租用数组，一次投递到游戏线程，入队后归还。按下和抬起用 `ActionIndex` 定位触点，跨事件跟踪使用 `GetPointerId`。`ACTION_CANCEL` 取消整组接触；API 33 起带 `FLAG_CANCELED` 的单指抬起只取消该触点。设备未声明压力轴时压力为 `null`。

## 安全区域与返回

`GameSurfaceView` 在 Surface、窗口 Insets 或布局变化时读取根窗口的系统栏和屏幕缺口。API 30 起使用 `GetInsets(SystemBars | DisplayCutout)`，更早版本用稳定边距限制系统窗口边距，并在 API 28 起合并缺口。`AndroidSafeArea` 将根窗口的可用矩形与视图的窗口位置求交，按 Surface 分辨率向内取整。游戏线程在创建或替换 Surface 时同步应用尺寸与安全区域；仅安全区域变化时调用 `AndroidPlatformBackend.SetSafeArea`，不报告缩放事件。

`AndroidGameSession` 为每次游戏会话提供独立的 `IBackNavigation`。只有会话可运行、视图聚焦且游戏设置了 `Handler` 时，`AndroidGameLoop` 才向 UI 线程发布返回目标。`SalixActivity` 在 API 33 起按需注册 `OnBackInvokedDispatcher` 回调，低版本通过 `OnBackPressed` 转发。嵌入式宿主由外层 Activity 根据 `CanHandleBack` 决定是否转发。`TryHandleBack()` 只投递已提交的请求，游戏线程在帧间核对目标仍属于当前活动会话，再通过该会话的 `SynchronizationContext.Send` 就地调用处理程序。此操作不进入逐帧或固定步输入窗口。

## 帧与会话

`AndroidGameSession` 只有在 Activity 已恢复且 Surface 有效时才能推进。首个可用的显示节拍启动会话；其余节拍使用 `Choreographer` 纳秒时间戳之差。软件限帧跳过早于目标时刻的节拍，时间步按实际执行的帧计算。暂停取消帧回调但保持 Looper 可处理控制消息；失焦仅改变窗口焦点并交给核心的失焦策略处理。

Surface 销毁或 Activity 暂停时挂起原会话并重置计时。重新绑定后通过 `OnWindowResized` 触发后备缓冲检查，即使尺寸不变也不省略。`EGL_CONTEXT_LOST` 使现有会话失效，释放后在下一次具备运行条件的节拍重新配置后端并创建新的游戏。其他错误结束会话并在 UI 线程传播，不作为上下文丢失重试。

## EGL 所有权

`AndroidOpenGLESContext` 在游戏线程选择单采样 RGBA8、匹配深度与模板位数的 EGLConfig。sRGB 表面要求 EGL 1.5 或 `EGL_KHR_gl_colorspace`，实际编码由 GLES 后端查询。核心入口从 `libGLESv3.so` 解析，扩展入口通过 `eglGetProcAddress` 获取。交换间隔由 GLES 后端请求，Android 将自适应同步映射到间隔 `1`。

Surface 属于 Android，平台只销毁对应的 EGLSurface。解绑时使用无表面上下文；不支持时使用同配置的 1×1 Pbuffer，以便在没有窗口时仍能卸载 GPU 资源。关闭时先释放游戏与设备资源，再解绑上下文、销毁 EGL 表面和上下文并释放线程的 EGL 状态。
