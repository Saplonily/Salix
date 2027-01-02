# 核心库 `Salix`

## 文件地图

| 路径 | 职责 |
| --- | --- |
| `Hosting/SalixApplication.cs` | 单次会话、单帧执行、暂停恢复、`IPlatformEventSink` 实现、逆序释放 |
| `Hosting/GameSynchronizationContext.cs` | 会话线程归属、同步上下文作用域、跨线程投递与分批执行 |
| `Hosting/SalixApplicationBuilder.cs` | 流式配置与后端实例校验 |
| `Hosting/SalixContext.cs` | 聚合 `Window`、`RenderingDevice`、`Input`、`FrameInput`、`FixedInput`、`DiscardPendingFixedInput()`、`ExitRequested`、`Exit()` |
| `Hosting/WindowOptions.cs`、`GraphicsOptions.cs`、`LoopOptions.cs` | 配置类型 |
| `Hosting/FrameTime.cs` | 时间信息 |
| `Hosting/Game.cs` | 宿主绑定的运行上下文与可选生命周期回调 |
| `src/Hosts/Salix.Desktop/SalixDesktop.Run.cs`、`DesktopFramePacer.cs`、`TimerResolution.cs` | 桌面阻塞驱动、软件限帧和 Windows 计时器租约 |
| `Backends/` | `IPlatformBackend`、`IPlatformEventSink`、`IPlatformWindow`、`IOpenGLPlatformContext`、`IOpenGLESPlatformContext`、`IGraphicsBackend` |
| `Graphics/IRenderingDeviceBackend.cs`、`RenderingDevice.cs` | 设备 SPI 与无状态门面 |
| `Graphics/ResourceId.cs`、`GraphicsResource.cs` 及各资源/描述文件 | 句柄、枚举、强类型包装类 |
| `Primitives/VertexPositionTextureColor.cs` | 32 字节共享二维顶点及属性描述 |
| `Input/` | `KeyCode`、`MouseButton`、`TouchTool`、`Input`、`InputState`、`InputContext`、`InputEvent`、`PointerEvent`、`PointerContact` 及集合视图 |
| `SR.cs`、`Properties/Resources.resx` | 强类型异常文本 |

## 帧循环

`SalixApplication.Start(game)` 绑定游戏线程，初始化后端，在 `OnLoad` 前绑定 `SalixContext`。固定步长、累积时间、模拟时间和已呈现帧数保存在会话中。`Tick`、`Suspend`、`Resume` 与 `Dispose` 在同一线程串行调用，不允许从回调重入。`Game` 只暴露受保护的虚回调，宿主通过内部非虚入口调用它们，卸载时在 `finally` 中解除绑定。

`Tick(deltaSeconds)` 接收驱动方提供的有限非负步长，执行顺序如下：

```text
 1. 已请求退出 → false；会话暂停 → true
 2. frameInput.ResetTransientState() → platform.PumpEvents(this)
 3. 窗口关闭或游戏请求退出 → false
 4. 最后一次有效缩放 → graphics.ResizeBackbuffer(w, h) → game.OnResize(w, h)
 5. GameSynchronizationContext.DispatchPending() → 按投递顺序处理当前批次
 6. IsWindowPaused → 清空固定窗口瞬时输入并跳过本帧更新与绘制
 7. deltaTime = min(deltaSeconds, MaximumDeltaTime)
 8. 启用固定步：accumulator += deltaTime；每满一步调用 OnFixedUpdate，
    每次返回后清固定窗口瞬时输入并推进 totalTime；达到 MaximumFixedStepsPerFrame
    后用 accumulator %= fixedDeltaTime 丢弃多余整步。否则 totalTime += deltaTime
 9. alpha = fixedDeltaTime > 0 ? accumulator / fixedDeltaTime : 0
10. game.OnUpdate(time)
11. 客户区宽高均为正 → game.OnRender(time) → graphics.Present(VerticalSync) → frameCount++
12. 返回 !ExitRequested
```

