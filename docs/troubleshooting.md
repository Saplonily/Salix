# 常见问题排查

按症状列出常见原因与处理方式。

## 资源与生命周期

| 症状 | 原因 | 处理 |
| --- | --- | --- |
| 绘制时抛 `ObjectDisposedException` | 资源在 DrawList 或 Pass 结束前被释放 | 确保纹理、图集、字体和离屏目标存活至所属 Pass 结束 |
| 释放图集或离屏目标后引用失效 | 手动释放了借用的 `Color` 或图集内部纹理 | 由所有者释放：`TextureAtlas` 拥有纹理，`BitmapFont` 拥有图集，`RenderTarget2D` 拥有 `Color` |
| `OnUnload` 抛 `NullReferenceException` | `OnLoad` 中途抛出异常，`OnUnload` 仍会执行 | 资源字段允许为 `null`，卸载时使用 `?.Dispose()` |
| 纹理颜色偏亮或偏暗 | 颜色贴图使用了 `Unorm`，或数据贴图使用了 `Srgb` | 颜色贴图用 `R8G8B8A8Srgb`，数据贴图用 `R8G8B8A8Unorm` |
| 透明边缘发黑或发亮 | 上传了未预乘的直通纹理，或对已预乘像素重复预乘 | 普通 PNG 使用默认加载器；已预乘或数据图使用 `TextureLoadMode.Preserve`；手动上传仅调用一次 `TexturePixels.PremultiplyAlpha` |
| 资源内存持续增长 | `ContentManager` 未释放，或自定义 `onUnload` 遗漏 GPU 资源 | 退出时调用 `Dispose` |

## 2D 绘制与字体

| 症状 | 原因 | 处理 |
| --- | --- | --- |
| 使用 `Canvas2D` 时抛 `ObjectDisposedException` | Pass 结束后继续使用其创建的 Canvas | 每个 Pass 重新调用 `CreateCanvas()` |
| 源矩形越界异常 | `TextureRegion` 或 `Subregion` 宽高非正或超出父区域 | 修正像素坐标 |
| 半透明层叠顺序与预期不符 | 预期 `Renderer2D` 会按纹理自动重排 | 合批仅合并连续且状态兼容的绘制，`A -> B -> A` 按提交顺序执行 |
| 离屏目标采样异常 | 在写入目标的同一 Pass 内采样该目标 | 结束写入 Pass 后，在后续 Pass 中采样 `target.Color` |
| 线性过滤下相邻图块串色 | 自定义图集缺少区域扩边 | 使用 `Salix.AssetPipeline` 生成图集（自动复制 1 纹素边和角） |
| 越界 UV 重复了整张图集 | 硬件 Repeat 作用于整张纹理 | 子区域平铺改为逐块绘制并配合 `Canvas2D.Clipped` |
| 文字模糊或锯齿明显 | 烘焙字号与显示尺寸差距过大 | 按实际显示尺寸增加字体变体（参考 `Salix.Sample.2048`） |
| 字符显示为 `?` 或缺失 | 字符未纳入集合，或源字体缺少字形 | 检查 `ranges` / `characters` / `characterFiles`、`sources` 备用字体及构建警告 |
| 鼠标点击位置偏移 | 直接使用物理像素与设计坐标比较 | 使用与绘制相同的 `ViewportLayout` 调用 `TryToLogical` |

## 低层图形 API

| 症状 | 原因 | 处理 |
| --- | --- | --- |
| 绑定管线时帧缓冲格式不匹配 | 管线输出格式与目标不一致 | 屏幕使用 `device.ScreenFormat`，离屏使用 `framebuffer.Format` |
| `UniformBlockCountMismatch` | 绑定的缓冲未覆盖使用的最高 `bN` | 按槽位顺序提供 `b0` 到 `bN` 的全部 `UniformBuffer` |
| DirectX 下读到残留数据、OpenGL 报错 | DirectX 11 不校验块数量 | 绑定全部块并在双后端分别验证 |
| 采样到错误纹理或参数 | 依赖 `BoundUniform.Binding` 指定槽位 | 后端按数组出现顺序分配连续槽位 `b/t/s`，不按 `Binding` 排序 |
| 绘制无输出 | 未绑定管线/顶点数组、深度或剔除拒绝图元、视口未设或错误 | 检查管线状态、视口、顶点数、Uniform 与清除色 |
| 深度裁剪反转或截断 | 投影矩阵按 `[-1, 1]` 编写 | 统一使用 `[0, 1]`（近 0 远 1） |
| OpenGL 下视口上下颠倒 | 应用层按左下角原点手动翻转了 Y | 框架对外统一左上角原点 |
| `DrawList` 命令未生效或抛异常 | 在 `DrawListEnd()` 之后继续记录 | 确保所有绘制命令在 `DrawListEnd()` 之前完成 |
| 截图全黑或落后一帧 | 在 `Present` 之后调用 `CaptureBackbuffer` | 移至 `DrawListEnd()` 之后、`OnRender` 返回之前 |

