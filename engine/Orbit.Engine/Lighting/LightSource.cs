using System.Numerics;

namespace Orbit.Engine;

/// <summary>
/// A white, unit-intensity light by default. Used directly for ambient light.
/// </summary>
public class LightSource
{
    private Vector3 linearColor = Vector3.One;

    /// <summary>Opaque sRGB color. Use Intensity to control brightness.</summary>
    public Color Color
    {
        get;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.Alpha != 1 || !Valid(value.Red) || !Valid(value.Green) || !Valid(value.Blue))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Expected opaque RGB channels in [0, 1].");
            }

            linearColor = new Vector3(Decode(value.Red), Decode(value.Green), Decode(value.Blue));
            field = value;
        }
    } = Colors.White;

    /// <summary>Finite, nonnegative linear multiplier. Values above one are allowed.</summary>
    public float Intensity
    {
        get;
        set
        {
            if (!float.IsFinite(value) || value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            field = value;
        }
    } = 1;

    /// <summary>Whether this source contributes to lighting. Defaults to true.</summary>
    public bool Enabled { get; set; } = true;

    internal Vector3 Contribution => Enabled ? linearColor * Intensity : Vector3.Zero;

    private static bool Valid(float channel) => channel is >= 0 and <= 1;

    internal static float Decode(float channel) => channel <= 0.04045f
        ? channel / 12.92f
        : MathF.Pow((channel + 0.055f) / 1.055f, 2.4f);
}
