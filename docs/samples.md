# 示例导览

仓库提供十个桌面示例，涵盖从最小 2D 渲染、宿主驱动到 3D 场景叠加 HUD 的完整流程。HelloQuad 和 2048 另有独立 Android 入口。

| 示例 | 主要演示 | 资源方式 |
| --- | --- | --- |
| [Salix.Sample.HelloQuad](../samples/Salix.Sample.HelloQuad/RotatingQuadApplication.cs) | 纹理创建、等比视口、旋转四边形 | 程序内生成 8×8 棋盘格 |
| [Salix.Sample.Gameplay](../samples/Salix.Sample.Gameplay/MotionLab.cs) | 时间轴、缓动曲线对比、节拍与可逆滑动面板 | 纯色图形与位图字体，复制到 `Content/` |
| [Salix.Sample.Hosting](../samples/Salix.Sample.Hosting/HostingShowcase.cs) | 外部驱动、运行时帧率/VSync、暂停恢复、窗口控制 | 几何图形与位图字体，字体复制到 `Content/` |
| [Salix.Sample.PhysicsBench](../samples/Salix.Sample.PhysicsBench/PhysicsShowcase.cs) | 大量独立物体的固定步长模拟、批量绘制与性能 HUD | 几何图形与位图字体，字体复制到 `Content/` |
| [Salix.Sample.FlappyBird](../samples/Salix.Sample.FlappyBird/FlappyBirdGame.cs) | `Salix.EC` / `Salix.EC.2D`、固定步长、HUD 通道、`F12` 截图 | 图集和位图字体，复制到 `Content/` |
| [Salix.Sample.Skytrail](../samples/Salix.Sample.Skytrail/Trail.cs) | 平台跳跃、碰撞扫掠、语义输入、多 Pass Glow/Bloom 后处理 | 图集、字体、Canvas 着色器，复制到 `Content/` |
| [Salix.Sample.Text](../samples/Salix.Sample.Text/TextApplication.cs) | 逐字动画、打字机、裁剪填充、分色画笔、排版辅助线 | 位图字体，复制到 `Content/` |
| [Salix.Sample.Audio](../samples/Salix.Sample.Audio/RainMix.cs) | 流式雨声循环、随机水滴、洗牌脚步、总线与混音快照 | 音频片段和字体，复制到 `Content/` |
| [Salix.Sample.2048](../samples/Salix.Sample.2048/PuzzleGame.cs) | 共享游戏库、状态机、规则与表现分离、逻辑坐标命中 | 桌面宿主嵌入图集和多字号字体，Android 宿主打包到 APK Assets |
| [Salix.Sample.CraftGame](../samples/Salix.Sample.CraftGame/CraftGame.cs) | 低层图形 API 绘制 3D 天空与方块世界，叠加 `Canvas2D` HUD | 程序生成贴图，字体和着色器嵌入程序集 |

桌面示例均通过 `SalixDesktop.CreateBuilder()` 启动，支持 `SALIX_GRAPHICS`、`SALIX_HEADLESS=1` 和 `SALIX_SAMPLE_FRAMES`。FlappyBird、Skytrail 和 2048 默认打包为图集，可通过 `-p:SalixAssetProfile=dev` 切换为散图输出。

## HelloQuad

```powershell
dotnet run --project samples\Salix.Sample.HelloQuad
```

`OnLoad` 上传一张 8×8 sRGB 棋盘格纹理并创建 `Renderer2D`；`OnRender` 使用 `ViewportLayout.Fit` 将 1280×720 设计空间等比居中，在 `Canvas2D` 上绘制旋转四边形（负高度翻转纹理）。按 `F11` 请求切换窗口化与无边框全屏（需要平台支持），`V` 在垂直同步和 120 FPS 软件限帧之间切换，`Esc` 退出。

