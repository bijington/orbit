using System;
using System.Numerics;
using Microsoft.Maui.Graphics;
using NUnit.Framework;
using Orbit.Engine.Tests.Mocks;

namespace Orbit.Engine.Tests;

public class SceneLightingTests
{
    private sealed class DrawProbe : GameScene
    {
        public int Calls { get; private set; }
        public RectF Dimensions { get; private set; }

        public override void Render(ICanvas canvas, RectF dimensions)
        {
            Calls++;
            Dimensions = dimensions;
        }
    }

    [Test]
    public void UnlitDrawForwardsOriginalRectangleWithoutRequiringCanvasServices()
    {
        var scene = new DrawProbe();
        var rect = new RectF(12, 34, 567, 89);
        ((IDrawable)scene).Draw(null!, rect);
        Assert.That(scene.Calls, Is.EqualTo(1));
        Assert.That(scene.Dimensions, Is.EqualTo(rect));
    }

    [Test]
    public void ScenesOptInIndependentlyAndDisabledLightingIsNeutral()
    {
        var scene = new MockGameScene();
        Assert.That(scene.Lighting, Is.Null);
        var lighting = new SceneLighting();
        scene.Lighting = lighting;
        Assert.That(new MockGameScene().Lighting, Is.Null);
        Assert.That(lighting.Sample(default), Is.EqualTo((Vector3.One, Vector3.Zero)));

        lighting.Ambient.Intensity = 0;
        lighting.PointLights.Add(new PointLight(default, 10) { Color = Colors.Red });
        lighting.EmissiveRegions.Add(new EmissiveRegion(new RectF(0, 0, 2, 2)));
        lighting.Enabled = false;
        Assert.That(lighting.Sample(default), Is.EqualTo((Vector3.One, Vector3.Zero)));
        lighting.Enabled = true;
        Assert.That(lighting.Sample(default), Is.EqualTo((Vector3.UnitX, Vector3.One)));
    }

    [TestCase(0, 0, 1)]
    [TestCase(3, 4, 0.25f)]
    [TestCase(-6, 8, 0)]
    [TestCase(11, 0, 0)]
    public void QuadraticFalloffUsesWorldDistance(float x, float y, float expected)
    {
        var lighting = new SceneLighting();
        lighting.Ambient.Enabled = false;
        lighting.PointLights.Add(new PointLight(new PointF(-20, 5), 10));
        var sample = lighting.Sample(new PointF(x - 20, y + 5));
        Assert.That(sample.Illumination, Is.EqualTo(new Vector3(expected)));
    }

    [Test]
    public void OverlapAndLiveEditsPreserveHighlights()
    {
        var lighting = new SceneLighting();
        lighting.Ambient.Intensity = 0.25f;
        var light = new PointLight(default, 10) { Color = Colors.Red, Intensity = 2 };
        lighting.PointLights.Add(light);
        lighting.PointLights.Add(new PointLight(default, 5) { Color = Colors.Blue });
        Assert.That(lighting.Sample(default).Illumination, Is.EqualTo(new Vector3(2.25f, 0.25f, 1.25f)));

        light.Position = new PointF(1, 0);
        light.Radius = 2;
        light.Falloff = LightFalloff.Linear;
        light.Intensity = 1;
        light.Color = Colors.Lime;
        lighting.PointLights[1].Enabled = false;
        Assert.That(lighting.Sample(default).Illumination, Is.EqualTo(new Vector3(0.25f, 0.75f, 0.25f)));
        lighting.PointLights.Remove(light);
        Assert.That(lighting.Sample(default).Illumination, Is.EqualTo(new Vector3(0.25f)));
    }

    [Test]
    public void AmbientDecodesSrgbBeforeApplyingIntensity()
    {
        var lighting = new SceneLighting();
        lighting.Ambient.Color = new Color(0.5f, 0.02f, 0f);
        lighting.Ambient.Intensity = 2;
        var rgb = lighting.Sample(default).Illumination;
        Assert.That(rgb.X, Is.EqualTo(0.4280823f).Within(0.000001f));
        Assert.That(rgb.Y, Is.EqualTo(0.04f / 12.92f).Within(0.000001f));
        Assert.That(rgb.Z, Is.Zero);
    }

    [Test]
    public void EmissionIsAdditiveAndUsesHalfOpenBounds()
    {
        var lighting = new SceneLighting();
        lighting.Ambient.Intensity = 0;
        var region = new EmissiveRegion(new RectF(-1, -1, 2, 2)) { Color = Colors.Red };
        lighting.EmissiveRegions.Add(region);
        lighting.EmissiveRegions.Add(new EmissiveRegion(region.Bounds) { Color = Colors.Blue });
        Assert.That(lighting.Sample(new PointF(-1, -1)), Is.EqualTo((Vector3.Zero, new Vector3(1, 0, 1))));
        Assert.That(lighting.Sample(new PointF(1, 0)).Emission, Is.EqualTo(Vector3.Zero));
        Assert.That(lighting.Sample(new PointF(0, 1)).Emission, Is.EqualTo(Vector3.Zero));
        region.Bounds = new RectF(5, 5, 1, 1);
        lighting.EmissiveRegions[1].Enabled = false;
        Assert.That(lighting.Sample(default).Emission, Is.EqualTo(Vector3.Zero));
    }

    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    [TestCase(float.NegativeInfinity)]
    public void NonFiniteValuesAreRejected(float invalid)
    {
        var lighting = new SceneLighting();
        var light = new PointLight(default, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Position = new PointF(invalid, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => lighting.Sample(new PointF(0, invalid)));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Radius = invalid);
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Intensity = invalid);
        Assert.Throws<ArgumentOutOfRangeException>(() => new EmissiveRegion(new RectF(0, invalid, 1, 1)));
        Assert.That(light.Radius, Is.EqualTo(1f));
        Assert.That(light.Intensity, Is.EqualTo(1f));
    }

    [Test]
    public void RejectsInvalidParametersAndNullSources()
    {
        var lighting = new SceneLighting();
        var light = new PointLight(default, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => new PointLight(default, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Radius = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Falloff = (LightFalloff)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => lighting.Ambient.Intensity = -1);
        Assert.Throws<ArgumentNullException>(() => light.Color = null!);
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Color = Colors.Transparent);
        Assert.Throws<ArgumentOutOfRangeException>(() => new EmissiveRegion(new RectF(0, 0, -1, 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new EmissiveRegion(default));
        Assert.Throws<ArgumentNullException>(() => lighting.PointLights.Add(null!));
        lighting.PointLights.Add(light);
        Assert.Throws<ArgumentNullException>(() => lighting.PointLights[0] = null!);
    }

    [Test]
    public void ExtremeFiniteInputsDoNotOverflowTheSample()
    {
        var lighting = new SceneLighting();
        lighting.Ambient.Intensity = float.MaxValue;
        lighting.PointLights.Add(new PointLight(default, float.Epsilon) { Intensity = float.MaxValue });
        Assert.That(lighting.Sample(default).Illumination, Is.EqualTo(new Vector3(float.MaxValue)));
        lighting.Ambient.Enabled = false;
        Assert.That(lighting.Sample(new PointF(float.MaxValue, 0)).Illumination, Is.EqualTo(Vector3.Zero));
    }
}
