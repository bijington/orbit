using System;
using Microsoft.Maui.Graphics;
using NUnit.Framework;

namespace Orbit.Engine.Tests;

public class LightingCompositorTests
{
    [Test]
    public void WhiteLightPreservesEveryValidPremultipliedByte()
    {
        var pixels = new byte[256 * 256 * 4];
        for (int a = 0; a < 256; a++)
        {
            for (int c = 0; c <= a; c++)
            {
                var index = (a * 256 + c) * 4;
                pixels[index] = (byte)c;
                pixels[index + 3] = (byte)a;
            }
        }

        var original = (byte[])pixels.Clone();
        new LightingCompositor(256).Apply(pixels, new SceneLighting());
        Assert.That(pixels, Is.EqualTo(original));
    }

    [Test]
    public void CompositesBeforeEncodingAndLeavesTransparentPixelsClear()
    {
        byte[] pixels = [255, 255, 255, 255, 128, 128, 128, 128, 0, 0, 0, 0];
        var lighting = new SceneLighting();
        lighting.Ambient.Intensity = 0.5f;
        lighting.EmissiveRegions.Add(new EmissiveRegion(new RectF(1, 0, 2, 1)) { Color = Colors.Red });
        new LightingCompositor(3).Apply(pixels, lighting);
        Assert.That(pixels, Is.EqualTo(new byte[] { 188, 188, 188, 255, 128, 94, 94, 128, 0, 0, 0, 0 }));
    }

    [Test]
    public void WindowsBgraMatchesRgbaIncludingAlphaAndEmission()
    {
        var lighting = new SceneLighting();
        lighting.Ambient.Intensity = 0.25f;
        lighting.PointLights.Add(new PointLight(new PointF(0.5f, 0.5f), 1) { Color = Colors.Red });
        lighting.EmissiveRegions.Add(new EmissiveRegion(new RectF(1, 0, 1, 1)) { Color = Colors.Blue });
        byte[] rgba = [200, 100, 20, 255, 90, 60, 10, 128];
        byte[] bgra = [20, 100, 200, 255, 10, 60, 90, 128];
        new LightingCompositor(2).Apply(rgba, lighting);
        new LightingCompositor(2, bgra: true).Apply(bgra, lighting);
        Assert.That(bgra, Is.EqualTo(new byte[] { rgba[2], rgba[1], rgba[0], 255, 128, rgba[5], rgba[4], 128 }));
        Assert.That(bgra[2], Is.GreaterThan(200));
        Assert.That(bgra[0], Is.LessThan(20));
    }

    [Test]
    public void OverlapMultipliesWorldAndEmissionSurvivesBlack()
    {
        var lighting = new SceneLighting();
        lighting.Ambient.Enabled = false;
        var red = new PointLight(new PointF(0.5f, 0.5f), 2) { Color = Colors.Red };
        lighting.PointLights.Add(red);
        lighting.PointLights.Add(new PointLight(new PointF(1.5f, 0.5f), 1) { Color = Colors.Blue });
        lighting.EmissiveRegions.Add(new EmissiveRegion(new RectF(-1, 1, 2, 1)) { Color = Colors.Lime });
        byte[] pixels = [0, 0, 0, 255, 255, 100, 150, 255, 0, 0, 0, 255, 0, 0, 0, 255];
        var compositor = new LightingCompositor(2);
        compositor.Apply(pixels, lighting);
        Assert.That(pixels, Is.EqualTo(new byte[] { 0, 0, 0, 255, 137, 0, 150, 255, 0, 255, 0, 255, 0, 0, 0, 255 }));

        red.Position = new PointF(1.5f, 0.5f);
        lighting.EmissiveRegions.Clear();
        lighting.PointLights[1].Enabled = false;
        Array.Fill(pixels, (byte)255);
        compositor.Apply(pixels, lighting);
        Assert.That(pixels[0], Is.EqualTo(137));
        Assert.That(pixels[4], Is.EqualTo(255));
        Assert.That(pixels[6], Is.Zero);
        Assert.That(pixels[9], Is.Zero);
    }

    [TestCase(800, 600, 0, 75, 800, 450)]
    [TestCase(1600, 720, 160, 0, 1280, 720)]
    public void CentersLogicalWorld(int width, int height, int x, int y, int w, int h)
    {
        var viewport = LightingViewport.Fit(new SizeF(width, height), new SizeF(640, 360));
        Assert.That(viewport.Destination, Is.EqualTo(new RectF(x, y, w, h)));
    }

    [TestCase(0)]
    [TestCase(-2)]
    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    [TestCase(0.5f)]
    public void LogicalSizeRequiresWholePositiveDimensions(float invalid)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneLighting { LogicalSize = new SizeF(1, invalid) });
    }

    [Test]
    public void UnsupportedViewForwardsDrawOnceAndReportsFallback()
    {
        var scene = new Probe { Lighting = new SceneLighting() };
        var view = new GameSceneView { Scene = scene };
        var rect = new RectF(2, 3, 40, 50);
        view.Drawable.Draw(null!, rect);
        Assert.That(view.LightingStatus, Is.EqualTo(LightingStatus.Unavailable));
        Assert.That(scene.Calls, Is.EqualTo(1));
        Assert.That(scene.LastRect, Is.EqualTo(rect));
        scene.Lighting.Enabled = false;
        view.Drawable.Draw(null!, rect);
        Assert.That(view.LightingStatus, Is.EqualTo(LightingStatus.Inactive));
        Assert.That(scene.Calls, Is.EqualTo(2));
    }

    [Test]
    public void WorldRendererCanBeSelectedAndRemovedWithoutLighting()
    {
        var scene = new Probe();
        var view = new GameSceneView { Scene = scene };
        Assert.That(view.WorldRendererFactory, Is.Null);
        view.WorldRendererFactory = _ => throw new System.Exception("No surface on this platform");
        Assert.That(view.Drawable, Is.TypeOf<SceneRenderer>());
        view.Drawable.Draw(null!, new RectF(0, 0, 40, 50));
        Assert.That(scene.Calls, Is.EqualTo(1));
        Assert.That(view.LightingStatus, Is.EqualTo(LightingStatus.Inactive));
        view.WorldRendererFactory = null;
        Assert.That(view.Drawable, Is.SameAs(scene));
    }

    [Test]
    public void OnlyOptedInScenesUseTheRenderer()
    {
        var scene = new Probe();
        var view = new GameSceneView { Scene = scene };
        Assert.That(view.Drawable, Is.SameAs(scene));
        scene.Lighting = new SceneLighting();
        Assert.That(view.Drawable, Is.TypeOf<SceneRenderer>());
        scene.Lighting = null;
        Assert.That(view.Drawable, Is.SameAs(scene));
        var next = new Probe();
        view.Scene = next;
        scene.Lighting = new SceneLighting();
        Assert.That(view.Drawable, Is.SameAs(next));
    }

    private sealed class Probe : GameScene
    {
        public int Calls { get; private set; }
        public RectF LastRect { get; private set; }
        public override void Render(ICanvas canvas, RectF dimensions)
        {
            Calls++;
            LastRect = dimensions;
        }
    }
}
