# 2D 绘制与字体

`Salix.Rendering` 是可选的 2D 绘制层，提供 `Renderer2D`、`RenderFrame` / `RenderPass`、`Canvas2D`、离屏 `RenderTarget2D`、位图字体 `BitmapFont` 与自定义材质 `CanvasMaterial`。适用于精灵、纯色图形和文字绘制。

## 屏幕绘制

`Renderer2D` 在 `OnLoad` 中创建并跨帧复用。每帧在 `OnRender` 中传入当前客户区物理像素尺寸创建 `RenderFrame` 与 `RenderPass`，均以 `using` 结束作用域：

```csharp
using System.Numerics;
using Salix.Rendering;

private Renderer2D? _renderer;

protected override void OnLoad()
{
    _renderer = new Renderer2D(RenderingDevice);
}

protected override void OnRender(in FrameTime frameTime)
{
    int width = Window.ClientWidth;
    int height = Window.ClientHeight;
    if (_renderer is null)
    {
        return;
    }

    using RenderFrame frame = _renderer.BeginFrame(width, height);
    using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.03f, 0.05f, 0.07f, 1));
    Canvas2D canvas = pass.CreateCanvas();
    canvas.Sprite(texture, new Vector2(24, 32), new Vector2(128, 64), Color.White);
}

protected override void OnUnload() => _renderer?.Dispose();
```

屏幕 Pass 接受清除色或 `RenderPassOptions.Load`。例如先通过低层 `RenderingDevice` 绘制 3D 场景，再开启 `Load` Pass 叠加 2D HUD（参考 `samples/Salix.Sample.CraftGame`）。`Load` 仅保留当前帧颜色，不保留深度或模板，也不保证跨 `Present` 保留后备缓冲内容。

## 纯色图形

`Canvas2D` 直接支持纯色几何绘制，无需准备白色纹理：

```csharp
var panel = new System.Drawing.RectangleF(20, 20, 160, 80);
var accent = new Color(0.2f, 0.8f, 1, 1);
canvas.Rectangle(panel, new Color(0, 0, 0, 0.6f));
canvas.RectangleOutline(panel, accent, thickness: 2);
canvas.Line(new(32, 48.5f), new(168, 48.5f), accent);
canvas.Triangle(new(36, 60), new(56, 72), new(36, 84), accent);
canvas.Quad(new(80, 60), new(112, 60), new(104, 84), new(72, 84), accent);
canvas.Circle(new(240, 60), 24, accent);
canvas.Ring(new(240, 60), 32, 3, accent, progress: 0.75f);
canvas.Circle(new(300, 60), 24, resolution: 96, color: accent);
canvas.Ring(new(300, 60), 32, 3, resolution: 96, color: accent);
```

- `Rectangle` 支持负宽高（向反方向延伸）。`RectangleOutline` 向内描边，半透明四角不叠色；线宽达到短边一半时填满矩形。
- `Line` 以线段为中心向两侧展开，端面垂直于线段且不超出端点；线宽 `thickness` 默认 `1`，随 Canvas 变换缩放。
- `Triangle`、`Quad` 与 `Circle` 为实心填充，顺逆时针均可；`Quad` 须沿凸四边形边界依次提供四个顶点，凹形或自交会抛出 `ArgumentException`。`Circle` 与 `Ring` 的圆心和半径使用局部坐标；`Ring` 接受单一半径或椭圆半径，环形进度从顶部顺时针绘制，范围为 `[0, 1]`。圆形和环形默认使用 48 段，也可通过 `resolution` 参数指定完整圆周的细分段数，最小为 3。
- 零长度线段、零线宽、零半径及零面积图形跳过绘制；负数或非有限线宽、半径、无效进度，以及小于 3 的分辨率抛出 `ArgumentOutOfRangeException`。

自定义着色器绘制纯色图形时收到内置白色主纹理和固定 `(0.5, 0.5)` UV；需要随位置变化的 UV 时请使用 `Sprite`。

