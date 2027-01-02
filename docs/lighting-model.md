# Scene lighting model

The [O2 renderer](lighting-renderer.md) applies this model in GameSceneView on Mac Catalyst, iOS, Android and Windows. See the renderer notes for platform validation status. Direct calls to Render draw the unlit world.

The [lighting backend guide](lighting-backends.md) covers Metal, OpenGL ES, Windows ANGLE deployment and the optional [SkiaSharp prototype](skia-prototype.md). CPU lighting remains the default on every platform.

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

## Directional light and shadows (O6)

Use the O6 checkout or a later revision for these APIs. Add this to the example constructor before assigning `Lighting`. Import `System.Numerics` for `Vector2`.

```csharp
var sun = new DirectionalLight(Vector2.UnitX) { Intensity = 0.8f };
var planet = new CircleOccluder(new PointF(320, 180), 64) { ShadeAsSphere = true };
lights.DirectionalLights.Add(sun);
lights.Occluders.Add(planet);
```

Draw the planet separately at the same center and radius. The disk controls light and draws no pixels itself. Direction is the path of the rays. A sun on the left sends rays to the right. For a moving sun, set `sun.Direction = planetPosition - sunPosition` using two world-space vectors. Skip the update when they coincide. The setter normalizes finite nonzero directions.

- Directional light has no distance falloff. With hard shadows, each enabled disk blocks parallel rays downstream to the edge of the world. A point light is blocked only when the segment to the sample crosses a disk interior. A tangent stays lit. A disk containing the point light or sample ignores that pair.
- A disk stays flat by default. With `ShadeAsSphere`, directional brightness inside the disk follows the positive dot product of the surface normal and the direction toward the sun. The night side still receives ambient light, visible point lights and emission. Overlapping disks use the lowest transmission for each directional light.
- Set `CastsShadows = false` on a light to skip cast shadows. Spherical surface shading remains active. Disable the disk to remove both effects. Empty occluder lists keep directional lighting uniform.
- The CPU compositor applies the disks to the flattened world. Foreground sprites crossing the disk receive the same shading. There is no depth buffer or automatic sprite silhouette. Keep HUD elements outside the world. Shadow work scales with the number of disks per light per affected pixel.

## Soft shadows (O17)

Point and directional lights default to hard edges. Set `ShadowSoftness` independently
on each light. Orbit uses the following value for its moving sun.

```csharp
sun.ShadowSoftness = 0.12f;
var lamp = new PointLight(new PointF(100, 80), 240) { ShadowSoftness = 0.08f };
lights.PointLights.Add(lamp);
```

The setting is a finite number from 0 to 1. At 100 world units behind the
blocker center, 0.12 gives a transition extending 12 units to either side
of the hard shadow edge. The transition widens along the ray and narrows near
the blocker. At long distances the two edges can overlap and the fully dark
core disappears. This approximates a broad light source with smooth curves.
It does not blur sprites or change spherical shading, ambient light or emission.

For point lights, the blocker center must project between the light and sample.
A disk containing either endpoint is ignored. Overlapping blockers use the
lowest visibility per light. Set `ShadowSoftness = 0` to restore hard edges
or `CastsShadows = false` to disable cast shadows.

## Coordinates and math

Use world units before camera or display scaling, with the origin at the top left, X increasing right and Y down. Offscreen and negative positions are valid. Radius must be positive. Rectangle dimensions must be positive with finite, distinct edges. Left and top edges are included, right and bottom excluded.

SceneLighting.Sample returns two linear RGB vectors in red, green, blue order. Supply opaque sRGB MAUI colors and finite nonnegative intensities. Color channels are decoded on assignment. Input alpha other than one is rejected. Use intensity for brightness.

- Illumination starts with ambient RGB times intensity. Each visible directional light adds its linear RGB times intensity times surface shading. Each visible point adds its linear RGB times intensity times attenuation. For distance d and radius r, let t = max(0, 1 − d/r). Quadratic uses t² by default. Linear uses t.
- Emission sums enabled regions containing the point, independently of illumination. It does not spread to nearby pixels.
- Both sums retain values above one up to the finite float limit. Disabled lighting returns white illumination and zero emission.

The composite is clamp(world × illumination + emission, 0, 1) in straight linear RGB. Preserve world alpha. For premultiplied storage, unpremultiply before decoding the world color and premultiply after encoding for the destination. Fully transparent pixels remain transparent. Draw host UI after composition.

Run `dotnet test engine/Orbit.Engine.Tests` for reference math and compatibility tests. These include RGBA and BGRA compositor checks. Device presentation and performance need separate verification.
