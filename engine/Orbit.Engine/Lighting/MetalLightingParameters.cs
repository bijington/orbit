namespace Orbit.Engine;

// Packed float4 records shared with the compute kernel. Header: ambient + width,
// counts (disks, suns, lamps, rectangles), height + padding. Each disk takes one
// record. Each source takes a geometry record followed by linear RGB + flags.
internal sealed class MetalLightingParameters
{
    internal const int Capacity = 4096;
    internal readonly float[] Values = new float[Capacity];

    // Keep squared cross products and accumulated light within Metal float range.
    private static bool SafeDisk(PointF center, float radius) =>
        Math.Abs(center.X) <= 1e8f && Math.Abs(center.Y) <= 1e8f && radius is >= 1e-8f and <= 1e8f;

    // Zero requests CPU fallback. Never upload a partial list.
    internal int Pack(SceneLighting scene, int width, int height)
    {
        if (!scene.Enabled || scene.Ambient.Intensity > 1e30f)
        {
            return 0;
        }

        scene.Ambient.Contribution.CopyTo(Values, 0);
        Values[3] = width;
        Array.Clear(Values, 4, 8);
        Values[8] = height;
        int offset = 12;

        for (int i = 0; i < scene.Occluders.Count; i++)
        {
            var disk = scene.Occluders[i];
            if (!disk.Enabled) continue;
            if (offset + 4 > Capacity || !SafeDisk(disk.Center, disk.Radius)) return 0;
            Write(offset, disk.Center.X, disk.Center.Y, disk.Radius, disk.ShadeAsSphere ? 1 : 0);
            Values[4]++;
            offset += 4;
        }

        for (int i = 0; i < scene.DirectionalLights.Count; i++)
        {
            var sun = scene.DirectionalLights[i];
            if (!sun.Enabled) continue;
            if (offset + 8 > Capacity || sun.Intensity > 1e30f) return 0;
            Write(offset, sun.Direction.X, sun.Direction.Y, 0, 0);
            WriteColor(offset + 4, sun, sun.CastsShadows);
            Values[5]++;
            offset += 8;
        }

        for (int i = 0; i < scene.PointLights.Count; i++)
        {
            var lamp = scene.PointLights[i];
            if (!lamp.Enabled) continue;
            if (offset + 8 > Capacity || lamp.Intensity > 1e30f || !SafeDisk(lamp.Position, lamp.Radius)) return 0;
            Write(offset, lamp.Position.X, lamp.Position.Y, lamp.Radius, lamp.Falloff == LightFalloff.Quadratic ? 1 : 0);
            WriteColor(offset + 4, lamp, lamp.CastsShadows);
            Values[6]++;
            offset += 8;
        }

        for (int i = 0; i < scene.EmissiveRegions.Count; i++)
        {
            var region = scene.EmissiveRegions[i];
            if (!region.Enabled) continue;
            if (offset + 8 > Capacity || region.Intensity > 1e30f) return 0;
            var bounds = region.Bounds;
            Write(offset, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
            WriteColor(offset + 4, region, false);
            Values[7]++;
            offset += 8;
        }
        return offset;
    }

    private void WriteColor(int offset, LightSource light, bool shadows)
    {
        light.Contribution.CopyTo(Values, offset);
        Values[offset + 3] = shadows ? 1 : 0;
    }

    private void Write(int offset, float x, float y, float z, float w)
    {
        Values[offset] = x;
        Values[offset + 1] = y;
        Values[offset + 2] = z;
        Values[offset + 3] = w;
    }
}
