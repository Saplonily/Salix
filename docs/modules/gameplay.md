# 计时与缓动

`Salix.Gameplay` 仅依赖 .NET。所有时间以 `float` 秒表示，由调用者显式推进。普通帧可以传入 `(float)frameTime.DeltaSeconds`，在 [EC](ec.md) 中可用 `context.DeltaTimeF`。只在选定的更新阶段推进一次，绘制时读取结果。参见 [Motion Lab 示例](../../samples/Games/Gameplay/Shared/MotionLab.cs)。

`Countdown`、`Interval`、`Timeline`、`Tween` 和 `Tween<T>` 都是可变结构体。请存入可写字段；赋值会复制播放状态，在 `readonly` 字段或按值返回的属性上调用更新方法只会修改副本。

## 倒计时和周期

```csharp
using Salix.Gameplay;

private Countdown _cooldown = new(0.3f);
private Interval _spawn = new(0.5f);

void Update(float dt)
{
    if (_cooldown.Update(dt)) EnableButton();

    int count = _spawn.Update(dt);
    for (int i = 0; i < count; i++) Spawn();
}
```

`Countdown` 构造后未启动。调用 `Start()` 按已有时长重新开始，或用 `Start(duration)` 指定时长并启动。`Update` 只在本次抵达终点时返回 `true`，之后 `IsCompleted` 保持为 `true`。`Stop()` 取消并复位，不报告完成。

`Interval` 构造后即可使用。`Update` 返回本次跨过的完整周期数并保留余量，例如周期 0.1 秒时一次推进 0.35 秒返回 3，余下约 0.05 秒。只需要每次更新至多触发一次时判断 `count > 0`。`Reset()` 清空当前周期进度。两种计时器都可查询 `Elapsed`、`Remaining` 和 `Progress`。

## 时间轴与播放方向

`Timeline` 的 `Duration` 是单程时长，`Position` 是当前采样位置（秒），`Progress` 是对应的归一化进度。可以用同一个进度驱动不同曲线：

```csharp
private Timeline _pulse = new(0.6f, PlaybackMode.PingPongLoop);

void Begin() => _pulse.Start();

void Update(float dt)
{
    _pulse.Update(dt);
    float t = _pulse.Progress;
    Scale = float.Lerp(0.8f, 1f, Ease.BackOut(t));
    Opacity = Ease.SineInOut(t);
}
```

| `PlaybackMode` | 正向采样进度 | 自然完成 |
| --- | --- | --- |
| `Once`（默认） | 0 → 1 | 一程 |
| `Loop` | 0 → 1，抵达边界立即回到 0 | 不完成 |
| `PingPong` | 0 → 1 → 0 | 两程 |
| `PingPongLoop` | 0 → 1 → 0，持续往返 | 不完成 |

- `Start()` 从整条路径的起点重新播放。`Start(reverse: true)` 从路径末尾重新倒放。往返路径的起点和末尾都采样为 0。
- `PlayForward()` / `PlayBackward()` 从当前位置按指定方向播放，也可从暂停中恢复；`Play(forward)` 可用布尔值选择方向（`true` 正向，`false` 反向）。重复指定同方向不会重启。有限路径已处于目标端点时不会重新播放。`IsReversed` 表示整条路径的播放方向，自动折返不改变它。
- `Pause()` 保持采样位置，`Resume()` 恢复原方向。`Stop()` 复位到起点。`Update` 仅在有限路径本次自然完成时返回 `true`，并保留终点采样值。

## 缓动与值插值

`Tween` 与 `Tween<T>` 都提供上述播放控制。`Progress` 是线性进度，`Eased` 是曲线结果，默认曲线为 `Ease.Linear`。`Tween<T>.Value` 将 `Eased` 用于起止值之间的插值。`SetRange(from, to)` 可在不改变播放进度的情况下替换起止值。

```csharp
private Tween<float> _slide = Tween.FromTo(-320f, 0f, 0.4f, Ease.SineInOut);

void Update(float dt, bool open)
{
    _slide.Play(open);
    _slide.Update(dt);
    X = _slide.Value;
}
```

`Tween.FromTo` 支持 `float`、`double`、`Vector2`、`Vector3`、`Vector4` 的线性插值和 `Quaternion` 的球面插值。其他类型可直接构造 `Tween<T>` 并传入 `Interpolator<T>`。倒放沿相同曲线回退，无需交换起止值。

`Ease` 提供 `Linear` 和 `Sine`、`Quad`、`Cubic`、`Quart`、`Quint`、`Expo`、`Circ`、`Back`、`Elastic`、`Bounce` 的 `In` / `Out` / `InOut` 变体。直接调用时传入 0 到 1 的进度，输出不裁剪，允许超调。`Ease.Reverse(f)` 返回 `t => 1 - f(1 - t)`，`Ease.Combine(a, b)` 将两条曲线分别映射到输入和输出的前后半段。组合时创建的委托适合保存后重复使用。

## 参数与默认状态

时长和周期必须为有限正数，步长必须为有限非负数。`default` 实例不会自行推进，进度为 0，`default(Tween<T>).Value` 为 `default(T)`。未配置时长时不能启动播放；空倒计时可用 `Start(duration)` 配置。`Interval.Update` 在周期数超过 `int` 范围时抛出 `OverflowException`。需要严格按帧触发的逻辑应使用帧计数而非浮点秒数。
