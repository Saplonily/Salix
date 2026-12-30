# 输入与操作

Salix 的输入分为两层：核心库提供原始键鼠状态、滚轮、文本和事件流；可选的 `Salix.Actions` 在此之上提供按键到语义操作的绑定、组合键、冲突仲裁、缓冲与连发。

## 原始输入：`FrameInput` 与 `FixedInput`

`SalixContext` 暴露三个输入入口：

- `context.Input`：原始逐帧 `Input`，同一帧内各回调看到同一状态。
- `context.FrameInput`：本帧的 `InputContext` 只读视图（等价于 `new InputContext(context.Input)`），适合在 `OnUpdate` 中处理菜单、快捷键与文本。
- `context.FixedInput`：自上一次固定更新结束（或显式丢弃）以来的 `InputContext` 只读视图，适合 `OnFixedUpdate`。

启用固定步长后，单帧可能执行零次或多次 `OnFixedUpdate`。若直接读取逐帧 `Input`，零步帧会丢失瞬时输入，多步帧会重复触发同一边沿。`FixedInput` 将瞬时输入（按下、抬起、位移、滚轮、文本和事件）保留至下一固定步，多步帧中仅第一步收到该批输入；每步结束保留按住状态与指针位置。关闭固定更新时，`FixedInput` 返回空视图。

同一场景内的输入交接（例如以空格关闭暂停菜单，而游戏内空格用于跳跃）可在恢复游戏时调用：

```csharp
context.DiscardPendingFixedInput();
```

该调用立即清除 `FixedInput` 中截至此刻的瞬时输入，保留按住状态、指针位置及完整的 `FrameInput`，不影响后续到达的输入。

`InputContext` 是实时只读视图，不应缓存为历史快照。`InputContext.Empty` 与 `default(InputContext)` 均表示空输入。

### 常用查询

| API | 含义 |
| --- | --- |
| `IsKeyDown(KeyCode)` | 当前是否按住 |
| `IsKeyPressed(KeyCode)` | 当前窗口内是否发生过按下（按下后立即抬起亦算） |
| `IsKeyReleased(KeyCode)` | 当前窗口内是否发生过抬起 |
| `IsMouseButtonDown/Pressed/Released(MouseButton)` | 鼠标按钮对应的按住、按下、抬起 |
| `MousePosition` | 指针位置，客户区左上角为原点，单位为物理像素 |
| `MouseDelta` | 绝对指针坐标变化量 |
| `RelativeMouseDelta` | 捕获鼠标时累积的相对位移 |
| `MouseWheelDelta` | 滚轮累积量 |
| `TextCharacters` | 输入的 UTF-32 码位 |

行为说明：

- 按下与抬起基于事件流记录，不会因高频点击而丢失。
- 通用修饰键 `Shift` / `Control` / `Alt` 在任一侧键按下时为按住状态。
- `KeyCode` 数值沿用 Win32 虚拟键码，Linux 后端映射至同一枚举。
- 输入不会自动消费；多个系统查询同一按键都会收到相同结果。
- 窗口失焦时清空按住状态与边沿，不合成抬起事件；失焦、最小化或暂停循环期间，未交付给固定步的瞬时输入会被丢弃。

实现第一人称视角时，可在窗口聚焦时调用 `context.Window.SetCursorCaptured(true)` 隐藏并捕获指针，通过 `RelativeMouseDelta` 旋转镜头；进入菜单时调用 `SetCursorCaptured(false)` 释放指针。失焦会自动解除捕获且重新聚焦后不自动恢复，可通过 `Window.IsCursorCaptured` 查询当前状态。

### 逐事件读取与坐标变换

同一窗口内发生多次点击时，`IsMouseButtonPressed` 仅表示至少按下一次，`MousePosition` 为最新位置。需要逐条处理时可遍历 `Events`（值类型枚举器，无托管堆分配）：

```csharp
InputContext local = context.FrameInput.Transformed(Matrix3x2.CreateTranslation(-panelOrigin));
foreach (InputEvent item in local.Events)
{
    if (item.Kind == InputEventKind.MouseButton && item.Button == MouseButton.Left && item.IsDown)
    {
        HandleClick(item.Position);
    }
}
```

`Transformed(matrix)` 按调用顺序复合矩阵，变换 `MousePosition` 与事件的 `Position`，并将线性部分应用于 `MouseDelta`、`RelativeMouseDelta` 与移动事件的 `Delta`；滚轮、按键与文本不变。

`InputEvent.Kind` 包括 `Key`、`MouseButton`、`MouseMove`、`MouseMoveRelative`、`MouseWheel` 和 `TextInput`。键盘自动重复会发出 `IsRepeat = true` 的事件，但不会使已按住的键再次触发 `IsKeyPressed`。

若需判断事件发生瞬间的按住状态，可从 `InitialState` 获取窗口起始状态副本并按序调用 `Apply`：

```csharp
InputState state = context.FrameInput.InitialState;
foreach (InputEvent item in context.FrameInput.Events)
{
    state.Apply(item);
    if (item.Kind == InputEventKind.MouseButton && item.IsDown && state.IsKeyDown(KeyCode.Shift))
    {
        ExtendSelection(item.Position);
    }
}
```

## 语义输入：`Salix.Actions`

引用 `Salix.Actions` 后，可将键鼠绑定为动作对象，使逻辑层只读取操作结果。指针位置、相对位移、滚轮和文本仍从原始 `InputContext` 读取。

### 定义与更新

