using System;
using LightingPlayground;
using NUnit.Framework;
using System.Diagnostics;

namespace LightingPlayground.Tests;

public class FrameSampleTests
{
    [Test]
    public void DiscardsWarmupAndUsesNearestRankAndWallTime()
    {
        var sample = new FrameSample(20);
        sample.Add(TimeSpan.FromSeconds(1));
        sample.Reset(1, new(10, 4, 6, 0, 0, 1));
        for (int i = 20; i > 0; i--) sample.Add(TimeSpan.FromMilliseconds(i));
        Assert.That(sample.Describe(RendererChoice.SkiaGpu, 1 + Stopwatch.Frequency, new(30, 24, 6, 0, 0, 1)),
            Is.EqualTo("GPU direct · 20.0 FPS · 10.50 ms avg · 19.00 ms p95"));
    }

    [Test]
    public void DistinguishesReadbackAndFallback()
    {
        var sample = new FrameSample(2);
        Assert.That(sample.Describe(RendererChoice.SkiaGpu, 1, default), Is.EqualTo("Idle"));
        sample.Add(TimeSpan.Zero);
        Assert.That(sample.Describe(RendererChoice.SkiaGpu, 1, new(1, 0, 1, 0, 4, 1)), Does.StartWith("GPU readback"));
        Assert.That(sample.Describe(RendererChoice.SkiaGpu, 1, new(1, 0, 0, 1, 0, 1)), Does.StartWith("GPU request → CPU"));
        sample.Add(TimeSpan.Zero);
        Assert.That(sample.Describe(RendererChoice.SkiaGpu, 2, new(2, 0, 1, 1, 4, 1)), Does.StartWith("GPU mixed"));
    }
}
