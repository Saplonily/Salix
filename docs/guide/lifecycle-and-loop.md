# 生命周期与循环

`Game` 描述游戏逻辑，`SalixApplication` 管理一次运行会话，包括窗口、图形设备、输入和帧处理。桌面应用通常调用 `app.Run(new MyGame())`；已有帧调度器或需要精确控制时间时，可以手动驱动同一套回调。

`Game` 的回调都是可选的 `protected virtual` 方法。`Context` 从 `OnLoad` 开始到 `OnUnload` 结束可用，期间可直接访问 `Window`、`RenderingDevice`、`Input`、`FrameInput` 与 `FixedInput`。在构造函数中或卸载后访问这些属性会抛出 `InvalidOperationException`。同一个游戏实例不能同时绑定到两个会话。

## 回调顺序

```text
OnLoad
每次未暂停的 Tick：
    拉取平台事件，检查关闭请求
    应用待处理的窗口缩放 -> OnResize
    处理投递到游戏线程的回调（窗口暂停时也执行）
    OnFixedUpdate（0..N 次，仅启用固定步长时）
    OnUpdate（1 次）
    OnRender → Present（客户区宽高均为正时）
直至窗口关闭、调用 Exit() 或驱动方结束会话
OnUnload
释放图形后端、窗口、平台后端
```

固定更新默认关闭；需要固定频率模拟（如 60 Hz 物理）时，在构建阶段设置 `.ConfigureLoop(loop => loop.FixedUpdateRate = 60)`。启用后每帧可能执行多次或零次 `OnFixedUpdate`，`OnUpdate` 在正常运行帧中每帧执行一次。

窗口最小化，或失焦且 `UnfocusedMode` 为 `PauseLoop` 时，跳过固定更新、普通更新与渲染；客户区宽高为 `0` 时仅跳过渲染。同一帧内的多次缩放事件会合并，并在更新与渲染前触发一次 `OnResize`。

事件泵检测到窗口关闭时，本帧不再更新或渲染。在游戏回调中调用 `Exit()` 不打断已开始的帧：例如在 `OnUpdate` 中退出，仍会完成本帧的绘制和呈现，当前 `Tick` 随即返回 `false`。

## 桌面与手动驱动

`Salix.Desktop` 提供 `Run` 扩展方法，负责启动会话、测量帧间隔、软件限帧，并在阻塞循环结束时释放会话。不要对同一会话混用 `Run` 和 `Start`。

手动驱动只需要核心库与选定的后端。下面用 Dummy 后端按 60 Hz 的步长推进至多 600 帧，不等待真实时间：

```csharp
using Salix;
using Salix.Graphics.Dummy;
using Salix.Platform.Dummy;

using SalixApplication app = SalixApplicationBuilder.Create()
    .UsePlatform(new DummyPlatformBackend())
    .UseGraphics(new DummyGraphicsBackend())
    .ConfigureLoop(loop => loop.FixedUpdateRate = 60)
    .Build();

app.Start(new MyGame());
for (int frame = 0; frame < 600; frame++)
{
    if (!app.Tick(1.0 / 60)) break;
}
```

`Start` 只加载一次，不执行首帧。`Tick(deltaSeconds)` 接收有限、非负的秒数，`0` 也可以处理事件、执行普通更新和绘制。`Tick` 不做软件限帧；手动驱动的桌面程序可以复用 `DesktopFramePacer`，在每次 `Tick` 后传入该帧开始时的 `Stopwatch.GetTimestamp()` 和 `FrameRateLimit`，会话结束时释放它。`FrameRateLimit` 为 `0` 时不等待；这是软件上限，不保证 GPU、驱动或显示系统能达到指定速率。

`Tick` 返回 `false` 或 `ExitRequested` 为真时停止调度，由驱动方调用 `Dispose`。宿主可以在 `Start` 后的帧间调用 `app.RequestExit()`，即使会话暂停也不需要先恢复。它和游戏的 `Exit()` 共享同一退出请求，重复调用不会卸载游戏。会话操作须在调用 `Start` 的线程上串行执行，不可从游戏回调中重入。启动或运行期间的回调异常会结束会话，宿主尝试完成清理后重抛原始异常。`Dispose` 可重复调用。

## 异步操作与游戏线程

在 `Game` 回调中使用普通的 `await` 等待 `Task` 时，默认会捕获当前会话的 `SynchronizationContext`。操作已经完成时，代码可以直接继续执行；需要异步返回游戏线程时，`Tick` 会在处理窗口事件和缩放后、固定更新前执行排队的回调。每次只处理一批，执行期间新投递的工作留到下次。窗口最小化或失焦暂停更新时仍处理队列；显式 `Suspend()` 期间要等到恢复后的 `Tick`。

例如，在游戏回调中调用下面的方法，即使玩家名称由后台任务提供，修改窗口标题的代码也会在游戏线程执行：

```csharp
private async Task UpdateTitleAsync(Task<string> playerName)
{
    string name = await playerName.WaitAsync(Context.SessionCancellationToken);
    Window.Title = name;
}
```

