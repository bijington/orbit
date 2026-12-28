using System.Numerics;

namespace Orbit.Engine;

/// <summary>Parallel rays of constant intensity throughout the world.</summary>
public sealed class DirectionalLight : LightSource
{
    /// <summary>Creates a light pointing along the path its rays travel.</summary>
    public DirectionalLight(Vector2 direction) => Direction = direction;

    /// <summary>Normalized ray direction, with positive Y down. Accepts any finite nonzero vector.</summary>
    public Vector2 Direction
    {
        get;
        set
        {
            double length = Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y);
            if (!double.IsFinite(length) || length == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            field = new Vector2((float)(value.X / length), (float)(value.Y / length));
        }
    }

    /// <summary>Whether circular blockers cast shadows from this light.</summary>
    public bool CastsShadows { get; set; } = true;
}
