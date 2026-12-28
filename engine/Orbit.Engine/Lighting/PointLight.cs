namespace Orbit.Engine;

/// <summary>Attenuation from the center to the edge of a point light.</summary>
public enum LightFalloff
{
    /// <summary>Square of the remaining fraction of the radius.</summary>
    Quadratic,
    /// <summary>Remaining fraction of the radius.</summary>
    Linear
}

/// <summary>A circular light in world coordinates.</summary>
public sealed class PointLight : LightSource
{
    /// <summary>Creates a light at the given world position with a positive radius.</summary>
    public PointLight(PointF position, float radius)
    {
        Position = position;
        Radius = radius;
    }

    /// <summary>Center in world units, including positions outside the viewport.</summary>
    public PointF Position
    {
        get;
        set
        {
            SceneLighting.ValidatePosition(value);
            field = value;
        }
    }

    /// <summary>Finite distance in world units at which illumination reaches zero.</summary>
    public float Radius
    {
        get;
        set
        {
            if (!float.IsFinite(value) || value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            field = value;
        }
    }

    /// <summary>Attenuation curve. Defaults to quadratic.</summary>
    public LightFalloff Falloff
    {
        get;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            field = value;
        }
    }

    /// <summary>Whether circular blockers cast shadows from this light.</summary>
    public bool CastsShadows { get; set; } = true;

    internal float Attenuation(PointF point)
    {
        // Widen before subtracting so even opposite finite float extremes are safe.
        double dx = (double)point.X - Position.X;
        double dy = (double)point.Y - Position.Y;
        var t = (float)Math.Max(0, 1 - Math.Sqrt(dx * dx + dy * dy) / Radius);
        return Falloff == LightFalloff.Quadratic ? t * t : t;
    }
}
