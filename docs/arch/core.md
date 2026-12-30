# 核心库 `Salix`

## 文件地图

| 路径 | 职责 |
| --- | --- |
| `Hosting/SalixApplication.cs` | 启停流程、主循环、`IPlatformEventSink` 实现、逆序释放 |
| `Hosting/SalixApplicationBuilder.cs` | 流式配置与后端实例校验 |
| `Hosting/SalixContext.cs` | 聚合 `Window`、`RenderingDevice`、`Input`、`FrameInput`、`FixedInput`、`DiscardPendingFixedInput()`、`ExitRequested`、`Exit()` |
| `Hosting/WindowOptions.cs`、`GraphicsOptions.cs`、`LoopOptions.cs` | 配置类型 |
| `Hosting/FrameTime.cs` | 时间信息 |
| `Hosting/IGameApplication.cs` | 六个生命周期回调 |
| `Hosting/TimerResolution.cs` | Windows `timeBeginPeriod(1)` 租约 |
| `Backends/` | `IPlatformBackend`、`IPlatformEventSink`、`IPlatformWindow`、`IOpenGLPlatformContext`、`IGraphicsBackend` |
| `Graphics/IRenderingDeviceBackend.cs`、`RenderingDevice.cs` | 设备 SPI 与无状态门面 |
| `Graphics/ResourceId.cs`、`GraphicsResource.cs` 及各资源/描述文件 | 句柄、枚举、强类型包装类 |
| `Primitives/VertexPositionTextureColor.cs` | 32 字节共享二维顶点及属性描述 |
| `Input/` | `KeyCode`、`MouseButton`、`Input`、`InputState`、`InputContext`、`InputEvent`、`InputEventCollection` |
| `SR.cs`、`Properties/Resources.resx` | 强类型异常文本 |

## 帧循环

`SalixApplication.RunMainLoop` 执行流程：

```text
fixedDeltaTime = FixedUpdateRate > 0 ? 1 / FixedUpdateRate : 0
accumulator = 0; totalTime = 0; frameCount = 0
lastTicks = Stopwatch.GetTimestamp()

loop:
  1. frameInput.ResetTransientState()      // 仅清空帧窗口瞬时状态
  2. platform.PumpEvents(this)             // 非阻塞
  3. window.IsClosing || context.ExitRequested -> 退出
  4. 存在挂起 resize -> graphics.ResizeBackbuffer(w, h) -> app.OnResize(context, w, h)
  5. deltaTime = clamp((now - lastTicks) / Frequency, 0, MaximumDeltaTime)
  6. 最小化，或失焦且 UnfocusedMode == PauseLoop -> 清空固定窗口瞬时输入，Sleep(16)，continue
  7. FixedUpdate：accumulator += deltaTime；每满一个 fixedDeltaTime 调用一次 OnFixedUpdate
     （最多 MaximumFixedStepsPerFrame 次），每次返回后清固定窗口瞬时输入并推进 totalTime；
     触顶后 accumulator %= fixedDeltaTime 丢弃多余累积
     （FixedUpdateRate == 0 时改为 totalTime += deltaTime）
  8. interpolationAlpha = fixedDeltaTime > 0 ? accumulator / fixedDeltaTime : 0
  9. OnUpdate(context, new FrameTime(deltaTime, totalTime, alpha, frameCount))
 10. 客户区宽高 > 0 -> OnRender(...) -> graphics.Present(VerticalSync) -> frameCount++
 11. 若 VerticalSync == Off 且有效限帧 > 0 -> WaitUntil(lastTicks + Frequency / limit)
```

`WaitUntil` 采用混合精度：剩余时间大于 `2 ms` 时调用 `Thread.Sleep((int)(remaining - 1.5))`，最后 `2 ms` 使用 `Thread.SpinWait(1)`。跳过渲染时 `frameCount` 不递增。

## 双输入窗口

`SalixApplication` 将同一批平台事件按序递交给两个独立的 `Input` 实例：

- `FrameInput`（与 `context.Input` 同源）：在每次 `PumpEvents` 前执行 `ResetTransientState()`，同一帧各回调共享该状态。
- `FixedInput`：在每次 `OnFixedUpdate` 返回后或调用 `DiscardPendingFixedInput()` 时重置。固定更新禁用时不创建，`FixedInput` 返回 `InputContext.Empty`。

重置清除按下、抬起、位移、滚轮、文本和事件序列，保留按住状态与指针位置，并将当前按住状态保存为 `InitialState`。失焦时两个窗口同时清空按住状态、边沿和事件，不合成释放事件；固定窗口在失焦、最小化和暂停循环期间同样丢弃瞬时输入。

`InputState.Apply` 由宿主与 `Salix.Actions` 共用，侧键与通用修饰键（`Shift`/`Control`/`Alt`）在同一步合并。`InputContext.Transformed` 复合 `Matrix3x2`，在查询和枚举时按需映射位置与位移向量（值类型枚举器，无副本分配），滚轮不受影响。

`KeyCode` 数值沿用 Win32 虚拟键码，Linux 后端将 X11 物理键码映射至同一枚举。

## 共享顶点 `VertexPositionTextureColor`

`readonly record struct`，依次存放 `Vector2 Position`（偏移 `0`）、`Vector2 TextureCoordinate`（偏移 `8`）、`Vector4 Color`（偏移 `16`），`Stride` 为 `32` 字节。`Format` 公开 `POSITION0` / `TEXCOORD0` / `COLOR0`。核心层仅定义内存布局，不规定坐标空间与投影；该 ABI 由 `tests/Salix.Tests/VertexPositionTextureColorTests.cs` 固定。

## `RenderingDevice` 与资源包装类

`RenderingDevice` 为无状态门面：资源构造函数直接调用 `IRenderingDeviceBackend`，绑定与组合阶段由设备校验归属并提取 `ResourceId`；`BoundUniform` 在进入 SPI 时转换为 `BackendUniform`。

`VertexFormat` 与 `FramebufferFormat` 在构造时复制数组，按内容判等并缓存哈希，与设备和尺寸无关。`DrawListDrawIndexed` 的 `firstIndex` 相对 `IndexArray` 起点按元素计数，后端校验区间后加上数组字节偏移。

`GraphicsResource.Dispose()` 先将句柄置为无效，再调用后端释放，具备幂等性。

## 异常文本（SR）

每个程序集包含一份 `Properties/Resources.resx` 与静态类 `SR`，资源基名须为 `{RootNamespace}.Properties.Resources`。不得为 `.resx` 手动设置 `LogicalName`，否则会丢失 SDK 默认生成的 `.resources` 后缀，导致运行时抛出 `MissingManifestResourceException`。

新增异常文本时，在 `.resx` 添加 `<data name="Key">`，在 `SR.cs` 添加同名访问器，调用点直接使用 `SR.Key(...)`。

## 扩展与测试

- 新增资源包装类：继承 `GraphicsResource`，经由 `RenderingDevice` / `IRenderingDeviceBackend` 实现。
- 新增平台能力（如剪贴板、光标形状）：扩展 `IPlatformWindow.GetFeature<TFeature>()`，使用直接接口转换。
- 测试宿主行为：复用 `tests/Salix.Tests/TestDoubles` 中的 fake 后端与 `HostHarness`，不在生产代码中加入测试钩子。