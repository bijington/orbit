using Orbit.Engine;
using SkiaSharp;

namespace Orbit.Skia;

/// <summary>Experimental SkSL compositor. The caller owns the GPU context and its thread.</summary>
#if ORBIT_SKIA_PACKAGE
internal
#else
public
#endif
sealed class SkiaLightingBackend : ILightingBackend
{
    private readonly SKImageInfo info;
    private readonly GRContext context;
    private SKSurface output;
    private readonly SKRuntimeEffect effect;
    private readonly SKPaint paint = new() { BlendMode = SKBlendMode.Src };
    private readonly float[] slots = new float[30 * 4];

    public SkiaLightingBackend(LightingSurfaceInfo surface, GRContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        this.context = context;
        info = new SKImageInfo(surface.Width, surface.Height,
            surface.Format == LightingPixelFormat.Rgba8888 ? SKColorType.Rgba8888 : SKColorType.Bgra8888,
            SKAlphaType.Premul);
        try
        {
            effect = SKRuntimeEffect.CreateShader(LightingShader.Source, out var error)
                ?? throw new InvalidOperationException(error);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    // O11 compatibility path. A CPU image goes in and the completed frame must come back.
    public bool TryApply(ReadOnlySpan<byte> source, Span<byte> destination, SceneLighting lighting)
    {
        if (source.Length != info.BytesSize || destination.Length != info.BytesSize) return false;
        if (!Pack(lighting)) return false;
        output ??= SKSurface.Create(context, false, info);
        if (output == null) return false;
        using var image = SKImage.FromPixelCopy(info, source);
        return image != null && Draw(image, output.Canvas) && ReadPixels(destination);
    }

    // A Skia host can use this entry point with a texture and canvas on the same
    // context. The host owns submission, synchronization and display presentation.
    public bool TryDraw(SKImage image, SKCanvas target, SceneLighting lighting)
    {
        if (image.Width != info.Width || image.Height != info.Height || !Pack(lighting)) return false;
        return Draw(image, target);
    }

    internal bool Draw(SKImage image, SKCanvas target)
    {
        using var world = image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, SKSamplingOptions.Default);
        using var uniforms = new SKRuntimeEffectUniforms(effect) { ["slots"] = slots };
        using var children = new SKRuntimeEffectChildren(effect) { ["world"] = world };
        using var shader = effect.ToShader(uniforms, children);
        if (shader == null) return false;
        paint.Shader = shader;
        try
        {
            target.DrawRect(0, 0, info.Width, info.Height, paint);
        }
        finally
        {
            paint.Shader = null;
        }
        return true;
    }

    private unsafe bool ReadPixels(Span<byte> destination)
    {
        fixed (byte* ptr = destination)
            return output.ReadPixels(info, (IntPtr)ptr, info.RowBytes, 0, 0);
    }

    // Constant loop bounds keep the runtime effect portable across SkSL targets.
    // One float4 for ambient, one for counts, four disks and three groups of four
    // sources with two float4 records each (geometry, then color and shadow flag).
    internal bool Pack(SceneLighting scene)
    {
        if (!scene.Enabled) return false;
        Array.Clear(slots);
        if (!Color(0, scene.Ambient, false)) return false;
        int disks = 0, suns = 0, lamps = 0, glows = 0;
        for (int i = 0; i < scene.Occluders.Count; i++)
        {
            var disk = scene.Occluders[i];
            if (!disk.Enabled) continue;
            if (disks == 4 || !ValidDisk(disk.Center.X, disk.Center.Y, disk.Radius)) return false;
            Set(2 + disks++, disk.Center.X, disk.Center.Y, disk.Radius, disk.ShadeAsSphere ? 1 : 0);
        }
        for (int i = 0; i < scene.DirectionalLights.Count; i++)
        {
            var sun = scene.DirectionalLights[i];
            if (!sun.Enabled) continue;
            if (suns == 4 || !Color(7 + 2 * suns, sun, sun.CastsShadows)) return false;
            Set(6 + 2 * suns++, sun.Direction.X, sun.Direction.Y, 0, 0);
        }
        for (int i = 0; i < scene.PointLights.Count; i++)
        {
            var lamp = scene.PointLights[i];
            if (!lamp.Enabled) continue;
            if (lamps == 4 || !ValidDisk(lamp.Position.X, lamp.Position.Y, lamp.Radius) ||
                !Color(15 + 2 * lamps, lamp, lamp.CastsShadows)) return false;
            Set(14 + 2 * lamps++, lamp.Position.X, lamp.Position.Y, lamp.Radius,
                lamp.Falloff == LightFalloff.Quadratic ? 1 : 0);
        }
        for (int i = 0; i < scene.EmissiveRegions.Count; i++)
        {
            var glow = scene.EmissiveRegions[i];
            if (!glow.Enabled) continue;
            if (glows == 4 || !Color(23 + 2 * glows, glow, false)) return false;
            var b = glow.Bounds;
            Set(22 + 2 * glows++, b.Left, b.Top, b.Right, b.Bottom);
        }
        Set(1, disks, suns, lamps, glows);
        return true;
    }

    private static bool ValidDisk(float x, float y, float r) =>
        Math.Abs(x) <= 1e8f && Math.Abs(y) <= 1e8f && r is >= 1e-8f and <= 1e8f;

    private bool Color(int index, LightSource light, bool shadows)
    {
        if (!light.Enabled) return true;
        if (light.Intensity > 1e30f) return false;
        float Linear(float c) => light.Intensity *
            (c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f));
        var color = light.Color;
        Set(index, Linear(color.Red), Linear(color.Green), Linear(color.Blue), shadows ? 1 : 0);
        return true;
    }

    private void Set(int index, float x, float y, float z, float w)
    {
        slots[index * 4] = x;
        slots[index * 4 + 1] = y;
        slots[index * 4 + 2] = z;
        slots[index * 4 + 3] = w;
    }

    public void Dispose()
    {
        paint.Dispose();
        output?.Dispose();
        effect?.Dispose();
    }
}
