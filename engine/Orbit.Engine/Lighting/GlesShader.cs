#if !IOS && !MACCATALYST
namespace Orbit.Engine;

internal static class GlesShader
{
    private const string Version = "#version 300 es\n";
    internal const string Vertex = Version + """
        void main() {
            vec2 corner = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
            gl_Position = vec4(corner * 2.0 - 1.0, 0.0, 1.0);
        }
        """;

    internal static string Fragment(LightingPixelFormat format) =>
        Version + Body.Replace("CHANNELS", format == LightingPixelFormat.Bgra8888 ? "bgra" : "rgba");

    private const string Body = """
        precision highp float;
        precision highp int;
        uniform highp sampler2D world;
        layout(std140) uniform Lights { vec4 p[1024]; };
        out vec4 result;

        float cross2(vec2 a, vec2 b) {
            return a.x * b.y - a.y * b.x;
        }

        """ + ShadowShader.Source + """
        float transmission(vec2 pos, vec2 ray, float shadows, uint count) {
            float result = 1.0f;
            for (uint i = 0u; i < count; ++i) {
                vec4 disk = p[3u + i];
                vec2 delta = pos - disk.xy;
                float along = dot(delta, ray);
                if (dot(delta, delta) <= disk.z * disk.z) {
                    if (disk.w != 0.0) result = min(result, clamp(-along / disk.z, 0.0, 1.0));
                } else if (shadows != 0.0 && along > 0.0) {
                    result = min(result, diskVisibility(cross2(delta, ray), disk.z, -shadows * along));
                    if (result == 0.0) return result;
                }
            }
            return result;
        }

        float pointVisibility(vec2 pos, vec2 source, float shadows, uint count) {
            vec2 segment = source - pos;
            float length2 = dot(segment, segment);
            float result = 1.0;
            for (uint i = 0u; i < count; ++i) {
                vec4 disk = p[3u + i];
                vec2 delta = disk.xy - pos;
                vec2 fromSource = disk.xy - source;
                float r2 = disk.z * disk.z;
                if (dot(delta, delta) <= r2 || dot(fromSource, fromSource) <= r2) continue;
                float along = dot(delta, segment);
                float across = cross2(delta, segment);
                if (along <= 0.0 || along >= length2) continue;
                if (shadows > 0.0) {
                    if (across * across < r2 * length2) return 0.0;
                } else {
                    float len = sqrt(length2);
                    result = min(result, diskVisibility(across / len, disk.z, -shadows * along / len));
                }
            }
            return result;
        }

        void main() {
            vec2 pos = gl_FragCoord.xy;
            vec4 pixel = texelFetch(world, ivec2(pos), 0).CHANNELS;
            if (pixel.a == 0.0) {
                result = pixel.CHANNELS;
                return;
            }

            vec3 light = p[0].rgb;
            vec3 glow = vec3(0.0);
            uvec4 counts = uvec4(p[1]);
            uint offset = 3u + counts.x;
            for (uint i = 0u; i < counts.y; ++i, offset += 2u) {
                vec4 color = p[offset + 1u];
                light += color.rgb * transmission(pos, p[offset].xy, color.w, counts.x);
            }
            for (uint i = 0u; i < counts.z; ++i, offset += 2u) {
                vec4 lamp = p[offset];
                vec4 color = p[offset + 1u];
                float t = 1.0f - distance(lamp.xy, pos) / lamp.z;
                if (t <= 0.0) continue;
                float visibility = color.w == 0.0 ? 1.0 : pointVisibility(pos, lamp.xy, color.w, counts.x);
                light += color.rgb * visibility * (lamp.w != 0.0 ? t * t : t);
            }
            for (uint i = 0u; i < counts.w; ++i, offset += 2u) {
                vec4 bounds = p[offset];
                if (all(greaterThanEqual(pos, bounds.xy)) && all(lessThan(pos, bounds.zw))) glow += p[offset + 1u].rgb;
            }

            vec3 rgb = pixel.rgb / pixel.a;
            vec3 linear = mix(pow((rgb + 0.055) / 1.055, vec3(2.4)), rgb / 12.92,
                              lessThanEqual(rgb, vec3(0.04045)));
            linear = clamp(linear * light + glow, 0.0, 1.0);
            vec3 encoded = mix(1.055 * pow(linear, vec3(1.0 / 2.4)) - 0.055, linear * 12.92,
                               lessThanEqual(linear, vec3(0.0031308)));
            result = vec4(encoded * pixel.a, pixel.a).CHANNELS;
        }
        """;
}
#endif
