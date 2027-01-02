namespace Orbit.Engine;

/// <summary>Light that can cast shadows from circular occluders.</summary>
public abstract class DirectLight : LightSource
{
    /// <summary>Whether circular blockers cast shadows from this light.</summary>
    public bool CastsShadows { get; set; } = true;

    /// <summary>
    /// Penumbra half-width per world unit behind the blocker center, from 0 to 1.
    /// Zero (default) gives hard shadows. For example, 0.1 creates a 20-unit
    /// transition 100 units downstream from a sufficiently large blocker.
    /// </summary>
    public float ShadowSoftness
    {
        get;
        set
        {
            if (!float.IsFinite(value) || value < 0 || value > 1)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
        }
    }
}