[Android 入口](../samples/Salix.Sample.HelloQuad.Android/MainActivity.cs) 通过 `SalixActivity` 运行同一份游戏代码，支持物理键盘 `V` 和 `Esc`，不接管系统返回键。见 [Android 宿主](guide/android.md#运行-helloquad)。

## Gameplay · Motion Lab

```powershell
dotnet run --project samples\Salix.Sample.Gameplay
```

`P` 暂停或恢复上方三条曲线共用的往返时间轴。下方左侧用 `Interval` 推进节拍，`Tween` 控制亮条高度。`Space` 或鼠标左键切换右侧滑动面板，滑动中再次操作可让 `Tween<Vector2>` 从当前位置沿原曲线折返。展开后由 `Countdown` 计时 3 秒自动收回。`Esc` 退出。详见[计时与缓动](modules/gameplay.md)。

## Hosting Lab

```powershell
dotnet run --project samples\Salix.Sample.Hosting
```

该示例不使用 `application.Run`，而是由 `Program` 驱动 `Start`、`Tick`、`Suspend`、`Resume` 和 `Dispose`。游戏通过 `Context` 修改运行时策略，画面内的面板显示快捷键、目标帧率、VSync、失焦策略、窗口模式和实际客户区尺寸。右侧的动画和两条进度条分别展示游戏时间与两种更新节奏。VSync 开启时，软件帧率上限仍可调整，但暂不生效。

| 操作 | 作用 |
| --- | --- |
| `V` | 切换 VSync |
| `T` | 循环切换 30 / 60 / 120 FPS 和关闭软件限帧 |
| `U` | 切换失焦策略：不处理 / 限帧 / 暂停循环 |
| `F11` | 在平台支持时请求切换窗口化与无边框全屏 |
| `R` | 在窗口化时循环请求三个客户区尺寸 |
| `P` | 由宿主暂停 1.5 秒后恢复同一会话 |
| `Esc` | 请求退出当前会话 |

## Physics Bench

```powershell
dotnet run -c Release --project samples\Salix.Sample.PhysicsBench -- --bodies 100000
```

默认运行 10,000 个物体，以 120 Hz 固定步长模拟重力和边界反弹。物体之间不碰撞；这是线性更新与批量绘制的压力演示，不是刚体求解器基准。左右方向键在 1,000 / 5,000 / 10,000 / 25,000 / 50,000 / 100,000 个物体间切换，同样可用 `--bodies` 指定启动档位。`R` 按固定种子重置，`Space` 暂停模拟，`D` 关闭或恢复物体绘制，`V` 切换 VSync，`Esc` 退出。默认关闭 VSync 与软件限帧。

HUD 约每半秒刷新：FPS 和帧间隔按实际经过时间计算（包含呈现等待）；模拟显示每个物理步的平均 CPU 耗时与实际步数每秒；绘制显示每帧 CPU 绘制和提交耗时，不包含 `Present`，也不是 GPU 执行时间。比较后端时使用相同窗口尺寸、物体档位和同步设置。

## Flappy Bird

```powershell
dotnet run --project samples\Salix.Sample.FlappyBird
```

`Space` 或鼠标左键振翅，撞击后按 `Space` 重开，`F12` 保存当前帧截图，`Esc` 退出。

- `FlappyBirdGame` 继承 `ECGame`，`FlightScene` 管理 `Ready` / `Playing` / `GameOver` 状态、计分与碰撞。
- `OnUpdate` 处理输入与退出；`OnFixedUpdate` 以 60 Hz 调用 `UpdateMembers` 推进 `PipeSpawner` 与实体。
- 同一 `Canvas2D` 先通过 `this.Draw2D(canvas)` 绘制默认通道，再通过 `this.Draw2D(canvas, Hud)` 叠加 HUD。
- `GameAssets` 使用 `Asset<string, T>` 集中声明资源键，`FlightArt` 在加载期解析 `Sprite` 与 `BitmapFont`。
- 地面与管道通过 `Canvas2D.Clipped` 配合循环绘制实现平铺。
- `ScreenshotWriter` 演示在 `OnRender` 末尾调用 `CaptureBackbuffer` 并写入 PNG。

## Skytrail

```powershell
dotnet run --project samples\Salix.Sample.Skytrail
```

从左下角出发，在 1920×1080 地图上收集九颗星星后触碰山顶旗帜。

- `A` / `D` 或左右方向键移动，`Space` / `W` / 上方向键跳跃。
- `C` 返回最近点亮的路标（掉落底部同样返回，保留已收集的星星与已打开的门）。
- `P` 暂停或继续，`R` 重开，`Esc` 退出。
- 薄桥可自下穿过，金色平台携带角色移动，绿色箭头踏板弹射，菱形踏板开门，红色裂纹平台踩踏后抖动并暂时塌落。

结构要点：

- `TrailControls` 使用 `Salix.Actions` 分离固定步操作与普通帧菜单操作；左右同时按下抵消，跳跃支持双键重触发与预输入缓冲。
- `Runner` 用局部 `Box2` 分轴扫掠 `SolidCollider`，脚底阴影通过向下 `Raycast<SolidCollider>` 查找支撑面；踏板、路标与终点通过 `Overlap<T>` 检测。
- `Trail` 先将世界写入 640×360 离屏目标，再将发光物体单独写入浮点 Glow 目标并执行水平/垂直高斯模糊，最后在输出 Pass 用自定义 `GlowMaterial` 合成，保持天空与 HUD 不受影响。

## Text

```powershell
dotnet run --project samples\Salix.Sample.Text
```

`Space` 暂停或继续，`R` 重播，`G` 切换排版辅助线（青色框为逻辑 `Size`，粉色框为 `InkBounds`，黄色线为基线，紫色点为 `EndOffset`），`Esc` 退出。

`TextShowcase` 在 960×500 设计空间内演示逐字动画标题、打字机（基于同一 `TextLayout` 控制显示字形数量）、`Clipped` 裁剪填充进度，以及 `TextPen` 跨颜色片段保留字偶距连续输出。

## Audio

```powershell
dotnet run --project samples\Salix.Sample.Audio
```

雨夜声景演示：点击画面按横向位置触发水滴，`A` / `D` 触发偏左/偏右脚步声，`↑` / `↓` 调整天气音量，`Space` 切换室内外混音快照，`P` 暂停或继续，`Esc` 退出。

`RainMix` 将流式 FLAC 雨声、压缩水滴和解码脚步挂载到不同总线；室内快照衰减天气和水滴，不影响脚步。设置 `SALIX_HEADLESS=1` 时切换为 `DummyAudioBackend` 无声模拟。

## 2048

```powershell
dotnet run --project samples\Salix.Sample.2048.Desktop
```

方向键或 `WASD` 滑动，`R` 重开，标题和结算面板支持鼠标点击或 `Enter` / `Space` 确认，`Esc` 退出。传入 `-- --font-license` 可输出内嵌字体许可证。

- `Board` 为纯规则模块，不依赖窗口、输入或图形接口。
- `PuzzleGame` 直接继承 `Game`，不依赖 `Salix.EC`。
- `GameView` 采用即时模式绘制 UI，绘制与点击命中共用同一组矩形；坐标通过 `ViewportLayout.Fit` 的 `TryToLogical` / `ToLogical` 换算。
- 字体通过 `variants` 烘焙六个字号，在默认 720×960 窗口下按 1:1 像素绘制。
- [桌面入口](../samples/Salix.Sample.2048.Desktop/Program.cs) 通过 `EmbeddedResourceBlobSource` 读取宿主程序集资源，[Android 入口](../samples/Salix.Sample.2048.Android/MainActivity.cs) 通过 `CreateAssetSource()` 读取 APK Assets。两个宿主都将源传给同一个 `PuzzleGame`，见 [Android 运行说明](guide/android.md#运行-2048)。

## CraftGame

```powershell
dotnet run --project samples\Salix.Sample.CraftGame
```

第一人称 48×48 方块世界，按 `Enter` 或点击 `Start` 进入。

| 操作 | 按键 |
| --- | --- |
| 移动 / 跳跃 / 视角 | `WASD` / `Space` / 鼠标移动 |
| 破坏 / 放置方块 | 鼠标左键 / 右键 |
| 选择草方块 / 泥土 / 原石 | `1` / `2` / `3` |
| 暂停 / 释放鼠标 | `Esc`（窗口失焦时自动暂停） |

在无法捕获鼠标指针的 X11 环境中，CraftGame 会自动切换为键盘视角（方向键转向，`Q` / `E` 破坏与放置），也可通过 `-- --keyboard-look` 或 `-- --mouse-look` 显式指定。传入 `-- --font-license` 可查看内嵌字体许可证。

绘制路径：先使用 `RenderingDevice` 的低层 DrawList 绘制天空盒（`TextureCube` 与无顶点数组的程序化全屏三角形）和 3D 方块网格（启用深度测试），`DrawListEnd()` 后使用 `frame.BeginPass(frame.Output, RenderPassOptions.Load)` 保留场景颜色，叠加 `Canvas2D` HUD。

## 新增示例

1. 在 `samples/` 下创建项目，引用 `Salix.Desktop` 和所需模块。
2. 在 `Program.cs` 中通过 `SalixDesktop.CreateBuilder()` 配置窗口和循环并调用 `application.Run(...)`。
3. 继承 `Game`，在 `OnLoad` 中创建资源并在 `OnUnload` 中逆序释放；使用 `ECGame` 时重写 `LoadScene` 与 `UnloadContent`。
4. 如需构建期资源，添加 `Assets/assets.salix.json` 并在项目文件中导入 `Salix.AssetPipeline.targets`。
5. 将项目加入 `Salix.slnx`。
6. 如需支持限帧退出，可读取 `SALIX_SAMPLE_FRAMES` 并在指定帧的 `OnRender` 中调用 `Exit()`。