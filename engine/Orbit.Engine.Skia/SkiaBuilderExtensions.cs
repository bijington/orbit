using Microsoft.Extensions.DependencyInjection.Extensions;
using Orbit.Engine.Skia;

namespace Orbit.Engine;

#nullable enable

/// <summary>Startup options for the optional Skia world renderer.</summary>
public sealed class OrbitSkiaOptions
{
    /// <summary>Request GPU rendering with CPU fallback. Defaults to CPU.</summary>
    public bool UseGpu { get; set; }
}

/// <summary>Optional SkiaSharp rendering for Orbit scenes.</summary>
public static class SkiaBuilderExtensions
{
    /// <summary>
    /// Select SkiaSharp for worlds loaded by the Orbit scene manager.
    /// Existing per-view factories take precedence. Lighting and HUD rendering are unchanged.
    /// </summary>
    public static MauiAppBuilder UseOrbitSkia(this MauiAppBuilder builder) => builder.UseOrbitSkia(false);

    /// <summary>Configure Skia once at startup. The first registered factory wins. A custom view lighting factory bypasses GPU rendering.</summary>
    public static MauiAppBuilder UseOrbitSkia(this MauiAppBuilder builder, Action<OrbitSkiaOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);
        var options = new OrbitSkiaOptions();
        configure(options);
        return builder.UseOrbitSkia(options.UseGpu);
    }

    /// <summary>Request GPU world rendering and lighting with CPU fallback.</summary>
    public static MauiAppBuilder UseOrbitSkia(this MauiAppBuilder builder, bool useGpu)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.TryAddSingleton(CreateSkiaRenderer(useGpu));
        return builder;
    }

    /// <summary>Creates a factory for switching an individual view to Skia at runtime.</summary>
    public static Func<LightingSurfaceInfo, IWorldRenderer> CreateSkiaRenderer(bool useGpu = false) =>
        info => useGpu ? new GpuRenderer(info) : new SkiaWorldRenderer(info);
}
