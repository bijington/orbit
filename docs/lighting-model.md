# O1 — Scene lighting model

The [O2 renderer](lighting-renderer.md) applies this model in GameSceneView on Mac Catalyst, iOS, Android and Windows. See the renderer notes for platform validation status. Direct calls to Render draw the unlit world.

## Using the model

```csharp
using Microsoft.Maui.Graphics;
using Orbit.Engine;

public sealed class ExampleScene : GameScene
{
    private readonly PointLight lamp = new(new PointF(80, 60), 48)
    {
        Color = Colors.Orange,
        Intensity = 1.5f
    };

    public ExampleScene()
    {
        var lights = new SceneLighting();
        lights.Ambient.Intensity = 0.2f;
        lights.PointLights.Add(lamp);
        lights.PointLights.Add(new PointLight(new PointF(120, 60), 64)
        {
            Color = Colors.CornflowerBlue
        });
        lights.EmissiveRegions.Add(new EmissiveRegion(new RectF(78, 58, 4, 4))
        {
            Color = Colors.Orange
        });
        Lighting = lights;
    }

    public void MoveLamp(PointF position) => lamp.Position = position;
}
```

GameScene.Lighting defaults to null. Assign a SceneLighting to opt in. Set its Enabled property to false to bypass all contributions while retaining settings. A new model has white ambient light at intensity one and empty lists. Each source also defaults to enabled, white and unit intensity. Disabling ambient alone leaves the other sources active.

Change properties and collections on the scene update thread, outside sampling. Sources are mutable references. Moving a point light leaves any separate emissive rectangle in place. The model owns no graphics resources.

## Coordinates and math

Use world units before camera or display scaling, with the origin at the top left, X increasing right and Y down. Offscreen and negative positions are valid. Radius must be positive. Rectangle dimensions must be positive with finite, distinct edges. Left and top edges are included, right and bottom excluded.

SceneLighting.Sample returns two linear RGB vectors in red, green, blue order. Supply opaque sRGB MAUI colors and finite nonnegative intensities. Color channels are decoded on assignment. Input alpha other than one is rejected. Use intensity for brightness.

- Illumination starts with ambient RGB times intensity. Each enabled point adds its linear RGB times intensity times attenuation. For distance d and radius r, let t = max(0, 1 − d/r). Quadratic uses t² by default. Linear uses t.
- Emission sums enabled regions containing the point, independently of illumination. It does not spread to nearby pixels.
- Both sums retain values above one up to the finite float limit. Disabled lighting returns white illumination and zero emission.

The composite is clamp(world × illumination + emission, 0, 1) in straight linear RGB. Preserve world alpha. For premultiplied storage, unpremultiply before decoding the world color and premultiply after encoding for the destination. Fully transparent pixels remain transparent. Draw host UI after composition.

Run `dotnet test engine/Orbit.Engine.Tests` for reference math and compatibility tests. These tests do not establish pixel output or renderer performance.
