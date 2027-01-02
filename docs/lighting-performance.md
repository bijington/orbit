# O8 lighting performance

Orbit uses the optimized CPU path by default on every platform. The Metal experiment accelerates the lighting pass on Apple devices. MAUI and Core Graphics still draw and present the scene. Metal buys more room for a detailed world, with little change to the draw cadence on the test Mac.

## Same-frame comparison

Mac Catalyst ARM64 Release, .NET 11. Each row shows the median and 95th percentile in milliseconds for one gameplay bitmap. Lower is better.

| World size | General CPU | Optimized CPU | Metal |
| --- | ---: | ---: | ---: |
| 654 × 471 | 9.356 / 9.554 | 1.669 / 1.725 | 0.570 / 1.474 |
| 1046 × 753 | 23.742 / 23.884 | 4.197 / 4.342 | 1.030 / 1.813 |

The benchmark restores the same source pixels before each pass and rotates execution order. It discards three warm-ups and times 40 runs per path. Metal timing includes copying to a shared buffer, encoding, waiting for completion and copying back. It excludes pipeline creation. All timings exclude the benchmark's input reset, scene drawing and presentation.

The optimized CPU output matched every byte of the general compositor on these frames. Metal preserved alpha and differed by at most one byte value per RGB channel. The shader uses float geometry and direct sRGB conversion. Edge pixels near tangencies can differ on other frames. The diagnostic counts RGB deviations above one and any alpha change.

## Gameplay

These ranges are means over 120 draw intervals, excluding the first window after starting a round. The first window in comparison mode includes a synchronous benchmark. Runs had different asteroid patterns and were measured independently.

| World size | Optimized CPU | Metal |
| --- | ---: | ---: |
| 654 × 471 | 17.00–17.08 ms | 16.89–17.50 ms |
| 1046 × 753 | 17.45–17.64 ms | 17.29–17.45 ms |

At O8 the game requested updates about every 16 ms. See [O9 display pacing](frame-pacing.md) for the new scheduler and measurements. Draw intervals include scheduling and other work and do not measure display presentation. The larger world shades about 2.56 times as many pixels. At that size Metal saved about 3.17 ms per lighting pass over the optimized CPU.

## Running the comparison

From the checkout on Apple silicon, close other Orbit instances and run

```sh
dotnet build games/Orbit/Orbit/Orbit.csproj -f net11.0-maccatalyst -c Release -r maccatalyst-arm64
app=games/Orbit/Orbit/bin/Release/net11.0-maccatalyst/maccatalyst-arm64/Orbit.app/Contents/MacOS/Orbit
ORBIT_FRAME_TIMING=1 ORBIT_LIGHTING=compare ORBIT_HIGH_DETAIL=1 "$app"
```

Start a round. Use the measurements after pressing Play, since initial layout and the menu can also create surfaces. Confirm the log says Metal is active. Quit and rerun with the following settings to compare live play.

- Omit `ORBIT_HIGH_DETAIL` for the default world budget of 307,200 pixels. Setting it to `1` raises the target to 786,432 pixels, limited by view size and rounded up to whole dimensions.
- Omit `ORBIT_LIGHTING` for CPU. Set it to `metal` for Metal without benchmarking or `compare` for the timed replay followed by Metal. Replay blocks the first draw of each eligible surface and runs only up to 1,048,576 pixels. Avoid comparison mode during normal play.
- Set `ORBIT_FRAME_TIMING=1` for draw intervals.

Both optimizations target one shadow-casting directional light, one enabled spherical disk, ambient light and no point lights or emissive regions. Other configurations retain the general CPU compositor. The optimized CPU maps opaque fully lit and shaded pixels through two per-frame color tables. Intermediate illumination and translucent pixels retain linear compositing. Metal is opt-in on Mac Catalyst and iOS. If setup or execution fails the surface logs the error and uses the CPU. Android and Windows use the shared CPU code.

Measurements apply to this Mac and scene. Validate on target devices before changing defaults. A scene with multiple lamps needs its own benchmark.
