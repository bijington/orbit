# Migrating to the O21 developer API

Rebuild games and libraries against the same revision of `Bijington.Orbit.Engine` and optional `Bijington.Orbit.Engine.Skia`. The new scene return types change the binary contract. The O20 local preview (0.3.0-preview.1) predates this API. Use project references or the matching 0.3.0-preview.2 local packages.

## Register and load a scene

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Orbit.Engine;

public static class GameRegistration
{
    public static void Register(MauiAppBuilder builder)
    {
        builder.UseOrbitEngine();
        builder.Services.AddTransient<PlanetScene>();
        builder.Services.AddTransient<PlanetPage>();
    }
}

public sealed class PlanetScene : GameScene
{
    public PlanetScene()
    {
        LogicalSize = new SizeF(640, 360);
        Lighting = new SceneLighting
        {
            Ambient = { Intensity = 0.2f },
            DirectionalLights = { new DirectionalLight(new System.Numerics.Vector2(1, 0)) },
            Occluders = { new CircleOccluder(new PointF(320, 180), 60) { ShadeAsSphere = true } }
        };
    }

    public override void Render(ICanvas canvas, RectF dimensions)
    {
        canvas.FillColor = Colors.SteelBlue;
        canvas.FillCircle(320, 180, 60);
    }
}

public sealed class PlanetPage : ContentPage
{
    public PlanetPage(IGameSceneManager manager)
    {
        var view = new GameSceneView();
        Content = view;
        manager.FrameRate = 60;
        PlanetScene planet = manager.LoadScene<PlanetScene>(view);
        manager.Start();
    }
}
```

Call `GameRegistration.Register(builder)` before building your MAUI app. Resolve the page through dependency injection. The singleton manager owns one active scene and a fresh service scope per load. Register scenes as transient or scoped. The manager disposes the old scope after a successful transition. A dependency resolution failure leaves the old scene, view and update clock intact. Release references to old scenes and their services on transition.

### Custom managers and scenes

* Ordinary calls can ignore the new return value. Update custom implementations of `IGameSceneManager` to return `TScene` from the generic overload and `IGameScene` from the type overload. Replace method groups assigned to void delegates with lambdas that discard the result.
* Implement `IGameScene? CurrentScene { get; }` and `double FrameRate { get; set; }`. The built-in manager defaults to 60 updates per second. Zero follows the display. Check for null before loading or after disposal.
* A registered `IGameScene` can implement drawing directly via `IDrawable.Draw`. Derive from `GameScene` for built-in lighting and fixed world sizing.
* Move `Lighting.LogicalSize` to `GameScene.LogicalSize`. The legacy value remains a fallback. The scene size takes precedence, even with lighting disabled or removed. Clear both sizes to follow the view. Use `view.TryGetWorldPoint(touch, out var point)` and ignore points outside the world.

## Select the renderer

MAUI Graphics remains the default. To opt into Skia, reference the Skia package and call `builder.UseOrbitSkia(options => options.UseGpu = true)` during startup. The existing parameterless and Boolean overloads still work. The first registered factory wins. GPU requests can fall back to CPU. A custom LightingBackendFactory requires CPU-accessible pixels and bypasses GPU world rendering.

| Intent | Call |
| --- | --- |
| Keep a view on native MAUI across scene loads | `view.UseMauiGraphics()` |
| Override with Skia CPU | `view.WorldRendererFactory = SkiaBuilderExtensions.CreateSkiaRenderer()` |
| Override with Skia GPU and CPU fallback | `view.WorldRendererFactory = SkiaBuilderExtensions.CreateSkiaRenderer(useGpu: true)` |
| Follow the current and future application default | `view.UseDefaultRenderer()` |

Assigning null to `WorldRendererFactory` now persists as a native override. Use `UsesDefaultRenderer` to distinguish an inherited native choice from an override. Renderer changes preserve scene state.

## Maintaining the public contracts

Build the shared `net11.0` target or run `dotnet test engine/Orbit.Engine.Tests -c Release`. The Microsoft public API analyzer checks both libraries against their O21 reference signatures, including nullable annotations. Add intentional new signatures to the relevant `PublicAPI.Unshipped.txt`. Review removals and signature changes for consumer impact. At release, merge approved changes into `PublicAPI.Shipped.txt`. The baseline starts at O21 and does not guarantee binary compatibility with older previews.

Objects can read CurrentScene during OnAdded and OnRemoved. Removing a subtree clears its scene after OnRemoved completes. Remove an object from its old parent before attaching it to a new parent.
