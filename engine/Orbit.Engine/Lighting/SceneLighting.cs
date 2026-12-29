using System.Collections.ObjectModel;
using System.Numerics;

namespace Orbit.Engine;

/// <summary>Mutable scene lighting. Change settings on the scene update thread.</summary>
public sealed class SceneLighting
{
    /// <summary>Disable to bypass lighting while retaining all settings.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Optional positive whole-number world dimensions for aspect-fit presentation.
    /// Null uses the view size rounded up to whole units.
    /// </summary>
    public SizeF? LogicalSize
    {
        get;
        set
        {
            if (value is SizeF size && (!ValidDimension(size.Width) || !ValidDimension(size.Height)))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            field = value;
        }
    }

    private static bool ValidDimension(float size) => size > 0 && size < int.MaxValue && float.IsInteger(size);

    /// <summary>Uniform illumination. Defaults to white at unit intensity.</summary>
    public LightSource Ambient { get; } = new();

    /// <summary>Parallel light sources in world space.</summary>
    public IList<DirectionalLight> DirectionalLights { get; } = new Sources<DirectionalLight>();

    /// <summary>World-space disks blocking direct light.</summary>
    public IList<CircleOccluder> Occluders { get; } = new Sources<CircleOccluder>();

    /// <summary>Point lights in world space. Initially empty.</summary>
    public IList<PointLight> PointLights { get; } = new Sources<PointLight>();

    /// <summary>Additive emissive rectangles in world space. Initially empty.</summary>
    public IList<EmissiveRegion> EmissiveRegions { get; } = new Sources<EmissiveRegion>();

    /// <summary>
    /// Samples unclamped linear RGB at a world position. Multiply straight world RGB
    /// by illumination, add emission, clamp and retain world alpha.
    /// Disabled lighting returns unit illumination and zero emission.
    /// </summary>
    public (Vector3 Illumination, Vector3 Emission) Sample(PointF position)
    {
        ValidatePosition(position);
        if (!Enabled)
        {
            return (Vector3.One, Vector3.Zero);
        }

        var illumination = Ambient.Contribution;
        for (int i = 0; i < DirectionalLights.Count; i++)
        {
            var light = DirectionalLights[i];
            illumination += light.Contribution * Transmission(light, position);
        }

        for (int i = 0; i < PointLights.Count; i++)
        {
            var light = PointLights[i];
            if (light.Enabled)
            {
                illumination += light.Contribution * Attenuation(light, position);
            }
        }

        var emission = Vector3.Zero;
        for (int i = 0; i < EmissiveRegions.Count; i++)
        {
            var region = EmissiveRegions[i];
            var bounds = region.Bounds;
            if (position.X >= bounds.Left && position.X < bounds.Right &&
                position.Y >= bounds.Top && position.Y < bounds.Bottom)
            {
                emission += region.Contribution;
            }
        }

        // Preserve highlights above one, but keep extreme sums finite for black pixels.
        var maximum = new Vector3(float.MaxValue);
        return (Vector3.Min(illumination, maximum), Vector3.Min(emission, maximum));
    }

    internal float Transmission(DirectionalLight light, PointF position)
    {
        float result = 1;
        for (int i = 0; i < Occluders.Count; i++)
        {
            var disk = Occluders[i];
            if (disk.Enabled)
            {
                result = Math.Min(result, disk.Transmission(position, light));
                if (result == 0)
                {
                    break;
                }
            }
        }
        return result;
    }

    internal float Attenuation(PointLight light, PointF position)
    {
        float factor = light.Attenuation(position);
        if (factor > 0 && light.CastsShadows)
        {
            float visibility = 1;
            for (int i = 0; i < Occluders.Count; i++)
            {
                var disk = Occluders[i];
                if (!disk.Enabled) continue;
                visibility = Math.Min(visibility, disk.Transmission(position, light));
                if (visibility == 0) return 0;
            }
            return factor * visibility;
        }
        return factor;
    }

    internal static void ValidatePosition(PointF position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }
    }

    private sealed class Sources<T> : Collection<T> where T : class
    {
        protected override void InsertItem(int index, T item) =>
            base.InsertItem(index, item ?? throw new ArgumentNullException(nameof(item)));

        protected override void SetItem(int index, T item) =>
            base.SetItem(index, item ?? throw new ArgumentNullException(nameof(item)));
    }
}
