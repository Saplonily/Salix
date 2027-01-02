# 低层图形 API

3D 渲染、自定义顶点/索引格式、实例化绘制和离屏多采样可直接使用 `SalixContext.RenderingDevice`。常规 2D 精灵、图形与文字优先使用 [2D 绘制与字体](rendering-2d.md)。

## 设备能力与纹理支持

`device.Capabilities` 是当前设备的只读能力快照，包含 2D、3D、立方体纹理的最大边长、纹理数组层数、颜色附件数、顶点属性数、单个 Uniform 缓冲大小（字节）、片元阶段纹理单元数和最大各向异性（`1` 表示不可用）。`SupportsWireframe`、`SupportsDepthClamp`、`SupportsIndependentBlend` 和 `SupportsClampToBorder` 分别表示线框、深度夹紧、逐附件独立混合和边界色寻址。支持多颜色附件不代表支持独立混合；不支持独立混合时，所有颜色附件须使用相同的有效混合状态。

`device.GetTextureSupport(in TextureFormat)` 查询具体的类型、尺寸、层数、mip 级数、格式、用途和采样数组合，不创建纹理，也不替换请求的格式或采样数。应使用与创建时相同的描述，例如同时作为颜色附件和采样输入的离屏纹理：

```csharp
TextureFormat format = TextureFormat.ColorAttachment(640, 360, DataFormat.R32G32B32A32Float) with
{
    Usage = TextureUsageBits.ColorAttachment | TextureUsageBits.Sampling
};
TextureSupport support = device.GetTextureSupport(format);
bool supportsFilteredBlending = support.CanCreate && support.CanFilterLinearly && support.CanBlend;
```

- `CanCreate` 表示该描述受支持，不保证显存分配成功、初始像素数据有效或与其他附件组合后可用。无效或不支持的描述返回全为 `false` 的结果。
- `CanFilterLinearly` 针对请求了 `Sampling` 的纹理；`CanBlend` 针对请求了 `ColorAttachment` 的纹理。可采样、可线性过滤、可渲染和可混合是不同的条件。
- `CanReadColor` 表示可通过 `Framebuffer.ReadColor` 读取单采样颜色附件；`CanResolveColor` 表示可作为 `ResolveColorTo` 的多采样源，目标须是同尺寸、同格式的单采样颜色附件。多采样纹理只支持单级 mip 的 2D 附件用途，不能同时请求采样或更新。

## 资源包装类与所有权

GPU 资源通过构造函数创建，首参数统一为 `device`：

| 类型 | 创建 | 说明 |
| --- | --- | --- |
| `Texture2D` | `new Texture2D(device, width, height, format, pixels, usage)` | 另有 `TextureCube`、`Texture2DArray`、`Texture3D` |
| `VertexBuffer` | `new VertexBuffer(device, sizeInBytes, data, isDynamic)` | 支持 `UpdateData` |
| `IndexBuffer` | `new IndexBuffer(device, sizeInBytes, format, data, isDynamic)` | `UInt16` 或 `UInt32` |
| `UniformBuffer` | `new UniformBuffer(device, sizeInBytes, data)` | 支持 `UpdateData` |
| `VertexArray` | `new VertexArray(device, vertexCount, vertexFormat, buffers, offsets)` | 组合顶点格式与缓冲 |
| `IndexArray` | `new IndexArray(device, indexBuffer, offsetInBytes, indexCount)` | 指向 `IndexBuffer` 的子区间 |
| `Sampler` | `new Sampler(device, state)` | 采样器状态 |
| `ShaderProgram` | `new ShaderProgram(device, code)` | 从设备格式的 `ShaderProgramCode` 创建完整程序 |
| `UniformSet` | `new UniformSet(device, uniforms, program, setIndex)` | 绑定 Uniform 缓冲、纹理与采样器 |
| `Framebuffer` | `new Framebuffer(device, textures, formatOverride)` | 离屏帧缓冲 |
| `RenderPipeline` | `new RenderPipeline(device, program, outputFormat, vertexFormat, primitive, ...)` | 固化管线状态 |

