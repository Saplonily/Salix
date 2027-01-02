---
name: salix-graphics-backends
description: Use for implementation changes in src/Graphics/OpenGLShared, src/Graphics/OpenGLNative, src/Graphics/Salix.Graphics.OpenGL33, src/Graphics/Salix.Graphics.OpenGLES30, src/Graphics/Salix.Graphics.DirectX11, or src/Graphics/Salix.Graphics.Dummy, including their implementations of the core graphics contract.
---

# Salix concrete graphics backends

## Backend ownership

Each graphics backend implements `IGraphicsBackend` and `IRenderingDeviceBackend` and references `Salix` only. The backend owns its native device/context, swapchain or backbuffer, native resource tables, and backend state. The host owns the backend lifetime and calls initialization, resize, present, and disposal on the host thread.

OpenGL 3.3 obtains `IOpenGLPlatformContext` from the platform window; OpenGL ES 3.0 requires `IOpenGLESPlatformContext`. DirectX 11 consumes the portable native window handle, creates a D3D11 device with hardware-to-WARP fallback, and uses Silk.NET Direct3D 11, DXGI and compiler packages. `ShaderProgramCreate` consumes `Glsl330`, `GlslEs300` or `Hlsl50` program sources with entry point `main`; translation belongs to the asset pipeline. Dummy accepts any supported format for headless runs.

## Resource handles and release

The OpenGL and DirectX 11 implementations use generation-aware resource tables so a released `ResourceId` cannot access a later object in the same slot. Preserve the table/remove/destroy sequence when adding resources. Native objects should be released exactly once, and partial creation must release already-created objects before propagating an error. Keep borrowed references distinct from owned native references, especially for swapchain attachments and COM interfaces.

## Immediate DrawList execution

DrawList calls execute in order. Begin binds the target and resets per-list state; pipeline, vertex/index arrays, uniform sets, viewport, scissor, and draw commands apply to that list; End clears the active-list state. Reject calls that occur outside recording or after End. Keep validation near the state boundary so failures identify the invalid operation rather than producing a corrupted frame.

## OpenGL-specific details

Both backends compile `src/Graphics/OpenGLShared/` (device logic and GL enums) and `src/Graphics/OpenGLNative/` (common native bindings) directly. Each context owns a single `GL` instance with `delegate* unmanaged` entry points resolved through the platform context. Keep context and presentation, profile-specific bindings, capability queries, state and native multisample operations in `src/Graphics/Salix.Graphics.OpenGL33/` or `src/Graphics/Salix.Graphics.OpenGLES30/`.

ES requires a single-sampled surface with the requested native encoding. Check the default draw framebuffer on initialization and resize, including same-size surface replacement. Preserve the context and restore offscreen bindings. ES 3.0 multisample attachments use renderbuffers, with exact per-format sample counts and slot-preserving draw buffers during blits. Set `SALIX_TEST_GLES=1` with a compatible `libEGL` to run the optional pbuffer tests.

Vertex attribute locations map to shader `layout(location = N)`. Vertex-frequency data uses buffer slot 0 and instance-frequency data uses slot 1. Use `OpenGLFramebufferResource.TopRowFirst` for viewport, scissor, vertex Y sign, winding and readback orientation. The native framebuffer handle tracks binding only.

Use the program's named block and combined sampler bindings. `BoundUniform` entries populate buffer, texture and sampler slots independently in appearance order; GL active-uniform order is not a slot index. Multiple blocks may share the same `bN`; require buffers through the highest active slot. The generated vertex shader already converts depth and uses `salix_InternalTargetYSign` for target orientation. A texture with one mip level must not be sampled with an incomplete mipmapped sampler. Multisampled off-screen color requires explicit resolve; the default screen target is single-sampled.

## DirectX 11-specific details

Use `NativeWindowHandle` and require a Win32 window. The swapchain uses two flip-discard buffers with `AllowTearing` when supported; `Present` maps `Off` to `(0, None)`, `On` to `(1, None)`, and `Adaptive` to `(0, AllowTearing)` when tearing is supported and windowed (otherwise `On`). Resize releases the current views and depth resources before `ResizeBuffers` (preserving creation flags), then recreates them at the new positive dimensions. Backbuffer capture must happen after `DrawListEnd` and before `Present`.

The program owns both shader objects and retains vertex bytecode for pipeline input layouts. Match SPIRV-Cross's `TEXCOORDn` using `VertexAttribute.Location` as `n`, not the attribute's index in the layout. Vertex data uses slot 0 and instance data slot 1. Uniform buffers, textures, and samplers are bound to both vertex and pixel stages in appearance order (`bN`, `tN`, `sN`). Constant-buffer sizes are aligned to 16 bytes; unlike OpenGL, DirectX 11 does not validate missing uniform block bindings. Public coordinates are already top-left, public depth is already `[0, 1]`, and `DepthClampEnabled` maps to `DepthClipEnable = !DepthClampEnabled`.

## Native failure and testing rules

Translate failed native calls into `SalixBackendException` with the backend’s SR message and native diagnostic. Do not swallow shader compilation, framebuffer, device, swapchain, or resource creation failures. Preserve the distinction between argument errors, invalid recording state, disposed resources, and backend/native failures.

Use core tests for fake-device behavior, graphics contract tests for invalid sequences and resource lifetime, and visual scenes for cross-backend image behavior. Run DirectX11 and OpenGL33 on Windows and OpenGL33 on Linux with manual X11 and GLX bindings. Linux skips native graphics tests when `DISPLAY` is unset or blank. Backends share reference images; only DirectX11 regenerates them (`SALIX_UPDATE_REFERENCE=1`).

```powershell
dotnet build src\Graphics\Salix.Graphics.OpenGL33\Salix.Graphics.OpenGL33.csproj
dotnet build src\Graphics\Salix.Graphics.DirectX11\Salix.Graphics.DirectX11.csproj
dotnet test --project tests\Salix.Tests.Graphics
```
