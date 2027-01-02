using Orbit.Engine;

namespace Orbit.Skia;

internal static class LightingShader
{
    internal const string Source = """
        uniform shader world;
        uniform float4 slots[30];

        float cross2(float2 a, float2 b) {
            return a.x * b.y - a.y * b.x;
        }

        """ + ShadowShader.Source + """
        float transmission(float2 pos, float2 ray, float shadows) {
            float result = 1.0;
            for (int i = 0; i < 4; ++i) {
                if (float(i) >= slots[1].x) break;
                float4 disk = slots[2 + i];
                float2 delta = pos - disk.xy;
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

        float pointVisibility(float2 pos, float2 source, float shadows) {
            float2 segment = source - pos;
            float length2 = dot(segment, segment);
            float result = 1.0;
            for (int i = 0; i < 4; ++i) {
                if (float(i) >= slots[1].x) break;
                float4 disk = slots[2 + i];
                float2 delta = disk.xy - pos;
                float2 fromSource = disk.xy - source;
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

        float decode(float v) {
            return v <= 0.04045 ? v / 12.92 : pow((v + 0.055) / 1.055, 2.4);
        }

        float encode(float v) {
            return v <= 0.0031308 ? v * 12.92 : 1.055 * pow(v, 1.0 / 2.4) - 0.055;
        }

        half4 main(float2 pos) {
            float4 pixel = float4(world.eval(pos));
            if (pixel.a == 0.0) return half4(0);
            float3 light = slots[0].rgb;
            float3 glow = float3(0);
            for (int i = 0; i < 4; ++i) {
                if (float(i) >= slots[1].y) break;
                float4 sun = slots[7 + 2*i];
                light += sun.rgb * transmission(pos, slots[6 + 2*i].xy, sun.w);
            }
            for (int i = 0; i < 4; ++i) {
                if (float(i) >= slots[1].z) break;
                float4 lamp = slots[14 + 2*i];
                float4 color = slots[15 + 2*i];
                float t = 1.0 - distance(lamp.xy, pos) / lamp.z;
                if (t <= 0.0) continue;
                float visibility = color.w == 0.0 ? 1.0 : pointVisibility(pos, lamp.xy, color.w);
                light += color.rgb * visibility * (lamp.w > 0.0 ? t * t : t);
            }
            for (int i = 0; i < 4; ++i) {
                if (float(i) >= slots[1].w) break;
                float4 b = slots[22 + 2*i];
                if (pos.x >= b.x && pos.y >= b.y && pos.x < b.z && pos.y < b.w)
                    glow += slots[23 + 2*i].rgb;
            }

            float3 rgb = pixel.rgb / pixel.a;
            float3 v = float3(decode(rgb.r), decode(rgb.g), decode(rgb.b));
            v = clamp(v * light + glow, 0.0, 1.0);
            return half4(float3(encode(v.r), encode(v.g), encode(v.b)) * pixel.a, pixel.a);
        }
        """;
}