生命周期回调本身是同步的，框架不会等待游戏启动的任务。游戏应观察任务的异常，不要在游戏线程用 `.Wait()` 或 `.Result` 阻塞等待。`Task.Run` 中的代码和使用 `ConfigureAwait(false)` 后的代码没有游戏线程保证。需要显式投递时，可在游戏回调中保存 `SynchronizationContext.Current`，或由宿主在 `Start` 后取得 `app.SynchronizationContext`，从其他线程调用 `Post`。`Send` 只允许在游戏线程同步调用。宿主在回调外保留自己的同步上下文。

`Context.SessionCancellationToken` 在会话开始清理时、`OnUnload` 之前取消。暂停和请求退出本身不取消令牌。会话结束时不会等待后台任务，未执行和迟到的投递都会被丢弃，依赖它们的 `await` 可能不再恢复。必须完成的保存应在请求退出前完成，不要依赖卸载后的续体或 `finally`。

## 暂停与恢复

- `Suspend()` 清空两个输入窗口的按住状态和瞬时输入，调用 `OnSuspend()`，但不卸载资源。`Context.IsSuspended` 在 `OnSuspend()` 中为真，在 `OnResume()` 中为假。暂停时 `Tick` 不拉取事件、不推进时间，也不渲染；没有退出请求时仍返回 `true`。
- `Resume()` 调用 `OnResume()`，保留原来的游戏实例、模拟时间、帧号与未满一个固定步的累积时间。重复暂停或重复恢复不重复触发回调。
- 驱动方在恢复时重置计时基准，只传入恢复后的实际帧间隔。核心会完整处理传入的首帧步长，仍受 `MaximumDeltaTime` 限制。
- 最小化或失焦导致的 `IsWindowPaused` 不触发上述回调。此时会话仍在运行（`IsRunning`），需继续调用 `Tick` 以处理窗口事件。

## `FrameTime`

| 字段 | 含义 |
| --- | --- |
| `DeltaSeconds` | 当前回调的步长：`OnFixedUpdate` 中为固定步长，`OnUpdate` 和 `OnRender` 中为经 `MaximumDeltaTime` 限制的帧间隔 |
| `TotalSeconds` | 累计模拟时间；固定更新读到步进前的时间，普通更新与绘制读到本帧所有固定步完成后的时间。关闭固定步长时按帧间隔推进 |
| `InterpolationAlpha` | 普通更新与绘制时尚未满一步的累积时间占固定步长的比例，可用于渲染插值；固定更新中或关闭固定步长时为 `0` |
| `FrameCount` | 已渲染的帧数（跳过渲染时不递增） |

`Context.LastFrameWorkSeconds` 是最近一次已呈现帧从帧开始到完成绘制的耗时，包含事件处理、更新和渲染提交，不含 `Present` 和驱动方限帧等待。它不是 GPU 耗时；首帧呈现前为 `0`，跳过渲染的帧不会覆盖该值。

固定步长常见结构：

```csharp
protected override void OnFixedUpdate(in FrameTime frameTime)
{
    if (_state != GameState.Playing)
    {
        return;
    }

    UpdatePhysics((float)frameTime.DeltaSeconds);
}

protected override void OnRender(in FrameTime frameTime)
{
    // 保持只读，可选用 frameTime.InterpolationAlpha 进行插值渲染
}
```

`MaximumFixedStepsPerFrame` 限制单帧的固定步数，达到上限后丢弃多余的整步，保留不足一步的余量。规则状态应仅在 `OnUpdate` 或 `OnFixedUpdate` 中推进，`OnRender` 保持只读。

## 窗口与循环配置

`Build()` 对窗口、图形和循环选项取快照。之后修改构建器或配置回调中保留的选项对象，不影响已构建的会话。

`WindowOptions`：

| 属性 | 默认值 | 说明 |
| --- | --- | --- |
| `Title` | `"Salix Application"` | 窗口标题 |
| `Width` / `Height` | `1280` / `720` | 客户区尺寸（物理像素，不含边框与标题栏） |
| `Mode` | `Windowed` | 启动偏好：窗口化或 `BorderlessFullscreen`（无边框全屏），平台不支持时可忽略 |
| `Resizable` | `true` | 是否允许调整大小 |
| `StartVisible` | `true` | `OnLoad` 返回后是否自动显示窗口 |
| `HighDpi` | `true` | 是否启用 DPI 感知 |

`LoopOptions`：

| 属性 | 默认值 | 说明 |
| --- | --- | --- |
| `FixedUpdateRate` | `0` | 固定更新频率（Hz），须为有限非负数；`0` 表示关闭 `OnFixedUpdate` |
| `MaximumFixedStepsPerFrame` | `8` | 单帧固定步上限 |
| `TargetFrameRate` | `0` | 软件限帧；`0` 表示不限 |
| `MaximumDeltaTime` | `0.25` | 单帧最大时间间隔，避免断点恢复后的大跳变 |
| `UnfocusedMode` | `None` | 失焦行为：`None`、`CapFrameRate` 或 `PauseLoop` |
| `UnfocusedFrameRate` | `15` | 失焦且使用 `CapFrameRate` 时的目标频率 |

