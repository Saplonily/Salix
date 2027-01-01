---
name: salix-samples-content
description: Use for samples, sample-local assets, asset manifests, sample command-line conventions, and sample-specific rendering or game behavior.
---

# Salix samples and content

See `docs\samples.md` for entry points, controls, and asset modes.

## Sample map

- `Salix.Sample.HelloQuad`: minimal `Canvas2D` rotating checkerboard (procedural texture, `ViewportLayout.Fit`), `F11` window mode and `V` frame pacing controls.
- `Salix.Sample.Hosting`: external `Start`/`Tick` driving, runtime frame pacing, suspension/resumption, and window controls.
- `Salix.Sample.PhysicsBench`: fixed-step simulation of up to 100,000 independent bodies, batched drawing, and a performance HUD.
- `Salix.Sample.FlappyBird`: lightweight EC, 60 Hz scene-owned fixed updates, world/HUD draw channels, sprite set, bitmap font, and `F12` PNG screenshots. Collision stays game-specific.
- `Salix.Sample.Skytrail`: entity-first platforming (1920×1080 world, 640×360 camera), 120 Hz fixed step, `Salix.Actions` controls, `Box2` sweeps against `SolidCollider` with `SafePosition`, `Raycast` ground shadow, `Overlap` triggers/`GoalArea`, and multi-pass offscreen Glow/Bloom compositing (`GlowMaterial`).
- `Salix.Sample.Text`: `TextLayout` per-glyph animation, typewriter, `Clipped` fill, `TextPen` multi-color kerning, and layout guide overlay (`G`).
- `Salix.Sample.Audio`: rain soundscape using `Salix.Audio` streaming rain FLAC, compressed drops, decoded shuffled steps, bus tree, indoor snapshot, and `DummyAudioBackend` under `SALIX_HEADLESS=1`.
- `Salix.Sample.Pointers`: Pointer Lab maps input through `ViewportLayout.InverseTransform` and demonstrates Inspector, Transform, Controller, Ink, Gestures, Timeline and Playground. Use `Salix.Actions` pointer trackers for press ownership; keep picking and gesture rules sample-local. Playground manually drives an EC scene with a shared tracker for cards and camera grips. Both hosts configure `PointerLab.FixedRate` (20 Hz) for the input timeline and package the shared font through `SalixAssets="true"`.
- `Salix.Sample.2048`: derives directly from `Game` (no EC), pure `Board` rules, responsive `PuzzleLayout` shared by pointer input and drawing, `Salix.Gameplay` animations, six baked font sizes. `Salix.Sample.2048.Desktop` embeds assets (`-- --font-license`); `Salix.Sample.2048.Android` uses APK assets. Both hosts import the targets and mark the shared project reference `SalixAssets="true"`.
- `Salix.Sample.CraftGame`: low-level `RenderingDevice` 3D skybox (`TextureCube`) and voxel mesh followed by `RenderPassOptions.Load` `Canvas2D` HUD, cursor capture with keyboard-look fallback, embedded assets (`-- --font-license`).

Use `salix-ec` and `salix-collision2d` for framework contracts. Keep gameplay state, HUDs, response to collisions, keyboard/mouse policy, and sample content formats in the sample that owns them. Use EC or generic collision queries when they fit the sample, not as requirements for every executable.

## Backend and runtime selection

Desktop samples reference `Salix.Desktop` and use `SalixDesktop.CreateBuilder()` for regular, trimmed, and Native AOT builds. Windows defaults to Win32 with DirectX11 and supports `SALIX_GRAPHICS=OpenGL33`; Linux uses OpenGL33. `SALIX_HEADLESS=1` takes priority over `SALIX_GRAPHICS` and selects both Dummy backends. Keep each sample's publish output in its own directory to avoid content collisions.

`samples/Salix.Sample.HelloQuad.Android/` links the desktop sample's game class, not its entry point or desktop dependencies. It uses `SalixActivity` and builds independently of `Salix.slnx`. See `docs/guide/android.md` and use `dotnet-android`.

`SALIX_SAMPLE_FRAMES` is a sample convention, not a framework setting. `SALIX_SCREENSHOT_FRAME` and `SALIX_SCREENSHOT_PATH` are used by Flappy Bird's screenshot path. Check the owning entry point, game, or scene before assuming a sample supports an environment variable.

## Asset manifests and generated content

For samples with build-time assets, `Assets/assets.salix.json` declares source resources and imports. The imported `Salix.AssetPipeline.targets` runs before compilation: `spriteSet` produces `.sprites` + packed PNG (or loose images under `packing none`), `bitmapFont` produces PNG + `.font`, `audioClip` produces `.audio` (8-byte `SLAU` header + raw source), `shaderProgram` produces one `.shader` package, `canvasShader` produces `.canvasshader`, and `raw` copies as-is. Output goes to `Content/` on desktop or `assets/Content/` in the APK by default; `SalixEmbedAssets=true` embeds it in the assembly.

When changing source art, font ranges, shader source, or a resource declaration, rebuild the owning sample. Do not edit `artifacts/obj` or `artifacts/bin` output manually. Verify that copied content is present under `Content/` next to the executable, while an embedded-content sample can run without an external content directory.

## Runtime content

`ContentManager<TKey>` in `src/Salix.Resource` accepts a constructor configuration delegate. Register `UseGraphics` (textures, atlases, linked programs), `UseSpriteSets`, `UseBitmapFonts`, `UseCanvasShaders`, `UseRendering2D` (all four), or `UseAudio`. Keep the manager alive through drawing/playback and dispose it before the device or `AudioServer`. Do not dispose borrowed results or pass them to `Own` again.

`BlobSource.Overlay` checks borrowed sources in order per blob, falling back only on a miss. Use `MapKeys` for custom layouts; do not derive file names in generic loaders. Default atlas keys are image paths. Sprite sets, fonts, and audio clips use their declared logical keys (without extensions). Program keys map to `.shader`; `canvasShader` keys map to `.canvasshader`.

## Shader conventions

Author shaders in HLSL. `SalixShaderTargets` selects complete target variants per application; include `Hlsl50` for DirectX 11 and `Glsl330` for OpenGL 3.3. Default desktop builds require `dxc` and `glslangValidator`. The asset pipeline supplies the default vertex stage for fragment-only `canvasShader` declarations. Check vertex attribute locations, uniform ordering, sampler bindings, public top-left coordinates, and the public `[0, 1]` depth range when changing a shader. A shader build failure should remain visible rather than being replaced by a fallback blob.

## Screenshots and visual evidence

Flappy Bird captures the backbuffer after its pass and frame have ended and before host presentation. Its PNG writer expects top-row-first RGBA8 data from `RenderingDevice.CaptureBackbuffer`. Screenshot output paths are application paths, not fixed build-output locations, and parent directories must exist. Visual graphics tests use fixed scenes and reference images; update-reference mode requires deliberate human inspection of the resulting image.

## Validation

```powershell
dotnet build Salix.slnx
dotnet test --project tests\Salix.Tests
dotnet test --project tests\Salix.Tests.Resources
dotnet test --project tests\Salix.Tests.AssetPipeline
dotnet test --project tests\Salix.Tests.Audio
dotnet test --project tests\Salix.Tests.Graphics
dotnet run --project samples\Salix.Sample.2048.Desktop
```

For a bounded sample run, set `SALIX_SAMPLE_FRAMES` before `dotnet run`. Native graphics validation requires the target platform and driver; core and resource tests should remain runnable without a window or GPU.
