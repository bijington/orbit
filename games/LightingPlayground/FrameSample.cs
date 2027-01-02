using System;
using Orbit.Engine;

namespace LightingPlayground;

internal enum RendererChoice { Maui, SkiaCpu, SkiaGpu }

internal sealed class FrameSample(int capacity)
{
    private readonly double[] times = new double[capacity];
    private RenderStatistics baseline;
    private long start;
    public int Count { get; private set; }

    public void Reset(long timestamp, RenderStatistics counters)
    {
        Count = 0;
        start = timestamp;
        baseline = counters;
    }

    public void Add(TimeSpan duration)
    {
        if (Count < times.Length) times[Count++] = duration.TotalMilliseconds;
    }

    public string ActualPath(RendererChoice renderer, RenderStatistics counters)
    {
        long direct = counters.DirectFrames - baseline.DirectFrames;
        long copies = counters.ReadbackFrames - baseline.ReadbackFrames;
        if (renderer != RendererChoice.SkiaGpu) return renderer.ToString();
        if (direct == Count && Count > 0) return "Direct";
        if (copies == Count && Count > 0) return "Readback";
        return direct + copies > 0 ? "Mixed" : "CpuFallback";
    }

    public string Describe(RendererChoice renderer, long timestamp, RenderStatistics counters)
    {
        var direct = counters.DirectFrames - baseline.DirectFrames;
        var copies = counters.ReadbackFrames - baseline.ReadbackFrames;
        var path = ActualPath(renderer, counters) switch
        {
            "Maui" => "MAUI",
            "SkiaCpu" => "Skia CPU",
            "Direct" => "GPU direct",
            "Readback" => "GPU readback",
            "Mixed" => $"GPU mixed ({direct} direct, {copies} readback, {Count-direct-copies} CPU)",
            _ => "GPU request → CPU"
        };
        if (Count == 0 || timestamp <= start) return "Idle";
        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(start, timestamp);
        var samples = times.AsSpan(0, Count);
        samples.Sort();
        double total = 0;
        foreach (var time in samples) total += time;
        var p95 = samples[(Count * 95 - 1) / 100];
        return FormattableString.Invariant($"{path} · {Count / elapsed.TotalSeconds:F1} FPS · {total / Count:F2} ms avg · {p95:F2} ms p95");
    }
}
