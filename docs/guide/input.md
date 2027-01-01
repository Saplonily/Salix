# 输入与操作

Salix 的输入分为两层：核心库提供原始键鼠状态、多点触摸、滚轮、文本和事件流；可选的 `Salix.Actions` 提供[指针追踪](#指针追踪pointertracker)、按键到语义操作的绑定、组合键、冲突仲裁、缓冲与连发。

## 原始输入：`FrameInput` 与 `FixedInput`

`Game` 可直接访问三个输入入口，也可通过 `Context` 将它们传给其他对象：

- `Input`：原始逐帧 `Input`，同一帧内各回调看到同一状态。
- `FrameInput`：本帧的 `InputContext` 只读视图（等价于 `new InputContext(Input)`），适合在 `OnUpdate` 中处理菜单、快捷键与文本。
- `FixedInput`：自上一次固定更新结束（或显式丢弃）以来的 `InputContext` 只读视图，适合 `OnFixedUpdate`。

启用固定步长后，单帧可能执行零次或多次 `OnFixedUpdate`。若直接读取逐帧 `Input`，零步帧会丢失瞬时输入，多步帧会重复触发同一边沿。`FixedInput` 将瞬时输入（按下、抬起、位移、滚轮、文本和事件）保留至下一固定步，多步帧中仅第一步收到该批输入；每步结束保留按住状态与指针位置。关闭固定更新时，`FixedInput` 返回空视图。

同一场景内的输入交接（例如以空格关闭暂停菜单，而游戏内空格用于跳跃）可在恢复游戏时调用：

```csharp
DiscardPendingFixedInput();
```

该调用立即清除 `FixedInput` 中截至此刻的瞬时输入，保留按住状态、指针位置及完整的 `FrameInput`，不影响后续到达的输入。

`InputContext` 是实时只读视图，不应缓存为历史快照。`WindowIndex` 在清除瞬时输入时递增，只能在同一输入流内比较；变换坐标不改变它。`InputContext.Empty` 与 `default(InputContext)` 均表示空输入，`WindowIndex` 为 `0`。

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
| `PointerEvents` | 按交付顺序读取鼠标和触摸的逐次采样 |
| `PointerContacts` | 枚举当前窗口内的接触，或用 `TryGet(id, out contact)` 查询一次按压 |
| `TimestampSeconds` | 本次事件泵结束时的输入时钟读数，单位为秒 |

行为说明：

- 按下与抬起基于事件流记录，不会因高频点击而丢失。
- 通用修饰键 `Shift` / `Control` / `Alt` 在任一侧键按下时为按住状态。
- `KeyCode` 数值沿用 Win32 虚拟键码，Linux 后端映射至同一枚举。
- 输入不会自动消费；多个系统查询同一按键都会收到相同结果。
- 窗口失焦时清空按住状态与边沿，不合成抬起事件；失焦、最小化或暂停循环期间，未交付给固定步的瞬时输入会被丢弃。

实现第一人称视角时，可在窗口聚焦时调用 `Window.SetCursorCaptured(true)` 隐藏并捕获指针，通过 `RelativeMouseDelta` 旋转镜头；进入菜单时调用 `SetCursorCaptured(false)` 释放指针。失焦会自动解除捕获且重新聚焦后不自动恢复，可通过 `Window.IsCursorCaptured` 查询当前状态。

### 逐事件读取与坐标变换

同一窗口内发生多次点击时，`IsMouseButtonPressed` 仅表示至少按下一次，`MousePosition` 为最新位置。需要逐条处理时可遍历 `Events`（值类型枚举器，无托管堆分配）：

```csharp
InputContext local = FrameInput.Transformed(Matrix3x2.CreateTranslation(-panelOrigin));
foreach (InputEvent item in local.Events)
{
    if (item.Kind == InputEventKind.MouseButton && item.Button == MouseButton.Left && item.IsDown)
    {
        HandleClick(item.Position);
    }
}
```

`Transformed(matrix)` 按调用顺序复合矩阵，变换 `MousePosition` 与事件的 `Position`，并将线性部分应用于 `MouseDelta`、`RelativeMouseDelta` 与移动事件的 `Delta`；滚轮、按键与文本不变。

`InputEvent.Kind` 包括 `Key`、`MouseButton`、`MouseButtonCancel`、`MouseMove`、`MouseMoveRelative`、`MouseWheel`、`TextInput` 和[触摸事件](#多点触摸)。只读取与事件类型对应的字段。键盘自动重复会发出 `IsRepeat = true` 的事件，但不会使已按住的键再次触发 `IsKeyPressed`。

`InputEvent.TimestampSeconds` 表示事件采样时间；后端没有原生时间时采用接收时间。它与 `InputContext.TimestampSeconds` 使用同一单调时钟，起点不指定，不是 `FrameTime.TotalSeconds`，不受帧间隔截断和固定步调度影响。同一事件在两个窗口和变换视图中的时间相同。多个采样可以同一时刻发生，批量交付的采样也可能早于先收到的事件；按 `Events` 顺序处理，不按时间戳重排。计算速度前检查时间差是否为正。

若需判断事件发生瞬间的按住状态，可从 `InitialState` 获取窗口起始状态副本并按序调用 `Apply`：

```csharp
InputState state = FrameInput.InitialState;
foreach (InputEvent item in FrameInput.Events)
{
    state.Apply(item);
    if (item.Kind == InputEventKind.MouseButton && item.IsDown && state.IsKeyDown(KeyCode.Shift))
    {
        ExtendSelection(item.Position);
    }
}
```

### 指针接触：按下、移动与结束

一次接触（`PointerContact`）是一次手指或笔接触，或一个鼠标按钮从按下到松开、取消的过程。处理按钮、滑动和拖拽时直接读 `PointerContacts`，不需要从按下事件开始自行累计位置和时长。

```csharp
InputContext input = FrameInput.Transformed(viewport.InverseTransform);
foreach (var contact in input.PointerContacts.Active)
    DrawContact(contact.Position, contact.DurationSeconds);

foreach (var contact in input.PointerContacts.Ended)
{
    if (!contact.Released || contact.Button is not (null or MouseButton.Left)) continue;
    if (button.Contains(contact.StartPosition) && button.Contains(contact.Position))
        Activate();
}
```

- `PointerContacts` 按按下顺序列出仍在进行或本窗口内结束的每次接触。`Started` 按按下顺序列出本窗口内开始的接触，包括已经结束的；`Active` 仅含仍按住的接触；`Ended` 按结束顺序列出 `Released` 或 `Canceled` 的接触。各视图均可按下标访问或直接 `foreach` 遍历。
- `Started` 表示本窗口内开始，独立于 `State`。快速点按可同时满足 `Started` 和 `Released`，同一窗口内的多次点按分别保留。`StartEventIndex` 和 `EndEventIndex` 指向原始 `Events`，对应边沿不在本窗口时为 `null`。
- `Pointer` 标识指针。所有鼠标按钮共用一个 `Pointer`，各自的 `Button` 和接触 `Id` 不同。触摸的 `Button` 为 `null`，`Pointer.Id` 等于原始 `TouchId`，结束后可复用。
- 跨帧跟踪一次按压请保存 `contact.Id`（`PointerContactId`）。它在同一运行会话内唯一，逐帧与固定窗口共享。`PointerContacts.TryGet(id, out var contact)` 在结束所在窗口仍可查询，之后返回 `false`。若只接受当前场景发起的操作，应在 `Started` 时选定 ID，离开场景时放弃它。
- `StartPosition` 和 `Position` 是起点与当前位置或终点。`Delta` 是本窗口内的净位移，包含抬起时的移动；`Displacement` 从按下位置算起，`Distance` 是它的长度。`Transformed` 用当前变换映射起点和终点，不保存按下时的摄像机变换。
- `DurationSeconds` 从 `StartTimestampSeconds` 算起，活动时按输入窗口的时钟推进，静止时也会增长。结束后 `TimestampSeconds` 固定为结束采样时间。时长不会为负。

固定步结束或 `DiscardPendingFixedInput()` 清除固定窗口的结束记录、`Started` 和 `Delta`，保留活动接触、起点与开始时间。失焦或挂起清空接触与事件，不合成松开或取消；若正在跟踪的 ID 消失，应放弃操作。点击与单指滑动见 [2048](../../samples/Salix.Sample.2048/PuzzleControls.cs)。

### 指针事件：逐次采样

绘画或分析轨迹时使用 `PointerEvents`，它按交付顺序提供 `Down`、`Move`、`Up` 和 `Cancel`。每个 `EventIndex` 对应同一窗口的原始 `Events` 下标。鼠标悬停产生 `Move`，但不创建接触；同时按住多个按钮时一次移动只有一条采样。滚轮、捕获模式的相对位移和非指针事件只出现在原始事件流中。

```csharp
foreach (var sample in FrameInput.PointerEvents)
{
    if (sample.Kind is PointerEventKind.Move or PointerEventKind.Up && sample.Delta != Vector2.Zero)
        DrawSegment(sample.Position - sample.Delta, sample.Position);
}
```

`Cancel` 放弃交互，不应触发点击或提交拖拽。Win32 按钮捕获被意外夺走时，受影响的按钮产生 `MouseButtonCancel`，清除按住状态，不触发 `IsMouseButtonReleased`。可在 [Pointer Lab](../samples.md#pointers--pointer-lab) 的 `Ink` 页对照逐次采样与逐帧位移，在 `Timeline` 页比较两个输入窗口。

### 多点触摸

用 `contact.Pointer.IsTouch` 或 `contact.Pointer.IsMouse` 区分设备，也可对 `PointerEvents` 使用相同条件。`Tool` 区分 `Finger`、`Stylus`、`Eraser` 和 `Unknown`，鼠标的 `Tool` 为 `null`。`Pressure` 是可选的设备读数；`null` 不等于零，数值可能超过 `1`，不同设备的读数不一定可比。

原始 `Events` 保留 `TouchDown`、`TouchMove`、`TouchUp` 和 `TouchCancel`，可与键鼠事件按顺序一起处理。移动和抬起的 `Delta` 相对同一触点的上一采样，取消保留最后已知位置、工具和压力。触摸不改变鼠标状态。

## 指针追踪：`PointerTracker`

只关心按下与松开的位置时，直接读 `PointerContacts`；需要包括悬停在内的全部采样时，读 `PointerEvents`。若要在按下时选定操作对象，随后持续接收它的采样，使用 `Salix.Actions` 中的 `PointerTracker<TSlot>`。它独立于 `InputActions`，不消费原始输入，也不负责命中测试。

例如左半屏控制摇杆，右半屏按住蓄力。跨过中线不会移交控制，同一个窗口内松开后可以再次按下：

```csharp
private enum Control { Stick, Charge }
private readonly PointerTracker<Control> _controls = new();

private void UpdateControls(InputContext input, float width)
{
    foreach (var change in _controls.Process(input))
    {
        if (change.TryGetPress(out var press))
        {
            if (press.Button is null or MouseButton.Left)
                press.TryCapture(press.Position.X < width / 2 ? Control.Stick : Control.Charge);
        }
        else if (change.TryGetTracked(out var pointer) && pointer.Slot == Control.Charge && pointer.Released)
        {
            Fire(pointer.DurationSeconds);
        }
    }

    Movement = _controls.TryGetActive(Control.Stick, out var stick)
        ? stick.Displacement / 52 : Vector2.Zero;
}
```

`Process` 按交付顺序逐条推进。先处理的拖动、放下或删除可以影响同一窗口内下一次按下的命中结果。三种变化分别通过以下方法读取：

- `TryGetPress`：真实按下。只有当前 `PointerPress<TSlot>` 能调用 `TryCapture(slot)`。槽位已占用时返回 `false`，可尝试其他槽位；成功后不再产生额外事件。跳过按压后，即使槽位空出，仍按住的指针也不会自动接管。
- `TryGetTracked`：已接纳的 `Moved`、`Released` 或 `Canceled`。`Slot` 是目标，`Position`、`Delta`、`Displacement` 与 `DurationSeconds` 对应当前采样。`Sample` 保留原始指针采样；多个鼠标按钮各自被接纳时，同一次移动按捕获顺序分别送达，`Button` 标识各自的按钮。仅在松开或取消时，`TryGetEnded` 才返回包含整个窗口位移的接触摘要。取消不应提交操作。
- `TryGetLost`：输入清空、错过结束等原因使归属丢失。先于新按压报告，只携带 `Slot` 和 `ContactId`，不伪造坐标或时间。拖拽等操作应撤销，例如 `if (change.TryGetLost(out var lost)) CancelDrag(lost.Slot);`。

每次更新都遍历一次 `Process`，即使没有移动。逐帧与固定步分别持有追踪器。遍历中 `IsOccupied(slot)` 和 `Count` 反映当前归属；遍历后用 `TryGetActive` 或 `foreach (var (slot, contact) in tracker.Active)` 读取窗口结束时的活动接触。先用 `input.Transformed(...)` 选择坐标系，跨帧的起点也按本次变换映射。

`Release(slot)` 可在遍历中立即解除单个归属，返回是否解除成功；`Reset()` 在遍历外放弃全部归属。两者都不生成事件。提前 `break` 会跳过余下按压，保留仍活动的归属，并在下次处理时对错过结束的归属报告丢失。同一追踪器不能嵌套遍历或重复处理同一窗口；使用过期或已经成功捕获的按压再次捕获会抛出 `InvalidOperationException`。

只有一个操作时使用非泛型 `PointerTracker`，调用 `press.TryCapture()`、`TryGetActive(out var contact)` 和 `Release()`，见 [Gestures](../../samples/Salix.Sample.Pointers/GesturesPage.cs)。[Ink](../../samples/Salix.Sample.Pointers/InkPage.cs) 用 `PointerId` 让每个指针独立绘画；[2048](../../samples/Salix.Sample.2048/PuzzleControls.cs) 用 `PointerType` 让触摸与鼠标各有一个槽位。不同追踪器互不排斥，竞争同一次按压的对象应共用追踪器。槽位默认按值比较；以实体实例为目标时可传入 `ReferenceEqualityComparer.Instance`，见 [EC Playground](../../samples/Salix.Sample.Pointers/PlaygroundPage.cs)。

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

每条更新序列维护一个 `InputActions` 实例：普通帧调用 `controls.Update(FrameInput)`，固定步调用 `controls.Update(FixedInput)`。同一窗口内调用一次 `Update` 即可多次读取。`Update` 不消费原始事件，也不自动调度游戏逻辑。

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

鼠标按钮被取消时，操作会重新计算 `Down`，但取消本身不产生按下或松开事件，也不清除本窗口内已有的计数。持续行为应依据 `Down`，例如按住时蓄力，仅在 `Released` 时施放。若取消使被覆盖的方向重新生效，轴和摇杆仍报告 `ValueChanged`，但不触发方向按下、阈值按钮边沿或快捷键。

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