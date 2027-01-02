# O12 SkiaSharp lighting experiment

The [adapter](../engine/Orbit.Engine.Skia/SkiaLightingBackend.cs) and [benchmark](../experiments/Orbit.Skia.Benchmarks/Program.cs) are isolated from the default game builds. The engine grants the benchmark assembly access to its internal reference compositors. The adapter uses the public lighting API. Only the experimental projects depend on SkiaSharp 4.159.0.

## Two ways to use the adapter

With an O11 view, reference the adapter project and set the factory on the drawing thread. Keep the caller-owned GPU context alive until the view releases its backend.

```csharp
gameView.LightingBackendFactory = info => new Orbit.Skia.SkiaLightingBackend(info, context);
```

This route receives a CPU bitmap, copies it to a Skia image, renders through a SkSL runtime effect and reads pixels into the supplied buffer. A declined frame returns to the CPU compositor. Assign null to the factory to restore normal backend selection.

A host that already draws with Skia can call `TryDraw(worldImage, target.Canvas, lighting)` directly. Use a texture-backed image and a separate GPU surface on the same context, with matching dimensions, an identity transform, full clip and premultiplied sRGB bytes. Avoid automatic color conversion since the shader handles the linear-light math. Check the return value and handle fallback in the host. The caller owns submission, synchronization and presentation. The benchmark waits for the GPU on every sample to measure completed work.

The prototype accepts up to four enabled sources of each kind (directional lights, point lights, emissive rectangles and circular blockers) plus ambient. Disabled entries do not count. Its geometry and intensity guards mirror the [native GPU limits](lighting-performance.md#limits-and-fallback). The benchmark verifies that adding a fifth lamp invokes CPU fallback and that subsequent supported draws still work.

## Reproduction

Run from the checkout on an Apple silicon Mac with .NET 11, the Mac Catalyst workload and Xcode.

```sh
dotnet build experiments/Orbit.Skia.Benchmarks -c Release -f net11.0-maccatalyst -r maccatalyst-arm64
experiments/Orbit.Skia.Benchmarks/bin/Release/net11.0-maccatalyst/maccatalyst-arm64/Orbit.Skia.Benchmarks.app/Contents/MacOS/Orbit.Skia.Benchmarks
```

The executable runs offscreen. Its deterministic frames contain seeded colors and a mix of opaque and translucent pixels. The solar case uses a directional light and a spherical blocker. The lamps case uses two point lights and two emissive bulbs. The mixed case adds a directional light, two overlapping disks and linear falloff on one lamp. The results describe synthetic lighting workloads. Gameplay and display timing require separate measurements.

Each path must preserve alpha exactly and stay within one byte level of the general CPU reference per RGB channel. The benchmark also checks BGRA output for Skia. The native Apple backend expects RGBA. The timed runs rotate the order of six paths, discard five warmups and report medians and 95th percentiles across 40 draws. Setup, shader compilation, initial texture upload for resident paths, input reset for in-place CPU work, validation and final display presentation are outside the timed regions.

## Results on Apple M1

Mac Catalyst ARM64, .NET 11 Release, SkiaSharp 4.159.0 on Metal. Each entry gives the median and p95 in milliseconds. The table takes the median of each statistic across three independent launches.

| Path | Solar 654 × 471 | Solar 1046 × 753 | Lamps 640 × 360 | Mixed 640 × 360 |
| --- | ---: | ---: | ---: | ---: |
| Engine CPU | 1.974 / 2.024 | 4.949 / 5.115 | 6.000 / 6.221 | 20.302 / 20.652 |
| Native Metal, CPU buffers | 0.621 / 0.856 | 0.989 / 1.240 | 0.683 / 0.943 | 0.839 / 1.143 |
| Skia, CPU buffers | 0.641 / 0.894 | 1.375 / 1.633 | 0.646 / 0.976 | 0.742 / 1.107 |
| Skia, GPU input and output | 0.347 / 0.503 | 0.498 / 0.623 | 0.374 / 0.455 | 0.422 / 0.552 |
| Skia, GPU input plus readback | 0.467 / 0.609 | 0.841 / 0.978 | 0.435 / 0.526 | 0.515 / 0.621 |
| Read previously completed Skia surface | 0.343 / 0.453 | 0.625 / 0.703 | 0.327 / 0.402 | 0.329 / 0.413 |

All three launches passed the byte checks, including the mixed BGRA fixture, overflow fallback and recovery. The CPU uses the optimized solar path where eligible. The buffer measurements call each backend directly and exclude the common pipeline's final staging copy.

For the larger solar frame, reading back as part of a draw added approximately 0.343 ms to the median. Reading an already completed surface as a separate operation cost 0.625 ms. Those timings include different synchronization costs and should not be added together. The GPU-only draw includes a synchronous flush. Validation reads the result back once outside that timing window.

See [O15 in-game timings](lighting-backends.md#o15-gpu-rendering) for the direct Metal implementation.

## Recommendation

Retain the existing defaults. Switching the existing buffer pipeline to SkiaSharp produced mixed results against native Metal. Keeping both images on the GPU reduced the Skia pass time by about 42–64% across these cases. Both Skia and native compute use Metal on this machine. The GPU-resident comparison changes the transfer boundary as well as the implementation.

To test the benefit in a game, draw the world into a Skia GPU surface, pass its texture snapshot to the lighting effect and draw directly into a presentation surface on the same context. Avoid CPU snapshots in the hot path. Measure full-frame latency, frame pacing, resize behavior and device loss on actual target hardware before adopting this architecture. Android, Windows and iOS GPU performance remains unmeasured in this experiment.
