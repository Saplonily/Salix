# 低层图形 API

3D 渲染、自定义顶点/索引格式、实例化绘制和离屏多采样可直接使用 `SalixContext.RenderingDevice`。常规 2D 精灵、图形与文字优先使用 [2D 绘制与字体](rendering-2d.md)。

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
| `Shader` | `new Shader(device, stage, spirv, entryPoint)` | 接收 SPIR-V 字节码 |
| `ShaderProgram` | `new ShaderProgram(device, vertexShader, fragmentShader)` | 链接后可释放两个 `Shader` |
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

`VertexAttribute` 同时携带 OpenGL 与 DirectX 11 所需描述：

```csharp
new VertexAttribute(Location: 0, SemanticName: "POSITION", SemanticIndex: 0,
    Format: DataFormat.R32G32Float, OffsetInBytes: 0, StrideInBytes: 16)
```

- OpenGL 使用 `Location` 对应 `layout(location = N)`；DirectX 11 使用 `SemanticName` / `SemanticIndex` 对应 HLSL 输入语义。
- `Frequency = VertexFrequency.Instance` 的属性取自 `vertexBuffers[1]` 并按实例步进。
- 无顶点输入的程序化绘制可传入 `new VertexFormat()`。

两个后端接收同一份 SPIR-V 字节码（构建期由 `dxc -fvk-use-gl-layout` 编译自 HLSL，保持 `std140` 布局），运行时分别转译为 HLSL 和 GLSL 330。

`UniformSet` 绑定约定：

- 槽位按数组出现顺序从 `0` 连续分配（`b0/b1...`、`t0/t1...`、`s0/s1...`），不按 `BoundUniform.Binding` 排序。仅使用 `t1/s1` 时仍需为 `t0/s0` 占位。
- 着色器声明的每个 `cbuffer` 都须提供对应的 `UniformBuffer`。OpenGL 缺失时抛出 `UniformBlockCountMismatch`；DirectX 11 不校验但会读取残留数据。
- `DrawListBindUniformSet` 传入的槽位须与创建 `UniformSet` 时的 `setIndex` 一致。

`DrawListDrawIndexed(drawList, indexCount, firstIndex)` 中，`firstIndex` 相对于 `IndexArray` 起点，单位为索引元素个数。

## 统一坐标系与深度约定

- 视口、裁剪、纹理行序和 UV 原点对外统一为左上角（`v = 0` 为顶行），OpenGL 后端在内部翻转 Y。
- NDC 深度统一为 `[0, 1]`（近平面 `0`，远平面 `1`），OpenGL 3.3 后端在顶点着色器尾部重映射原生 `[-1, 1]`。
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