```csharp
using Salix;
using Salix.Actions;

public sealed class PlayerControls : InputActions
{
    public ButtonAction Jump { get; }
    public AxisAction Move { get; }
    public StickAction Aim { get; }

    public PlayerControls()
    {
        Jump = Add(new ButtonAction(KeyCode.Space, MouseButton.Left));

        var horizontal = new DirectionalAxis
        {
            Negative = [new AnyBinding(KeyCode.A, KeyCode.Left)],
            Positive = [new AnyBinding(KeyCode.D, KeyCode.Right)],
            Overlap = OverlapBehavior.TakeNewer
        };

        Move = Add(new AxisAction(horizontal));
        Aim = Add(new StickAction(new DirectionalStick(horizontal,
            new DirectionalAxis(KeyCode.W, KeyCode.S))));
    }
}
```

每条更新序列维护一个 `InputActions` 实例：普通帧调用 `controls.Update(context.FrameInput)`，固定步调用 `controls.Update(context.FixedInput)`。同一窗口内调用一次 `Update` 即可多次读取。`Update` 不消费原始事件，也不自动调度游戏逻辑。

使用 `Salix.EC` 时，`UpdateContext.Input` 已对应当前阶段的输入窗口，在调度成员前先调用 `controls.Update(context.Input)` 即可（示例见 `samples/Salix.Sample.Skytrail`）。

### 按钮与组合键

`KeyCode` 和 `MouseButton` 可直接作为 `ButtonBinding` 使用；多个操作可绑定同一按键。

```csharp
var controls = new InputActions();
var chord = controls.Add(new ButtonAction(new ChordBinding(KeyCode.Shift, MouseButton.Left)));
var save = controls.Add(new ButtonAction(new ShortcutBinding(KeyCode.Control, KeyCode.S)));
var horizontal = new DirectionalAxis(KeyCode.A, KeyCode.D);
var left = controls.Add(new ButtonAction(new ThresholdBinding(horizontal, -0.5f)));
```

- `AnyBinding`：任一子按钮按住即有效，组内切换按键不中断。
- `ChordBinding`：全部子按钮同时按住有效，不限按下顺序。
- `ShortcutBinding`：最后一个按钮为主键，须先按住全部修饰键再按下主键才触发；任一必需键松开即结束。
- `ThresholdBinding`：将轴映射为按钮。正阈值判断 `>= 阈值`，负阈值判断 `<= 阈值`，绝对值范围 `(0, 1]`，默认 `0.5`。

`ButtonAction.Behavior` 控制 `PressCount` 与 `ReleaseCount` 的触发规则：

| `ButtonBehavior` | 按下计数 | 松开计数 |
| --- | --- | --- |
| `Combined`（默认） | 从无到有 | 从有到无 |
| `Independent` | 每个直接绑定按下 | 每个直接绑定松开 |
| `Retrigger` | 每个直接绑定按下 | 从有到无 |

`Pressed` 与 `Released` 分别表示本次更新内是否至少发生过一次对应变化，两者可同时为 `true`。

### 方向冲突与多来源仲裁

`DirectionalAxis` 的 `Overlap` 决定正负同时有效时的结果：`CancelOut`（默认）返回 `0`，`TakeOlder` 取最早按住者，`TakeNewer` 取最近按住者；无法区分先后时负方向优先。

每个直接绑定独立参与竞争：依次按下 A、D、左方向键并保持按住，当 `Overlap = TakeNewer` 且 `Negative = [KeyCode.A, KeyCode.Left]` 时结果为左；若将二者合并进 `AnyBinding(KeyCode.A, KeyCode.Left)`，按下 A 时该组已激活，后续按下左方向键不会刷新激活顺序，结果仍为右。

`AxisAction` 与 `StickAction` 支持多个来源，由 `Resolution` 控制合并规则：`LastActive`（默认）、`Strongest`、`FirstActive` 或 `Sum`，平局按声明顺序决定。

- `AxisAction.Value` 限制在 `[-1, 1]`，`Direction` 按 `Threshold`（默认 `0.5`）返回 `-1` / `0` / `1`，同时提供 `PressedNegative` 与 `PressedPositive`。
- `StickAction.Scope` 默认为 `StickResolution.Whole`（整体选源），`PerAxis` 按 X/Y 分别选源；`ClampMagnitude` 默认将长度大于 1 的向量截为单位长度。
- `PreviousValue` / `PreviousDirection` 表示窗口起始值，`Value` / `Direction` 表示结束值；窗口内的中间变化见 `Events`。

### 有序事件、改键、缓冲与连发

`controls.Events` 在下一次 `Update` 前有效，按原始事件顺序排列（同一原始事件触发多个操作时按 `Add` 顺序）：

```csharp
foreach (ActionEvent item in controls.Events)
{
    if (item.Action == move)
    {
        HandleDirectionChange(item.AxisValue);
    }
}
```

调用 `SetBindings(...)` 可替换全部绑定（无参表示清空），保留原操作实例，于下一次 `Update` 生效。若改键界面在普通帧运行且需避免选键事件进入固定步，可在交接时调用 `DiscardPendingFixedInput()`。

`InputBuffer` 与 `InputRepeat` 独立于操作对象，由角色或菜单按自身时间步持有和消费：

```csharp
private readonly InputBuffer _jump = new(0.1f);
private readonly InputRepeat _next = new(initialDelay: 0.4f, interval: 0.08f);

private void UpdateControls(PlayerControls controls, float deltaTime)
{
    _jump.Update(controls.Jump.Pressed, deltaTime);
    if (CanJump && _jump.Consume())
    {
        Jump();
    }

    if (_next.Update(controls.Move.Direction > 0, deltaTime))
    {
        SelectNext();
    }
}
```

`InputBuffer` 仅保留一次请求，重复按下刷新有效期，`Consume()` 成功时清空。`InputRepeat` 接收按住状态，首次按下立即返回 `true`，随后按 `initialDelay` 与 `interval` 周期触发，每次更新最多返回一次 `true`。