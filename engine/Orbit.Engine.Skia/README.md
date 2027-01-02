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
XAML views too. Lighting, input and the HUD are independent. The renderer draws
into CPU memory and caches immutable sprites for the lifetime of the surface.

Omit `UseOrbitSkia()` to keep the native MAUI canvas. Remove the optional package
and clean the build output to exclude SkiaSharp from the app bundle.
