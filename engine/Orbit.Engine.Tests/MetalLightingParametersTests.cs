using System.Numerics;
using Microsoft.Maui.Graphics;
using NUnit.Framework;

namespace Orbit.Engine.Tests;

public class MetalLightingParametersTests
{
    [Test]
    public void PacksGeometryLinearColorAndShadowFlagsInShaderOrder()
    {
        var scene = new SceneLighting
        {
            Ambient = { Color = Colors.Blue, Intensity = 0.25f },
            Occluders =
            {
                new CircleOccluder(new PointF(1, 2), 3) { Enabled = false },
                new CircleOccluder(new PointF(4, 5), 6) { ShadeAsSphere = true },
                new CircleOccluder(new PointF(-10, 12), 20)
            },
            DirectionalLights =
            {
                new DirectionalLight(Vector2.UnitY) { Color = Colors.Red, CastsShadows = false }
            },
            PointLights =
            {
                new PointLight(new PointF(8, 9), 11) { Color = Colors.Lime, Intensity = 2 },
                new PointLight(default, 13) { Falloff = LightFalloff.Linear, CastsShadows = false }
            },
            EmissiveRegions =
            {
                new EmissiveRegion(new RectF(11, 12, 13, 14)) { Color = Colors.Blue }
            }
        };
        var buffer = new MetalLightingParameters();
        var count = buffer.Pack(scene, 101, 25);
        Assert.That(buffer.Values[..count], Is.EqualTo(new float[]
        {
            0, 0, 0.25f, 101, 2, 1, 2, 1, 25, 0, 0, 0,
            4, 5, 6, 1, -10, 12, 20, 0,
            0, 1, 0, 0, 1, 0, 0, 0,
            8, 9, 11, 1, 0, 2, 0, 1,
            0, 0, 13, 0, 1, 1, 1, 0,
            11, 12, 24, 26, 0, 0, 1, 0
        }));

        scene.Occluders.Clear();
        scene.DirectionalLights[0].Enabled = false;
        scene.EmissiveRegions[0].Enabled = false;
        scene.PointLights[0].Enabled = false;
        scene.PointLights[1].Position = new PointF(-123, 42);
        scene.Ambient.Enabled = false;
        count = buffer.Pack(scene, 80, 45);
        Assert.That(buffer.Values[..count], Is.EqualTo(new float[]
        {
            0, 0, 0, 80, 0, 0, 1, 0, 45, 0, 0, 0,
            -123, 42, 13, 0, 1, 1, 1, 0
        }));
    }

    [Test]
    public void OverflowSelectsWholeFrameFallbackAndRecoversOnNextFrame()
    {
        var buffer = new MetalLightingParameters();
        var scene = new SceneLighting();
        for (int i = 12; i < MetalLightingParameters.Capacity; i += 4)
        {
            scene.Occluders.Add(new CircleOccluder(default, 1));
        }
        Assert.That(buffer.Pack(scene, 10, 10), Is.EqualTo(MetalLightingParameters.Capacity));
        scene.PointLights.Add(new PointLight(default, 25));
        Assert.That(buffer.Pack(scene, 10, 10), Is.Zero);
        scene.Occluders.Clear();
        Assert.That(buffer.Pack(scene, 10, 10), Is.EqualTo(20));
        scene.PointLights[0].Radius = float.MaxValue;
        Assert.That(buffer.Pack(scene, 10, 10), Is.Zero);
        scene.PointLights[0].Enabled = false;
        Assert.That(buffer.Pack(scene, 10, 10), Is.EqualTo(12));
        scene.Enabled = false;
        Assert.That(buffer.Pack(scene, 10, 10), Is.Zero);
    }
}
