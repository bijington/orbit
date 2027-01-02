using System;
using System.Numerics;
using Microsoft.Maui.Graphics;
using NUnit.Framework;

namespace Orbit.Engine.Tests;

public class ShadowTests
{
    private static SceneLighting DarkScene() => new() { Ambient = { Intensity = 0 } };

    [Test]
    public void PenumbraWidensDownstreamWithoutChangingTheLightFacingSide()
    {
        var scene = DarkScene();
        var sun = new DirectionalLight(Vector2.UnitX);
        scene.DirectionalLights.Add(sun);
        scene.Occluders.Add(new CircleOccluder(default, 2));
        float Sample(float x, float y) => scene.Sample(new PointF(x, y)).Illumination.X;

        Assert.That(sun.ShadowSoftness, Is.Zero);
        Assert.That(Sample(4, 2), Is.EqualTo(1));
        sun.ShadowSoftness = 0.25f;
        Assert.That(Sample(4, 1), Is.Zero);
        Assert.That(Sample(4, 2), Is.EqualTo(0.5f));
        Assert.That(Sample(4, -2), Is.EqualTo(0.5f));
        Assert.That(Sample(4, 3), Is.EqualTo(1));
        Assert.That(Sample(8, 1), Is.InRange(0.1f, 0.2f));
        Assert.That(Sample(16, 0), Is.InRange(0.3f, 0.4f));
        Assert.That(Sample(-4, 2), Is.EqualTo(1));
        sun.CastsShadows = false;
        Assert.That(Sample(4, 2), Is.EqualTo(1));
    }

    [Test]
    public void PointShadowScalesOnlyDirectLightAndOverlapsDoNotDoubleDarken()
    {
        var scene = DarkScene();
        var lamp = new PointLight(new PointF(-4, 2), 16)
        {
            Color = Colors.Red, Falloff = LightFalloff.Linear, ShadowSoftness = 0.25f
        };
        scene.PointLights.Add(lamp);
        scene.Ambient.Color = Colors.Blue;
        scene.Ambient.Intensity = 1;
        var sample = new PointF(4, 2);
        scene.Occluders.Add(new CircleOccluder(default, 2));
        scene.Occluders.Add(new CircleOccluder(default, 2));
        Assert.That(scene.Sample(sample).Illumination, Is.EqualTo(new Vector3(0.25f, 0, 1)));
        lamp.CastsShadows = false;
        Assert.That(scene.Sample(sample).Illumination, Is.EqualTo(new Vector3(0.5f, 0, 1)));
        lamp.CastsShadows = true;
        lamp.Position = default;
        Assert.That(scene.Attenuation(lamp, sample), Is.EqualTo(lamp.Attenuation(sample)));
    }