`Dispose` 幂等且仅释放当前对象，不级联释放引用依赖（例如释放 `Framebuffer` 不会释放附件纹理，释放 `UniformSet` 不会释放纹理和缓冲）。混用不同设备的资源抛出 `ArgumentException`，访问已释放资源抛出 `ObjectDisposedException`。

## DrawList 模型

DrawList 为立即执行的录制句柄，同一设备同时只允许打开一个 DrawList，命令按调用顺序下发：

```csharp
long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.07f, 0.09f, 1.0f));
device.DrawListSetViewport(drawList, 0, 0, width, height);
device.DrawListBindRenderPipeline(drawList, pipeline);
device.DrawListBindVertexArray(drawList, vertexArray);
device.DrawListBindUniformSet(drawList, uniformSet, 0);
device.DrawListDraw(drawList, proceduralVertexCount: 6);
device.DrawListEnd();
```

- `DrawListBeginForScreen` 面向后备缓冲（指定清除色时清除颜色，深度和模板每次均清除）。
- `DrawListBegin` 面向离屏 `Framebuffer`，需显式指定颜色/深度的初始与最终动作。
- 绑定状态在同一 DrawList 内持续生效，不会自动还原。
- 单帧内可依次打开多个 DrawList（如先离屏后屏幕），每个均须以 `DrawListEnd()` 结束；宿主在 `OnRender` 返回后呈现。

## 顶点布局、着色器与 Uniform 绑定

`VertexAttribute.Location` 对应顶点着色器的输入位置，与属性在 `VertexFormat` 中的排列顺序无关。位置可以不连续；`OffsetInBytes` 和 `StrideInBytes` 描述数据在缓冲区中的布局。

```csharp
VertexFormat format = new(
    new VertexAttribute(Location: 0, Format: DataFormat.R32G32Float, OffsetInBytes: 0, StrideInBytes: 16),
    new VertexAttribute(Location: 1, Format: DataFormat.R32G32Float, OffsetInBytes: 8, StrideInBytes: 16));
```

- HLSL 仍按常规编写输入语义。例如 `float2 position : POSITION, float2 uv : TEXCOORD0` 默认依次对应位置 `0`、`1`。需要固定位置时可在各输入前标注 `[[vk::location(N)]]`。`SV_VertexID` 等系统值不占用顶点属性位置。
- `Frequency = VertexFrequency.Instance` 的属性取自 `vertexBuffers[1]` 并按实例步进。
- 无顶点输入的程序化绘制可传入 `new VertexFormat()`。

