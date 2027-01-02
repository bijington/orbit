# O11 lighting backends

Scenes keep the [same lighting model](lighting-model.md). A game can change how the lighting pass runs without changing lights, assets, game logic or the HUD. The platform surface draws the world, the lighting backend transforms its pixels, then the surface presents the result. The CPU compositor remains the default and the reference for correctness.

## Selecting a backend

Set `ORBIT_LIGHTING` in the host process before the first lit draw. Use `gpu` for the platform choice or leave it unset for CPU. A custom view factory takes precedence.

| Target | GPU choice | Requirements |
| --- | --- | --- |
| Mac Catalyst and iOS | Metal via `gpu` or `metal` | A Metal device. Use `compare` for the [synchronous diagnostic](lighting-performance.md#o10-multi-light-metal). |
| Android | OpenGL ES via `gpu` or `gles` | System EGL and OpenGL ES 3.0 with an RGBA8 pbuffer. |
| Windows | OpenGL ES via `gpu` or `gles` | Supply a matching ANGLE pair, `libEGL.dll` and `libGLESv2.dll`, for the app architecture beside the app's engine assembly. Include any dependencies and license notices for the selected ANGLE distribution. Orbit does not bundle these binaries. |

Each GPU pass uses the same [light records and capacity limits](lighting-performance.md#limits-and-fallback). An unsupported frame uses CPU lighting and the next frame can retry. If a library is missing, shader compilation fails, or a backend throws, the pipeline logs the failure and uses CPU lighting for the rest of the surface lifetime. The view's Active status means that lighting was applied, including CPU fallback.

The ES implementation owns an unshared context and offscreen pbuffer. It restores the previous EGL binding after each pass and leaves the host's display initialized. Both GPU paths return pixels to the platform surface synchronously. Texture transfers, readback and the extra output buffer can outweigh the shader savings. Benchmark the complete frame on each target before changing defaults.

## Optional SkiaSharp adapter

The [O12 experiment](skia-prototype.md) implements the public `Orbit.Engine.ILightingBackend` interface in a separate project. Reference `experiments/Orbit.Skia` and supply a live Skia GPU context on the drawing thread.

```csharp
gameView.LightingBackendFactory = info => new Orbit.Skia.SkiaLightingBackend(info, context);
```

- The factory receives logical width, height and pixel format. Create reusable resources for those dimensions. Map Rgba8888 or Bgra8888 to the matching Skia color type with premultiplied alpha, sRGB and a row stride of width times four.
- Implement `bool TryApply(ReadOnlySpan<byte> source, Span<byte> destination, SceneLighting lighting)`. The buffers have separate storage and start at the top left. Do not retain pointers, spans or scene references after the synchronous call. A Skia effect must finish writing or reading back the entire destination before returning true.
- Treat lighting as read-only. Match the documented linear color math, world pixel centers and shadow rules. Preserve alpha and avoid double sRGB conversion. Use `SceneLighting.Sample` as a reference for individual positions.
- Return false if a frame cannot be rendered. Partial output is discarded. Returning null from the factory explicitly selects CPU for that surface. Assigning null to the factory property restores environment selection.
- Dispose adapter-owned surfaces, shaders and context resources in `Dispose`. The view releases the backend on replacement, resize that changes the backing surface, scene change or unload.

This extension point supports a SkiaSharp lighting pass. The world and presentation still use the platform canvas. A fully GPU-resident Skia renderer would also need a surface integration to share textures and avoid CPU readback. SkiaSharp and its native assets remain optional dependencies of the experiment.

## Verification

Run `dotnet test engine/Orbit.Engine.Tests -c Release` to exercise backend lifetime, format selection, failure recovery and packing. Set `ORBIT_TEST_GLES=1` with trusted EGL and GLES libraries available to the test host to run the two native shader tests. These tests call the ES backend directly, so CPU fallback cannot hide a shader failure.

The macOS ARM64 test run used local ANGLE libraries. Both RGBA and BGRA tests compared a 97 × 67 alpha ramp against CPU lighting with overlapping disks, directional and point lights, emissive rectangles, and a second frame with moved and disabled sources. The tests require exact alpha and at most one level of RGB deviation per channel.

The Android app and iOS simulator builds check compilation. The Windows engine cross-build skips PRI generation. Android device rendering, packaged Windows ANGLE loading, Windows presentation and physical iOS playback still need native checks. On each host, try the two Platformer lamps, move one, toggle lighting, resize or rotate, and check for fallback logs and color or orientation differences.

## World renderer selection

The default game uses the native MAUI Graphics canvas and ships without SkiaSharp.
For a game using NuGet, add [Bijington.Orbit.Engine.Skia](../engine/Orbit.Engine.Skia/README.md)
and call `builder.UseOrbitEngine().UseOrbitSkia();` with `using Orbit.Engine;`.
The registration belongs to the app's service provider. Installing the package
alone leaves native drawing selected. A factory already set on a view wins.

The Orbit sample uses a build flag to include the optional project and startup
call together. Consumers do not need this flag. For example, on Mac Catalyst run

```sh
dotnet build games/Orbit/Orbit/Orbit.csproj -f net11.0-maccatalyst -p:OrbitRenderer=Skia
```

Omit the property to use the default. Skia builds write to a separate `Skia` directory under the build configuration so native libraries cannot carry over to a default app bundle. The same option applies to the Android, iOS and Windows targets.
The Orbit sample keeps input, menus and HUD on MAUI. Its scenes still call the same
`ICanvas` methods. The [Skia renderer](../engine/Orbit.Engine.Skia/SkiaWorldRenderer.cs)
in CPU mode caches decoded copies of immutable sprites and draws directly into the platform
surface's CPU buffer. The lighting switch controls the subsequent pass independently.
The GPU timings in the [O12 experiment](skia-prototype.md) do not describe this path.

Other games can set `GameSceneView.WorldRendererFactory` on the UI thread to supply
a new [IWorldRenderer](../engine/Orbit.Engine/IWorldRenderer.cs) per surface.
Setting the factory to null restores native drawing until the scene manager next loads a scene with an app-wide renderer. The view releases
the renderer when the surface changes, the scene changes or the view unloads.
This applies to GameScene subclasses with or without lighting. Unsupported canvases
and dimensions outside the surface limits use the existing MAUI fallback.

## O15 GPU rendering

```csharp
builder.UseOrbitEngine().UseOrbitSkia(useGpu: true);
```

The parameterless overload still uses CPU Skia. See the [package guide](../engine/Orbit.Engine.Skia/README.md)
for prerequisites and fallback. Orbit's sample build with `-p:OrbitRenderer=Skia` reads
`ORBIT_SKIA_GPU=1` at startup. Set `ORBIT_FRAME_TIMING=1` to log draw intervals and
`ORBIT_HIGH_DETAIL=1` for the larger world. Leave `ORBIT_LIGHTING` unset for this comparison.

The Apple renderer draws into a texture and runs the shared SkSL shader directly
on a Metal drawable. Unlit frames draw straight to the drawable. No CPU bitmap is
allocated until fallback. Android and Windows use a private GLES context and
copy the completed frame back to the MAUI surface. The GPU path supersedes the
environment lighting selection while active. A view-specific lighting factory
takes precedence. Keep scene drawing free of gameplay updates because a failed
GPU submission can require a CPU redraw.

### Orbit on Mac Catalyst

Release ARM64, lighting enabled, one gameplay launch per setting. Each row uses
four consecutive 120-interval batches after discarding the first batch. The
p95 columns average the four batch p95 values. These are intervals between scene
draws, including pacing and game work. They do not measure GPU time or display latency.

| World | CPU mean | Metal mean | CPU p95 | Metal p95 |
| --- | ---: | ---: | ---: | ---: |
| 654 × 471 | 13.48 ms | 13.40 ms | 17.05 ms | 15.46 ms |
| 1046 × 753 | 17.35 ms | 13.37 ms | 26.16 ms | 15.64 ms |

At high detail the mean interval decreased by about 23%. Normal detail ran near
75 draws per second on both paths. These results are specific to this Mac.
The desktop macOS .NET test host exercised fallback when Skia could not create
a GLES interface. Android, Windows and iOS still need on-device measurements.
