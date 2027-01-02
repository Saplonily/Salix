# 图形后端：OpenGL 3.3

[桌面后端](../../src/Graphics/Salix.Graphics.OpenGL33/) 和 [OpenGL ES 后端](graphics-opengles30.md) 分别编译 [OpenGLShared](../../src/Graphics/OpenGLShared/) 中的设备逻辑与 GL 枚举，以及 [OpenGLNative](../../src/Graphics/OpenGLNative/) 中的原生函数绑定。两个共享目录都不生成程序集。桌面着色器由驱动编译和链接 GLSL 330。

每个上下文激活后独立创建 `GL`，通过平台的 `GetProcedureAddress` 取得 `delegate* unmanaged` 函数指针。初始化时按版本和扩展加载可选入口，必需入口缺失时抛出带函数名的 `SalixBackendException`。指针只在对应上下文的生命周期内使用，不跨设备缓存。

| 位置 | 文件 | 职责 |
| --- | --- | --- |
| 原生共享 | `GL.cs`、`GL.Commands.cs`、`GL.Shaders.cs` | 入口解析、公共命令、着色器源码与日志的 UTF-8 互操作 |
| 桌面 | `GL.Desktop.cs` | 桌面专用入口、扩展与版本判断 |
| 桌面 | `OpenGL33GraphicsBackend.cs` | 上下文、设备创建、呈现与销毁 |
| 桌面 | `OpenGLRenderingDeviceBackend.Desktop.cs` | 桌面状态初始化、sRGB 写入、多采样开关、线框与深度夹紧 |
| 桌面 | `OpenGLRenderingDeviceBackend.Capabilities.cs`、`.Multisample.cs` | 设备与格式能力查询、多采样存储和颜色解析 |
| 共享 | `OpenGLRenderingDeviceBackend.cs`、`.DrawLists.cs`、`.Pipelines.cs` | 屏幕目标、设备上限、资源生命周期、DrawList 执行、管线应用和状态镜像 |
| 共享 | `OpenGLRenderingDeviceBackend.Buffers.cs`、`.Textures.cs`、`.Framebuffers.cs` | 缓冲、VAO、纹理、帧缓冲、读回和解析参数校验 |
| 共享 | `OpenGLRenderingDeviceBackend.Shaders.cs` | GLSL 编译、链接、资源槽映射和采样器 |
| 共享 | `OpenGLConversions.cs`、`OpenGLFormatDescription.cs` | 枚举与像素格式映射 |
| 共享 | `OpenGL*Resource.cs`、`ResourceTable.cs` | GL 对象持有者与带代数的句柄表 |

## 初始化与呈现

`Initialize` 通过 `window.GetFeature<IOpenGLPlatformContext>()` 获取上下文，请求 3.3 Core Profile 并激活。设备构造后设置 `GL_UNPACK_ALIGNMENT = 1`、关闭 `GL_SCISSOR_TEST`、启用 `GL_DEPTH_TEST`（`GL_LESS`）与 `GL_CCW`，并按 `UseSrgbBackbuffer` 开关 `GL_FRAMEBUFFER_SRGB`。

`Present` 仅在 `VerticalSync` 请求值变化时调用 `SetSwapInterval`（`Off → 0`、`On → 1`、`Adaptive → -1`，不支持 `swap_control_tear` 时由平台上下文退回 `1`），随后执行 `SwapBuffers`。

## 设备能力

`OpenGLRenderingDeviceBackend.Capabilities.cs` 根据当前上下文版本、扩展和设备限制生成能力快照。颜色附件数取后端上限 8、`GL_MAX_COLOR_ATTACHMENTS` 和 `GL_MAX_DRAW_BUFFERS` 的最小值。共享混合状态不依赖逐附件混合函数；独立混合需要 OpenGL 4.0 或 `ARB_draw_buffers_blend`。

OpenGL 4.3 或 `ARB_internalformat_query2` 可按纹理目标和内部格式查询渲染、过滤、混合及精确采样数列表。仅有 3.3 核心能力时，按保证支持的格式报告颜色附件能力，并通过多采样代理纹理检查实际采样数，不将驱动向上取整视为支持请求值。