## 逻辑精灵 `SpriteSet` 与物理区域 `TextureRegion`

常规绘制建议使用 `SpriteSet`（由 `UseRendering2D` 或 `UseSpriteSets` 注册加载器）：

```csharp
SpriteSet sprites = content.Load<SpriteSet>("sprites");
Sprite bird = sprites["bird"];
canvas.Sprite(bird, position);
canvas.Sprite(bird, center - bird.Size * 0.5f, bird.Size, tint, rotation: angle, pivot: center);
```

`Sprite` 仅公开 `Width`、`Height` 和 `Size`，不暴露纹理或 UV；开发期散图与发布期图集共用相同的加载与绘制代码。显式指定目标尺寸时支持负值翻转。

需要直接控制物理纹理与采样矩形时使用 `TextureRegion`：

```csharp
using Salix.Rendering;
using Salix.Resource;

TextureRegion tile = atlas.GetTextureRegion("tile");
TextureRegion icon = new(iconTexture);
TextureRegion crop = new TextureRegion(texture).Subregion(16, 0, 16, 16);

canvas.Sprite(tile, position);
canvas.Sprite(icon, iconPosition, material: linear);
canvas.Sprite(crop, center - crop.Size * 0.5f, crop.Size, tint, rotation: angle, pivot: center);
```

`Subregion` 坐标相对于当前区域左上角，支持嵌套；宽高非正或越界抛出 `ArgumentOutOfRangeException`。`TextureRegion` 仅借用纹理，不负责释放或生成扩边。

## 固定设计分辨率

使用 `ViewportLayout` 将固定设计坐标映射到实际输出尺寸：

```csharp
var layout = ViewportLayout.Fit(320, 180, width, height);
using var frame = renderer.BeginFrame(width, height);
using var pass = frame.BeginPass(frame.Output, new ClearColor(0, 0, 0, 1));
DrawGame(pass.CreateCanvas(layout));
```

| 策略 | 行为 |
| --- | --- |
| `Fit` | 等比居中，完整显示，允许留边 |
| `IntegerFit` | 优先按整数倍放大并对齐像素，需要缩小时退回 `Fit` |
| `Cover` | 等比居中填满，裁切超出区域 |
| `Stretch` | 横纵独立拉伸填满，允许变形 |

上述策略也接受目标内的子矩形（例如分屏），矩形必须完全位于目标内。布局仅限制使用它的 `Canvas2D`，清屏与背景仍覆盖整张目标。

`layout.Transform` 将设计坐标映射到目标像素；`layout.InverseTransform` 反向映射，包含子矩形偏移。用 `FrameInput.Transformed(layout.InverseTransform)` 在设计坐标下读取鼠标和指针接触。变换不裁剪留边区域；需要排除留边时用 `layout.TryToLogical` 检查原始像素位置。

## 变换、分屏与裁剪

`Canvas2D` 为不可变值类型。`Translated`、`Rotated`、`Scaled` 与 `Transformed` 均返回带有新变换的副本，不修改原实例：

```csharp
Canvas2D actor = canvas.Translated(position).Rotated(angle).Scaled(scale);
actor.Sprite(body, Vector2.Zero, bodySize, Color.White);
actor.Sprite(hat, new Vector2(0, -16), hatSize, Color.White);
```

分屏可直接通过目标像素矩形创建多个 Canvas：

```csharp
using var pass = frame.BeginPass(frame.Output, ClearColor.Transparent);
Canvas2D left = pass.CreateCanvas(new Rectangle(0, 0, width / 2, height));
Canvas2D right = pass.CreateCanvas(new Rectangle(width / 2, 0, width - width / 2, height));
DrawWorld(left.Transformed(leftCamera));
DrawHud(left);
DrawWorld(right.Transformed(rightCamera));
DrawHud(right);
DrawGlobalUi(pass.CreateCanvas());
```