`GraphicsOptions.VerticalSync` 默认为 `VerticalSyncMode.On`。仅在 `Off` 模式下软件限帧（`TargetFrameRate`）生效。`Adaptive` 在不支持的环境退回 `On`，细节见 [平台与后端](../modules/backends.md#后端约定差异)。

## 运行时控制

游戏通过 `Context` 设置帧率、垂直同步和失焦策略。写入后可以立即读到请求值；每次运行帧开始时统一采用最新设置，因此在 `OnUpdate` 中切换垂直同步不会改变当前帧的呈现和限帧。`OnLoad` 中的设置从首帧生效。

```csharp
Context.VerticalSync = VerticalSyncMode.Off;
Context.TargetFrameRate = 144;
Context.UnfocusedMode = UnfocusedThrottleMode.CapFrameRate;
Context.UnfocusedFrameRate = 15;
```

`TargetFrameRate` 必须是有限非负数，`UnfocusedFrameRate` 必须是有限正数。启用垂直同步会暂停软件限帧，但保留两个目标值。`Context.FixedUpdateRate` 只读，显示设置不改变模拟频率。

通过 `Window.Title` 修改标题，`Window.Resize(width, height)` 请求正数像素尺寸。使用 `CanChangeMode` 决定是否提供模式切换选项，无需判断操作系统：

```csharp
Window.Title = "Salix";
if (Window.CanChangeMode && FrameInput.IsKeyPressed(KeyCode.F11))
{
    WindowMode next = Window.Mode == WindowMode.Windowed
        ? WindowMode.BorderlessFullscreen
        : WindowMode.Windowed;
    Window.TrySetMode(next);
}
```

`TrySetMode` 返回 `false` 表示请求未被接受；返回 `true` 也不保证已完成切换。显示当前状态应读取 `Window.Mode` 和实际客户区尺寸。无边框全屏不改变显示器分辨率，全屏期间忽略尺寸请求。退出时恢复窗口化布局，具体行为见[平台与后端](../modules/backends.md#窗口模式)。

## 缩放与 DPI

`OnResize` 以及 `Window.ClientWidth` / `ClientHeight` 报告客户区物理像素，`Window.DpiScale` 报告显示器缩放比例（96 DPI 为 `1.0`）。框架不做自动逻辑坐标换算，由应用按设计分辨率处理。

`Window.SafeArea` 是客户区内适合放置 UI 的物理像素矩形，默认覆盖整个客户区。[Android 安全区域](android.md#安全区域) 避开系统栏和屏幕缺口。它可以在窗口尺寸不变时单独变化，缓存布局时应同时检查该矩形。宽高非正时没有可用的 UI 区域。

使用 `Salix.Rendering` 的 [设计分辨率布局](../modules/rendering-2d.md#固定设计分辨率) 时，命中测试与渲染应共用相同的 `ViewportLayout` 参数。鼠标坐标本身已是客户区物理像素，无需再乘除 `DpiScale`：

```csharp
if (width > 0 && height > 0 && input.IsMouseButtonPressed(MouseButton.Left))
{
    var layout = ViewportLayout.Fit(480, 720, width, height);
    if (layout.TryToLogical(input.MousePosition, out Vector2 point))
    {
        HandleClick(point);
    }
}
```

- `TryToLogical`：在留边或区域外返回 `false`，适合按钮点击。
- `ToLogical`：不限制范围，适合越界拖拽。
- `ToTarget`：将设计坐标反向映射回目标像素。

上述方法不依赖活动的 `RenderPass`，也不包含应用自行叠加的相机变换。

## 状态机与场景

仅区分标题、对局、胜利、结束等规则状态时，直接继承 `Game` 配合状态枚举即可（参考 `samples/Games/2048/Shared`）。需要整组替换实体及其专属资源时，再考虑 [ECGame 的场景切换](../modules/ec.md)。

## 资源释放顺序

`OnLoad` 按依赖顺序创建资源，`OnUnload` 按逆序释放：

- `TextureAtlas` 拥有其纹理，`BitmapFont` 拥有其图集，`RenderTarget2D` 拥有 `Color`。
- `IndexArray`、`Framebuffer`、`UniformSet` 仅借用输入资源，释放自身不会级联释放依赖对象。
- `Renderer2D` 不拥有传入的纹理、字体或离屏目标。
- 资源须存活至最后一个引用它的 DrawList 或 Pass 结束。

```csharp
protected override void OnUnload()
{
    _renderer?.Dispose();
    foreach (BitmapFont font in _fonts.Values)
    {
        font.Dispose();
    }

    _fonts.Clear();
    _atlas?.Dispose();
}
```

`OnUnload` 在窗口与图形后端销毁前执行；即使 `OnLoad` 抛出异常也会调用，因此推荐使用 `?.Dispose()`。