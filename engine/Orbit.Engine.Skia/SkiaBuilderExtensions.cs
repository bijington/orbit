using Microsoft.Extensions.DependencyInjection.Extensions;
using Orbit.Engine.Skia;

namespace Orbit.Engine;

/// <summary>Optional SkiaSharp rendering for Orbit scenes.</summary>
public static class SkiaBuilderExtensions
{
    /// <summary>
    /// Select SkiaSharp for worlds loaded by the Orbit scene manager.
    /// Existing per-view factories take precedence. Lighting and HUD rendering are unchanged.
    /// </summary>
    public static MauiAppBuilder UseOrbitSkia(this MauiAppBuilder builder) => builder.UseOrbitSkia(false);

    /// <summary>Request GPU world rendering and lighting with CPU fallback.</summary>
    public static MauiAppBuilder UseOrbitSkia(this MauiAppBuilder builder, bool useGpu)
    {
        builder.Services.TryAddSingleton(CreateSkiaRenderer(useGpu));
        return builder;
    }

    /// <summary>Creates a factory for switching an individual view to Skia at runtime.</summary>
    public static Func<LightingSurfaceInfo, IWorldRenderer> CreateSkiaRenderer(bool useGpu = false) =>
        info => useGpu ? new GpuRenderer(info) : new SkiaWorldRenderer(info);
}
