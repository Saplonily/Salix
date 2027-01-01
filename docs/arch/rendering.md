# 2D 绘制 `Salix.Rendering`

`Salix.Rendering` 单向引用 `Salix` 与 `Salix.Resource.Graphics`。外部用法见 [2D 绘制与字体](../modules/rendering-2d.md)。

## 核心组件与生命周期

- `Renderer2D` 持有 `RenderingDevice` 引用、合批顶点/索引缓冲、按需创建的 1×1 白纹理，以及管线/采样器/绑定集缓存。帧开始时移除依赖已释放外部资源的缓存项。
- `RenderFrame` 借用屏幕输出目标，串行创建 `RenderPass`（禁止嵌套）。
- `RenderPass` 独占一条 DrawList，结束时提交最后一批、结束 DrawList，并使借出的 `Canvas2D` 失效；释放路径不调用 `Present`。
- `Canvas2D` 为只读值类型，携带累积的 `Matrix3x2`（`local * parent.Transform`）、像素中心量化的半开整数裁剪框、材质、不透明度及 Pass 快照偏移。

## 批处理与材质快照

- 每批上限 `2048` 个四边形，复用静态 `UInt16` 索引（`0, 1, 2, 0, 2, 3` 重复）。绘制时仅上传本批实际使用的顶点区间，并以 `DrawListDrawIndexed` 提交有效索引数。
- 纹理、材质、参数快照或裁剪变化、批次满或 Pass 结束时立即提交，不对 `A → B → A` 重排。提交前脱离待绘制状态，防止失败后向下一 Pass 重放。
- 纯色图形（`Canvas2D.Shapes`）复用 1×1 白纹理与 `QuadGeometry` 顶点变换；`Triangle` 和圆形细分片使用退化四边形表示三角形，`RectangleOutline` 连接内外框四角避免半透明接缝叠色。
- `CanvasShader` 拥有 `ShaderProgram` 和构建期反射得到的 `CanvasParameterLayout`。`CanvasMaterial` 借用着色器，保存不可变的采样与混合状态。`CanvasShader.CreateParameters()` 按同一布局创建独立的 `CanvasParameters`，按字段偏移存放数值，按槽位存放借用的纹理引用。
- `WithMaterial(material, parameters)` 要求材质和参数使用同一个着色器实例，在派生时将数值与纹理引用复制到 `MaterialSnapshots`。同一 Pass 内未修改的参数集复用同一快照，每个带数值参数的程序复用一个常量缓冲，提交时上传快照。

## 字体、图集与加载

- `BitmapFont.Layout` 在 `Measure`、即时 `Text`、`TextPen` 与 `TextLayout` 间共享标量推进规则（缺字回退 `?`、字偶距、CR/LF/CRLF）。
- `TextureAtlasExtensions` 将图集条目转换为借用式 `TextureRegion`，嵌套 `Subregion` 直接合成绝对源矩形。
- `UseRendering2D` 组合 `UseGraphics`、`UseSpriteSets`、`UseBitmapFonts` 与 `UseCanvasShaders`。`CanvasShaderLoader` 读取 `.canvasshader` 参数布局，再将其中的完整程序交给 `ShaderProgramLoader`。`Renderer2D` 的内置精灵程序也使用这条加载路径。
- 颜色约定：公开 tint 与清除色为直通线性 RGBA，写入顶点或清除前乘以有效 Alpha；纹理与字体覆盖率在加载期预乘。