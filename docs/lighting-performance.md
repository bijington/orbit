# Lighting performance

See [O11 lighting backends](lighting-backends.md) for current platform options and [O10 multi-light Metal](#o10-multi-light-metal) for the original shader measurements.

## O20 mobile preview validation

The [unattended playground](../games/LightingPlayground/README.md#run-both-presets-unattended) consumed local `Bijington.Orbit.Engine.Skia` and its transitive engine dependency at `0.3.0-preview.1`. Both presets used the O19 sampling method. Each cell gives draws per second, then mean and p95 draw time in milliseconds. These are single runs on virtual devices hosted by an Apple M1. A physical phone or Windows machine can have different bottlenecks.

| Target | Scene | MAUI | Skia CPU | GPU request | Observed path |
| --- | --- | ---: | ---: | ---: | --- |
| iPhone 18 Pro simulator, iOS 27.2 | Twin lights | 44.6 / 17.93 / 23.63 | 46.3 / 18.20 / 24.91 | 60.0 / 0.89 / 1.29 | Direct |
| iPhone 18 Pro simulator, iOS 27.2 | Solar eclipse | 45.7 / 18.52 / 23.88 | 60.0 / 5.23 / 5.61 | 60.0 / 4.04 / 4.39 | Direct |
| Android API 35 ARM64 emulator | Twin lights | 52.6 / 11.41 / 31.24 | 59.4 / 8.80 / 10.06 | 54.6 / 13.06 / 15.45 | Direct via SwiftShader |
| Android API 35 ARM64 emulator | Solar eclipse | 60.0 / 3.16 / 4.52 | 60.0 / 6.51 / 8.01 | 30.0 / 18.48 / 20.64 | Direct via SwiftShader |

Android used emulator 37.3.10 with a 320 × 640 display, SwiftShader, and a Release APK with trimming and ReadyToRun disabled. Direct presentation avoided readback but the emulator executed graphics commands in software. Android reported three PNG metadata warnings during the run. Chunk checksums passed for all three source PNGs. Verify the solar artwork visually on hardware before release.

Use standard Release settings for the iOS simulator. An initial project-reference run with ReadyToRun disabled exceeded the 30-second MAUI limit on Twin lights.

## O19 playground comparison

Apple M1, Mac Catalyst ARM64 Release, .NET 11. Each row is one run of the [playground comparison](../games/LightingPlayground/README.md#compare-renderers) at the default preset, with a fixed 640 × 440 world. The playground requests redraws every 8 ms, discards 12 warm-ups and samples 90 draws per renderer in the order shown.

| Scene | Renderer | Draws/s | Mean draw (ms) | p95 draw (ms) |
| --- | --- | ---: | ---: | ---: |
| Twin lights | MAUI Graphics | 46.9 | 14.94 | 16.67 |
| Twin lights | Skia CPU | 53.0 | 15.05 | 17.22 |
| Twin lights | Skia GPU direct | 75.0 | 0.76 | 1.24 |
| Solar eclipse | MAUI Graphics | 67.5 | 3.87 | 5.31 |
| Solar eclipse | Skia CPU | 75.0 | 4.71 | 5.76 |
| Solar eclipse | Skia GPU direct | 74.9 | 2.72 | 3.77 |

A repeat run of Twin lights measured 37.4 draws/s on MAUI (19.20 ms mean, 25.47 ms p95), 38.6 on Skia CPU (19.87 ms mean, 27.62 ms p95) and 74.9 on direct GPU (0.90 ms mean, 1.51 ms p95). CPU results varied considerably between runs.

Direct GPU rendering freed the most UI thread time in the twin-light preset. In the solar scene both Skia paths reached about 75 draws per second. The callback rate includes dispatcher delays and can differ from the display refresh rate. Timings include world drawing, lighting and synchronous presentation work. GPU execution can continue after submission. These figures cannot predict performance on devices that need readback or CPU fallback.

To instrument another game, subscribe to `GameSceneView.FrameDrawn` and record the supplied `TimeSpan` on the UI thread. Keep the handler short. Only views using the lighting or custom rendering pipeline raise this event. Unsubscribe when finished to skip timing overhead.

## O8 single-sun baseline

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

Start a round. Use the measurements after pressing Play, since initial layout and the menu can also create surfaces. In comparison mode, confirm the log includes a scene Metal timing and no fallback message. Initialization alone does not establish which path rendered the frame. Quit and rerun with the following settings to compare live play.

- Omit `ORBIT_HIGH_DETAIL` for the default world budget of 307,200 pixels. Setting it to `1` raises the target to 786,432 pixels, limited by view size and rounded up to whole dimensions.
- Omit `ORBIT_LIGHTING` for CPU. Set it to `metal` for Metal without benchmarking or `compare` for the timed replay followed by Metal. Replay blocks the first draw of each eligible surface and runs only up to 1,048,576 pixels. Avoid comparison mode during normal play.
- Set `ORBIT_FRAME_TIMING=1` for draw intervals.

At O8 both optimizations targeted one shadow-casting directional light, one enabled spherical disk, ambient light and no point lights or emissive regions. The CPU uses its general compositor for other configurations. The optimized CPU maps opaque fully lit and shaded pixels through two per-frame color tables. Intermediate illumination and translucent pixels retain linear compositing. Metal is opt-in on Mac Catalyst and iOS. If setup or execution fails the surface logs the error and uses the CPU. Android and Windows use the shared CPU code.

Measurements apply to this Mac and scene. Validate on target devices before changing defaults.

## O10 multi-light Metal

Use the existing SceneLighting API. CPU remains the default. On Mac Catalyst or iOS set the process environment variable `ORBIT_LIGHTING=metal` before launching to opt into GPU lighting. O11 adds opt-in OpenGL ES on Android and Windows. Metal handles ambient RGB, multiple directional and point lights, linear and quadratic falloff, overlapping emissive rectangles, and multiple circular occluders. The CPU still draws the world on Apple platforms. The compute pass preserves premultiplied alpha.

Each directional light takes the lowest transmission across enabled disks, including spherical shading. Point lights check the segment between each pixel and the lamp and ignore disks containing either endpoint. Shadow switches are per light. Emission and ambient survive shadows. The geometry supports hard circular shadows only.

### Using Platformer to compare two lamps

Run from the checkout on Apple silicon with Platformer closed.

```sh
dotnet build games/Platformer/Platformer.csproj -c Release -f net11.0-maccatalyst -r maccatalyst-arm64
app=games/Platformer/bin/Release/net11.0-maccatalyst/maccatalyst-arm64/Platformer.app/Contents/MacOS/Platformer
ORBIT_LIGHTING=compare "$app"
```

Select Neon and tap the scene to move a lamp. The bulb should follow the pool of light. Off bypasses the effect. Selecting Dim after Off creates a fresh lighting surface and triggers another comparison. Use `metal` instead of `compare` during normal play. The on-screen Active indicator covers either backend.

The diagnostic replays the live frame using the O8 method above. It also uses a separate 97 × 67 premultiplied image with an alpha ramp and partial thread groups. The mixed test combines two suns, two lamps, two overlapping disks and two overlapping emissive regions. The moved test reuses the buffers after moving a lamp into a disk, disabling the other disk and removing both suns and emissive regions. These tests leave the visible game unchanged. Read `errors` as the number of RGB channel deviations over one level or alpha deviations of any size.

### Mac Catalyst ARM64 Release results

Median and 95th percentile in milliseconds across 40 replays per path. The CPU column uses the optimized single-sun path when eligible. The measurements include both Metal buffer copies and the synchronous wait. These are lighting-pass measurements only.

| Frame | CPU median / p95 | Metal median / p95 |
| --- | ---: | ---: |
| Platformer Normal, 640 × 360 | 5.706 / 5.864 | 0.605 / 0.917 |
| Mixed fixture, 97 × 67 | 0.853 / 0.888 | 0.250 / 0.311 |
| Moved fixture, 97 × 67 | 0.502 / 0.509 | 0.235 / 0.283 |
| Orbit menu, 654 × 471 | 1.637 / 1.687 | 0.777 / 0.860 |

All four comparisons preserved alpha and stayed within one RGB level of the general CPU reference. The Platformer median was about 9.4 times faster on Metal. These figures describe individual scenes on one Mac. Single-precision GPU geometry can differ near tangencies and at very large coordinates.

### Limits and fallback

The reusable 16 KiB parameter buffer contains 1,024 four-float records. Three hold the header. Each enabled disk consumes one record and each enabled directional light, point light or emissive region consumes two. Disabled entries consume no records. Capacity is a storage limit, not a performance target. Shadow cost grows with both light and disk counts.

The complete frame goes to the CPU if packing exceeds capacity, if a disk or lamp has either center coordinate outside ±100,000,000 or a radius outside 10⁻⁸ to 10⁸, or if a contributing intensity exceeds 10³⁰. The surface can use Metal again on the next eligible draw. A Metal initialization or execution exception instead switches that surface to the CPU for its remaining lifetime. The CPU source bitmap remains intact until the command completes.

## O17 soft shadow cost

On Apple M1, Mac Catalyst ARM64 Release, the 1046 × 753 solar benchmark
used identical inputs except for the sun's [shadow softness](lighting-model.md#soft-shadows-o17).
One 40-sample run of the final implementation gave these median lighting times.

| Lighting path | Hard edges | Softness 0.12 |
| --- | ---: | ---: |
| CPU | 5.431 ms | 6.744 ms |
| Metal with CPU buffers | 1.062 ms | 1.025 ms |
| Skia with GPU textures | 0.527 ms | 0.519 ms |

The CPU spent about 1.3 ms more on the soft shadow. GPU differences were
small enough to treat as timing variation. The benchmark checked hard and
soft solar and mixed-light frames against the general CPU compositor, allowing
one byte level of RGB deviation and requiring identical alpha. All 50 checks
passed, including BGRA and fallback recovery. In a separate Orbit gameplay run
with the GPU path and soft shadows, the first four 120-interval batches after
warmup averaged 13.34 ms between draws. Device and scene complexity affect
these results.
