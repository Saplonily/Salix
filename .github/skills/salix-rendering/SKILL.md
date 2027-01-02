---
name: salix-rendering
description: Use for high-level 2D drawing in src/Rendering/Salix.Rendering and its interaction with Salix.Resource.Graphics, including Renderer2D, RenderFrame, RenderPass, Canvas2D, ViewportLayout, materials, sprite batching, and bitmap text. For the scene's entity drawing index, use salix-ec.
---

# Salix.Rendering

## Module boundary

Rendering references `Salix` and `Salix.Resource.Graphics`. It consumes `RenderingDevice`, graphics wrappers, and blob-source contracts, but does not create windows, select backends, call native APIs, own application lifecycle, or define file-system policy.

## Frame, pass, and canvas

- Reuse a device-bound `Renderer2D`. Begin a `RenderFrame` with actual output pixel dimensions, then open a `RenderPass` for `frame.Output` or a caller-owned `RenderTarget2D`. Passes are serial; each owns its DrawList. Dispose passes before the frame, sample an offscreen color attachment only after its writing pass, and leave presentation to the host.
- `Canvas2D` is a readonly value that borrows its pass. Derived canvases carry transform, clip, material, and opacity without mutating their parent. Compose transforms as `local * parent`; clips map from local coordinates to target pixels at the call site and do not move with subsequent transforms.
- `ViewportLayout.Fit`, `IntegerFit`, `Cover`, and `Stretch` compute design-to-output mapping without a graphics context. `pass.CreateCanvas(layout)` uses its absolute target mapping and clip, while the GPU viewport still covers the full target. Keep pixel-center, half-open quantization consistent with `TryToLogical` and canvas clipping.

## Sprite submission and resources

- Use `Canvas2D.Sprite` for sprites, `Canvas2D.Shapes` (`Rectangle`, `RectangleOutline`, `Line`, `Triangle`, `Quad`) for solid geometry, and `canvas.Text` / `CreateTextPen` / `Glyph` for bitmap text. Solid shapes sample an internal 1×1 white texture at `(0.5, 0.5)` and break sprite batches when interleaved. Sprite submission supports signed extents, atlas regions, explicit UVs, clockwise rotation, and an absolute local pivot. Only consecutive draws with compatible texture, material, parameter snapshot, and clip batch together (up to 2048 quads per batch); never reorder them.
- `CanvasMaterial` combines a borrowed `CanvasShader` (or the built-in sprite program), sampler states and blend state. The default is nearest-clamp sampling and premultiplied source-over. Public tint and clear colors are straight linear RGBA; the renderer premultiplies them for submission. Raw texture uploads are verbatim; texture-loading paths and font coverage supply premultiplied pixels for the default blend. Keep atlas extrusion consistent with filtering and region coordinates.
- Keep textures, fonts, and targets alive through the pass that uses them and on the same device as the renderer. The renderer owns its batching resources and caches, not the device or external textures, fonts, and targets. `RenderTarget2D.Color` is borrowed from the target.

## SpriteSet, TextureAtlas and BitmapFont

`SpriteSet` owns its private textures. Resolve and cache `Sprite` references by name, including aliases, and draw them whole. Sprites expose size, not texture layout or cropping. Keep the set alive through the pass.

`TextureAtlas` owns the texture and maps names to pixel rectangles. For repeated drawing, resolve names once with `GetTextureRegion` or `TryGetTextureRegion` from `Salix.Rendering`. `TextureRegion` borrows the texture and stores an absolute `Source`; `Subregion` uses parent-relative coordinates and cannot extend outside the parent. Draw it with `Canvas2D.Sprite` without giving the region ownership or a separate batch key.

`BitmapFontLoader.Load<TKey>` consumes `IBlobSource<(TKey Key, BitmapFontPart Part)>` for the image and combined glyph metadata (accepts `# salix-font v2` and v3 with optional `kern` lines). `BitmapFontParts()` and `SpriteSetParts()` map logical keys to the default layout. `UseRendering2D` combines `UseSpriteSets`, `UseBitmapFonts`, `UseCanvasShaders` and `UseGraphics`. Measurement, `Text`, `TextPen`, and `TextLayout` share Unicode scalar, kerning, line-break, and missing-glyph behavior.

Keep file access in the provider and default layouts outside the loaders. `ContentManager<TKey>` in `src/Resources/Salix.Resource` owns cached resources and instances handed to `Own`; the renderer only borrows external textures and fonts.

## Shader and asset workflow

`CanvasShader.CreateParameters()` creates independent `CanvasParameters` collections reusable across materials borrowing the same shader instance. Keep `CanvasParameter<T>` handles scoped to their collection. `Canvas2D.WithMaterial(material, parameters)` captures values and borrowed texture references at derivation. Preserve snapshots across transforms, clips and opacity changes. Only the program, target format and blend state affect pipeline reuse. Validate device ownership and attachment feedback for additional textures too.

The built-in sprite program is declared in `src\Rendering\Salix.Rendering\Assets\assets.salix.json`. A `canvasShader` bundles one reflected parameter layout and a complete multi-target program in `.canvasshader`. `Salix.Rendering` embeds all three targets regardless of application trimming. `CanvasShaderLoader` delegates device-specific program selection to `ShaderProgramLoader`.

Use `src\Tools\Salix.AssetPipeline\Includes\Salix\Sprite.hlsli` for the HLSL interface. Material parameters occupy `b0`, the sprite uses `t0/s0`, and named texture pairs use consecutive slots from `t1/s1` (up to `t15/s15`, `space0`, no arrays). A shader change must be checked against the manifest, source entry point, vertex ABI, bindings, generated program, and embedding/copy behavior. Do not hand-edit generated output under `artifacts`.

## Change checklist

1. Read `docs\arch\rendering.md` and `docs\modules\rendering-2d.md`.
2. Test observable pass lifetime, target and device affinity, ordering, layout and clipping, sprite regions, and text or alpha behavior as affected.
3. Run focused CPU tests; include native graphics tests when shader or rendered output changes.

```powershell
dotnet build src\Rendering\Salix.Rendering\Salix.Rendering.csproj
dotnet test --project tests\Salix.Tests
dotnet test --project tests\Salix.Tests.Resources
dotnet test --project tests\Salix.Tests.Graphics
```
