namespace Orbit.Engine;

/// <summary>Completed world frames that used a platform surface. Counts exclude the HUD.</summary>
/// <param name="Frames">All completed surface frames, including ordinary CPU rendering.</param>
/// <param name="DirectFrames">GPU frames presented without readback.</param>
/// <param name="ReadbackFrames">GPU frames copied back for platform presentation.</param>
/// <param name="FallbackFrames">Frames declined by a full-frame GPU renderer.</param>
/// <param name="ReadbackBytes">Total bytes copied from GPU to CPU by full-frame rendering.</param>
/// <param name="Surfaces">Backing surfaces created, including replacements.</param>
public readonly record struct RenderStatistics(long Frames, long DirectFrames, long ReadbackFrames,
    long FallbackFrames, long ReadbackBytes, long Surfaces);

internal sealed class RenderCounters
{
    internal long Surfaces;
    private long frames, direct, readbacks, fallback, bytes;

    internal void Record(FrameResult result, int width, int height)
    {
        frames++;
        switch (result)
        {
            case FrameResult.Presented: direct++; break;
            case FrameResult.Composited:
                readbacks++;
                bytes += 4L * width * height;
                break;
            case FrameResult.DeviceLost:
            case FrameResult.Fallback: fallback++; break;
        }
    }

    internal RenderStatistics Snapshot() => new(frames, direct, readbacks, fallback, bytes, Surfaces);
}
