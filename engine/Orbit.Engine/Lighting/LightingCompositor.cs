using System.Numerics;

namespace Orbit.Engine;

// One row of scratch storage, independent of frame height. Input is tightly packed
// premultiplied sRGB RGBA or BGRA, with the top left sample centered at (0.5, 0.5).
internal sealed class LightingCompositor(int width, bool bgra = false)
{
    private readonly int red = bgra ? 2 : 0;
    private readonly int blue = bgra ? 0 : 2;
    private readonly Vector3[] illumination = new Vector3[width];
    private readonly Vector3[] emission = new Vector3[width];
    private static readonly float[] Decode = CreateDecodeTable();
    private static readonly float[] Encode = CreateEncodeTable();

    private readonly byte[] sunlight = new byte[768];
    private readonly byte[] shadow = new byte[768];

    internal static bool IsSolarScene(SceneLighting scene) =>
        scene.Enabled && scene.DirectionalLights.Count == 1 && scene.Occluders.Count == 1 &&
        scene.PointLights.Count == 0 && scene.EmissiveRegions.Count == 0 &&
        scene.Occluders[0].Enabled && scene.Occluders[0].ShadeAsSphere &&
        scene.DirectionalLights[0].CastsShadows;

    public void Apply(Span<byte> pixels, SceneLighting lighting)
    {
        if (IsSolarScene(lighting))
        {
            ApplySolar(pixels, lighting);
            return;
        }
        ApplyGeneral(pixels, lighting);
    }

    // Most of the frame is opaque and either fully illuminated or in full shadow.
    // Precompute the byte mapping for those two cases, keeping the same linear math.
    private void ApplySolar(Span<byte> pixels, SceneLighting lighting)
    {
        var sun = lighting.DirectionalLights[0];
        var disk = lighting.Occluders[0];
        var ambient = lighting.Ambient.Contribution;
        var direct = sun.Contribution;
        FillTable(shadow, ambient);
        FillTable(sunlight, ambient + direct);
        int stride = width * 4;
        for (int offset = 0; offset < pixels.Length; offset += stride)
        {
            float y = offset / stride + 0.5f;
            for (int x = 0; x < width; x++)
            {
                int p = offset + x * 4;
                byte alpha = pixels[p + 3];
                if (alpha == 0)
                {
                    continue;
                }
                var factor = disk.Transmission(new PointF(x + 0.5f, y), sun);
                if (alpha == 255 && (factor == 0 || factor == 1))
                {
                    var table = factor == 0 ? shadow : sunlight;
                    pixels[p + red] = table[pixels[p + red]];
                    pixels[p + 1] = table[256 + pixels[p + 1]];
                    pixels[p + blue] = table[512 + pixels[p + blue]];
                    continue;
                }
                var light = ambient + direct * factor;
                pixels[p + red] = Channel(pixels[p + red], alpha, light.X, 0);
                pixels[p + 1] = Channel(pixels[p + 1], alpha, light.Y, 0);
                pixels[p + blue] = Channel(pixels[p + blue], alpha, light.Z, 0);
            }
        }
    }

    private static void FillTable(byte[] table, Vector3 light)
    {
        for (int i = 0; i < 256; i++)
        {
            table[i] = Channel((byte)i, 255, light.X, 0);
            table[256 + i] = Channel((byte)i, 255, light.Y, 0);
            table[512 + i] = Channel((byte)i, 255, light.Z, 0);
        }
    }

    internal void ApplyGeneral(Span<byte> pixels, SceneLighting lighting)
    {
        if (!lighting.Enabled)
        {
            return;
        }

        var uniform = lighting.Ambient.Contribution;
        if (lighting.Occluders.Count == 0)
        {
            for (int i = 0; i < lighting.DirectionalLights.Count; i++)
            {
                uniform += lighting.DirectionalLights[i].Contribution;
            }
        }

        int stride = width * 4;
        for (int offset = 0; offset < pixels.Length; offset += stride)
        {
            float y = offset / stride + 0.5f;
            Array.Fill(illumination, uniform);
            Array.Clear(emission);

            if (lighting.Occluders.Count != 0)
            {
                for (int i = 0; i < lighting.DirectionalLights.Count; i++)
                {
                    var light = lighting.DirectionalLights[i];
                    if (!light.Enabled)
                    {
                        continue;
                    }

                    var color = light.Contribution;
                    for (int x = 0; x < width; x++)
                    {
                        illumination[x] += color * lighting.Transmission(light, new PointF(x + 0.5f, y));
                    }
                }
            }

            for (int i = 0; i < lighting.PointLights.Count; i++)
            {
                var light = lighting.PointLights[i];
                if (!light.Enabled || Math.Abs((double)y - light.Position.Y) >= light.Radius)
                {
                    continue;
                }

                var color = light.Contribution;
                int start = Edge((double)light.Position.X - light.Radius);
                int end = Edge((double)light.Position.X + light.Radius);
                for (int x = start; x < end; x++)
                {
                    illumination[x] += color * lighting.Attenuation(light, new PointF(x + 0.5f, y));
                }
            }

            for (int i = 0; i < lighting.EmissiveRegions.Count; i++)
            {
                var region = lighting.EmissiveRegions[i];
                var bounds = region.Bounds;
                if (!region.Enabled || y < bounds.Top || y >= bounds.Bottom)
                {
                    continue;
                }

                var color = region.Contribution;
                int end = Edge(bounds.Right);
                for (int x = Edge(bounds.Left); x < end; x++)
                {
                    emission[x] += color;
                }
            }

            for (int x = 0; x < width; x++)
            {
                int p = offset + x * 4;
                byte alpha = pixels[p + 3];
                if (alpha == 0)
                {
                    continue;
                }

                var light = illumination[x];
                var glow = emission[x];
                pixels[p + red] = Channel(pixels[p + red], alpha, light.X, glow.X);
                pixels[p + 1] = Channel(pixels[p + 1], alpha, light.Y, glow.Y);
                pixels[p + blue] = Channel(pixels[p + blue], alpha, light.Z, glow.Z);
            }
        }
    }

    private int Edge(double coordinate) => (int)Math.Clamp(Math.Ceiling(coordinate - 0.5), 0, width);

    private static byte Channel(byte value, byte alpha, float light, float glow)
    {
        float linear = Decode[(alpha << 8) | value] * Math.Min(light, float.MaxValue) + glow;
        if (linear >= 1)
        {
            return alpha;
        }

        int index = (int)(linear * (Encode.Length - 1) + 0.5f);
        return (byte)(Encode[index] * alpha + 0.5f);
    }

    // Unpremultiply before decoding. Tables keep powers out of the inner loop.
    private static float[] CreateDecodeTable()
    {
        var table = new float[256 * 256];
        for (int a = 1; a <= 255; a++)
        {
            for (int c = 0; c <= a; c++)
            {
                table[(a << 8) | c] = LightSource.Decode((float)c / a);
            }
        }

        return table;
    }

    private static float[] CreateEncodeTable()
    {
        var table = new float[65536];
        for (int i = 0; i < table.Length; i++)
        {
            float v = (float)i / (table.Length - 1);
            table[i] = v <= 0.0031308f ? 12.92f * v : 1.055f * MathF.Pow(v, 1f / 2.4f) - 0.055f;
        }

        return table;
    }
}
