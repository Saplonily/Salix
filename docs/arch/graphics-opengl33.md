# 图形后端：OpenGL 3.3

`Salix.Graphics.OpenGL33` 通过 `Silk.NET.OpenGL` `2.23.0` 绑定 GL 函数（经 `context.GetProcedureAddress` 惰性解析），通过 `Silk.NET.SPIRV.Cross` `2.23.0` 将 SPIR-V 转译为 GLSL 330。

| 文件 | 职责 |
| --- | --- |
| `OpenGL33GraphicsBackend.cs` | `IGraphicsBackend` 入口：获取上下文、创建设备、`Present`、`Dispose` |
| `OpenGL33RenderingDeviceBackend.cs` | 资源创建、DrawList 执行与状态镜像 |
| `SpirvTranspiler.cs` | SPIR-V → GLSL 330（含合成采样器命名） |
| `OpenGLConversions.cs` | 枚举与像素格式映射 |
| `OpenGLResource.cs` 及各资源文件 | GL 对象持有者 |
| `ResourceTable.cs` | 带代数的句柄表 |

## 初始化与呈现

`Initialize` 通过 `window.GetFeature<IOpenGLPlatformContext>()` 获取上下文，请求 3.3 Core Profile 并激活。设备构造后设置 `GL_UNPACK_ALIGNMENT = 1`、关闭 `GL_SCISSOR_TEST`、启用 `GL_DEPTH_TEST`（`GL_LESS`）与 `GL_CCW`，并按 `UseSrgbBackbuffer` 开关 `GL_FRAMEBUFFER_SRGB`。

`Present` 仅在 `VerticalSync` 请求值变化时调用 `SetSwapInterval`（`Off → 0`、`On → 1`、`Adaptive → -1`，不支持 `swap_control_tear` 时由平台上下文退回 `1`），随后执行 `SwapBuffers`。

## 设备能力

`OpenGL33RenderingDeviceBackend.Capabilities.cs` 根据当前上下文版本、扩展和设备限制生成能力快照。颜色附件数取后端上限 8、`GL_MAX_COLOR_ATTACHMENTS` 和 `GL_MAX_DRAW_BUFFERS` 的最小值。共享混合状态不依赖逐附件混合函数；独立混合需要 OpenGL 4.0 或 `ARB_draw_buffers_blend`。

OpenGL 4.3 或 `ARB_internalformat_query2` 可按纹理目标和内部格式查询渲染、过滤、混合及精确采样数列表。仅有 3.3 核心能力时，按保证支持的格式报告颜色附件能力，并通过多采样代理纹理检查实际采样数，不将驱动向上取整视为支持请求值。

## 资源与句柄表

所有对象保存在 `ResourceTable<OpenGLResource>`（`RawValue = (generation << 32) | (slot + 1)`）：

- `TextureCreate`：初始数据仅上传 level `0`，默认 `LINEAR` + `CLAMP_TO_EDGE`；`cube` 按面、`2DArray` 按 layer 更新。
- `VertexArrayCreate`：`Vertex` 属性取自 `vertexBuffers[0]`，`Instance` 取自 `vertexBuffers[1]` 并设置 `VertexAttribDivisor(location, 1)`。索引缓冲不在 VAO 中保存，绘制时绑定 `ELEMENT_ARRAY_BUFFER`。
- `IndexArrayCreate` / `UniformSetCreate` / `RenderPipelineCreate`：不创建原生 GL 对象，仅保存元数据与引用。
- `ShaderProgramCreate` 同时接收顶点与片元代码，转译时启用 `GlslSeparateShaderObjects` 保留 varying location；顶点着色器追加深度重映射与 Y 翻转包装。
- `CreateProgram` 编译并链接 GLSL，临时着色器对象不进入资源表。链接后合并两个阶段的采样器映射、查询 location，并将第 `i` 个 uniform 块绑定至绑定点 `i`。

## DrawList 与 Uniform 映射

后端维护 `_boundProgram`、`_boundVertexArray`、`_boundFramebuffer`、`_boundPipeline`、`_scissorEnabled` 等状态镜像。`DrawListBegin*` 清除管线镜像、将视口重置为完整目标并关闭裁剪。无顶点属性的程序化绘制绑定内部空 VAO。

Uniform 映射规则：

1. **纹理与采样器**：`SpirvTranspiler` 从 SPIRV-Cross 合成采样器的原始图像与采样器 ID 读取各自 `Binding`，按 `tN/sM` 命名 GLSL uniform。链接阶段合并两个阶段共用的组合并分配纹理单元。绘制时纹理与采样器分别按数组出现顺序编号（`SamplerWithTexture` 各占一项），未使用的槽位不影响后续编号。
2. **Uniform 缓冲**：按出现顺序绑定至块绑定点 `0, 1, 2...`（`std140` 布局）。绑定数少于程序声明的块数时抛出 `SR.UniformBlockCountMismatch`。
3. **mipmap 防护**：纹理仅含 1 级 mipmap 而采样器包含 mipmap 阶段时，自动切换为内部缓存的无 mipmap 采样器，避免纹理不完整。

## 坐标、深度、帧缓冲与读回

- 屏幕目标将视口与裁剪的 Y 翻转为 `framebufferHeight - (y + height)`；离屏目标在顶点着色器中反射裁剪空间 Y 并同步翻转正面绕序，使离屏纹理与上传纹理保持相同的顶行语义（`v = 0` 为顶行）。
- 顶点着色器后处理将 `[0, 1]` NDC 深度重映射至 GL 原生 `[-1, 1]`（`z' = 2z - w`）。自定义 `gl_ClipDistance` 不在重映射范围内。
- 多采样离屏颜色附件通过 `FramebufferResolveColor` 解析到单采样目标：Unorm 使用原生 blit，sRGB 通过 `sampler2DMS` 在线性空间平均后经 `GL_FRAMEBUFFER_SRGB` 编码写回。
- `CaptureBackbuffer` 从默认帧缓冲读取 RGBA8 并翻转行序；`Framebuffer.ReadColor` 直接读取离屏颜色附件（原生已顶行在前）。

## 限制

- 默认帧缓冲保持单采样。
- 不支持 `glGenerateMipmap`、颜色写掩码、计算着色器、存储缓冲与图像纹理。
- 着色器编译错误仅报告转译后的 GLSL 行号。