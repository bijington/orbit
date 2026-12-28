# Orbit lighting integration handoff

**Ready for local Mac Catalyst integration.** The tested engine and Platformer sample are at `392af6ddee41024d6212335f6787d03a15f7347c` on `feature/o3-lighting-demo`. The O4 branch adds documentation and captures only. Use the same checkout for the game. No package release is required.

For [directional light and circular shadows](lighting-model.md#directional-light-and-shadows-o6), use `feature/o6-directional-shadows` or a descendant. The O3 revision above predates those APIs.

## Connect the game

1. Confirm the first room works unlit, record its existing engine reference and check the host targets .NET 11 MAUI. The Mac target is `net11.0-maccatalyst` with minimum Catalyst 17. If the game's targets differ, resolve that with the owner before retargeting.
2. In the game project, condition the **existing** Orbit package reference with `Condition="'$(OrbitRoot)' == ''"`. Keep its version. Add the following inside `Project`. Use the same pattern for Orbit.Input only if the game uses it.

```xml
<ItemGroup Condition="'$(OrbitRoot)' != ''">
  <ProjectReference Include="$(OrbitRoot)/engine/Orbit.Engine/Orbit.Engine.csproj" />
</ItemGroup>
```

3. Set the path locally. From the Orbit checkout run `export OrbitRoot="$(git rev-parse --show-toplevel)"`, then change to the game project directory in that shell. Run `dotnet build -c Release -f net11.0-maccatalyst -r maccatalyst-arm64`. Keep the variable set for restore, build and run. Never commit machine paths or publish a package. Check the referenced checkout with `git -C "$OrbitRoot" rev-parse HEAD`. A project reference follows the working tree, including uncommitted edits. Pin a separate checkout if development continues.
4. The older package lacks this API. Keep the game's lighting integration behind a conditional build or a local development branch until its regular dependency supports lighting. Removing the environment variable alone cannot make new API calls compile against the old package.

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
        var lights = new SceneLighting { LogicalSize = new SizeF(640, 360) };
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
| `GameScene.Lighting` | Nullable `SceneLighting`, initially null. Set to null to restore the original drawable. Use a concrete GameScene subclass. |
| `SceneLighting.Enabled`, `LogicalSize` | Enabled by default. False bypasses composition and retains an explicit viewport. Null size uses the lit view size rounded up. Otherwise use a positive integral MAUI `SizeF`. |
| `Ambient`, `PointLights`, `EmissiveRegions` | One uniform `LightSource` and initially empty mutable lists of `PointLight` and `EmissiveRegion`. Sources default to enabled, opaque white and intensity 1. Use opaque sRGB `Color` and finite nonnegative float `Intensity`. |
| `PointLight.Position`, `Radius`, `Falloff` | Finite `PointF` and positive finite float radius in world units. `LightFalloff.Quadratic` by default, or `Linear`. Multiple lights add before clamping. |
| `EmissiveRegion.Bounds` | Positive finite `RectF`, right and bottom exclusive. Adds emission to covered pixels regardless of which object drew them. Move it separately from the light. |
| `SceneLighting.Sample(PointF)` | Returns linear RGB `Vector3` values for illumination and emission. This is a math query, not evidence of an active backend. |
| `GameSceneView.LightingStatus` | Read after drawing. `Active` means composited, `Unavailable` means unlit fallback, `Inactive` means no draw yet, unloaded or disabled. |

Draw backgrounds, props, actors and foreground inside the scene. Everything in `Render` receives lighting. The view multiplies straight linear RGB by illumination, adds emission, clamps and preserves world alpha. Transparent pixels stay transparent. Add the HUD as a separate MAUI layer after the view. Drawing the scene directly bypasses composition.

Use top-left origin, +X right and +Y down. Display scale is the smaller of view width / 640 and view height / 360 for this example. Subtract the centered letterbox offsets from pointer coordinates and divide by scale. Ignore margin taps. A custom scrolling camera must transform geometry, lights and emissive regions together. The renderer requests nearest-neighbour presentation. Fractional scales can produce uneven pixel widths. Orbit sprites draw whole images into destination bounds. No atlas source-rectangle API was added.

Mutate existing lights on the UI thread during update or input, before drawing. The running manager schedules invalidation. For a paused scene call `view.Invalidate()` after edits. Avoid calling Start twice. The view releases its surface when scenes change or the view unloads, and replaces it on bitmap resize. The model has no resources to dispose. The maximum is 16,384 per axis and 8,388,608 total pixels, subject to device limits. Shadows, occlusion, directional lights, normal maps and bloom are deferred.

## Verification and source map

Run from the Orbit root on Apple Silicon with SDK 11.0.101, MAUI 11.0.0 and Xcode 27.2.

```sh
dotnet test engine/Orbit.Engine.Tests
dotnet test games/Platformer.Tests
dotnet build games/Platformer/Platformer.csproj -f net11.0-maccatalyst -c Release -r maccatalyst-arm64
open games/Platformer/bin/Release/net11.0-maccatalyst/maccatalyst-arm64/Platformer.app
```

- 29 engine and 7 Platformer tests passed, including unlit compatibility, alpha, falloff, overlap, channel order, viewport mapping and live edits. The example above compiled in a separate Catalyst library with the documented reference and zero warnings or errors. The Platformer Release build succeeded with 13 warnings and zero errors. The consuming game has not been tested here.
- Mac Catalyst uses Core Graphics. The Release demo verified movement with A/D, lamp repositioning, the ambient slider, all four modes and the unlit controls. A separate 640×360 two-light probe measured 5.01 and 5.14 ms per draw in Release versus about 196 ms in optimized Debug. These are 60-draw averages after 10 warmups, excluding updates and display latency. Use Release for playtesting.
- The iOS simulator passed Core Graphics pixel checks. The Android arm64 APK built. The Windows Win2D library cross-built with PRI packaging disabled. Physical iOS, Android runtime and native Windows packaging and playback remain unverified. See [platform evidence](lighting-renderer.md).
- The main changes are in [GameScene](../engine/Orbit.Engine/GameScene.cs), [GameSceneView](../engine/Orbit.Engine/GameSceneView.cs), [GameSceneManager](../engine/Orbit.Engine/GameSceneManager.cs) and [Lighting](../engine/Orbit.Engine/Lighting/). See [LightingDemo](../games/Platformer/GameScenes/LightingDemo.cs), [FirstScene](../games/Platformer/GameScenes/FirstScene.cs) and [MainPage](../games/Platformer/MainPage.xaml) for the working sample. Run `git diff --name-only 7de8f9b..392af6d` for the full list, including .NET 11 project changes.

### Same-frame comparison

These 640×360 world captures came from the sample drawable in a temporary Mac Catalyst Release harness. It switched presets between draws without advancing simulation. The host controls sit outside the capture.

| Normal | Neon |
| --- | --- |
| ![Amber and blue lamps](lighting-captures/OrbitO4-Normal.png) | ![Pink and cyan lamps](lighting-captures/OrbitO4-Neon.png) |
| **Dim** | **Off** |
| ![Dim world with bright bulbs](lighting-captures/OrbitO4-Dim.png) | ![Unlit artwork](lighting-captures/OrbitO4-Off.png) |

## Game-side acceptance

Keep scene data and preset names in the game. Restore the base configuration before applying each preset so repeated switches cannot accumulate lights. After the unlit baseline, test three modes with identical artwork, move the character across overlapping lights, verify that the HUD stays unchanged and record the status after drawing. Report the actual game revision, platform, commands and captures or smoke steps. If the engine is missing a capability, report a minimal reproduction against the pinned commit before changing Orbit.