`canvas.Clipped(RectangleF)` 将局部矩形变换到目标空间并与已有裁剪求交；后续变换不会移动已建立的裁剪框。当前不支持斜置裁剪矩形，传入旋转后的非轴对齐矩形会抛出异常。

## 离屏绘制

需要固定内部光栅分辨率、整层淡出或后处理时，创建可跨帧复用的 `RenderTarget2D`：

```csharp
using RenderTarget2D target = new RenderTarget2D(device, 320, 180);
using RenderFrame frame = renderer.BeginFrame(width, height);

using (RenderPass world = frame.BeginPass(target, ClearColor.Transparent))
{
    world.CreateCanvas().Sprite(background, Vector2.Zero);
    DrawActors(world.CreateCanvas());
}

using (RenderPass output = frame.BeginPass(frame.Output, new ClearColor(0, 0, 0, 1)))
{
    var layout = ViewportLayout.IntegerFit(target.Width, target.Height, width, height);
    output.CreateCanvas(layout).Sprite(target.Color, Vector2.Zero);
    DrawHud(output.CreateCanvas());
}
```

结束写入 Pass 后才能在后续 Pass 中采样 `target.Color`，不得在同一 Pass 内同时读写。继续上一次内容使用 `RenderPassOptions.Load`，完全覆盖旧内容可使用 `RenderPassOptions.DontCare`。由调用方释放 `target`，不要单独释放借用的 `target.Color`。

## 位图字体

构建期 `bitmapFont` 资源生成字形图集与同名 `.font` 描述文件，通过 `UseBitmapFonts`（或 `UseRendering2D`）注册后加载：

```csharp
var source = SalixDesktop.CreateAssetSource();
using var content = new ContentManager<string>(config => config.UseBitmapFonts(device, source));
BitmapFont font = content.Load<BitmapFont>("ui-30");
canvas.Text(font, "Score: 2048", new Vector2(24, 16));
```

排版按 Unicode 标量从左到右进行，支持 LF / CR / CRLF 换行，缺字优先回退为 `?`，否则跳过。`font.Measure(text, scale)` 返回逻辑尺寸（最宽行步进与总行高，包含尾随空格）。启用构建期字偶距后，相邻字符之间会调整步进，分段测量之和不一定等于整体宽度。

### 复用排版与逐字绘制

同一文本需要同时测量与绘制，或在多帧内保持不变时，可创建 `TextLayout`（借用字体，无需释放）：

```csharp
TextLayout title = font.CreateLayout("Hello 世界！", scale: 1.5f);
Vector2 origin = center - title.Size * 0.5f;
canvas.Text(title, origin + new Vector2(2, 2), new Color(0, 0, 0, 0.6f));
canvas.Text(title, origin);
```

- `Size` 为逻辑尺寸，`InkBounds` 为可见字形位图矩形的并集，`EndOffset` 为末行结束偏移。
- `Lines` 提供各行宽度、基线及字形范围；`Glyphs` 仅包含可见字形。
- 逐字动画可遍历 `title.Glyphs`，调用 `canvas.Glyph(glyph, origin + glyph.Position + offset)`。

### 分色连续输出

同一行内切换颜色或穿插图标时使用 `TextPen`：

```csharp
TextPen pen = canvas.CreateTextPen(font, new Vector2(24, 16));
pen.Write("Score: ");
pen.Write("2048", new Color(1, 0.8f, 0.2f, 1));
canvas.Sprite(icon, pen.Position);
pen.NewLine();
pen.Write("Next level");
```

`TextPen` 跨 `Write` 保留字偶距与 CRLF 状态，`pen.Position` 返回当前局部光标位置。

## 材质、自定义着色器与后处理

