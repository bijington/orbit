using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using NUnit.Framework;

namespace Orbit.Engine.Tests;

public class SkiaRenderingTests
{
    private sealed class Probe : IDrawable
    {
        public int Draws;

        public void Draw(ICanvas canvas, RectF bounds)
        {
            Draws++;
            canvas.FillColor = Colors.Red;
            canvas.FillRectangle(0, 0, 2, 2);
        }
    }

    private static IWorldRenderer Create(bool gpu, LightingPixelFormat format)
    {
        var builder = MauiApp.CreateBuilder(false).UseOrbitEngine();
        Assert.That(builder.Services.Any(d => d.ServiceType == typeof(Func<LightingSurfaceInfo, IWorldRenderer>)), Is.False);
        if (gpu) builder.UseOrbitSkia(useGpu: true);
        else builder.UseOrbitSkia();
        using var provider = builder.Services.BuildServiceProvider();
        return provider.GetRequiredService<Func<LightingSurfaceInfo, IWorldRenderer>>()(new(4, 4, format));
    }

    [Test]
    public void DefaultSkiaRegistrationUsesCpu()
    {
        using var renderer = Create(false, LightingPixelFormat.Rgba8888);
        Assert.That(renderer, Is.Not.InstanceOf<IFrameRenderer>());
        var pixels = new byte[64];
        renderer.Draw(new Probe(), pixels);
        Assert.That(pixels[0], Is.EqualTo(255));
        Assert.That(pixels[15], Is.Zero);
    }

    [Test]
    public void ExplicitLightingBackendKeepsTheOriginalPipeline()
    {
        using var renderer = (IFrameRenderer)Create(true, LightingPixelFormat.Rgba8888);
        var view = new GameSceneView { LightingBackendFactory = _ => null! };
        var scene = new Probe();
        var pixels = new byte[64];
        Assert.That(renderer.Render(view, scene, new SceneLighting(), new RectF(0, 0, 4, 4), pixels),
            Is.EqualTo(FrameResult.Fallback));
        Assert.That(scene.Draws, Is.Zero);
        renderer.Draw(scene, pixels);
        Assert.That(pixels[0], Is.EqualTo(255));
    }

    [TestCase(LightingPixelFormat.Rgba8888)]
    [TestCase(LightingPixelFormat.Bgra8888)]
    public void GlesCompositesOrPreservesCpuFallbackOnDesktopMac(LightingPixelFormat format)
    {
        if (Environment.GetEnvironmentVariable("ORBIT_TEST_GLES") != "1")
            Assert.Ignore("Requires ANGLE. Set ORBIT_TEST_GLES=1 to run.");

        using var renderer = (IFrameRenderer)Create(true, format);
        var view = new GameSceneView();
        var scene = new Probe();
        var lighting = new SceneLighting { Ambient = { Intensity = 0.5f } };
        var pixels = new byte[64];
        FrameResult Render() => renderer.Render(view, scene, lighting, new RectF(0, 0, 4, 4), pixels);
        int red = format == LightingPixelFormat.Rgba8888 ? 0 : 2;
        var first = Render();
        // The desktop macOS Skia binary has no GLES interface. Catalyst uses Metal.
        if (OperatingSystem.IsMacOS() && first == FrameResult.Fallback)
        {
            Assert.That(scene.Draws, Is.Zero);
            Assert.That(Render(), Is.EqualTo(FrameResult.Fallback));
            renderer.Draw(scene, pixels);
            Assert.That(pixels[red], Is.EqualTo(255));
            return;
        }
        Assert.That(first, Is.EqualTo(FrameResult.Composited));
        Assert.That(pixels[red], Is.InRange(186, 189));
        Assert.That(pixels[3], Is.EqualTo(255));
        Assert.That(pixels[51], Is.Zero);
        for (int i = 0; i < 5; i++) lighting.PointLights.Add(new PointLight(default, 1));
        Assert.That(Render(), Is.EqualTo(FrameResult.Fallback));
        Assert.That(scene.Draws, Is.EqualTo(1));
        lighting.Enabled = false;
        Assert.That(Render(), Is.EqualTo(FrameResult.Composited));
        Assert.That(pixels[red], Is.EqualTo(255));
    }
}