## 资源与句柄表

带 `ResourceId` 的对象保存在 `ResourceTable<OpenGLResource>`（`RawValue = (generation << 32) | (slot + 1)`）。屏幕目标由设备单独持有，不进入资源表。

- `TextureCreate`：初始数据仅上传 level `0`，默认 `LINEAR` + `CLAMP_TO_EDGE`；`cube` 按面、`2DArray` 按 layer 更新。
- `VertexArrayCreate`：`Vertex` 属性取自 `vertexBuffers[0]`，`Instance` 取自 `vertexBuffers[1]` 并设置 `VertexAttribDivisor(location, 1)`。索引缓冲不在 VAO 中保存，绘制时绑定 `ELEMENT_ARRAY_BUFFER`。
- `IndexArrayCreate` / `UniformSetCreate` / `RenderPipelineCreate`：不创建原生 GL 对象，仅保存元数据与引用。
- `ShaderProgramCreate` 将 `Glsl330` 顶点与片元源码交给 `LinkProgram`，临时着色器对象不进入资源表。链接后按程序绑定表查询有效的 Uniform 块索引和组合采样器位置，并取得 `salix_InternalTargetYSign` 的位置。

## DrawList 与 Uniform 映射

后端维护 `_boundProgram`、`_boundVertexArray`、`_boundFramebuffer`、`_boundPipeline`、`_scissorEnabled` 等状态镜像。`DrawListBegin*` 清除管线镜像、将视口重置为完整目标并关闭裁剪。无顶点属性的程序化绘制绑定内部空 VAO。

Uniform 映射规则：

1. **纹理与采样器**：每个有效的组合采样器占用一个纹理单元，按绑定表中的 `tN/sM` 分别查找纹理和采样器。绘制时两类槽位分别按数组出现顺序编号（`SamplerWithTexture` 各占一项），未使用的槽位不影响后续编号。
2. **Uniform 缓冲**：按出现顺序绑定至绑定点 `0, 1, 2...`（`std140` 布局）。各块按名称映射到原始 `bN`，同一槽可以供两个阶段使用不同布局。所需缓冲数为最高有效槽位加一，不足时抛出 `SR.UniformBlockCountMismatch`。
3. **mipmap 防护**：纹理仅含 1 级 mipmap 而采样器包含 mipmap 阶段时，自动切换为内部缓存的无 mipmap 采样器，避免纹理不完整。

## 坐标、深度、帧缓冲与读回

DrawList 持有目标帧缓冲。`OpenGLFramebufferResource.TopRowFirst` 指明 GL 第 0 行是否为图像顶行，决定视口、裁剪、顶点变换、正面绕序与读回方向。`_boundFramebuffer` 只跟踪原生绑定。

- 屏幕目标将视口与裁剪的 Y 翻转为 `framebufferHeight - (y + height)`；离屏目标在顶点着色器中反射裁剪空间 Y 并同步翻转正面绕序，使离屏纹理与上传纹理保持相同的顶行语义（`v = 0` 为顶行）。
- 构建期生成的顶点着色器将 `[0, 1]` NDC 深度重映射至 GL 原生 `[-1, 1]`（`z' = 2z - w`）。自定义 `gl_ClipDistance` 不在重映射范围内。
- 多采样离屏颜色附件通过 `FramebufferResolveColor` 解析到单采样目标：Unorm 使用原生 blit，sRGB 通过 `sampler2DMS` 在线性空间平均后经 `GL_FRAMEBUFFER_SRGB` 编码写回。
- `CaptureBackbuffer` 从默认帧缓冲读取 RGBA8 并翻转行序；`Framebuffer.ReadColor` 直接读取离屏颜色附件（原生已顶行在前）。

## 限制

- 默认帧缓冲保持单采样。
- 不支持 `glGenerateMipmap`、颜色写掩码、计算着色器、存储缓冲与图像纹理。
- 着色器编译错误仅报告转译后的 GLSL 行号。