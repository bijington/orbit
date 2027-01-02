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
    public static MauiAppBuilder UseOrbitSkia(this MauiAppBuilder builder)
    {
        builder.Services.TryAddSingleton<Func<LightingSurfaceInfo, IWorldRenderer>>(
            static info => new SkiaWorldRenderer(info));
        return builder;
    }
}
