# 资源层与素材管线

本文记录数据访问、资源管理与 `Salix.AssetPipeline` 的内部结构及产物格式。用法见 [资源与素材构建](../modules/resources.md)。

## 资源层

`Salix.IO` 仅依赖 .NET，提供 `IAsyncBlobSource<TKey>`、`IBlobSource<TKey>`、组合操作及文件、内存和程序集嵌入源。`Salix.Desktop` 和 `Salix.Android` 提供平台默认源，游戏直接接收所需的源；核心运行时和平台后端均不依赖 `Salix.IO`。

`IAsyncBlobSource<TKey>` 要求实现 `TryOpenReadAsync`、`ExistsAsync` 和 `ReadAllBytesAsync`。`IBlobSource<TKey>` 继承该接口，并要求实现对应的三个同步操作。两者均无默认实现。`BlobSource.OpenRead` 和 `OpenReadAsync` 是扩展方法，直接尝试打开，仅在源确认缺失时用调用方传入的键构造 `BlobNotFoundException`。

`MemoryBlobSource<TKey>` 直接查询字典和复制字节。`FileSystemBlobSource` 同步打开支持异步读取的文件流，整块异步读取直接使用 `File.ReadAllBytesAsync`。程序集嵌入源和 APK 源在调用线程上打开流，显式使用 `BlobSource` 的流式辅助方法完成存在性查询和整块读取。

`Salix.Resource` 只引用 `Salix.IO`，负责加载器注册、缓存和资源释放。`Salix.Resource.Graphics` 与它共用 `Salix.Resource` 命名空间，引用资源层、核心运行时和 `StbImageSharp`，提供使用 `DataFormat` 的 `RawImageData`、PNG 解码与纹理、图集、着色器加载器。

- `ContentManager<TKey>` 为同步单线程实现，维护独立缓存与固定加载器集。仅构造成功的条目进入缓存；卸载/释放前先摘除整批条目，尝试全部释放回调后通过 `AggregateException` 汇总异常。`ResourceCache<TKey, TResource>` 为单类型版本，复用相同语义。
- `BlobSource.Overlay` 与 `MapKeys` 仅借用输入源，异步请求转发到底层源的异步接口。叠加源按序尝试打开，仅在 `TryOpenRead` 返回 `false` 或 `TryOpenReadAsync` 返回 `null` 时尝试下一个源。
- `FileSystemBlobSource` 对规范化路径执行带分隔符的根前缀比较，防止兄弟目录前缀碰撞与 `..` 路径穿越。
- `Texture2DLoader` 与 `TextureAtlasLoader` 在独立像素副本上调用 `TexturePixels.PremultiplyAlpha`（`Srgb` 在线性空间相乘后重编码，`Unorm` 直接相乘），不修改解码器缓冲。

## 可写存储

`IAsyncStorage` 继承 `IAsyncBlobSource<string>`，`IStorage` 同时继承 `IAsyncStorage` 和 `IBlobSource<string>`。子视图对传入路径增加目录前缀，对查询和流式枚举返回的路径去掉前缀。路径按段验证，目录由可见文件隐式形成，Blob 查询不把目录当成文件。

`MemoryStorage` 在发布时替换私有字节数组，已打开的流继续读取原数组。`FileSystemStorage` 在目标目录内创建独占临时文件，关闭写入流后再替换目标。Windows 对已有目标使用 `File.Replace`，读取流允许删除共享；其他情况下使用同目录 `File.Move`。临时名称保留，不参与查询和枚举。文件后端拒绝经过根目录下的符号链接或重解析点，要求目录树由应用控制，不作为对抗外部并发修改的安全沙箱。

