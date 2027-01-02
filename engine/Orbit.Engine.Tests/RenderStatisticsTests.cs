using NUnit.Framework;

namespace Orbit.Engine.Tests;

public class RenderStatisticsTests
{
    [Test]
    public void ReadbackCountsOnlyCompletedGpuCopiesAndUses64BitTotals()
    {
        var counters = new RenderCounters { Surfaces = 1 };
        counters.Record(FrameResult.Raster, 1, 1);
        counters.Record(FrameResult.Presented, 512, 256);
        counters.Record(FrameResult.Fallback, 512, 256);
        counters.Record(FrameResult.DeviceLost, 512, 256);
        var beforeResize = counters.Snapshot();
        counters.Surfaces++;
        for (int i = 0; i < 1024; i++)
            counters.Record(FrameResult.Composited, 1024, 768);

        Assert.That(beforeResize, Is.EqualTo(new RenderStatistics(4, 1, 0, 2, 0, 1)));
        Assert.That(counters.Snapshot(), Is.EqualTo(
            new RenderStatistics(1028, 1, 1024, 2, 3221225472L, 2)));
    }
}
