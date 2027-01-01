# 音频

`Salix.Audio` 是独立的可选音频模块，不依赖宿主、窗口或场景。应用需同时引用后端：`Salix.Audio.MiniAudio`（设备播放与离线混音）或 `Salix.Audio.Dummy`（无声模拟），并自行管理 `AudioServer` 的生命周期。

## 加载与播放

在资源项目中声明 `audioClip` 后，通过 `ContentManager` 加载逻辑键（资源声明详见 [资源与素材构建](resources.md#支持的资源类型)）：

```csharp
using Salix.Audio;
using Salix.Audio.MiniAudio;
using Salix.IO;
using Salix.Resource;

var source = new FileSystemBlobSource(Path.Combine(AppContext.BaseDirectory, "Content"));
using var audio = new AudioServer(new MiniAudioBackend());
using var content = new ContentManager<string>(config => config.UseAudio(audio, source));

var click = content.Load<AudioClip>("ui/click");
var wind = content.Load<AudioClip>("ambient/cave/wind");

audio.Play(click);
AudioVoice ambience = audio.Play(wind, new()
{
    Loop = true,
    Volume = 0.6f,
    FadeIn = TimeSpan.FromSeconds(1)
});
```

在 `Game` 中使用时：

- 在 `OnLoad` 中创建并保存 `AudioServer` 与 `ContentManager`。
- 每帧在 `OnUpdate` 中调用一次 `audio.Update()`，回收已结束、完成淡出或读取失败的实例。`Update()` 不推进音频设备时钟；游戏暂停时若需静音或暂停声音，应显式暂停对应总线。
- 在 `OnUnload` 中先释放 `ContentManager`，再释放 `AudioServer`。

## 加载模式与所有权

资源声明中的 `loadMode` 决定运行时加载策略，三种模式均原样保留源编码数据（`.wav`、`.mp3`、`.flac`）：

| `loadMode` | 行为 | 适用场景 | 直接创建 API |
| --- | --- | --- | --- |
| `decoded`（默认） | 加载时解码为常驻 PCM | 高频短音效 | `audio.CreateDecodedClip(stream)` |
| `compressed` | 常驻编码数据，每个实例独立解码 | 体积较大、并发较少的声音 | `audio.CreateCompressedClip(stream)` |
| `streaming` | 播放时独立打开流并在后台分页解码 | BGM、环境音等长音频 | `audio.CreateStreamingClip(() => source.OpenRead("wind.flac"))` |

流式工厂每次须返回一条独立、可读、可定位且长度已知的流，允许被后台线程读取，所有权移交音频模块。卸载 `AudioClip` 会停止其全部播放实例并等待读取任务退出。

## 播放控制

`AudioVoice` 为值类型句柄，无需释放：

- 状态与控制：`IsValid`、`IsPlaying`、`IsPaused`、`Pause()`、`Resume()`、`Position`（`TimeSpan`）、`Pitch`（正数倍率）、`Pan`（`[-1, 1]`）、`Loop`。
- 音量：`Volume` 直接赋值立即生效；`SetVolume(target, duration)` 按音频时钟渐变。
- 停止：`Stop()` 立即停止并使句柄失效；`Stop(duration)` 淡出后结束（已暂停时直接停止）。对失效句柄调用 `Stop()` 无效，调用其他控制方法或属性会抛出 `ObjectDisposedException`。
- 流式音频运行中修改 `Loop` 仅影响后续解码，不影响已缓冲内容；需要从头连续循环应在 `Play` 时指定 `Loop = true`。

## `AudioCue` 随机与变化

使用 `AudioCue` 为同类音效配置片段选择与随机参数：

```csharp
var footsteps = new AudioCue
{
    Clips = [content.Load<AudioClip>("steps/1"), content.Load<AudioClip>("steps/2"), content.Load<AudioClip>("steps/3")],
    Selection = AudioSelection.Shuffle,
    PitchRange = (0.92f, 1.08f),
    VolumeRange = (0.8f, 1f)
};

var steps = audio.Master.CreateBus();
steps.MaxVoices = 2;
steps.Overflow = VoiceOverflow.StopOldest;
steps.Play(footsteps, new() { Volume = 0.5f, Pan = -0.65f });
```

`Random` 每次独立等概率抽取；`Shuffle` 按轮洗牌，片段互不相同且多于一个时跨轮不连续重复。音高与音量区间结果会与本次 `AudioPlayOptions` 相乘。`AudioCue` 仅借用片段，无需释放。

## 混音总线与快照

`audio.Play` 等价于 `audio.Master.Play`。总线支持树状层级，增益与暂停状态向下叠加：

```csharp
using var effects = audio.Master.CreateBus();
var gameplay = effects.CreateBus();
var ui = effects.CreateBus();
effects.Volume = 0.8f;

using var menuMix = audio.CreateSnapshot().SetGain(gameplay, 0.2f);
void OpenMenu() => menuMix.Activate(TimeSpan.FromMilliseconds(150));
void CloseMenu() => menuMix.Deactivate(TimeSpan.FromMilliseconds(250));
```

快照在目标总线上叠加临时增益而不修改用户音量，多个快照的增益相乘。`Paused`、`Muted` 和 `StopAll()` 作用于整棵子树。

## 并发上限

`audio.MaxVoices` 默认为 `128`（对应主总线），子总线默认不设限制。达到上限时按 `Overflow` 处理：

- `RejectNew`（默认）：拒绝新播放并返回无效句柄（不打开流）。
- `StopOldest`：替换最早启动的实例。
- `StopLowestPriority`：优先替换 `Priority` 最低者（数值越大优先级越高），同优先级替换最早者；新实例不会挤掉更高优先级的实例。

## 无声后端与离线混音

- `new DummyAudioBackend(clipLength)`：不访问音频设备也不解码，通过 `backend.Advance(elapsed)` 推进模拟时钟并配合 `audio.Update()` 回收，适用于测试与无头运行。
- `MiniAudioBackend.CreateOffline(sampleRate: 48000, channels: 2)`：不打开设备，通过 `backend.Mix(span)` 输出交错浮点采样并推进时钟。发布时需保留 `miniaudio` 原生库。

完整示例见 `samples/Salix.Sample.Audio`。