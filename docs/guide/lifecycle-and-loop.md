# 生命周期与循环

`SalixApplication` 负责驱动窗口、图形设备、输入与主循环，`IGameApplication` 通过六个回调接入各个阶段。

## 回调顺序

```text
OnLoad
主循环：
    拉取平台事件
    应用待处理的窗口缩放 -> OnResize
    OnFixedUpdate（0..N 次，仅启用固定步长时）
    OnUpdate（1 次）
    OnRender（1 次，客户区非零且循环未暂停时）
直至窗口关闭或调用 context.Exit()
OnUnload
释放图形后端、窗口、平台后端
```

固定更新默认关闭；需要固定频率模拟（如 60 Hz 物理）时，在构建阶段设置 `.ConfigureLoop(loop => loop.FixedUpdateRate = 60)`。启用后每帧可能执行多次或零次 `OnFixedUpdate`，`OnUpdate` 在正常运行帧中每帧执行一次。

窗口最小化，或失焦且 `UnfocusedMode` 为 `PauseLoop` 时，跳过固定更新、普通更新与渲染；客户区宽高为 `0` 时仅跳过渲染。同一帧内的多次缩放事件会合并，并在更新与渲染前触发一次 `OnResize`。

`context.Exit()` 与窗口关闭按钮（`Window.IsClosing`）只设置退出请求，不会中断当前回调，主循环会在下一轮开始时退出。

## `FrameTime`

| 字段 | 含义 |
| --- | --- |
| `DeltaSeconds` | 当前回调的步长：`OnFixedUpdate` 中为固定步长，`OnUpdate` 和 `OnRender` 中为真实帧间隔 |
| `TotalSeconds` | 主循环启动以来的累计时间；启用固定步长时按固定步推进 |
| `InterpolationAlpha` | 范围 `[0, 1]`，仅在 `OnRender` 中有效，表示距下一固定步的插值比例 |
| `FrameCount` | 已渲染的帧数（跳过渲染时不递增） |

固定步长常见结构：

```csharp
public void OnFixedUpdate(SalixContext context, in FrameTime frameTime)
{
    if (_state != GameState.Playing)
    {
        return;
    }

    UpdatePhysics((float)frameTime.DeltaSeconds);
}

public void OnRender(SalixContext context, in FrameTime frameTime)
{
    // 保持只读，可选用 frameTime.InterpolationAlpha 进行插值渲染
}
```

主循环通过 `MaximumFixedStepsPerFrame` 限制单帧固定步上限，达到上限后丢弃多余的累积时间，因此模拟逻辑应能适应单帧多步与零步两种情况。规则状态应仅在 `OnUpdate` 或 `OnFixedUpdate` 中推进，`OnRender` 保持只读。

## 窗口与循环配置

`WindowOptions`：

| 属性 | 默认值 | 说明 |
| --- | --- | --- |
| `Title` | `"Salix Application"` | 窗口标题 |
| `Width` / `Height` | `1280` / `720` | 客户区尺寸（物理像素，不含边框与标题栏） |
| `Resizable` | `true` | 是否允许调整大小 |
| `StartVisible` | `true` | `OnLoad` 返回后是否自动显示窗口 |
| `HighDpi` | `true` | 是否启用 DPI 感知 |

`LoopOptions`：

| 属性 | 默认值 | 说明 |
| --- | --- | --- |
| `FixedUpdateRate` | `0` | 固定更新频率（Hz）；`0` 表示关闭 `OnFixedUpdate` |
| `MaximumFixedStepsPerFrame` | `8` | 单帧固定步上限 |
| `TargetFrameRate` | `0` | 软件限帧；`0` 表示不限 |
| `MaximumDeltaTime` | `0.25` | 单帧最大时间间隔，避免断点恢复后的大跳变 |
| `UnfocusedMode` | `None` | 失焦行为：`None`、`CapFrameRate` 或 `PauseLoop` |
| `UnfocusedFrameRate` | `15` | 失焦限帧或暂停时的目标频率 |

`GraphicsOptions.VerticalSync` 默认为 `VerticalSyncMode.On`。仅在 `Off` 模式下软件限帧（`TargetFrameRate`）生效。`Adaptive` 在不支持的环境退回 `On`，细节见 [平台与后端](../modules/backends.md#后端约定差异)。

## 缩放与 DPI

`OnResize` 以及 `Window.ClientWidth` / `ClientHeight` 报告客户区物理像素，`Window.DpiScale` 报告显示器缩放比例（96 DPI 为 `1.0`）。框架不做自动逻辑坐标换算，由应用按设计分辨率处理。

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

仅区分标题、对局、胜利、结束等规则状态时，直接实现 `IGameApplication` 配合状态枚举即可（参考 `samples/Salix.Sample.2048`）。需要整组替换实体及其专属资源时，再考虑 `Salix.EC` 的场景切换。

## 资源释放顺序

`OnLoad` 按依赖顺序创建资源，`OnUnload` 按逆序释放：

- `TextureAtlas` 拥有其纹理，`BitmapFont` 拥有其图集，`RenderTarget2D` 拥有 `Color`。
- `IndexArray`、`Framebuffer`、`UniformSet` 仅借用输入资源，释放自身不会级联释放依赖对象。
- `Renderer2D` 不拥有传入的纹理、字体或离屏目标。
- 资源须存活至最后一个引用它的 DrawList 或 Pass 结束。

```csharp
public void OnUnload(SalixContext context)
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