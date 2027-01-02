# Salix 文档

初次使用 Salix 建议按以下顺序阅读：

1. [快速上手](guide/getting-started.md)：配置项目、启动宿主、编写第一个 `Game`。
2. [生命周期与循环](guide/lifecycle-and-loop.md)：桌面与手动驱动、暂停恢复、固定步长、窗口缩放与资源释放。
3. [输入与操作](guide/input.md)：`FrameInput` / `FixedInput`、事件流、坐标变换与 `Salix.Actions`。
4. 按实际需求查阅对应的模块文档。

常用构建、测试与发布命令见 [构建与运行](build-and-run.md)，示例说明见 [示例导览](samples.md)。

## 使用指南

| 文档 | 内容 |
| --- | --- |
| [快速上手](guide/getting-started.md) | 环境要求、项目引用、最小宿主、第一个 2D 画面 |
| [生命周期与循环](guide/lifecycle-and-loop.md) | 回调顺序、`FrameTime`、窗口与循环配置、DPI、资源释放顺序 |
| [Android 宿主](guide/android.md) | 运行 HelloQuad、`SalixActivity`、嵌入游戏视图、暂停恢复与输入 |
| [浏览器宿主](guide/browser.md) | 使用 .NET 11 和 WebGL 2 在 Canvas 上绘制、处理页面可见性与输入 |
| [输入与操作](guide/input.md) | `InputContext`、`FrameInput` / `FixedInput`、事件流、坐标变换、`Salix.Actions` |
| [构建与运行](build-and-run.md) | 构建、运行示例、环境变量、截图、测试、裁剪与 Native AOT 发布 |
| [示例导览](samples.md) | 各示例的功能定位、操作方式与代码结构 |
| [常见问题](troubleshooting.md) | 常见报错与行为问题的排查表 |

## 模块文档

Salix 按职责拆分为多个可选程序集，应用只需引用用到的模块：

| 文档 | 程序集 | 职责 |
| --- | --- | --- |
| [2D 绘制与字体](modules/rendering-2d.md) | `Salix.Rendering` | `Renderer2D`、`Canvas2D`、纯色图形、精灵、设计分辨率、离屏目标、位图字体、材质与后处理 |
| [资源与素材构建](modules/resources.md) | `Salix.IO`、`Salix.Resource`、`Salix.Resource.Graphics`、`Salix.AssetPipeline` | `ContentManager`、Blob 源、[可写存储](modules/resources.md#可写存储)、加载器、资源声明与 MSBuild 集成 |
| [计时与缓动](modules/gameplay.md) | `Salix.Gameplay` | 倒计时、周期、时间轴、缓动曲线、值插值与定向播放 |
| [场景与实体组件](modules/ec.md) | `Salix.EC`、`Salix.EC.2D` | `ECGame`、`Scene`、实体与组件、调度、查询、二维绘制通道 |
| [二维碰撞](modules/collision-2d.md) | `Salix.Collision2D`、`Salix.EC.2D` | 几何图元、相交与重叠、穿透、扫掠、射线、`Collider2D` 与场景查询 |
| [音频](modules/audio.md) | `Salix.Audio`、`Salix.Audio.MiniAudio`、`Salix.Audio.Dummy` | 片段加载策略、播放控制、`AudioCue`、混音总线、快照、并发上限 |
| [低层图形 API](modules/graphics.md) | `Salix`（`RenderingDevice` 等） | 资源包装类、DrawList、顶点布局、Uniform 绑定、离屏 MSAA、模板测试 |
| [平台与后端](modules/backends.md) | `Salix.Desktop`、`Salix.Platform.*`、`Salix.Graphics.*` | 后端选择、跨后端差异、平台能力与扩展方式 |

## 架构文档

需要修改框架源码、了解后端实现或核对内部不变量时，请参阅 [架构文档](arch/README.md)。