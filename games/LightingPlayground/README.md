# Lighting playground

Run the standalone sample with the .NET 11 MAUI workload for your target. From the repository root on a Mac, run

```sh
dotnet build games/LightingPlayground/LightingPlayground.csproj -t:Run -f net11.0-maccatalyst -c Release
```

You can also open the project in your IDE and select Android, iOS or Windows on a supported host.

## Try the two scenes

* **Twin lights** lets you drag the orange and blue point lights around a circular blocker. Turn off the blue light to see how it fills the other light's shadow. Set shadow softness to zero for a hard edge.
* **Solar eclipse** uses a directional light and a spherical occluder. Drag the sun or planet to move the day–night boundary. The images come from the Orbit game.
* **Animate** moves the light. Dragging a handle pauses motion. **Reset** restores the current preset.

Switch between MAUI Graphics (the default), Skia CPU and Skia GPU while keeping the same scene. The footer reports the rendering path, including GPU readback or CPU fallback, and a cumulative frame count. Use that count to check that rendering is active. It does not measure frames per second.

## Use the settings in your game

Choose **Copy C#** and paste the assignment inside your `GameScene` constructor with `Orbit.Engine` and `Microsoft.Maui.Graphics` in scope. It captures the lighting and occluder at their current positions in a 640 × 440 world. Supply your own drawing and animation, and adjust the coordinates and radii if your world has a different size.

For pointer input, pass the view-local touch position to `view.TryGetWorldPoint(point, out var world)`. Ignore a false result, including touches in the letterbox margins. See [PlaygroundPage.cs](PlaygroundPage.cs) for drag handling.

With the optional `Orbit.Engine.Skia` reference and `using Orbit.Engine;`, you can change the renderer on a loaded view without reloading its scene.

```csharp
view.WorldRendererFactory = SkiaBuilderExtensions.CreateSkiaRenderer(useGpu: true);
view.Invalidate();
```

Pass `false` for Skia CPU or assign `null` to the factory to return to MAUI Graphics. For an app-wide Skia default, register `.UseOrbitSkia(useGpu: true)` on the app builder.
