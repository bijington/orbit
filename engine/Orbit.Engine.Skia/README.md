# Orbit Engine for SkiaSharp

Install `Bijington.Orbit.Engine.Skia` alongside the matching version of
`Bijington.Orbit.Engine`. In your MAUI startup code, enable SkiaSharp before building the app.

```csharp
using Orbit.Engine;

builder.UseMauiApp<App>()
       .UseOrbitEngine()
       .UseOrbitSkia();
```

Scenes continue to draw with MAUI Graphics `ICanvas`. The scene manager uses SkiaSharp
for the world unless a view already supplies a custom renderer. This works for
XAML views too. Lighting, input and the HUD are independent. The default Skia renderer draws
into CPU memory and caches immutable sprites for the lifetime of the surface.

Omit `UseOrbitSkia()` to keep the native MAUI canvas. Remove the optional package
and clean the build output to exclude SkiaSharp from the app bundle.

## Optional GPU rendering

Replace the final call with `.UseOrbitSkia(options => options.UseGpu = true)` or the shorter `.UseOrbitSkia(useGpu: true)`. Call it once during
startup. The first registered world factory wins.

A view follows the application choice by default. Call `view.UseMauiGraphics()` for a persistent native override, or set `view.WorldRendererFactory = SkiaBuilderExtensions.CreateSkiaRenderer(useGpu: true)`. Assigning null also selects native rendering. Call `view.UseDefaultRenderer()` to inherit the app choice again. These changes preserve the active scene.

- iOS and Mac Catalyst use Metal to present the lit world directly.
- Android uses OpenGL ES 3 and presents to a TextureView on hardware-accelerated
  hosts. It can copy frames back to MAUI while the texture becomes available.
- Windows needs compatible EGL and GLES libraries from ANGLE. It copies frames
  back to MAUI by default. The experimental Win2D texture path is for validation
  only. Set `ORBIT_WINDOWS_TEXTURE=1` to try it on a Windows test host.
- An unavailable context falls back to CPU Skia. An explicit lighting factory
  keeps the existing lighting pipeline. More than four enabled sources in
  any one category (point lights, directional lights, occluders or emissive
  regions) also uses that pipeline for the frame.

Check the application log for `Orbit Skia GPU` and the selected backend or
fallback reason. Measure on the target device before enabling GPU by default.

### Renderer precedence

A custom view lighting factory needs CPU-accessible pixels. It bypasses GPU world rendering even when GPU acceleration is requested. Clear the factory to allow GPU presentation again. The ORBIT_LIGHTING environment variable selects a diagnostic lighting backend only on the bitmap path when no custom factory is set.
Read `GameSceneView.RenderStatistics` on the UI thread to compare direct GPU,
readback and fallback counts. Counters persist across scene and size changes.
Subtract two snapshots to measure a specific time interval.
