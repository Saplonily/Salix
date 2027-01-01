---
name: salix-build-conformance
description: Use for Salix project references and graph, target frameworks, generated assets, output layout, solution-wide changes, and build/test validation.
---

# Salix build and project conformance

## Build baseline

`Directory.Build.props` applies `net10.0`, latest C#, nullable reference types, implicit usings, unsafe blocks, deterministic builds, and `UseArtifactsOutput=true`. Build output is under `artifacts\bin\<ProjectName>\<Configuration>`; intermediate output is under `artifacts\obj\<ProjectName>\<Configuration>`. `global.json` selects Microsoft.Testing.Platform for tests.

`Salix.slnx` contains desktop and portable projects only. Build `samples/Salix.Sample.HelloQuad.Android/`, `samples/Salix.Sample.Pointers.Android/` and `samples/Salix.Sample.2048.Android/` separately with the .NET 11 Android workload. The runtime dependency directions are:

```text
Salix.Desktop -> Salix + Salix.IO + desktop and Dummy backends
Salix.Android -> Salix + Salix.IO + Salix.Platform.Android + Salix.Graphics.OpenGLES30
Salix.Platform.* / Salix.Graphics.* -> Salix
Salix.Actions -> Salix
Salix.Resource.Graphics -> Salix + Salix.Resource (-> Salix.IO, .NET only)
Salix.Audio.MiniAudio / Salix.Audio.Dummy -> Salix.Audio -> Salix.Resource
Salix.Rendering -> Salix + Salix.Resource.Graphics
Salix.EC -> Salix
Salix.EC.2D -> Salix.EC + Salix.Rendering + Salix.Collision2D
Salix.Collision2D -> .NET only
Salix.AssetPipeline (build-time CLI invoked via targets; never referenced by apps)
```

Applications reference `Salix.Desktop` or explicitly select `Salix` and concrete backend implementations, plus any optional layers they need. Do not make the core or a backend depend on a higher layer, or introduce a scene, graphics, or resource dependency into pure collision geometry.

## Project-file details

All projects inherit the root output layout. The Android platform, host and app override the default framework with `net11.0-android` (API 24+). Library projects under `src/` inherit `IsAotCompatible=true` via `src\Directory.Build.targets`. Package ownership stays in the concrete projects: OpenGL33 owns `Silk.NET.OpenGL`; OpenGLES30 owns `Silk.NET.OpenGLES`; DirectX11 owns `Silk.NET.Direct3D11`, `Silk.NET.DXGI` and `Silk.NET.Direct3D.Compilers`; Resource.Graphics owns `StbImageSharp`; Audio.MiniAudio owns `Miniaudio-CS`; AssetPipeline owns `Microsoft.Extensions.FileSystemGlobbing`, `StbImageSharp`, `StbImageWriteSharp`, `StbTrueTypeSharp`, and `Silk.NET.SPIRV.Cross`. Both GL backends compile `src/OpenGLShared/` directly. Do not move native or decoding packages into `Salix` or `Salix.Resource`.

Hosts, Rendering, and shader fixtures import `src/Salix.AssetPipeline/Salix.AssetPipeline.targets`. The host combines its `SalixAssetProject` (default `Assets/assets.salix.json`, optional with marked references) with the manifests of direct `ProjectReference` items marked `SalixAssets="true"`. Reference metadata `SalixAssetProject` is relative to the referenced project. Shared games do not import the targets. One CLI invocation writes `$(IntermediateOutputPath)SalixAssets/Content/` and `outputs.txt` per consuming project. Register `Content` on desktop or `AndroidAsset` on Android under `SalixContentRoot` (default `Content`); `SalixEmbedAssets=true` selects `EmbeddedResource` instead. Importing the targets disables Visual Studio fast up-to-date checks so external files, globs, and `#include` changes are not missed. Treat generated files and output directories as build outputs; edit manifests and source inputs instead.

## Test projects and scope

- `Salix.Tests`: host loop, lifecycle, input, `Salix.Actions`, EC, pure geometry, typed scene collision, and CPU-side rendering contracts (with fake backends).
- `Salix.Tests.Resources`: managed-only blob sources, path traversal checks, Overlay/MapKeys, caches, PNG decoding, premultiplied alpha, atlas sidecar parsing, and shader loading.
- `Salix.Tests.AssetPipeline`: temp-directory CLI tests for imports, expansion, atlas packing, incremental fingerprints, output lists, and error paths.
- `Salix.Tests.Audio`: `DummyAudioBackend` logic tests and `MiniAudioBackend.CreateOffline` native mixing tests (no audio device needed; native cases require Windows or Linux x64/arm64).
- `Salix.Tests.Graphics`: Win32 with DirectX11 and OpenGL33 on Windows, and manual X11/GLX with OpenGL33 on Linux; reference image comparisons and property assertions.

Prefer the smallest affected project. Use `--no-restore` only when dependencies and project files are unchanged and required assets already exist. Remove temporary environment variables in the same PowerShell session after a targeted run.

```powershell
dotnet build Salix.slnx
dotnet test --project tests\Salix.Tests
dotnet test --project tests\Salix.Tests.Resources
dotnet test --project tests\Salix.Tests.AssetPipeline
dotnet test --project tests\Salix.Tests.Audio
dotnet test --project tests\Salix.Tests.Graphics
```

Building shaders requires `dxc` on `PATH` and `glslangValidator` for GLSL, including default desktop builds, Rendering and graphics tests. `SalixShaderTargets` and `--shader-targets` select semicolon-separated program variants. The CLI defaults to `Hlsl50;Glsl330`; MSBuild selects `Glsl330` for Linux RIDs and `GlslEs300` for Android and browser targets. Rendering embeds all three. Keep SPIRV-Cross in the build tool only.

`Salix.Tests.Graphics` also needs a working native graphics environment. On Linux, unset or blank `DISPLAY` skips desktop graphics tests; a configured but unusable display fails. Set `SALIX_TEST_GLES=1` to enable the separate ES 3.0 pbuffer tests when a compatible `libEGL` is available. Native AOT verification for audio tests requires keeping `miniaudio.dll` in the publish directory.
