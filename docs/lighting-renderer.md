# O2 — Platform lighting renderers

## Starting a local game prototype

Use a .NET 11 MAUI host targeting net11.0-maccatalyst, net11.0-ios, net11.0-android or net11.0-windows10.0.19041.0 and a project reference to this checkout's `engine/Orbit.Engine/Orbit.Engine.csproj`. Use the relative path from the consumer project and remove any duplicate engine package reference. The published package does not include this branch's changes. Register Orbit and load a GameScene into GameSceneView through GameSceneManager as usual.

Start with the [scene example](lighting-model.md). For a fixed pixel-art viewport set `LogicalSize = new SizeF(640, 360);` in your scene constructor, with or without lighting. Choose dimensions appropriate to the game. Set the host background to the desired letterbox color. Place HUD controls outside the scene, above the view. All drawing inside the scene's Render override receives lighting, including debug text. Direct calls to Render or the scene's IDrawable bypass the view renderer.

Read `gameView.LightingStatus` after the view draws. Invalidation schedules drawing asynchronously.

| Status | Meaning |
| --- | --- |
| Inactive | No frame yet, unloaded, lighting absent or disabled |
| Active | The most recent draw composited world pixels on the current backend |
| Unavailable | Lighting requested but no usable viewport, unsupported canvas or unsupported bitmap dimensions. The scene drew unlit |

The four adapters use the same lighting settings and software compositor. A custom ICanvas without the native MAUI PlatformCanvas backing draws unlit.

| Target | Surface | Evidence |
| --- | --- | --- |
| Mac Catalyst | Core Graphics RGBA | Live gameplay and resizing on Apple Silicon in O2. Rebuilt after sharing the Apple adapter. |
| iOS | Core Graphics RGBA | iOS 27.2 arm64 simulator reported Active. Offscreen pixel checks passed. Physical device performance pending. |
| Android | Android Canvas and mutable ARGB_8888 bitmap | Android 37 SDK and JDK 21 built the arm64 diagnostic APK. No connected device or installed emulator image. |
| Windows | Win2D BGRA render target at 96 DPI | Engine library cross-built on macOS with PRI generation disabled. Native build, packaging and playback pending on Windows. |

The bitmap is limited to 16,384 per axis and 8,388,608 pixels in total. These are resource limits, not performance recommendations. Exceptions from game code and unexpected native allocation failures propagate.

## Coordinates and ownership

With LogicalSize set, Render receives a rectangle starting at zero in logical units. Each world pixel is sampled at its center. The final image is centered and aspect fitted using the smaller of view width / world width and view height / world height. Use GameSceneView.TryGetWorldPoint to remove the offset and scaling and reject touches in the margins. For a custom scrolling camera, apply the same camera transform to the geometry, light positions, radii and emissive rectangles before drawing. Orbit cannot infer transforms applied inside a Render override.

Without LogicalSize, lit frames use the full view rounded up to whole MAUI units. Hardware display density affects presentation, not world dimensions. Each adapter requests nearest-neighbour presentation. Source image sampling inside the world pass depends on the native canvas. Fractional scaling can produce uneven pixel widths. Disabling lighting keeps an explicit logical viewport but uses normal canvas sampling. Setting Lighting to null keeps GameScene.LogicalSize. Clear both properties to restore automatic sizing.

The view owns a reusable premultiplied surface and two scanline arrays. Android copies locked rows into a reusable RGBA buffer, respecting native row padding. Windows reads and writes a reusable BGRA buffer and recreates the render target when the drawing device changes. Both transfers add cost. The software pass decodes sRGB, applies lighting and emission in linear RGB, and encodes through a 65,536-entry lookup table. It preserves coverage. On Apple platforms the presentation image is disposed after drawing. Native snapshot copies may occur. Buffers are released on scene replacement, unload, a change of bitmap size or the next disabled draw. Update lighting on the UI thread before drawing. Do not change scenes or replace lighting from inside Render.

## Checks

Run from the repository root with .NET 11 MAUI and Xcode 27.2.

```sh
dotnet test engine/Orbit.Engine.Tests
dotnet test games/Platformer.Tests
dotnet build games/Platformer/Platformer.csproj -f net11.0-maccatalyst
```

The [interactive Platformer demo](../games/Platformer/README.md) now includes an Off mode for unlit comparison. An isolated local Platformer build exercised a 640×360 world with 0.1 ambient intensity, overlapping red and blue lights, green emission, white reference shapes and the existing sprites. The player changed color while moving, the host controls stayed unlit, and zooming from a 1024×768 window to 2560×1410 preserved alignment. An instrumented run changed the bitmap to 320×180, disabled lighting and re-enabled it.

On this Apple Silicon Mac two arm64 Release runs averaged 5.01 and 5.14 ms per draw and 24,760 managed bytes per draw on the drawing thread. The same optimized Debug probe took about 196 ms, including with UseInterpreter=false. Use Release for playtesting. The measurement covers the scene render, software pass and image submission for 60 draws after 10 warmup draws. It excludes game updates, display latency and native allocations. It is not a sustained frame rate guarantee. These timings apply only to Mac Catalyst. The O3 demo uses different light radii and artwork from the timing probe.


## Platform verification

The iPhone 18 Pro simulator ran the isolated lighting probe at 402×728 view units. A second draw of the same drawable into an sRGB Core Graphics bitmap produced the following opaque RGB values at logical positions. These are renderer readbacks, not screen captures.

| White reference area | Position | RGB |
| --- | --- | --- |
| Ambient only | (8, 8) | (89, 89, 89) |
| Green emissive region | (36, 25) | (89, 255, 89) |
| Red light with blue overlap | (112, 258) | (255, 89, 101) |
| Blue light | (270, 258) | (89, 89, 255) |

Build the engine on each target host using the applicable command. Windows uses the Win2D dependency provided by MAUI 11. The normal Windows build requires Windows SDK resource tooling.

```sh
dotnet build engine/Orbit.Engine/Orbit.Engine.csproj -f net11.0-ios -r iossimulator-arm64
dotnet build engine/Orbit.Engine/Orbit.Engine.csproj -f net11.0-android
dotnet build engine/Orbit.Engine/Orbit.Engine.csproj -f net11.0-windows10.0.19041.0
```

For the pending device checks, load the example scene with an opaque white background, a moving sprite and an independent MAUI label. Verify Active after drawing, distinct red and blue channels using red and blue point lights, transparent edges, unchanged label color, alignment after resizing or rotation, and Inactive after disabling. Measure Release frame times on each device, especially Windows GPU readback. A successful library build alone does not verify native rendering.


## O3 sample validation

The Mac Catalyst arm64 Release demo was run with all four presets. Moving the player through pink and blue light changed its appearance. Moving a lamp moved its emissive area, the ambient slider updated the scene, and Off followed by Normal changed status from Unlit back to Active. The control bar stayed outside the light pass. The iOS simulator and Android arm64 demo builds compiled. The interactive demo has not been exercised on those targets or on Windows.
