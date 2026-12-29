using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui;
using Microsoft.Maui.Graphics;
using Orbit.Engine;
using NUnit.Framework;
using Platformer.GameScenes;
using System.Numerics;

namespace Platformer.Tests;

public class LightingDemoTests
{
    private sealed class TestRoom : GameScene { }

    private static void Tap(LightingDemo demo, PointF touch, SizeF size)
    {
        using var services = new ServiceCollection().AddTransient<TestRoom>().BuildServiceProvider();
        using var manager = new GameSceneManager(null, services.GetRequiredService<IServiceScopeFactory>());
        var view = new GameSceneView();
        manager.LoadScene<TestRoom>(view).LogicalSize = LightingDemo.WorldSize;
        ((IView)view).Arrange(new Rect(0, 0, size.Width, size.Height));
        if (view.TryGetWorldPoint(touch, out var point)) demo.MoveNearestLamp(point.X);
    }

    [Test]
    public void ModesReuseTheSceneAndRestoreNormal()
    {
        var demo = new LightingDemo();
        var lights = demo.Lighting;
        var normal = lights.Sample(new PointF(192, 144));
        Assert.That(normal.Emission.X, Is.GreaterThan(1));
        var midpoint = lights.Sample(new PointF(320, 144));
        lights.PointLights[0].Enabled = false;
        Assert.That(lights.Sample(new PointF(320, 144)).Illumination.X, Is.LessThan(midpoint.Illumination.X));
        lights.PointLights[0].Enabled = true;
        lights.PointLights[1].Enabled = false;
        Assert.That(lights.Sample(new PointF(320, 144)).Illumination.Z, Is.LessThan(midpoint.Illumination.Z));
        lights.PointLights[1].Enabled = true;

        demo.SetMode(LightingMode.Neon);
        Assert.That(lights.Sample(new PointF(192, 144)).Emission.Z, Is.GreaterThan(normal.Emission.Z));
        demo.SetMode(LightingMode.Dim);
        Assert.That(lights.Sample(default).Illumination.X, Is.LessThan(0.05f));
        demo.SetMode(LightingMode.Off);
        Assert.That(lights.Sample(new PointF(192, 144)), Is.EqualTo((Vector3.One, Vector3.Zero)));
        demo.SetMode(LightingMode.Normal);
        Assert.That(lights.Sample(new PointF(192, 144)), Is.EqualTo(normal));
        Assert.That(lights.PointLights.Count, Is.EqualTo(2));
    }

    [TestCase(800, 600, 250, 255, 200)]
    [TestCase(1600, 720, 600, 288, 220)]
    public void TouchMovesTheLightAndBulbTogether(int w, int h, int x, int y, int expected)
    {
        var demo = new LightingDemo();
        Tap(demo, new PointF(x, y), new SizeF(w, h));
        var center = demo.Lighting.PointLights[0].Position;
        Assert.That(center, Is.EqualTo(new PointF(expected, 144)));
        Assert.That(demo.Lighting.EmissiveRegions[0].Bounds.Center, Is.EqualTo(center));
        Assert.That(demo.Lighting.PointLights[1].Position.X, Is.EqualTo(448));
    }

    [Test]
    public void LetterboxTapsAreIgnoredAndLampsStayInsideTheWorld()
    {
        var demo = new LightingDemo();
        var view = new SizeF(800, 600);
        Tap(demo, new PointF(750, 30), view);
        Assert.That(demo.Lighting.PointLights[1].Position.X, Is.EqualTo(448));
        Tap(demo, new PointF(799, 300), view);
        Assert.That(demo.Lighting.PointLights[1].Position.X, Is.EqualTo(612));
    }
}