`CanvasMaterial` 是不可变的着色器、采样器与混合状态组合，默认使用内置精灵程序、`NearestClamp` 采样与预乘 Source Over 混合。`WithMaterial` 修改派生 Canvas 的默认材质；单次绘制的 `material:` 参数仅覆盖当次调用，不继承已绑定的参数集合。

```csharp
var linear = new CanvasMaterial(SamplerState.LinearClamp, CanvasMaterial.Default.Blend);
canvas.Sprite(texture, position, material: linear);
canvas.Sprite(texture, nextPosition);
```

`CanvasShader` 是符合 `Canvas2D` 顶点输入、片元输出和资源绑定约定的完整着色器程序。将着色器在[资源清单](resources.md)中声明为 `canvasShader`，省略 `vertex` 时使用内置精灵顶点着色器。例如，下面的片元着色器为画面叠加雾色：

```hlsl
#include <Salix/Sprite.hlsli>

cbuffer Haze : register(b0)
{
    float Density;
    float3 FogColor;
};

float4 main(SpriteInput input) : SV_Target
{
    float4 scene = SampleSprite(input);
    return float4(lerp(scene.rgb, FogColor * scene.a, Density), scene.a);
}
```

材质只借用着色器，不保存参数值。通过 `CanvasShader.CreateParameters()` 创建独立的参数集，同一着色器实例的不同材质可以共用一份参数集：

```csharp
CanvasShader shader = content.Load<CanvasShader>("haze");
CanvasMaterial haze = CanvasMaterial.Default.WithShader(shader);
CanvasParameters parameters = shader.CreateParameters();
parameters.Set("FogColor", new Vector3(0.7f, 0.8f, 1));
CanvasParameter<float> density = parameters.Get<float>("Density");

density.Value = 0.6f;
screen.WithMaterial(haze, parameters).Sprite(target.Color, Vector2.Zero);
```

参数绑定约定：

- 无参数的材质可直接调用 `WithMaterial(material)`。着色器有参数时必须使用 `WithMaterial(material, parameters)`，在派生 Canvas 时捕获参数值与纹理引用，后续修改仅影响下一次绑定。
- 高频参数可缓存 `Get<T>(name)` 返回的强类型句柄，通过 `Value` 读写以避免重复查找。
- 参数名区分大小写，支持 `float`、`int`、`float2`、`float3`、`float4`，按原值传递，不做颜色空间转换。
- 主纹理与采样器占用 `t0/s0`；额外纹理从 `t1/s1` 连续配对声明，通过 `parameters.Set("Noise", noiseTexture)` 绑定，采样器通过 `material.WithSampler("Noise", SamplerState.LinearRepeat)` 覆盖。
- 多 Pass 后处理通过串联多个 `RenderTarget2D` 实现，参考 `samples/Salix.Sample.Skytrail`。

## 颜色与透明度

精灵、纯色图形与文字颜色使用 `Salix.Color`，采用直通线性 RGBA（例如半透明红色为 `new Color(1, 0, 0, 0.5f)`）；清除色使用 `ClearColor`。`WithOpacity` 取值 `[0, 1]`，嵌套时相乘。对一组重叠精灵整体淡出时，应先绘制至透明 `RenderTarget2D`，再以 `WithOpacity` 一次合成。

纹理采样前要求预乘 Alpha：`Texture2DLoader` 与 `TextureAtlasLoader` 默认在线性空间完成预乘，`RenderTarget2D.Color` 已为预乘格式。手动通过 `new Texture2D(...)` 上传直通像素时，需先调用一次 `TexturePixels.PremultiplyAlpha(pixels, format)`。

## 合批与范围

同一 Pass 内绘制严格按提交顺序执行，仅合批连续且纹理、材质、参数快照与裁剪均兼容的绘制，`A -> B -> A` 不会重排。纯色图形之间可以合批；在图集精灵间插入纯色图形会切换至内置白纹理并打断合批。

`Salix.Rendering` 当前不包含自定义 Mesh、UI 控件与布局系统。