namespace Orbit.Engine;

/// <summary>A solid world-space disk that blocks direct light outside its silhouette.</summary>
public sealed class CircleOccluder
{
    /// <summary>Creates a disk with a positive radius in world units.</summary>
    public CircleOccluder(PointF center, float radius)
    {
        Center = center;
        Radius = radius;
    }

    /// <summary>World center of the disk.</summary>
    public PointF Center
    {
        get;
        set
        {
            SceneLighting.ValidatePosition(value);
            field = value;
        }
    }

    /// <summary>Finite positive world radius.</summary>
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

    /// <summary>Whether the disk participates in lighting.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Shade the interior as a sphere under directional light, instead of a flat disk.</summary>
    public bool ShadeAsSphere { get; set; }

    internal float Transmission(PointF sample, DirectionalLight light)
    {
        double dx = (double)sample.X - Center.X;
        double dy = (double)sample.Y - Center.Y;
        double radiusSquared = (double)Radius * Radius;
        var direction = light.Direction;
        double along = dx * direction.X + dy * direction.Y;
        if (dx * dx + dy * dy <= radiusSquared)
        {
            // The XY components of the sphere normal are the radial offset divided by radius.
            return ShadeAsSphere ? (float)Math.Clamp(-along / Radius, 0, 1) : 1;
        }

        if (!light.CastsShadows || along <= 0) return 1;
        double across = dx * direction.Y - dy * direction.X;
        if (light.ShadowSoftness == 0) return across * across < radiusSquared ? 0 : 1;
        return Visibility(Math.Abs(across), along * light.ShadowSoftness);
    }

    internal float Transmission(PointF sample, PointLight light)
    {
        var source = light.Position;
        double x = (double)Center.X - sample.X;
        double y = (double)Center.Y - sample.Y;
        double radiusSquared = (double)Radius * Radius;
        double sx = (double)Center.X - source.X;
        double sy = (double)Center.Y - source.Y;
        // Ignore a disk containing either endpoint, including a lamp's own housing.
        if (x * x + y * y <= radiusSquared || sx * sx + sy * sy <= radiusSquared)
        {
            return 1;
        }

        double dx = (double)source.X - sample.X;
        double dy = (double)source.Y - sample.Y;
        double lengthSquared = dx * dx + dy * dy;
        double along = x * dx + y * dy;
        double across = x * dy - y * dx;
        if (along <= 0 || along >= lengthSquared) return 1;
        if (light.ShadowSoftness == 0) return across * across < radiusSquared * lengthSquared ? 0 : 1;
        double length = Math.Sqrt(lengthSquared);
        return Visibility(Math.Abs(across) / length, along / length * light.ShadowSoftness);
    }

    // The two smooth transitions meet when the full shadow disappears.
    private float Visibility(double edge, double spread)
    {
        double distance = edge - Radius;
        if (distance >= spread) return 1;
        if (distance <= -spread) return 0;
        double near = Smooth(distance);
        return (float)(spread <= Radius + edge ? near : near + Smooth(-edge - Radius));

        double Smooth(double offset)
        {
            double t = Math.Clamp(0.5 + 0.5 * offset / spread, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }
}
