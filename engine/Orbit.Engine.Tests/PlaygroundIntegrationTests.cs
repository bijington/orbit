using Microsoft.Maui;
using Microsoft.Maui.Graphics;
using NUnit.Framework;
using Orbit.Engine.Tests.Mocks;

namespace Orbit.Engine.Tests;

public class PlaygroundIntegrationTests
{
    [TestCase(800, 300, 99, 150)]
    [TestCase(600, 500, 300, 99)]
    public void TouchMappingUsesTheSameMarginsAsPresentation(int width, int height, int x, int y)
    {
        var scene = new MockGameScene { Lighting = new SceneLighting { LogicalSize = new SizeF(400, 200) } };
        var view = new GameSceneView { Scene = scene };
        Assert.That(view.TryGetWorldPoint(default, out _), Is.False);
        ((IView)view).Arrange(new Rect(0, 0, width, height));
        Assert.That(view.TryGetWorldPoint(new PointF(x, y), out _), Is.False);
        Assert.That(view.TryGetWorldPoint(new PointF(width / 2, height / 2), out var center), Is.True);
        Assert.That(center, Is.EqualTo(new PointF(200, 100)));
        Assert.That(view.TryGetWorldPoint(new PointF(float.NaN, 0), out _), Is.False);
        scene.Lighting.LogicalSize = null;
        Assert.That(view.TryGetWorldPoint(new PointF(x, y), out var unscaled), Is.True);
        Assert.That(unscaled, Is.EqualTo(new PointF(x, y)));
    }

    [Test]
    public void CustomLightingUsesBitmapPipelineEvenWhenGpuWasRequested()
    {
        var calls = 0;
        var view = new GameSceneView { LightingBackendFactory = _ => { calls++; return null; } };
        var info = new LightingSurfaceInfo(8, 8, LightingPixelFormat.Rgba8888);
        using var renderer = (IFrameRenderer)SkiaBuilderExtensions.CreateSkiaRenderer(true)(info);
        var scene = new MockGameScene { Lighting = new SceneLighting() };
        var pixels = new byte[256];
        Assert.That(renderer.Render(view, scene, scene.Lighting, default, pixels), Is.EqualTo(FrameResult.Fallback));
        using var pipeline = new LightingPipeline(info, view.LightingBackendFactory);
        pipeline.Apply(pixels, scene.Lighting);
        Assert.That(calls, Is.EqualTo(1));
    }

    [Test]
    public void PerViewSwitchPreservesLightingAndScene()
    {
        var lighting = new SceneLighting { Ambient = { Intensity = 0.25f } };
        var scene = new MockGameScene { Lighting = lighting };
        var view = new GameSceneView { Scene = scene };
        var info = new LightingSurfaceInfo(8, 8, LightingPixelFormat.Rgba8888);
        foreach (var gpu in new[] { false, true })
        {
            view.WorldRendererFactory = SkiaBuilderExtensions.CreateSkiaRenderer(gpu);
            using var renderer = view.WorldRendererFactory(info);
            Assert.That(renderer is IFrameRenderer, Is.EqualTo(gpu));
        }
        view.WorldRendererFactory = null;
        Assert.That(view.Scene, Is.SameAs(scene));
        Assert.That(scene.Lighting, Is.SameAs(lighting));
        Assert.That(lighting.Ambient.Intensity, Is.EqualTo(0.25f));
    }
}
