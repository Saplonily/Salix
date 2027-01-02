# 浏览器平台与宿主

[Salix.Browser](../../src/Hosts/Salix.Browser/) 引用核心和 [Salix.Platform.Browser](../../src/Platforms/Salix.Platform.Browser/)。两个项目面向 `net11.0`，标注 `SupportedOSPlatform("browser")`，不加入桌面解决方案。应用使用 `Microsoft.NET.Sdk.WebAssembly` 并选择图形后端，见[浏览器宿主](../guide/browser.md)。

## 窗口和事件

`BrowserPlatformBackend.CreateAsync` 从页面基址下的 `_content/Salix.Platform.Browser/` 加载平台 ES 模块，绑定已有 Canvas。模块由平台项目作为静态 Web 资源提供。`ResizeObserver` 和分辨率媒体查询跟踪布局和设备像素比；窗口保留最新物理尺寸，`PumpEvents` 只上报最后一次有效变化，由核心调整后备缓冲。窗口不拥有页面元素，也不提供原生窗口句柄。

DOM 回调按到达顺序写入数值队列。`PumpEvents` 通过同步内存视图分批取出事件，`BrowserInput` 将页面时间戳换算到 `Stopwatch` 时钟并交给 `IPlatformEventSink`。按键按 `KeyboardEvent.code` 映射，文本取自 `key`。鼠标按键与触点只通过 Pointer Events 交付，避免触摸生成第二份鼠标输入。失去指针捕获会取消仍按住的按钮或触点；失焦由核心清除按住状态。暂停时清空未投递的输入。

`BrowserWindow.GetFeature<IBrowserCanvas>()` 提供画布元素 ID。[WebGL 2 后端](graphics-webgl2.md) 在同一画布上创建绘图上下文，不参与 DOM 事件处理。

## 帧与会话

`SalixBrowser.RunAsync` 在主线程订阅平台状态变化，页面可见且画布尺寸有效时安排 `requestAnimationFrame`。`BrowserGameSession` 在首个可用节拍调用 `Start`，按相邻实际执行帧的毫秒时间差推进 `Tick`，软件限帧采用累积截止时间。失焦改变节拍限制，不停止事件泵。页面隐藏、进入往返缓存或画布失去尺寸时取消帧请求、挂起会话并重置时钟。恢复时先调用 `Resume`，再以零步长推进第一帧。

游戏退出、取消令牌、非缓存的 `pagehide` 或回调异常会结束驱动。宿主移除帧请求和状态订阅，再由会话按顺序卸载游戏并释放后端。平台解除 DOM 监听、尺寸观察和指针捕获，不删除画布。
