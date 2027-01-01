# 资源与素材构建

构建期由 `Salix.AssetPipeline` 将源素材（PNG、字体、音频、HLSL）加工为运行时产物。运行时由 `Salix.IO` 提供字节读取，`Salix.Resource` 负责加载与缓存，`Salix.Resource.Graphics` 提供 PNG 解码与图形资源加载器。

## 运行时加载：`ContentManager<TKey>`

宿主可以在启动游戏前创建 `IBlobSource<string>` 并通过构造函数传给游戏。游戏在 `OnLoad` 中用该源创建 `ContentManager<string>`，在 `OnUnload` 中释放管理器。例如，桌面单项目也可以直接在 `OnLoad` 中读取程序目录下的 `Content/`：

```csharp
using Salix;
using Salix.IO;
using Salix.Rendering;
using Salix.Resource;

IBlobSource<string> source = SalixDesktop.CreateAssetSource();
_content = new ContentManager<string>(config => config.UseRendering2D(device, source));
_renderer = _content.Own(new Renderer2D(device));

SpriteSet sprites = _content.Load<SpriteSet>("sprites");
Sprite bird = sprites["bird"];

Asset<string, BitmapFont> title = new("ui-30");
BitmapFont font = _content.Load(title);
```

`Asset<TKey, T>` 是携带结果类型的键，便于集中声明（参考 `samples/Salix.Sample.FlappyBird/GameAssets.cs`）。

缓存与所有权规则：

- `UseRendering2D` 一次注册 `UseGraphics`（`Texture2D`、`TextureAtlas`、`ShaderProgram`）、`UseSpriteSets`、`UseBitmapFonts` 与 `UseCanvasShaders`。音频加载器通过 `UseAudio(audio, source)` 注册。
- `Load` 返回的实例由管理器释放；`Own` 可接管非按键缓存的对象（例如 `Renderer2D`）。设备、blob 源与加载器仍由调用方管理。
- 资源统一通过声明中的逻辑键加载，不附带产物扩展名。同一键在卸载前只能对应一种结果类型，否则抛出 `InvalidOperationException`。加载失败不写入缓存，也不占用键。
- `TryGetLoaded<T>(key, out value)` 仅查询不加载；`Unload(key)` 释放单个条目；`UnloadAll()` 清空所有条目并保留加载器。
- 管理器为同步单线程设计，无自动引用计数。卸载前应确保引用该资源的绘制 Pass 已结束。

## Blob 源

| 类型 | 键 | 用途 |
| --- | --- | --- |
| `FileSystemBlobSource` | `string` | 读取根目录下的相对路径，拒绝越出根目录的路径穿越 |
| `EmbeddedResourceBlobSource` | `string` | 读取指定程序集的嵌入资源，区分大小写，直接拼接前缀（默认空；使用管线默认布局时传入 `"Content/"`） |
| `AndroidAssetBlobSource` | `string` | `Salix.Android` 提供，读取 APK 的 `assets/Content/`，在 `SalixActivity` 中可调用 `CreateAssetSource()` |
| `MemoryBlobSource<TKey>` | 任意非空类型 | 内存字典，适用于测试或动态内容 |

`IBlobSource<TKey>.TryOpenRead` 仅在资源不存在时返回 `false`，其他错误向上传播；`OpenRead` 和 `ReadAllBytes` 在资源不存在时抛出 `BlobNotFoundException`。调用者负责释放打开的流，不应假设流支持随机访问。可以将多个源组合为同一个读取入口：

```csharp
var patches = new FileSystemBlobSource("Patches");
var bundled = new EmbeddedResourceBlobSource(typeof(MyGame).Assembly, "Content/");
var source = BlobSource.Overlay(patches, bundled);
var icons = source.MapKeys((int id) => $"icons/{id}.png");
```

- `Overlay` 按顺序查找每份 blob，仅在源确认缺失（`TryOpenRead` 返回 `false`）时回退至下一源；读取或解析错误直接向上传播。
- `MapKeys` 将逻辑键完整映射为源键。

## 加载器

直接调用 `new XxxLoader(...).Load(...)` 不经过缓存，返回值由调用方负责释放。

