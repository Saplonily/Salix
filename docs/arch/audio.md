# 音频 `Salix.Audio`

`Salix.Audio` 仅引用 `Salix.Resource`，独立于 `SalixContext` 与图形后端。`Salix.Audio.MiniAudio` 与 `Salix.Audio.Dummy` 实现 `IAudioBackend`。用法见 [音频](../modules/audio.md)。

## 服务、句柄与 Cue

- `AudioServer` 管理片段所有权、播放句柄槽位（`VoiceSlot`）、总线树、并发准入与快照目标增益。
- 播放句柄 `AudioVoice` 引用可复用槽位与代数：回收时先使旧句柄失效，再释放后端实例，防止失效操作误作用到后续播放。
- 回收仅在调用线程的 `Update()` 中执行，不在混音线程执行游戏代码或释放资源。
- `AudioCue` 借用不可变片段列表，保存选取策略、参数区间与洗牌进度，不记录活跃实例。播放时先校验候选片段并按总线树预算准入，启动成功后才推进洗牌状态。

## MiniAudio 后端

`MiniAudioBackend` 基于 `Miniaudio-CS` `1.0.4`（配套原生 miniaudio `0.11.22`，绑定与原生库版本须一致）。引擎拥有原生资源管理器；引擎、声音节点与数据源位于地址稳定的原生内存中。

流式播放由引擎串行初始化，原生工作线程通过 `StreamVfs` 获取本次打开的流句柄，以流初始位置为相对起点。卸载或释放时先分离节点，等待原生读取任务退出，再释放句柄并关闭流。

`DummyAudioBackend` 不依赖原生库，仅通过模拟时长与手动 `Advance` 推进状态。