namespace Orbit.Engine;

/// <summary>Channel order of tightly packed, premultiplied sRGB pixels.</summary>
public enum LightingPixelFormat
{
    /// <summary>Red, green, blue, alpha.</summary>
    Rgba8888,
    /// <summary>Blue, green, red, alpha.</summary>
    Bgra8888
}

/// <summary>Logical surface dimensions in pixels and channel order for a lighting backend.</summary>
public readonly record struct LightingSurfaceInfo(int Width, int Height, LightingPixelFormat Format);

/// <summary>
/// Optional frame compositor owned by a single view surface. Calls are synchronous on the
/// drawing thread. Recreate native resources in the factory when the surface changes.
/// </summary>
public interface ILightingBackend : IDisposable
{
    /// <summary>
    /// Write the complete lit frame into destination, retaining alpha. Rows start at top left
    /// with no padding. Treat lighting as read-only and do not retain the spans.
    /// Return false to discard the output and use CPU lighting for this frame.
    /// </summary>
    bool TryApply(ReadOnlySpan<byte> source, Span<byte> destination, SceneLighting lighting);
}