通常用 `content.Load<ShaderProgram>("world")` 从[多目标程序包](resources.md#着色器输出目标)加载程序。`device.Capabilities.ShaderFormat` 指明设备需要的源码格式：DirectX 11 使用 `Hlsl50`，OpenGL 3.3 使用 `Glsl330`，OpenGL ES 3.0 和 WebGL 2 使用 `GlslEs300`。Dummy 返回 `null`，接受任一已知格式。

已有目标语言源码时，可直接创建程序。以下示例用于 OpenGL 3.3，块 `Camera` 对应 `b0`，组合采样器 `image` 使用 `t2` 和 `s1`：

```csharp
ShaderProgramCode code = new(ShaderFormat.Glsl330, vertexBytes, fragmentBytes,
    uniformBlocks: [new ShaderUniformBlockBinding("Camera", 0)],
    samplers: [new ShaderSamplerBinding("image", 2, 1)]);
using ShaderProgram program = new(device, code);
```

`ShaderProgramCode` 借用两个阶段的 UTF-8 源码和绑定表，入口均为 `main`。构造 `ShaderProgram` 返回后即可复用输入内存。格式与设备不符时抛出 `ArgumentException`。

- 直接传入 HLSL SM5 时，顶点属性使用 `TEXCOORDn` 对应位置 `n`，资源使用寄存器声明，不传绑定表。
- 直接传入 GLSL 时，按链接后的名称提供 Uniform 块和组合采样器绑定。顶点阶段须将裁剪空间的 `z` 改为 `2.0 * z - w`，并将 `y` 乘以 `uniform float salix_InternalTargetYSign`（屏幕为 `1`，离屏为 `-1`）。资源管线生成的代码已包含这两项处理。

`UniformSet` 绑定约定：

- 槽位按数组出现顺序从 `0` 连续分配（`b0/b1...`、`t0/t1...`、`s0/s1...`），不按 `BoundUniform.Binding` 排序。仅使用 `t1/s1` 时仍需为 `t0/s0` 占位。
- 同一 `bN` 在两个阶段共享一个 `UniformBuffer`。仅使用 `b2` 时也须提供 `b0` 和 `b1` 占位。OpenGL 在绘制时检查缓冲数量，不足时抛出 `InvalidOperationException`；DirectX 11 不校验。
- `DrawListBindUniformSet` 传入的槽位须与创建 `UniformSet` 时的 `setIndex` 一致。

`DrawListDrawIndexed(drawList, indexCount, firstIndex)` 中，`firstIndex` 相对于 `IndexArray` 起点，单位为索引元素个数。

## 统一坐标系与深度约定

- 视口、裁剪、纹理行序和 UV 原点对外统一为左上角（`v = 0` 为顶行），OpenGL 后端在内部翻转 Y。
- NDC 深度统一为 `[0, 1]`（近平面 `0`，远平面 `1`），构建时生成的 GLSL 顶点着色器负责重映射到原生 `[-1, 1]`。
- 颜色纹理使用 `R8G8B8A8Srgb`（采样时线性化），数据纹理使用 `R8G8B8A8Unorm`。立方体贴图六个面按 `+X, -X, +Y, -Y, +Z, -Z` 顺序紧密排列。

## 离屏渲染、MSAA 与模板

```csharp
FramebufferFormat format = new(new AttachmentFormat(DataFormat.R8G8B8A8Srgb));
using Texture2D target = new Texture2D(device, width, height, DataFormat.R8G8B8A8Srgb,
    usage: TextureUsageBits.ColorAttachment | TextureUsageBits.Sampling);
using Framebuffer framebuffer = new Framebuffer(device, [target], format);
long drawList = device.DrawListBegin(framebuffer, InitialAction.Clear, FinalAction.Read,
    InitialAction.Discard, FinalAction.Discard, [new ClearColor(0, 0, 0, 1)]);
device.DrawListEnd();
```

离屏多采样使用 `TextureFormat.ColorAttachment(width, height, format, TextureSamples.Samples4)`，并保持管线 `PipelineMultisampleState.SampleCount` 一致。绘制完成后通过 `multisampleFramebuffer.ResolveColorTo(singleSampleFramebuffer)` 解析到单采样附件后再采样或读回。窗口后备缓冲目前为单采样。

模板测试需搭配 `Depth24Stencil8` 附件，在 `PipelineDepthStencilState` 中启用 `EnableStencilTest`，通过 `DrawListSetStencilReference` 设置动态参考值（每个 DrawList 初始为 `0`，切换管线不重置）。

像素读回：`framebuffer.ReadColor()` 读取离屏单采样 RGBA8/BGRA8 附件（返回顶行在前的 RGBA8）；屏幕后备缓冲使用 `device.CaptureBackbuffer(width, height)`，在 `DrawListEnd()` 之后、`Present` 之前调用。读回会等待 GPU，不适合每帧执行。

跨后端差异见 [平台与后端](backends.md#后端约定差异)。3D 与 2D HUD 混合示例见 `samples/Salix.Sample.CraftGame`。