# 语义输入 `Salix.Actions`

`Salix.Actions` 仅引用 `Salix`，公开类型位于 `Salix.Actions` 命名空间。宿主负责收集双窗口原始输入，应用显式推进 `InputActions` 与 `PointerTracker`（EC 不隐式更新）。用法见 [输入与操作](../guide/input.md)。

## 指针归属

- `PointerTracker<TSlot>` 按捕获顺序保存槽位、接触 ID、指针、按钮和窗口内接触下标，不复制采样序列。非泛型 `PointerTracker` 以单一槽位复用同一实现。
- `Process` 的枚举器按 `PointerEvents` 顺序推进，每个 `Down` 对应 `PointerContacts.Started` 中的下一项。窗口开头按接触 ID 重新定位跨窗口的绑定，缺失时先交付 `LostPointer`。共用的鼠标移动按接触下标继续分发，因此中途 `Release` 不会跳过下一按钮。
- `PointerChange<TSlot>` 分别提供按下、已追踪采样与丢失视图。`PointerPress` 持有当前枚举步的有效性标识；只有本步内首次成功的捕获可以改变归属。`TrackedPointer` 只在终止采样时公开完整接触摘要。提前结束枚举会标记尚未交付的终止，下次处理时报告丢失。
- `InputContext.WindowIndex` 区分同一输入流的窗口。每条更新序列各用一个追踪器，处理后从本次输入视图读取活动接触。命中测试、手势和场景对象的生命周期由应用负责。

## 更新与求值细节

- `InputActions.Update` 清空上次事件列表，通过 `InputContext.InitialState` 同步各操作基准（不发事件，保留仍按住来源的激活顺序；基准中首次出现的按住输入统一使用序号 `0`）。
- 随后在本地状态副本上逐个 `Apply` 原始事件，键鼠按钮状态实际变化时按注册顺序求值所有操作。正常按下和松开递增激活序号；`MouseButtonCancel` 使用序号 `0` 同步状态，允许轴和摇杆报告值变化，不生成按钮边沿或激活快捷键。只有窗口起始步会清空计数并设置初值。`ActionEvent.SourceEventIndex` 记录原始事件列表下标，而非激活序号。
- 绑定配置与求值器均使用 `ImmutableArray<T>`。`SetBindings` 仅替换该操作的求值器，保留操作引用与其他操作；每个操作仅可注册一次。
- 组合绑定（`Any` / `Chord` / `Shortcut`）逐事件推进全部子节点，不短路跳过子状态更新。`ShortcutBinding` 验证主键按下前修饰键已就绪。
- `DirectionalAxis` 先决出反方向胜者并保留原激活顺序；多来源的 `AxisAction` / `StickAction` 按该顺序、力度、声明顺序选择或累加（松开覆盖键不刷新仍按住键的顺序）。
- `InputBuffer` 与 `InputRepeat` 独立于求值树，由调用方按选定时间步推进。