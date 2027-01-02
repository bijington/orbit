namespace Orbit.Engine;

// Shared by MSL, GLSL ES and SkSL. Keep the original 0/1 flags for off/hard.
// Negative values encode the slope without increasing the uniform buffer.
internal static class ShadowShader
{
    internal static float Pack(DirectLight light) =>
        !light.CastsShadows ? 0 : light.ShadowSoftness == 0 ? 1 : -light.ShadowSoftness;

    internal const string Source = """

        float diskVisibility(float across, float radius, float spread) {
            float edge = abs(across);
            if (spread <= 0.0) return edge < radius ? 0.0 : 1.0;
            // Include light from the opposite edge when the penumbra spans the disk.
            return smoothstep(-spread, spread, edge - radius)
                 + smoothstep(-spread, spread, -edge - radius);
        }

        """;
}
