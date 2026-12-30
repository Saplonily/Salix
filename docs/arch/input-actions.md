# 语义输入 `Salix.Actions`

`Salix.Actions` 仅引用 `Salix`，公开类型位于 `Salix.Actions` 命名空间。宿主负责收集双窗口原始输入，应用显式推进 `InputActions`（EC 不隐式更新）。用法见 [输入与操作](../guide/input.md#语义输入salixactions)。

## 更新与求值细节

- `InputActions.Update` 清空上次事件列表，通过 `InputContext.InitialState` 同步各操作基准（不发事件，保留仍按住来源的激活顺序；基准中首次出现的按住输入统一使用序号 `0`）。
- 随后在本地状态副本上逐个 `Apply` 原始事件。仅当键鼠按钮状态实际变化时递增激活序号，并按注册顺序求值所有操作。`ActionEvent.SourceEventIndex` 记录原始事件列表下标，而非激活序号。
- 绑定配置与求值器均使用 `ImmutableArray<T>`。`SetBindings` 仅替换该操作的求值器，保留操作引用与其他操作；每个操作仅可注册一次。
- 组合绑定（`Any` / `Chord` / `Shortcut`）逐事件推进全部子节点，不短路跳过子状态更新。`ShortcutBinding` 验证主键按下前修饰键已就绪。
- `DirectionalAxis` 先决出反方向胜者并保留原激活顺序；多来源的 `AxisAction` / `StickAction` 按该顺序、力度、声明顺序选择或累加（松开覆盖键不刷新仍按住键的顺序）。
- `InputBuffer` 与 `InputRepeat` 独立于求值树，由调用方按选定时间步推进。