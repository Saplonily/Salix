# 图形后端：DirectX 11

`Salix.Graphics.DirectX11` 使用 `Silk.NET.Direct3D11` / `DXGI` / `Direct3D.Compilers` / `SPIRV.Cross` `2.23.0`。所有权通过 `ComPtr<T>` 表达，借用指针保留裸指针。

| 文件 | 职责 |
| --- | --- |
| `DirectX11GraphicsBackend.cs` | 校验 Win32 句柄、创建设备与交换链、`Present`、`ResizeBackbuffer` |
| `DirectX11SwapChain.cs` | 交换链、RTV/DSV、翻页、回读与尺寸重建 |
| `DirectX11RenderingDeviceBackend.cs` | 资源创建、DrawList 执行与状态应用 |
| `SpirvTranspiler.cs` | SPIR-V → HLSL（保留独立纹理与采样器绑定） |
| `DirectX11Conversions.cs`、`DirectX11Result.cs`、`ResourceTable.cs` | 枚举映射、HRESULT 格式化、代数句柄表 |

## 设备与交换链

后端不引用 `Salix.Platform.Win32`，仅校验 `NativePlatformKind.Win32` 与非零 `WindowHandle`。特性级别按 `11_1 → 11_0 → 10_1 → 10_0` 请求，优先 `Hardware`，失败回退 `Warp`。创建标志固定包含 `BgraSupport`；启用 `EnableDebugLayer` 时追加 `Debug`（未安装调试层时 Hardware 与 Warp 均会失败）。

交换链使用 `R8G8B8A8_UNorm`、双缓冲、`FlipDiscard`、`Stretch`、`Ignore`。当工厂实现 `IDXGIFactory5` 且确认支持 `DXGI_FEATURE_PRESENT_ALLOW_TEARING` 时，创建标志包含 `AllowTearing`。

关键实现约束：

- 后备缓冲 RTV 必须显式设置 `ViewDimension = Texture2D`，否则 `CreateRenderTargetView` 返回 `E_INVALIDARG`。
- `ResizeBuffers` 必须沿用创建时的标志，缺失 `AllowTearing` 会被 DXGI 拒绝。

`Present` 规则：`Off` 始终使用间隔 `0`，在支持撕裂且不处于独占全屏时加上 `AllowTearing`；`On` 使用 `(1, None)`；`Adaptive` 能使用 `AllowTearing` 时与 `Off` 相同，否则退回 `On`。

## 设备能力

`DirectX11RenderingDeviceBackend.Capabilities.cs` 按实际设备的 Feature Level 确定纹理、数组、顶点属性等上限和独立混合支持。`CheckFormatSupport` 检查 DXGI 格式的维度、采样、附件、混合与 Resolve 能力，多采样查询与创建共用 `CheckMultisampleQualityLevels`。深度纹理不创建着色器资源视图，不报告采样支持。

## 资源与着色器

使用 `ResourceTable<DirectX11Resource>` 管理句柄：

- `UniformBuffer` 大小向上对齐至 16 字节；局部更新先写入 CPU 副本再整块上传。
- `TextureCreate`：默认用途的 2D 纹理按 D3D11 要求补全子资源描述（较粗级别临时填入 mip `0`，实际内容由 `TextureUpdate` 写入）。立方体贴图使用 `ArraySize = 6` 与 `TextureCube` 标志。
- `ShaderProgramCreate` 将两份 SPIR-V 转译为 HLSL 并编译为 `vs_5_0` / `ps_5_0`（转译后入口统一为 `main`）。程序拥有顶点和像素着色器，保留顶点字节码供不同管线创建输入布局。
- `RenderPipelineCreate` 使用程序的顶点字节码创建输入布局，按 `VertexAttribute.Location` 匹配 SPIRV-Cross 生成的 `TEXCOORDn` 语义。空 `VertexFormat` 不创建输入布局。管线通过程序句柄借用两个着色器。
- `VertexArrayCreate` 记录顶点和实例缓冲区的绑定、步幅与偏移。

## DrawList 与 Uniform 槽位

视口与裁剪直接使用左上角原点，不做 Y 翻转，裁剪始终启用。

Uniform 按 `setIndex` 升序应用，同类条目按出现顺序占用连续槽位，同时绑定至顶点与像素阶段：`b0/b1...`（常量缓冲）、`t0/t1...`（SRV）、`s0/s1...`（采样器）。后端不校验块数量，漏绑会读取残留数据或全零。

NDC 深度原生为 `[0, 1]`。因 D3D11 不支持深度夹紧，`DepthClampEnabled` 映射为 `DepthClipEnable = !DepthClampEnabled`。

## 回读与限制

`CaptureBackbuffer` 先解绑 RTV/DSV，拷贝至 staging 纹理后按 `RowPitch` 逐行读取 RGBA8，随后重新绑定。必须在 `DrawListEnd()` 之后、`Present` 之前调用（Flip 模型翻页后后备缓冲索引会轮换）。

已知限制：交换链单采样（MSAA 通过离屏与 resolve 实现）、颜色写掩码固定全开、不支持自动 mip 生成、虽然保留 `Storage` 纹理创建标志但无 UAV 绑定与计算着色器路径。