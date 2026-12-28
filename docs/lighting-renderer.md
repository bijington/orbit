# O2 — Mac Catalyst lighting renderer

## Starting a local game prototype

Use a .NET 11 MAUI host targeting net11.0-maccatalyst and a project reference to this checkout's `engine/Orbit.Engine/Orbit.Engine.csproj`. Use the relative path from the consumer project and remove any duplicate engine package reference. The published package does not include this branch's changes. Register Orbit and load a GameScene into GameSceneView through GameSceneManager as usual.

Start with the [scene example](lighting-model.md). For a fixed pixel-art viewport set `lights.LogicalSize = new SizeF(640, 360);` before assigning Lighting. Choose dimensions appropriate to the game. Set the host background to the desired letterbox color. Place HUD controls outside the scene, above the view. All drawing inside the scene's Render override receives lighting, including debug text. Direct calls to Render or the scene's IDrawable bypass the view renderer.

Read `gameView.LightingStatus` after the view draws. Invalidation schedules drawing asynchronously.

| Status | Meaning |
| --- | --- |
| Inactive | No frame yet, unloaded, lighting absent or disabled |
| Active | The most recent draw composited world pixels on Mac Catalyst |
| Unavailable | Lighting requested but no usable viewport, unsupported canvas or unsupported bitmap dimensions. The scene drew unlit |

Only the Mac Catalyst MAUI PlatformCanvas with a Core Graphics context has an adapter. Other targets draw unlit. The bitmap is limited to 16,384 per axis and 8,388,608 pixels in total. These are resource limits, not performance recommendations. Exceptions from game code and unexpected native allocation failures propagate.

## Coordinates and ownership

With LogicalSize set, Render receives a rectangle starting at zero in logical units. Each world pixel is sampled at its center. The final image is centered and aspect fitted using the smaller of view width / world width and view height / world height. Subtract the centered offset from input coordinates in view units, then divide by that scale. Ignore points in the margins. For a custom scrolling camera, apply the same camera transform to the geometry, light positions, radii and emissive rectangles before drawing. Orbit cannot infer transforms applied inside a Render override.

Without LogicalSize, lit frames use the full view rounded up to whole MAUI units. Hardware display density affects presentation, not world dimensions. The adapter requests nearest-neighbour interpolation for bitmap drawing and presentation. Fractional scaling can produce uneven pixel widths. Disabling lighting keeps an explicit logical viewport but uses normal canvas sampling. Setting Lighting to null restores the original drawable and sizing.

The view owns one reusable premultiplied RGBA bitmap, a Core Graphics context and two scanline arrays. The software pass decodes sRGB, applies lighting and emission in linear RGB, and encodes through a 65,536-entry lookup table. It preserves coverage. The presentation image is disposed after drawing. Native snapshot copies may occur. Buffers are released on scene replacement, unload, a change of bitmap size or the next disabled draw. Update lighting on the UI thread before drawing. Do not change scenes or replace lighting from inside Render.

## Checks

Run from the repository root with .NET 11 MAUI and Xcode 27.2.

```sh
dotnet test engine/Orbit.Engine.Tests
dotnet test games/Platformer.Tests
dotnet build games/Platformer/Platformer.csproj -f net11.0-maccatalyst
```

Platformer in this commit remains the unlit regression sample. An isolated local Platformer build exercised a 640×360 world with 0.1 ambient intensity, overlapping red and blue lights, green emission, white reference shapes and the existing sprites. The player changed color while moving, the host controls stayed unlit, and zooming from a 1024×768 window to 2560×1410 preserved alignment. An instrumented run changed the bitmap to 320×180, disabled lighting and re-enabled it.

On this Apple Silicon Mac two arm64 Release runs averaged 5.01 and 5.14 ms per draw and 24,760 managed bytes per draw on the drawing thread. The same optimized Debug probe took about 196 ms, including with UseInterpreter=false. Use Release for playtesting. The measurement covers the scene render, software pass and image submission for 60 draws after 10 warmup draws. It excludes game updates, display latency and native allocations. It is not a sustained frame rate guarantee. Other platforms have not been visually tested. O3 will provide a reproducible interactive demo and O4 the integration report.
