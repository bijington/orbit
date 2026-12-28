namespace Orbit.Engine;

/// <summary>Adds light to covered world pixels without illuminating nearby objects.</summary>
public sealed class EmissiveRegion : LightSource
{
    /// <summary>Creates an axis-aligned emissive rectangle in world units.</summary>
    public EmissiveRegion(RectF bounds) => Bounds = bounds;

    /// <summary>Finite rectangle with positive dimensions. Right and bottom edges are exclusive.</summary>
    public RectF Bounds
    {
        get;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) ||
                !float.IsFinite(value.Right) || !float.IsFinite(value.Bottom) ||
                value.Right <= value.X || value.Bottom <= value.Y)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            field = value;
        }
    }
}