    [TestCase(-0.1f)]
    [TestCase(1.1f)]
    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    public void ShadowSoftnessRejectsInvalidSlopes(float value)
    {
        var lamp = new PointLight(default, 2);
        Assert.Throws<ArgumentOutOfRangeException>(() => lamp.ShadowSoftness = value);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SolarPathMatchesGeneralForMovingLightsAndMixedAlpha(bool bgra)
    {
        const int width = 101;
        var compositor = new LightingCompositor(width, bgra);
        var sun = new DirectionalLight(Vector2.UnitX) { Color = Colors.Coral, Intensity = 1.35f };
        var disk = new CircleOccluder(new PointF(50.5f, 31.5f), 20) { ShadeAsSphere = true };
        var scene = new SceneLighting
        {
            Ambient = { Color = Colors.CornflowerBlue, Intensity = 0.35f },
            DirectionalLights = { sun },
            Occluders = { disk }
        };

        var original = new byte[width * 63 * 4];
        var random = new Random(73);
        for (int i = 0; i < original.Length; i += 4)
        {
            byte alpha = (byte)(i % 12 == 0 ? random.Next(256) : 255);
            original[i + 3] = alpha;
            for (int channel = 0; channel < 3; channel++)
            {
                original[i + channel] = (byte)random.Next(alpha + 1);
            }
        }

        for (int frame = 0; frame < 8; frame++)
        {
            sun.Direction = new Vector2(MathF.Cos(frame), MathF.Sin(frame));
            sun.Enabled = frame != 5;
            sun.ShadowSoftness = frame < 4 ? 0 : 0.12f;
            scene.Ambient.Intensity = frame / 8f;
            var actual = (byte[])original.Clone();
            var expected = (byte[])original.Clone();
            Assert.That(LightingCompositor.IsSolarScene(scene), Is.True);
            compositor.ApplyGeneral(expected, scene);
            compositor.Apply(actual, scene);
            Assert.That(actual, Is.EqualTo(expected));
        }

        scene.PointLights.Add(new PointLight(default, 50));
        Assert.That(LightingCompositor.IsSolarScene(scene), Is.False);
        scene.PointLights.Clear();
        disk.Enabled = false;
        Assert.That(LightingCompositor.IsSolarScene(scene), Is.False);
    }

    [Test]
    public void DirectionAndDiskRejectInvalidGeometry()
    {
        var sun = new DirectionalLight(new Vector2(float.MaxValue, 0));
        Assert.That(sun.Direction, Is.EqualTo(Vector2.UnitX));
        sun.Direction = new Vector2(0, float.Epsilon);
        Assert.That(sun.Direction, Is.EqualTo(Vector2.UnitY));
        Assert.Throws<ArgumentOutOfRangeException>(() => sun.Direction = Vector2.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => sun.Direction = new Vector2(float.NaN, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CircleOccluder(default, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CircleOccluder(default, float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CircleOccluder(new PointF(0, float.NaN), 1));
    }

    [Test]
    public void OnlyDownstreamSamplesLoseTheBlockedLight()
    {
        var scene = DarkScene();
        var sun = new DirectionalLight(Vector2.UnitX) { Color = Colors.Red };
        scene.DirectionalLights.Add(sun);
        scene.DirectionalLights.Add(new DirectionalLight(-Vector2.UnitX) { Color = Colors.Blue });
        var disk = new CircleOccluder(default, 2);
        scene.Occluders.Add(disk);
        Assert.That(scene.Sample(new PointF(3, 0)).Illumination, Is.EqualTo(Vector3.UnitZ));
        Assert.That(scene.Sample(new PointF(-3, 0)).Illumination, Is.EqualTo(Vector3.UnitX));
        Assert.That(scene.Sample(new PointF(3, 2)).Illumination, Is.EqualTo(Vector3.UnitX + Vector3.UnitZ));
        sun.CastsShadows = false;
        Assert.That(scene.Sample(new PointF(3, 0)).Illumination, Is.EqualTo(Vector3.UnitX + Vector3.UnitZ));
        sun.Enabled = false;
        disk.Enabled = false;
        Assert.That(scene.Sample(new PointF(-3, 0)).Illumination, Is.EqualTo(Vector3.UnitZ));
    }

    [Test]
    public void SphereHasADaySideAndReversesWithSun()
    {
        var scene = DarkScene();
        var sun = new DirectionalLight(Vector2.UnitX);
        scene.DirectionalLights.Add(sun);
        scene.Occluders.Add(new CircleOccluder(default, 2) { ShadeAsSphere = true });
        Assert.That(scene.Sample(new PointF(-1, 0)).Illumination, Is.EqualTo(new Vector3(0.5f)));
        Assert.That(scene.Sample(new PointF(1, 0)).Illumination, Is.EqualTo(Vector3.Zero));
        sun.Direction = -Vector2.UnitX;
        Assert.That(scene.Sample(new PointF(1, 0)).Illumination, Is.EqualTo(new Vector3(0.5f)));
    }

    [Test]
    public void PointShadowRequiresABlockerBetweenEndpoints()
    {
        var scene = DarkScene();
        var lamp = new PointLight(default, 8) { Falloff = LightFalloff.Linear };
        scene.PointLights.Add(lamp);
        var disk = new CircleOccluder(new PointF(2, 0), 1);
        scene.Occluders.Add(disk);
        var sample = new PointF(4, 0);
        Assert.That(scene.Sample(sample).Illumination, Is.EqualTo(Vector3.Zero));
        lamp.CastsShadows = false;
        Assert.That(scene.Sample(sample).Illumination, Is.EqualTo(new Vector3(0.5f)));
        lamp.CastsShadows = true;
        foreach (int x in new[] { -2, 0, 4, 6 })
        {
            disk.Center = new PointF(x, 0);
            Assert.That(scene.Sample(sample).Illumination, Is.EqualTo(new Vector3(0.5f)));
        }
    }

    [Test]
    public void MovingSunReversesRenderedSphereWithoutLeavingAStaleShadow()
    {
        var scene = DarkScene();
        var sun = new DirectionalLight(new Vector2(0, 3));
        scene.DirectionalLights.Add(sun);
        scene.Occluders.Add(new CircleOccluder(new PointF(0.5f, 3.5f), 2) { ShadeAsSphere = true });
        var compositor = new LightingCompositor(1);
        var pixels = new byte[7 * 4];
        foreach (var direction in new[] { 1, -1 })
        {
            sun.Direction = new Vector2(0, direction);
            Array.Fill(pixels, (byte)255);
            compositor.Apply(pixels, scene);
            byte[] expected = [255, 255, 188, 0, 0, 0, 0];
            for (int y = 0; y < 7; y++)
            {
                Assert.That(pixels[y * 4], Is.EqualTo(expected[direction == 1 ? y : 6 - y]));
                Assert.That(pixels[y * 4 + 3], Is.EqualTo(255));
            }
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RenderedShadowsKeepAmbientEmissionAndAlpha(bool bgra)
    {
        var scene = new SceneLighting { Ambient = { Intensity = 0.5f } };
        scene.DirectionalLights.Add(new DirectionalLight(Vector2.UnitX));
        scene.PointLights.Add(new PointLight(new PointF(0.5f, 0.5f), 10));
        scene.EmissiveRegions.Add(new EmissiveRegion(new RectF(2, 0, 1, 1)) { Color = Colors.Red });
        var compositor = new LightingCompositor(3, bgra);
        byte[] pixels = [255, 255, 255, 255, 255, 255, 255, 255, 128, 128, 128, 128];
        var original = (byte[])pixels.Clone();
        compositor.Apply(pixels, scene);
        Assert.That(pixels, Is.EqualTo(original));
        scene.Occluders.Add(new CircleOccluder(new PointF(1.5f, 0.5f), 0.4f));
        compositor.Apply(pixels, scene);
        Assert.That(pixels[..8], Is.EqualTo(original[..8]));
        Assert.That(pixels[8..], Is.EqualTo(bgra ? new byte[] { 94, 94, 128, 128 } : new byte[] { 128, 94, 94, 128 }));
    }
}
