# Salix repository instructions

Salix is a code-first .NET 10 game framework. The implementation is the authority for current behavior; use [`docs/arch/`](../docs/arch/) for the code-mapped architecture. Preserve observable behavior unless the task explicitly changes the contract.

## Project map

- [`src/Salix/`](../src/Salix/) is the core assembly: `SalixApplication`, `SalixApplicationBuilder`, lifecycle callbacks, fixed-step loop, input state, backend SPI, `RenderingDevice`, resource handles, and graphics value types.
- [`src/Platforms/Salix.Platform.Win32/`](../src/Platforms/Salix.Platform.Win32/) and [`src/Platforms/Salix.Platform.Linux/`](../src/Platforms/Salix.Platform.Linux/) implement native windows and event pumps. Linux uses X11/GLX; Windows provides Win32/WGL.
- [`src/Platforms/Salix.Platform.Android/`](../src/Platforms/Salix.Platform.Android/) provides the Surface window, keyboard and touch event queue, and EGL feature. [`src/Hosts/Salix.Android/`](../src/Hosts/Salix.Android/) drives the game thread, Choreographer and lifecycle. These, [`samples/Demos/HelloQuad/Android/`](../samples/Demos/HelloQuad/Android/), [`samples/Labs/Pointers/Android/`](../samples/Labs/Pointers/Android/) and [`samples/Games/2048/Android/`](../samples/Games/2048/Android/) target `net11.0-android` separately from `Salix.slnx`.
- [`src/Platforms/Salix.Platform.Dummy/`](../src/Platforms/Salix.Platform.Dummy/) and [`src/Graphics/Salix.Graphics.Dummy/`](../src/Graphics/Salix.Graphics.Dummy/) provide headless fakes.
- [`src/Graphics/Salix.Graphics.OpenGL33/`](../src/Graphics/Salix.Graphics.OpenGL33/) and [`src/Graphics/Salix.Graphics.OpenGLES30/`](../src/Graphics/Salix.Graphics.OpenGLES30/) each compile the device logic in [`src/Graphics/OpenGLShared/`](../src/Graphics/OpenGLShared/) and the native bindings in [`src/Graphics/OpenGLNative/`](../src/Graphics/OpenGLNative/). [`src/Graphics/Salix.Graphics.DirectX11/`](../src/Graphics/Salix.Graphics.DirectX11/) uses Silk.NET Direct3D 11, DXGI and compiler packages. SPIRV-Cross belongs to the build-time asset pipeline.
- [`src/Rendering/Salix.Rendering/`](../src/Rendering/Salix.Rendering/) owns high-level 2D rendering through `Renderer2D`, render passes, `Canvas2D`, viewport layouts, materials, and bitmap text.
- [`src/Modules/Salix.Actions/`](../src/Modules/Salix.Actions/) owns optional slot-based pointer tracking, semantic input bindings, conflict resolution, ordered action events, buffers, and repeat helpers.
- [`src/Audio/Salix.Audio/`](../src/Audio/Salix.Audio/), [`src/Audio/Salix.Audio.MiniAudio/`](../src/Audio/Salix.Audio.MiniAudio/), and [`src/Audio/Salix.Audio.Dummy/`](../src/Audio/Salix.Audio.Dummy/) own optional audio playback, buses, snapshots, cues, and backends.
- [`src/Modules/Salix.EC/`](../src/Modules/Salix.EC/) owns optional scene and entity-component infrastructure. [`src/Modules/Salix.EC.2D/`](../src/Modules/Salix.EC.2D/) adds scene drawing and colliders. See the [EC skill](skills/salix-ec/SKILL.md).
- [`src/Modules/Salix.Collision2D/`](../src/Modules/Salix.Collision2D/) implements .NET-only geometry; typed scene queries live in `Salix.EC.2D`. See the [collision skill](skills/salix-collision2d/SKILL.md).
- [`src/Resources/Salix.IO/`](../src/Resources/Salix.IO/) provides blob contracts and portable sources. Desktop and Android hosts supply default sources. [`src/Resources/Salix.Resource/`](../src/Resources/Salix.Resource/) depends only on IO for loader and cache abstractions; [`src/Resources/Salix.Resource.Graphics/`](../src/Resources/Salix.Resource.Graphics/) provides PNG, texture, shader, and atlas implementations.
- [`src/Tools/Salix.AssetPipeline/`](../src/Tools/Salix.AssetPipeline/) is a build-time executable and MSBuild targets for sprite atlases, fonts, audio clips, and shader assets.
- [`samples/`](../samples/) contains executable examples (`HelloQuad`, `FlappyBird`, `Skytrail`, `Text`, `Audio`, `Pointers`, `2048`, `CraftGame`); [`tests/`](../tests/) contains core, resource, asset-pipeline, audio, and graphics tests.