`Suspend` 清空两个输入窗口的按住状态和瞬时输入并调用 `OnSuspend`。`Resume` 调用 `OnResume`，不重置固定步余量；驱动器负责排除后台时间。最小化或失焦触发的 `PauseLoop` 只暂停更新和绘制，仍需继续泵送事件。

`Salix.Desktop` 的 `Run` 扩展方法调用 `Start`，用 `Stopwatch` 测量相邻帧起点的间隔并调用 `Tick`，结束时释放会话。窗口暂停时休眠 `16 ms`；否则通过 `DesktopFramePacer` 按 `FrameRateLimit` 等待。该类复用 Windows 高精度计时器租约，按帧起点计算截止时间，将睡眠与短时自旋结合。计时和等待均不进入核心库。

## 游戏线程调度

`Start` 在调用线程创建每个会话独有的 `GameSynchronizationContext`。`SalixApplication` 在游戏回调和队列处理期间安装该上下文，离开作用域时恢复宿主上下文。`Post` 只入队；游戏线程在锁内交换两批工作，在锁外执行回调，避免反复投递阻塞当前帧。`Send` 仅支持游戏线程上的同步调用，不能让其他线程等待游戏帧。

投递回调直接抛出的异常与更新异常走同一清理路径。`Shutdown` 在 `OnUnload` 前取消 `SalixContext.SessionCancellationToken`，即使取消回调抛出异常也继续卸载和释放后端。关闭的上下文清空队列并忽略后续投递，不将工作转移到线程池或其他会话。使用限制见[异步操作与游戏线程](../guide/lifecycle-and-loop.md#异步操作与游戏线程)。

## 运行时配置与控制

`Build` 复制三个选项对象。`Hosting/FramePacing.cs` 集中校验初始与运行时的目标帧率、失焦帧率、垂直同步与失焦行为。`SalixContext` 保存游戏请求值；每个运行帧在事件泵之前按值复制到会话，失焦暂停判断、`Present` 和驱动器读取的 `FrameRateLimit` 使用同一帧配置。模拟步长、累积时间与固定输入窗口不随显示策略重置。

`SalixApplication.RequestExit()` 在帧间通过游戏的 `Exit()` 提交退出请求，暂停时同样有效，不直接销毁资源。游戏从 `Context.IsSuspended` 读取会话暂停状态，窗口最小化或失焦不修改该状态。

## 双输入窗口

`SalixApplication` 将同一批平台事件按序递交给两个独立的 `Input` 实例：

- `FrameInput`（与 `context.Input` 同源）：在每次 `PumpEvents` 前执行 `ResetTransientState()`，同一帧各回调共享该状态。
- `FixedInput`：在每次 `OnFixedUpdate` 返回后或调用 `DiscardPendingFixedInput()` 时重置。固定更新禁用时不创建，`FixedInput` 返回 `InputContext.Empty`。

重置清除按下、抬起、位移、滚轮、文本和事件序列，保留按住状态与指针位置，并将当前按住状态保存为 `InitialState`。失焦时两个窗口同时清空按住状态、边沿和事件，不合成释放事件；固定窗口在失焦、最小化和暂停循环期间同样丢弃瞬时输入。

`IPlatformEventSink` 的输入回调接受可选的 `timestampSeconds`，基准为 `Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency`。缺省时在分发前取一次接收时间。事件泵返回后两个窗口共享一次时钟采样；事件不按时间戳重排。`InputEvent` 用 `Kind` 区分共用整数载荷的键码、鼠标按钮、字符和触点 ID。

`InputState.Apply` 由宿主与 `Salix.Actions` 共用，只处理键鼠按钮，侧键与通用修饰键（`Shift`/`Control`/`Alt`）在同一步合并。`MouseButtonCancel` 清除按钮按住状态，不生成原始松开边沿。`PointerEvents` 用原始事件下标投影指针采样，多键共用一次鼠标移动。`InputContext.Transformed` 复合 `Matrix3x2`，在查询时用当前矩阵映射位置与位移，滚轮不受影响。

`SalixApplication.DispatchInput` 在两次 `Apply` 之前为按下分配会话内唯一的 `PointerContactId`。各窗口的 `PointerContactBuffer` 按开始顺序保存接触，按活动和结束顺序分别索引。`FirstStarted` 标识本窗口新增接触的起始位置，`Started` 视图与 `PointerEvents` 中的 `Down` 一一对应。一次接触按触点 ID 或鼠标按钮匹配采样，起止下标各自对应本窗口的原始事件。切换窗口时只保留活动接触，清除起始事件下标与窗口位移。失焦和挂起清空全部接触，之后到达的无对应触点的移动与结束事件会被丢弃。

`KeyCode` 数值沿用 Win32 虚拟键码，Linux 后端将 X11 物理键码映射至同一枚举。

## 共享顶点 `VertexPositionTextureColor`

`readonly record struct`，依次存放 `Vector2 Position`（偏移 `0`）、`Vector2 TextureCoordinate`（偏移 `8`）、四个 `float` 的 `Color`（偏移 `16`），`Stride` 为 `32` 字节。`Format` 将三项属性分别绑定到输入位置 `0`、`1`、`2`。核心层不规定坐标空间与投影；该 ABI 由 `tests/Salix.Tests/VertexPositionTextureColorTests.cs` 固定。

## `RenderingDevice` 与资源包装类

`RenderingDevice` 为无状态门面：资源构造函数直接调用 `IRenderingDeviceBackend`，绑定与组合阶段由设备校验归属并提取 `ResourceId`；`BoundUniform` 在进入 SPI 时转换为 `BackendUniform`。

`ShaderProgram` 是设备管理的最小着色器资源。`ShaderProgramCode` 同时借用目标格式的顶点和片元源码、Uniform 块及组合采样器绑定表。`ShaderProgram` 按 `GraphicsCapabilities.ShaderFormat` 校验格式后调用 `ShaderProgramCreate`，后端自行复制创建返回后仍需使用的数据。Dummy 不限定格式。

`IRenderingDeviceBackend.Capabilities` 提供设备初始化时确定的 `GraphicsCapabilities`，不持有原生资源。`RenderingDevice.GetTextureSupport` 先按设备上限检查描述的尺寸、形状、mip 链和附件用途，再由后端查询格式与采样数组合。不支持时返回 `default(TextureSupport)`，不尝试分配纹理或选择替代格式。Dummy 使用固定的虚拟设备能力，不探测宿主 GPU。

`VertexFormat` 与 `FramebufferFormat` 在构造时复制数组，按内容判等并缓存哈希，与设备和尺寸无关。`DrawListDrawIndexed` 的 `firstIndex` 相对 `IndexArray` 起点按元素计数，后端校验区间后加上数组字节偏移。

`GraphicsResource.Dispose()` 先将句柄置为无效，再调用后端释放，具备幂等性。

## 异常文本（SR）

每个程序集包含一份 `Properties/Resources.resx` 与静态类 `SR`，资源基名须为 `{RootNamespace}.Properties.Resources`。不得为 `.resx` 手动设置 `LogicalName`，否则会丢失 SDK 默认生成的 `.resources` 后缀，导致运行时抛出 `MissingManifestResourceException`。

新增异常文本时，在 `.resx` 添加 `<data name="Key">`，在 `SR.cs` 添加同名访问器，调用点直接使用 `SR.Key(...)`。

## 扩展与测试

- 新增资源包装类：继承 `GraphicsResource`，经由 `RenderingDevice` / `IRenderingDeviceBackend` 实现。
- 新增平台能力（如剪贴板、光标形状）：扩展 `IPlatformWindow.GetFeature<TFeature>()`，使用直接接口转换。
- 测试宿主行为：复用 `tests/Salix.Tests/TestDoubles` 中的 fake 后端与 `HostHarness`，不在生产代码中加入测试钩子。