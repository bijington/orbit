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

Switch between MAUI Graphics (the default), Skia CPU and Skia GPU while keeping the same scene. The footer samples completed draws every 750 ms. Choose **Animate** for live FPS and frame timings. A still scene only redraws on demand, so its last sample is not a sustained frame rate.

## Compare renderers

Choose a preset, adjust the controls and press **Compare renderers** with lighting enabled. The playground pauses motion, keeps the scene fixed and requests redraws every 8 ms. Each renderer gets 12 warm-up draws followed by 90 measured draws. The comparison restores your renderer and animation state. Cancel with the same button or resize the preview to stop a run.

* FPS counts draw callbacks per elapsed second. Dispatcher scheduling, display cadence and coalesced redraw requests can limit it.
* Average and p95 measure time spent in the draw call, including synchronous waits. The 95th percentile is the 86th fastest of 90 draws. GPU commands may still be executing after the call returns.
* Check whether GPU rendering was direct, required readback or fell back to CPU before comparing results.

Use Release builds on the same device, with the same window size and controls. Repeat each run and keep the app in the foreground. The [performance notes](../../docs/lighting-performance.md) distinguish full draws from lighting-only measurements.

## Use the settings in your game

Choose **Copy C#** and paste the assignment inside your `GameScene` constructor with `Orbit.Engine` and `Microsoft.Maui.Graphics` in scope. It captures the lighting and occluder at their current positions in a 640 × 440 world. Supply your own drawing and animation, and adjust the coordinates and radii if your world has a different size.

For pointer input, pass the view-local touch position to `view.TryGetWorldPoint(point, out var world)`. Ignore a false result, including touches in the letterbox margins. See [PlaygroundPage.cs](PlaygroundPage.cs) for drag handling.

With the optional `Orbit.Engine.Skia` reference and `using Orbit.Engine;`, you can change the renderer on a loaded view without reloading its scene.

```csharp
view.WorldRendererFactory = SkiaBuilderExtensions.CreateSkiaRenderer(useGpu: true);
view.Invalidate();
```

Pass `false` for Skia CPU or assign `null` to the factory to return to MAUI Graphics. For an app-wide Skia default, register `.UseOrbitSkia(useGpu: true)` on the app builder.