## 输入与主循环

| 症状 | 原因 | 处理 |
| --- | --- | --- |
| 单次按键触发多次 | 在 `Game.OnFixedUpdate` 读取 `Input` / `FrameInput`，或两个回调同时处理同一动作 | 固定步读取 `FixedInput`，普通帧读取 `FrameInput`，同一动作仅在一个阶段处理 |
| 快速点击丢失 | 使用 `IsKeyDown` 判断边沿 | 改用 `IsKeyPressed` / `IsMouseButtonPressed` |
| 窗口缩放后画面错位 | 使用了未更新的旧宽高 | 每帧读取 `Window.ClientWidth` / `ClientHeight`，或在 `OnResize` 中更新 |
| 失焦后逻辑停止 | `UnfocusedMode` 设为 `PauseLoop` | 如需继续运行，改为 `None` 或 `CapFrameRate` |
| 恢复游戏时触发误操作 | 关闭暂停菜单的按键仍留在固定输入窗口 | 在恢复时调用 `DiscardPendingFixedInput()` |

## 资源构建

| 症状 | 原因 | 处理 |
| --- | --- | --- |
| `error SALIX001` | 声明错误、文件缺失、图集超出 4096×4096 或着色器构建失败 | 根据错误中的资源项目路径和逻辑键修正，检查 `PATH` 中的 `dxc` 和 `glslangValidator` |
| 着色器包缺少设备要求的变体 | `SalixShaderTargets` 裁剪了所选后端 | 将所需[着色器输出目标](modules/resources.md#着色器输出目标)加入构建配置并重建资源 |
| `Duplicate resource key` 或产物路径冲突 | 导入文件、`variants` 或 `perFile` 展开后发生键或路径冲突 | 修改冲突的逻辑键 |
| 修改素材后未生效 | 使用了 `--no-build`，或文件未被 `include` 匹配 / 被 `exclude` 排除 | 检查 Glob 与 Profile 并重新构建 |
| 运行时找不到嵌入资源 | 未设置 `SalixEmbedAssets=true`，或 `SalixContentRoot` 与读取前缀不一致 | 核对前缀与大小写（默认 `Content/`） |
| 发布目录缺少 `Content/` | 已开启 `SalixEmbedAssets=true` | 预期行为，运行时使用 `EmbeddedResourceBlobSource` |

## 平台、后端与发布

| 症状 | 原因 | 处理 |
| --- | --- | --- |
| `Build()` 提示缺少后端 | 使用 `SalixApplicationBuilder.Create()` 但未设置平台或图形后端 | 改用 `SalixDesktop.CreateBuilder()`，或同时调用 `UsePlatform` 与 `UseGraphics` |
| `SALIX_HEADLESS=1` 未生效 | 手动配置的后端覆盖了 `SalixDesktop` 的默认选择 | 使用 `SalixDesktop.CreateBuilder()` 且保留 Dummy 实例 |
| Linux 下无法创建窗口 | `DISPLAY` 未设置或无效，或缺少 `libx11-6` / `libgl1` | 确认 `DISPLAY` 可用并安装运行库 |
| Linux 下设置 `SALIX_GRAPHICS=DirectX11` 报错 | DirectX 11 仅在 Windows 提供 | 改用 `OpenGL33` |
| Native AOT 发布后 JSON 反序列化失败 | 使用了未配置 `JsonTypeInfo` 的反射序列化 | 改用 `System.Text.Json` 源生成 |