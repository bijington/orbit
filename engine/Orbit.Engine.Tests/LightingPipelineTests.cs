using System;
using System.Numerics;
using Microsoft.Maui.Graphics;
using NUnit.Framework;

namespace Orbit.Engine.Tests;

public class LightingPipelineTests
{
    private sealed class Backend : ILightingBackend
    {
        public int Calls;
        public int Disposals;

        public bool TryApply(ReadOnlySpan<byte> source, Span<byte> destination, SceneLighting lighting)
        {
            destination.Fill(0);
            Calls++;
            if (Calls == 1) return false;
            if (Calls == 3) throw new InvalidOperationException("Device lost");
            destination[3] = source[3];
            return true;
        }

        public void Dispose() => Disposals++;
    }

    [TestCase(LightingPixelFormat.Rgba8888)]
    [TestCase(LightingPixelFormat.Bgra8888)]
    public void ExternalBackendCanDeclineRecoverAndFailWithoutLosingOriginalPixels(LightingPixelFormat format)
    {
        var info = new LightingSurfaceInfo(1, 1, format);
        var backend = new Backend();
        LightingSurfaceInfo received = default;
        using (var pipeline = new LightingPipeline(info, surface =>
        {
            received = surface;
            return backend;
        }))
        {
            var scene = new SceneLighting { Ambient = { Color = Colors.Red } };
            byte[] original = [61, 42, 30, 80];
            byte[] expected = format == LightingPixelFormat.Rgba8888 ? [61, 0, 0, 80] : [0, 0, 30, 80];
            for (int i = 0; i < 4; i++)
            {
                var frame = (byte[])original.Clone();
                pipeline.Apply(frame, scene);
                Assert.That(frame, Is.EqualTo(i == 1 ? new byte[] { 0, 0, 0, 80 } : expected));
            }
            Assert.That(received, Is.EqualTo(info));
            Assert.That(backend.Calls, Is.EqualTo(3));
        }
        Assert.That(backend.Disposals, Is.EqualTo(1));
    }

    [Test]
    public void FactoryFailureUsesCpuAndDisabledLightingIsAnIdentity()
    {
        var scene = new SceneLighting { Ambient = { Enabled = false } };
        using var pipeline = new LightingPipeline(new(1, 1, LightingPixelFormat.Rgba8888),
            _ => throw new NotSupportedException());
        byte[] frame = [1, 2, 3, 4];
        scene.Enabled = false;
        pipeline.Apply(frame, scene);
        Assert.That(frame, Is.EqualTo(new byte[] { 1, 2, 3, 4 }));
        scene.Enabled = true;
        pipeline.Apply(frame, scene);
        Assert.That(frame, Is.EqualTo(new byte[] { 0, 0, 0, 4 }));
    }

    [TestCase(LightingPixelFormat.Rgba8888)]
    [TestCase(LightingPixelFormat.Bgra8888)]
    public void GlesMatchesCpuWithMovingLightsAndMixedAlpha(LightingPixelFormat format)
    {
        if (Environment.GetEnvironmentVariable("ORBIT_TEST_GLES") != "1")
            Assert.Ignore("Requires an ES 3 EGL runtime. Set ORBIT_TEST_GLES=1 to run.");

        const int width = 97, height = 67;
        using var gpu = new GlesLighting(new(width, height, format));
        var cpu = new LightingCompositor(width, format == LightingPixelFormat.Bgra8888);
        var scene = new SceneLighting
        {
            Ambient = { Intensity = 0.08f },
            DirectionalLights =
            {
                new DirectionalLight(Vector2.UnitX) { Color = Colors.Red },
                new DirectionalLight(new Vector2(-3, 2)) { Color = Colors.Blue, CastsShadows = false }
            },
            PointLights =
            {
                new PointLight(new PointF(8.5f, 31.5f), 93) { Color = Colors.Lime, Falloff = LightFalloff.Linear },
                new PointLight(new PointF(78, 60), 80) { Color = Colors.Orange }
            },
            Occluders =
            {
                new CircleOccluder(new PointF(34.5f, 31.5f), 10) { ShadeAsSphere = true },
                new CircleOccluder(new PointF(48.5f, 33.5f), 12)
            },
            EmissiveRegions =
            {
                new EmissiveRegion(new RectF(38.5f, 11.5f, 20, 18)) { Color = Colors.Pink, Intensity = 0.25f },
                new EmissiveRegion(new RectF(45, 22, 10, 20)) { Color = Colors.Cyan, Intensity = 0.15f }
            }
        };
        var source = new byte[width * height * 4];
        var actual = new byte[source.Length];
        for (int i = 0; i < source.Length; i += 4)
        {
            byte alpha = (byte)((i / 4) % 256);
            source[i] = alpha;
            source[i + 1] = (byte)(alpha / 2);
            source[i + 2] = (byte)(alpha / 3);
            source[i + 3] = alpha;
        }

        void Compare()
        {
            var expected = (byte[])source.Clone();
            cpu.Apply(expected, scene);
            Assert.That(gpu.TryApply(source, actual, scene), Is.True);
            for (int i = 0; i < expected.Length; i++)
            {
                if (Math.Abs(expected[i] - actual[i]) > (i % 4 == 3 ? 0 : 1))
                    Assert.Fail($"Channel {i} expected {expected[i]}, got {actual[i]}");
            }
        }
        Compare();
        scene.DirectionalLights[0].ShadowSoftness = 0.12f;
        scene.PointLights[0].ShadowSoftness = 0.25f;
        scene.PointLights[1].ShadowSoftness = 0.08f;
        Compare();
        scene.PointLights[0].Position = scene.Occluders[0].Center;
        scene.Occluders[1].Enabled = false;
        scene.DirectionalLights.Clear();
        scene.EmissiveRegions.Clear();
        Compare();
    }
}