## Dependency and layer rules

Applications choose optional layers and concrete backends. `Salix.Actions` depends only on `Salix`; `Salix.Audio` depends only on `Salix.Resource` (with `MiniAudio`/`Dummy` referencing `Salix.Audio`); `Salix.Rendering` depends on `Salix` and `Salix.Resource.Graphics`; `Salix.EC` depends only on `Salix`; `Salix.EC.2D` depends on EC, Rendering, and Collision2D. Keep dependencies one-way: the core must not reference backends or higher layers, and pure geometry must not depend on other Salix projects. Graphics and platform backends use `Salix` as their shared contract; graphics obtains platform-specific context through `IPlatformWindow.GetFeature<TFeature>()`, not by referencing a platform project. Keep file I/O and image decoding out of `Salix`.

Keep low-level GPU handles, DrawList recording, framebuffers, pipelines, shaders, and presentation in `Salix.Graphics` types under the core assembly. Keep sprite batching, atlas regions, bitmap fonts, and other draw intent in `Salix.Rendering`. Keep game rules, UI, scene state, and sample-specific formats in the sample that owns them.

[`src/Hosts/Salix.Desktop/`](../src/Hosts/Salix.Desktop/) provides `SalixDesktop.CreateBuilder()` for normal, trimmed, and Native AOT apps. It statically selects Win32 with DirectX11 or OpenGL33 on Windows, Linux with OpenGL33 on Linux, and both Dummy backends when `SALIX_HEADLESS=1` overrides `SALIX_GRAPHICS`. The core builder accepts backend instances only.

## Runtime invariants

- `SalixApplication` owns platform, window, graphics device, input, and the main loop. Initialization is platform -> window -> graphics -> context -> `OnLoad`; shutdown is `OnUnload` -> graphics -> window -> platform.
- Each loop iteration begins input accumulation, pumps non-blocking platform events, applies the last pending resize, performs zero or more fixed updates, performs one variable update, renders when the client area is valid, then presents.
- Fixed updates use `LoopOptions.FixedUpdateRate`, are capped by `MaximumFixedStepsPerFrame`, and clamp wall-clock delta to `MaximumDeltaTime`. Minimized windows and `PauseLoop` focus mode skip the loop iteration.
- `RenderingDevice` is an immediate low-level facade. Resource wrappers own their `ResourceId` and must be disposed by their owner. `DrawListBegin*`/`DrawListEnd` delimit recording; the application never implements a second presentation path.
- `Renderer2D` batches only consecutive draws with compatible texture, material, and clip. Each pass owns its DrawList; `Canvas2D` borrows that pass. Keep graphics resources alive through use and on the same `RenderingDevice`.
- The host supplies the clock and input windows; the scene schedules its members. Model game objects with independent identity as entities and extract components for independently composable or queryable capabilities.

## Change workflow

In skill files, write repository paths as inline code from the project root, not as Markdown links relative to the skill file. Refer to other skills by name.

Read the nearest architecture (`docs/arch/`) and guide/module doc (`docs/guide/`, `docs/modules/`), inspect the existing symbol and its tests, then make the smallest change in the owning project. Public API changes require updating the core types, all relevant backend implementations, rendering/resource callers, samples, and focused tests. Preserve the existing project graph and use the owning module for each new abstraction.

Do not edit `artifacts/` output, generated asset files, copied binaries, or generated metadata by hand. Change source manifests and run the asset pipeline or build to regenerate them. Keep XML and code comments in English; user-facing README and usage documentation is Chinese. Use SR resource accessors for framework exception text rather than constructing localized messages at call sites.

## Commands

```powershell
dotnet build Salix.slnx
dotnet test
dotnet test --project tests\Salix.Tests
dotnet test --project tests\Salix.Tests.Resources
dotnet test --project tests\Salix.Tests.AssetPipeline
dotnet test --project tests\Salix.Tests.Audio
dotnet test --project tests\Salix.Tests.Graphics
dotnet run --project samples\Games\2048\Desktop
```

Build output is under `artifacts\bin\<ProjectName>\<Configuration>` and intermediates under `artifacts\obj\<ProjectName>\<Configuration>`. Core, resource, and asset-pipeline tests are headless; audio tests need no sound card (native cases require Windows or Linux x64/arm64). Native graphics tests use DirectX11 and OpenGL33 on Windows, and OpenGL33 on Linux with manual X11/GLX bindings. Linux skips those tests if `DISPLAY` is unset or blank. For short sample runs use `SALIX_SAMPLE_FRAMES`; choose a graphics backend with `SALIX_GRAPHICS`; use `SALIX_HEADLESS=1` for Dummy backends. Do not report routine successful validation in product documentation or commit messages.