`SalixDesktop` 和 `SalixActivity` 分别为用户数据与可清除缓存创建 `FileSystemStorage`。宿主决定根目录，核心运行时不持有或调度存储。位置和写入契约见[可写存储](../modules/resources.md#可写存储)。

## `Salix.AssetPipeline` 与 MSBuild 集成

`AssetProject` 解析 v1 JSON 清单，检测 `imports` 循环引用并按规范化路径去重；`AssetFiles` 使用 `Microsoft.Extensions.FileSystemGlobbing` 展开文件选择器。`AssetCompiler` 负责规划加工。

`ShaderProgramBuilder` 按程序跟踪两个阶段的源文件、入口、`#include` 依赖和规范化的目标集合，使用 `ShaderCompiler` 调用 `dxc` 编译 HLSL。`SpirvModule` 为每个阶段解析一次 SPIR-V，Canvas 反射和各转译目标分别使用独立的编译器副本。`canvasShader` 未指定顶点阶段时使用管线自带的 `SpriteVertex.hlsl`。

`ShaderTranspiler` 按位置匹配顶点输出与片元输入的类型和插值方式。GLSL 两阶段使用一致的 varying 名称；SPIRV-Cross 在顶点阶段转换深度，`salix_InternalTargetYSign` 由绘制目标决定。`glslangValidator -l` 校验最终 GLSL 源码与跨阶段链接。GLSL 绑定表按块名保留原始 `bN`，按组合采样器名保留独立的 `tN` 和 `sM`。HLSL 直接使用寄存器，绑定表为空。

`AssetBuild` 在写入前检查产物路径冲突，按加工参数、工具程序集标识、源文件及 DXC 报告的依赖计算指纹。全部暂存成功后才写入交付目录；清理陈旧产物时仅删除先前记录且内容未被外部修改的文件。

`Salix.AssetPipeline.targets` 通过仅用于构建的 `ProjectReference` 调用 CLI。工具在构建机上运行，不继承应用的 RID 或自包含部署设置，也不参与应用的可执行依赖一致性检查。应用的目标平台仍决定着色器变体。

`_SalixBuildAssets` 将宿主清单和 `SalixAssets="true"` 的直接项目引用清单传给同一次 CLI 调用。所有入口共享导入去重、冲突检查和宿主的增量缓存。`_SalixRegisterAssetOutputs` 在 `AssignTargetPaths` 和 Android 的 `_ComputeAndroidAssetsPaths` 前登记 `$(IntermediateOutputPath)SalixAssets/Content/` 下由 `outputs.txt` 列出的文件。嵌入模式使用 `EmbeddedResource`；否则 Android 使用带 `LogicalName` 的 `AndroidAsset`，桌面使用 `Content`。导入 targets 的项目会禁用 Visual Studio 的快速最新检查，避免漏检外部文件、Glob 或 `#include` 变化。

## 产物格式

### 着色器 `.shader` 与 `.canvasshader`

`.shader` 是完整程序包。`.canvasshader`（`S2D2`）在程序包前保存一份材质参数布局和额外纹理名称。程序包的整数为小端 32 位，文本为字节长度加 UTF-8 数据。

`SSP2` 包头后为目标数量，随后按目标编号严格递增写入编号（`1` Hlsl50、`2` Glsl330、`3` GlslEs300）、负载字节数和负载。负载依次为顶点源码、片元源码、Uniform 块数量及各项（名称、缓冲槽）、组合采样器数量及各项（名称、纹理槽、采样器槽）。

`ShaderProgramLoader` 检查整个包的分段边界，仅解析 `GraphicsCapabilities.ShaderFormat` 指定的负载。格式为 `null` 时选取首个已知目标。源码直接借用包内字节，绑定表和源码一起交给 `ShaderProgram` 创建程序。缺失所需目标或包格式错误时不调用后端。

### 图集 `.txt`（`TextureAtlasMetadata`）

```text
# salix-atlas v1
size <w> <h>
<name> <x> <y> <w> <h>
```

### 精灵集合 `.sprites`

```text
# salix-sprites v1
packing atlas
sprite actor/run 1 1 26 25
alias runner actor/run
```

`packing none` 下 `sprite` 行省略坐标；`alias` 不单独排版或复制图片。`AtlasPacker` 按高、宽、名称降序排列，四边与四角各复制 1 纹素，从最宽矩形的含边宽度起寻找 `4096×4096` 内面积最小的单页方案，区域表仅记录原图内容矩形。

### 位图字体 `.font`

```text
# salix-font v3
metrics <ascent> <lineHeight>
U+0020 <advance> <offsetX> <offsetY>
U+0041 <advance> <offsetX> <offsetY> <x> <y> <width> <height>
kern U+0041 U+0056 <adjustment>
```

`FontAtlasBuilder` 校验 SFNT 目录与表边界，通过 `StbTrueTypeSharp` 栅格化，RGB 填白、Alpha 存储覆盖率。启用 `kerning` 时 `FontKerning` 优先读取 GPOS `kern` 特性中的 PairPos，缺失时回退传统 `kern` 表（每来源最多 `262,144` 对，不跨来源）。`BitmapFontLoader` 同时兼容 v2（无 `kern`）与 v3（含可选 `kern`）。

### 音频片段 `.audio`

8 字节固定头加原始源文件内容（不解码、不转码）：

| 偏移 | 内容 |
| --- | --- |
| `0–3` | ASCII `SLAU` |
| `4` | 版本 `1` |
| `5` | 加载模式：`0`=`decoded`、`1`=`compressed`、`2`=`streaming` |
| `6` | 编码：`1`=`WAV`、`2`=`MP3`、`3`=`FLAC` |
| `7` | 保留（`0`） |

`AudioClipLoader` 校验包头；流式模式保存打开流的委托，每次播放重新打开并校验包头后将流移交后端。

## 失败输出

资源解析与加工失败统一输出 `error SALIX001: <说明>`（附带资源项目路径）。