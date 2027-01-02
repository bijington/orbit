# Integrate lighting into a game

Use the .NET 11 engine and matching optional Skia package from the same revision. See the [developer migration guide](developer-api.md) for the current contracts and the [lighting model](lighting-model.md) for directional lights, circular occluders and soft shadows.

## Connect the game

Register `UseOrbitEngine()` and each scene as shown below. For local development use a project reference to this checkout in place of the package. Set `OrbitRoot` to the checkout path at build time.

```xml
<ItemGroup>
  <ProjectReference Include="$(OrbitRoot)/engine/Orbit.Engine/Orbit.Engine.csproj" />
</ItemGroup>
```

## Minimal host and scene

This example uses only Orbit.Engine and MAUI. Call `LightingExample.Register(builder)` once before building the host, merging it with existing registration if needed. Resolve `LightPage` through dependency injection. In an existing game keep its own host and adapt the scene code.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Orbit.Engine;

public static class LightingExample
{
    public static void Register(MauiAppBuilder builder)
    {
        builder.UseOrbitEngine();
        builder.Services.AddTransient<LightScene>();
        builder.Services.AddTransient<LightPage>();
    }
}

public sealed class LightPage : ContentPage
{
    public LightPage(IGameSceneManager manager)
    {
        var view = new GameSceneView();
        var hud = new Label { Text = "Unlit HUD", TextColor = Colors.White,
                              InputTransparent = true, Margin = 12 };
        Content = new Grid { Children = { view, hud } };
        manager.LoadScene<LightScene>(view);
        manager.Start();
    }
}

public sealed class LightScene : GameScene
{
    private readonly PointLight warm = new(new PointF(192, 144), 268)
        { Color = Colors.Orange, Intensity = 2.8f };
    private readonly EmissiveRegion bulb = new(new RectF(180, 138, 24, 12))
        { Color = Colors.Orange };

    public LightScene()
    {
        LogicalSize = new SizeF(640, 360);
        var lights = new SceneLighting();
        lights.Ambient.Intensity = 0.2f;
        lights.PointLights.Add(warm);
        lights.PointLights.Add(new PointLight(new PointF(448, 144), 268)
            { Color = Colors.CornflowerBlue, Intensity = 2.8f });
        lights.EmissiveRegions.Add(bulb);
        Lighting = lights;
    }

    public void MoveLamp(PointF center)
    {
        warm.Position = center;
        bulb.Bounds = new RectF(center.X - 12, center.Y - 6, 24, 12);
    }

    public override void Render(ICanvas canvas, RectF dimensions)
    {
        canvas.FillColor = Colors.Gray;
        canvas.FillRectangle(dimensions);
        canvas.FillColor = Colors.White;
        canvas.FillRectangle(bulb.Bounds);
        base.Render(canvas, dimensions);
    }
}
```

## API and drawing contract

| Orbit.Engine member | Behavior |
| --- | --- |
| `GameScene.Lighting` | Nullable `SceneLighting`, initially null. Set to null to remove lighting while keeping the scene viewport. |
| `SceneLighting.Enabled`, `GameScene.LogicalSize` | Enabled by default. False bypasses composition and retains an explicit viewport. Null size uses the lit view size rounded up. Otherwise use a positive integral MAUI `SizeF`. |
| `Ambient`, `PointLights`, `EmissiveRegions` | One uniform `LightSource` and initially empty mutable lists of `PointLight` and `EmissiveRegion`. Sources default to enabled, opaque white and intensity 1. Use opaque sRGB `Color` and finite nonnegative float `Intensity`. |
| `PointLight.Position`, `Radius`, `Falloff` | Finite `PointF` and positive finite float radius in world units. `LightFalloff.Quadratic` by default, or `Linear`. Multiple lights add before clamping. |
| `EmissiveRegion.Bounds` | Positive finite `RectF`, right and bottom exclusive. Adds emission to covered pixels regardless of which object drew them. Move it separately from the light. |
| `SceneLighting.Sample(PointF)` | Returns linear RGB `Vector3` values for illumination and emission. This is a math query, not evidence of an active backend. |
| `GameSceneView.LightingStatus` | Read after drawing. `Active` means composited, `Unavailable` means unlit fallback, `Inactive` means no draw yet, unloaded or disabled. |

Draw backgrounds, props, actors and foreground inside the scene. Everything in `Render` receives lighting. The view multiplies straight linear RGB by illumination, adds emission, clamps and preserves world alpha. Transparent pixels stay transparent. Add the HUD as a separate MAUI layer after the view. Drawing the scene directly bypasses composition.

Use top-left origin, +X right and +Y down. Display scale is the smaller of view width / 640 and view height / 360 for this example. Use `view.TryGetWorldPoint(touch, out var world)` and ignore a false result. A custom scrolling camera must transform geometry, lights and emissive regions together. The renderer requests nearest-neighbour presentation. Fractional scales can produce uneven pixel widths. Orbit sprites draw whole images into destination bounds. No atlas source-rectangle API was added.

Mutate existing lights on the UI thread during update or input, before drawing. The running manager schedules invalidation. For a paused scene call `view.Invalidate()` after edits. Avoid calling Start twice. The view releases its surface when scenes change or the view unloads, and replaces it on bitmap resize. The model has no resources to dispose. The maximum is 16,384 per axis and 8,388,608 total pixels, subject to device limits. Add directional lights to `DirectionalLights` and circular shadow casters to `Occluders`. Set each light’s `ShadowSoftness` between zero and one.

## Verification

Run the [playground comparison](../games/LightingPlayground/README.md) on your target. Check the [performance notes](lighting-performance.md) for measured paths and device limitations. The [Platformer demo](../games/Platformer/GameScenes/LightingDemo.cs) moves lights and emissive regions together.

## Same-frame comparison

These 640×360 world captures came from the sample drawable in a temporary Mac Catalyst Release harness. It switched presets between draws without advancing simulation. The host controls sit outside the capture.

| Normal | Neon |
| --- | --- |
| ![Amber and blue lamps](lighting-captures/OrbitO4-Normal.png) | ![Pink and cyan lamps](lighting-captures/OrbitO4-Neon.png) |
| **Dim** | **Off** |
| ![Dim world with bright bulbs](lighting-captures/OrbitO4-Dim.png) | ![Unlit artwork](lighting-captures/OrbitO4-Off.png) |

## Game-side acceptance

Keep scene data and preset names in the game. Restore the base configuration before applying each preset so repeated switches cannot accumulate lights. After the unlit baseline, test three modes with identical artwork, move the character across overlapping lights, verify that the HUD stays unchanged and record the status after drawing. Report the actual game revision, platform, commands and captures or smoke steps. If the engine is missing a capability, report a minimal reproduction against the pinned commit before changing Orbit.
