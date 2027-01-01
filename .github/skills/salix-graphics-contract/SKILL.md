---
name: salix-graphics-contract
description: Use for changes to the low-level graphics API in src/Salix/Graphics, IRenderingDeviceBackend, graphics value types, resource wrappers, or observable behavior shared by OpenGL 3.3, DirectX 11, and Dummy implementations.
---

# Salix graphics contract

## Contract ownership

The `Salix` assembly owns `RenderingDevice`, `ResourceId`, texture/buffer/pipeline descriptions, shader and uniform types, framebuffer operations, DrawList commands, and graphics enums. `IGraphicsBackend` owns device initialization, backbuffer resize, and presentation. Concrete projects implement `IRenderingDeviceBackend` and keep native API types private to their assembly.

`RenderingDevice` is an immediate facade. A normal sequence is resource creation, `DrawListBeginForScreen` or `DrawListBegin`, viewport/scissor and resource binding, draw calls, `DrawListEnd`, optional `CaptureBackbuffer`, and host-owned `Present`. `CaptureBackbuffer` must occur after `DrawListEnd` and before presentation. `GraphicsResource` wrappers are explicit disposable owners of their `ResourceId`; they do not own the device.

## DrawList state rules

Every draw-list command must target the currently recording list. Reject stale or unknown IDs, commands after `DrawListEnd`, invalid resource IDs, incompatible shader stages, and invalid binding set indices. Render pipeline, vertex array, index array, and uniform set state must be applied before a draw that needs them. Indexed draws use the `IndexArray` format and offset; non-indexed draws use the vertex count or the explicit procedural count. Keep error behavior explicit rather than silently ignoring invalid commands.

`DrawListBeginForScreen` targets the platform backbuffer and always clears depth/stencil while optionally clearing color. `DrawListBegin` targets an off-screen framebuffer and follows its initial color/depth actions. Viewports and scissors use the public top-left coordinate convention. Framebuffer attachments must agree on dimensions and sample count; multisampled color requires explicit resolve before sampling or readback.

## Shared semantics

Preserve these backend-independent meanings:

- texture data is tightly packed RGBA-compatible data with the first row at the top;
- `DataFormat`, `TextureUsageBits`, `TextureType`, index format, primitive type, culling, blending, depth, and sampler values describe observable rendering behavior;
- the public depth range is `[0, 1]`;
- sRGB behavior follows `GraphicsOptions.UseSrgbBackbuffer` and texture format;
- resources cannot be used after their wrapper is disposed;
- `FreeResource` must not permit a released handle to alias a later resource;
- `CaptureBackbuffer` returns top-row-first RGBA8 data.

`GraphicsCapabilities.ShaderFormat` selects the required program variant, or null for headless devices. `ShaderProgramCode` borrows both target sources and their shared bindings through `ShaderProgramCreate`. Package decoding belongs to `Salix.Resource.Graphics`, and source translation to `Salix.AssetPipeline`.

Backend-specific conversion belongs in the concrete project. Do not expose Silk.NET types, native handles, GL/D3D enums, driver names, scene objects, materials, sprite draws, or a second presentation API through the contract.

## Contract change workflow

1. Read the relevant backend page in `docs\arch\` and `docs\modules\graphics.md`.
2. Inspect all declarations and both real backend implementations before changing a public type or enum.
3. Update fake-device tests and backend contract/visual tests for externally observable behavior.
4. Route failures through `SalixBackendException` and assembly SR resources; retain native diagnostics.
5. Build and test the smallest affected set, then run graphics tests when rendering or native mapping changed.

```powershell
dotnet test --project tests\Salix.Tests
dotnet test --project tests\Salix.Tests.Graphics
```