- **纹理**：`PngImageDecoder` 默认声明格式 `R8G8B8A8Srgb`，`Texture2DLoader` 与 `TextureAtlasLoader` 默认使用 `TextureLoadMode.PremultiplyAlpha`（在线性空间预乘）。非颜色数据图或已预乘输入应指定 `DataFormat.R8G8B8A8Unorm` 与 `TextureLoadMode.Preserve`。若只需覆盖独立纹理策略，可在 `ContentConfiguration` 中调用 `ReplaceLoader`。
- **精灵集合**：`SpriteSet` 一次性加载集合的全部纹理，支持 `aliases` 别名（与原名共享实例）。
- **纹理集**：`TextureAtlas` 读取 `<name>.png` 与同名 `.txt`（首行 `# salix-atlas v1`，每行 `<name> <x> <y> <w> <h>`），释放时同步释放纹理。
- **位图字体**：`BitmapFontLoader` 读取 `<name>.png` 与 `<name>.font`，按 `R8G8B8A8Unorm` 预乘，上传后四个通道均为覆盖率。
- **着色器**：`UseGraphics` 将 `content.Load<ShaderProgram>("world")` 映射到 `world.shader`。`UseCanvasShaders` 将 `content.Load<CanvasShader>("haze")` 映射到 `haze.canvasshader`，其中还包含 [Canvas 参数布局](rendering-2d.md#材质自定义着色器与后处理)。直接调用 `ShaderProgramLoader.Load` 或 `CanvasShaderLoader.Load` 时传入完整的 Blob 键；`ShaderProgramLoader.LoadFromBytes` 可读取内存中的程序包。加载器按 `device.Capabilities.ShaderFormat` 选择完整变体，缺少所需目标时抛出 `InvalidDataException`，不回退到其他语言。

单一资源类型的独立缓存可使用 `ResourceCache<TKey, TResource>`。

## 构建期资源项目

在项目中放置源素材与 `Assets/assets.salix.json`，并于 `.csproj` 末尾导入 targets：

```xml
<Import Project="../../src/Salix.AssetPipeline/Salix.AssetPipeline.targets" />
```

`dotnet build`、`dotnet run` 和 `dotnet publish` 会自动执行增量加工。可在导入前通过 MSBuild 属性配置交付方式：

| 属性 | 默认值 | 说明 |
| --- | --- | --- |
| `SalixAssetProject` | `Assets/assets.salix.json` | 资源声明路径（相对 `.csproj`） |
| `SalixAssetProfile` | 空 | 选择声明中定义的 Profile，不随 Debug/Release 自动切换 |
| `SalixShaderTargets` | 按目标平台选择 | 指定以分号分隔的[着色器输出目标](#着色器输出目标)，对本次资源构建中的所有程序生效 |
| `SalixEmbedAssets` | `false` | 为 `true` 时嵌入构建项目的程序集；否则桌面复制到输出和发布目录，Android 注册为 `AndroidAsset` |
| `SalixContentRoot` | `Content` | 输出目录、APK 中相对 `assets/` 的目录或嵌入前缀（末尾不带 `/`） |

```xml
<PropertyGroup>
  <SalixAssetProfile Condition="'$(Configuration)' == 'Release'">production</SalixAssetProfile>
  <SalixEmbedAssets>true</SalixEmbedAssets>
</PropertyGroup>
```

也可直接通过命令行调用工具（独立构建不执行程序集嵌入）：

```powershell
dotnet build src\Salix.AssetPipeline\Salix.AssetPipeline.csproj
$tool = (Resolve-Path artifacts\bin\Salix.AssetPipeline\debug\Salix.AssetPipeline.dll).Path
dotnet $tool build MyGame\Assets\assets.salix.json --profile development --output MyGame\Content
```

`build` 后可以连续指定多个清单路径，再传入选项。`--output-list <文件>` 可导出本次应交付的相对路径列表（每行一个）。

### 跨项目资源

共享游戏库保存代码、素材与清单，不导入管线 targets。每个宿主在直接引用共享库时标记 `SalixAssets="true"`，并在自己的项目中导入 targets：

```xml
<ItemGroup>
  <ProjectReference Include="..\MyGame\MyGame.csproj" SalixAssets="true" />
</ItemGroup>
<Import Project="..\..\src\Salix.AssetPipeline\Salix.AssetPipeline.targets" />
```

标记按引用生效，不递归收集其他项目。每个引用默认读取对应项目目录下的 `Assets/assets.salix.json`，可在该 `ProjectReference` 上用 `SalixAssetProject="Data/game.json"` 指定其他相对路径。有标记引用时，宿主可以没有自己的清单；若存在默认清单或显式指定了 `SalixAssetProject` 属性，也会一起加工。清单中的素材和 `imports` 路径相对各自的清单解析。

宿主统一选择 Profile、着色器目标和交付方式，使用自己的增量缓存。所有清单共享逻辑键、Profile 名和产物路径，冲突会使构建失败。Android 项目自身的 `Assets/` 还受 Android SDK 的打包规则约束，建议将源素材放在共享库中。

以 [2048](../../samples/Salix.Sample.2048/Assets/assets.salix.json) 为例，[桌面宿主](../../samples/Salix.Sample.2048.Desktop/Salix.Sample.2048.Desktop.csproj) 启用嵌入，使用 `new EmbeddedResourceBlobSource(typeof(Program).Assembly, "Content/")` 读取宿主程序集；[Android 宿主](../../samples/Salix.Sample.2048.Android/Salix.Sample.2048.Android.csproj) 使用 `SalixActivity.CreateAssetSource()` 读取 APK。两者都向共享游戏传入 `IBlobSource<string>`。

### 着色器输出目标

每个 `shaderProgram` 或 `canvasShader` 生成一个文件，各目标变体包含顶点与片元源码及绑定信息。清单的 `entryPoint` 指定 HLSL 源文件中的入口，产物入口统一为 `main`。所有目标共享一份 Canvas 参数布局。

| 构建目标 | 默认变体 |
| --- | --- |
| 通用桌面、Windows、直接调用 CLI | `Hlsl50`（DirectX 11）和 `Glsl330`（OpenGL 3.3） |
| Linux RID（`linux-*`） | `Glsl330` |
| Android 或浏览器目标框架、`android-*` 或 `browser-wasm` RID | `GlslEs300`（GLSL ES 300 源码） |

默认选择与构建机器的操作系统无关。生成 GLSL ES 源码不代表提供了 GLES 或浏览器运行时。可以在项目中设置 `<SalixShaderTargets>Glsl330</SalixShaderTargets>` 只交付 OpenGL 变体，或从 CLI 显式指定多个目标。目标顺序和重复项不影响增量构建。`Salix.Rendering` 的内置着色器始终包含全部三种变体，不随应用裁剪。

```powershell
dotnet $tool build MyGame\Assets\assets.salix.json --shader-targets "Hlsl50;Glsl330;GlslEs300" --output MyGame\Content
```

转译时，片元输入与顶点输出按位置、类型和插值方式匹配。资源使用 `space0`，不支持绑定数组或在同一阶段重复占用同类寄存器。纹理槽和采样器槽相互独立。GLSL 目标需要显式配对采样，不支持无采样器的 `Texture2D.Load`。

生成任一 GLSL 目标时，`PATH` 中必须有 `glslangValidator`，用于离线编译并链接两个阶段。此检查不替代设备驱动的最终编译。任一目标失败时保留上次成功的产物。生成 `Hlsl50` 不需要 Windows SDK，DirectX 11 在运行时将源码编译为 DXBC。

### 声明文件示例

仓库内 VS Code 自动为 `assets.salix.json` 与 `*.assets.salix.json` 关联 [v1.schema.json](../../schemas/assets/v1.schema.json)。

```json
{
  "version": 1,
  "imports": ["**/assets.salix.json"],
  "profiles": {
    "development": { "sprites": { "packing": "none" } },
    "production": { "packaging": "loose", "sprites": { "packing": "atlas" } }
  },
  "resources": [
    {
      "key": "world",
      "type": "spriteSet",
      "source": { "root": "Sprites", "include": ["**/*.png"], "exclude": ["Drafts/**"] }
    },
    {
      "type": "bitmapFont",
      "source": "Fonts/Game.ttf",
      "ranges": ["U+0020-U+007E"],
      "variants": {
        "ui-24": { "pixelSize": 24 },
        "ui-90": { "pixelSize": 90, "ranges": ["U+0030-U+0039"] }
      }
    },
    {
      "type": "raw",
      "perFile": { "root": "Levels", "include": "**/*.json", "key": "levels/{path}" }
    }
  ]
}
```

每条 `resources` 声明通过以下方式之一展开为逻辑键：

- `key`：生成单个逻辑资源。
- `variants`：键名为完整逻辑键，子对象按属性覆盖公共配置（不允许变更 `type` 或嵌套 `variants`）。
- `perFile`：每个匹配文件生成一个资源，键模板支持 `{path}`（不含最后一个扩展名）、`{name}`、`{file}`、`{ext}`。

通过 `imports` 引入的所有文件共享同一逻辑键空间与 Profile 名称空间，重名直接报错。JSON 中的相对路径相对于声明文件自身。

### 支持的资源类型

以 `K` 表示展开后的逻辑键：

| `type` | 输入与主要字段 | 生成产物 |
| --- | --- | --- |
| `raw` | 单个文件，按字节复制 | `K`（如需扩展名请写在 `K` 中） |
| `audioClip` | `.wav` / `.mp3` / `.flac`，可选 `loadMode`（`decoded`、`compressed`、`streaming`） | `K.audio`（加 8 字节头，不解码不转码） |
| `texture2D` | 单张 PNG | `K.png` |
| `spriteSet` | PNG 匹配规则，可选 `aliases` | `K.sprites` + `K/原名.png`（`none`）或 `K.png`（`atlas`） |
| `textureAtlas` | PNG 匹配规则，或 `regions` 显式映射 | `K.png` + `K.txt` |
| `bitmapFont` | `source` 或多来源 `sources`、`pixelSize`、字符集合 | `K.png` + `K.font` |
| `shaderProgram` | `vertex` 与 `fragment` 各指定 HLSL `source` 和可选的 `entryPoint`（默认 `main`，可共用源文件） | `K.shader` |
| `canvasShader` | 必填 `fragment`，可选 `vertex`（省略时在构建期加入内置精灵顶点着色器） | `K.canvasshader`（完整程序与片元参数布局） |

补充约束：

- **图集打包**：`sprites.packing` 默认为 `atlas`。每个精灵与字形在四边和四角各复制 1 纹素防线性过滤串色，区域表仅记录原图尺寸。单页上限 `4096×4096`。区域名不可包含空白、以 `#` 开头或使用 `size`。
- **位图字体**：`pixelSize` 范围为 `1..1024`。多字体回退使用 `sources`，按顺序选用首个包含对应字符的字体，支持为每个来源配置 `scale` 与 `baselineOffset`。字符由 `ranges`、`characters`、`characterFiles`（UTF-8 文本）取并集，最多 16,384 个标量；建议包含 `?` 作为缺字替代。`kerning: true` 烘焙同一来源内的非零水平字偶距。
- **着色器编译**：管线调用 `PATH` 中的 `dxc` 并附带 `-fvk-use-gl-layout` 生成 SPIR-V，双后端均使用 `std140` 布局。更换 `dxc` 或 `glslangValidator` 版本后需删除输出目录旁的 `<目录名>.salix-cache.json` 以强制重建。
- **`canvasShader`**：支持 `#include <Salix/Sprite.hlsli>` 使用 `SpriteInput` 与 `SampleSprite(input)`。片元仅使用 `space0`，不支持数组；最多一个 `b0`，字段仅支持平铺的 `float`、`int`、`float2`、`float3`、`float4`（对齐后不超过 16 KiB）；`t0/s0` 保留给主纹理，额外纹理与采样器自 `t1/s1` 连续配对，上限 `t15/s15`。
- **缓存与交付**：输出目录旁的 `<目录名>.salix-cache.json` 仅供构建工具使用，不随应用分发。`dotnet publish --no-build` 不会重新运行资源构建。当前不支持资源热重载。

### 示例共享字体授权

`Text`、`2048`、`Skytrail` 与 `CraftGame` 共用 [SalixSampleSans.ttf](../../samples/Shared/Fonts/SalixSampleSans.ttf)（Noto Sans SC 子集，[SIL OFL 1.1](../../samples/Shared/Fonts/OFL.txt)），各项目通过 `imports` 引入共享许可证声明并随产物分发。