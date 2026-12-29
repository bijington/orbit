#if MACCATALYST || IOS
using System.Runtime.InteropServices;
using Metal;

namespace Orbit.Engine;

// Opt-in compute pass for the scene lighting model. Core Graphics still draws
// and presents the world. The CPU bitmap stays intact until the command succeeds.
internal sealed class MetalLighting : ILightingBackend
{
    private readonly IMTLCommandQueue queue;
    private readonly IMTLComputePipelineState pipeline;
    private readonly IMTLBuffer rgba;
    private readonly IMTLBuffer parameters;
    private readonly LightingParameters inputs = new();

    private readonly int width;
    private bool compare;

    public MetalLighting(LightingSurfaceInfo info, bool compare)
    {
        width = info.Width;
        int length = width * info.Height * 4;
        this.compare = compare && length <= 4 * 1024 * 1024;
        try
        {
            var device = MTLDevice.SystemDefault ?? throw new NotSupportedException("Metal unavailable");
            using var options = new MTLCompileOptions();
            using var library = device.CreateLibrary(Source, options, out var error)
                ?? throw new InvalidOperationException(error?.LocalizedDescription);
            using var function = library.CreateFunction("illuminate")
                ?? throw new InvalidOperationException("No lighting kernel");
            pipeline = device.CreateComputePipelineState(function, out error)
                ?? throw new InvalidOperationException(error?.LocalizedDescription);
            queue = device.CreateCommandQueue() ?? throw new InvalidOperationException("No Metal queue");
            rgba = device.CreateBuffer((nuint)length, MTLResourceOptions.StorageModeShared)
                ?? throw new InvalidOperationException("No Metal pixel buffer");
            parameters = device.CreateBuffer(LightingParameters.Capacity * sizeof(float), MTLResourceOptions.StorageModeShared)
                ?? throw new InvalidOperationException("No Metal parameter buffer");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool TryApply(ReadOnlySpan<byte> source, Span<byte> destination, SceneLighting lighting)
    {
        if (compare)
        {
            compare = false;
            LightingComparison.Run(source.ToArray(), width, lighting, new LightingCompositor(width), this);
        }
        return Compute(source, destination, width, lighting);
    }

    internal unsafe bool Compute(ReadOnlySpan<byte> pixels, Span<byte> destination, int width, SceneLighting scene)
    {
        // Diagnostics can use a smaller frame than the owning surface.
        if (width <= 0 || pixels.IsEmpty || (nuint)pixels.Length > rgba.Length ||
            pixels.Length != destination.Length || pixels.Length % (width * 4) != 0)
        {
            return false;
        }
        int height = pixels.Length / 4 / width;
        int count = inputs.Pack(scene, width, height);
        if (count == 0)
        {
            return false;
        }

        Marshal.Copy(inputs.Values, 0, parameters.Contents, count);
        var shared = new Span<byte>((void*)rgba.Contents, pixels.Length);
        pixels.CopyTo(shared);

        using var command = queue.CommandBuffer();
        using var encoder = command.ComputeCommandEncoder;
        encoder.SetComputePipelineState(pipeline);
        encoder.SetBuffer(rgba, 0, 0);
        encoder.SetBuffer(parameters, 0, 1);
        encoder.DispatchThreadgroups(new MTLSize((width + 15) / 16, (height + 15) / 16, 1),
            new MTLSize(16, 16, 1));
        encoder.EndEncoding();
        command.Commit();
        command.WaitUntilCompleted();
        if (command.Status != MTLCommandBufferStatus.Completed)
        {
            throw new InvalidOperationException(command.Error?.LocalizedDescription);
        }
        shared.CopyTo(destination);
        return true;
    }

    public void Dispose()
    {
        parameters?.Dispose();
        rgba?.Dispose();
        queue?.Dispose();
        pipeline?.Dispose();
    }

    // Keep the Metal directive off the start of a line in excluded C# regions.
    private const string Source = "#include <metal_stdlib>\n" + """
        using namespace metal;

        float cross2(float2 a, float2 b) {
            return a.x * b.y - a.y * b.x;
        }

        """ + ShadowShader.Source + """
        float transmission(float2 pos, float2 ray, float shadows, constant float4* disks, uint count) {
            float result = 1.0f;
            for (uint i = 0; i < count; ++i) {
                float4 disk = disks[i];
                float2 delta = pos - disk.xy;
                float along = dot(delta, ray);
                if (dot(delta, delta) <= disk.z * disk.z) {
                    if (disk.w != 0) result = min(result, saturate(-along / disk.z));
                } else if (shadows != 0.0 && along > 0.0) {
                    result = min(result, diskVisibility(cross2(delta, ray), disk.z, -shadows * along));
                    if (result == 0.0) return result;
                }
            }
            return result;
        }

        float pointVisibility(float2 pos, float2 source, float shadows, constant float4* disks, uint count) {
            float2 segment = source - pos;
            float length2 = dot(segment, segment);
            float result = 1.0;
            for (uint i = 0; i < count; ++i) {
                float4 disk = disks[i];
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

        kernel void illuminate(device uchar4* pixels [[buffer(0)]],
                               constant float4* p [[buffer(1)]],
                               uint2 id [[thread_position_in_grid]]) {
            uint width = uint(p[0].w);
            if (id.x >= width || id.y >= uint(p[2].x)) return;
            uint index = id.y * width + id.x;
            uchar4 rgba = pixels[index];
            if (rgba.a == 0) return;

            float2 pos = float2(id) + 0.5f;
            float3 light = p[0].rgb;
            float3 glow = 0;
            uint4 counts = uint4(p[1]);
            constant float4* disks = p + 3;
            uint offset = 3 + counts.x;
            for (uint i = 0; i < counts.y; ++i, offset += 2) {
                float4 color = p[offset + 1];
                light += color.rgb * transmission(pos, p[offset].xy, color.w, disks, counts.x);
            }
            for (uint i = 0; i < counts.z; ++i, offset += 2) {
                float4 lamp = p[offset];
                float4 color = p[offset + 1];
                float t = 1.0f - distance(lamp.xy, pos) / lamp.z;
                if (t <= 0.0) continue;
                float visibility = color.w == 0.0 ? 1.0 : pointVisibility(pos, lamp.xy, color.w, disks, counts.x);
                light += color.rgb * visibility * (lamp.w != 0 ? t * t : t);
            }
            for (uint i = 0; i < counts.w; ++i, offset += 2) {
                float4 bounds = p[offset];
                if (all(pos >= bounds.xy) && all(pos < bounds.zw)) glow += p[offset + 1].rgb;
            }

            float3 rgb = float3(rgba.rgb) / float(rgba.a);
            float3 linear = select(pow((rgb + 0.055f) / 1.055f, 2.4f),
                                   rgb / 12.92f, rgb <= 0.04045f);
            linear = saturate(linear * light + glow);
            float3 encoded = select(1.055f * pow(linear, 1.0f / 2.4f) - 0.055f,
                                    linear * 12.92f, linear <= 0.0031308f);
            pixels[index] = uchar4(uchar3(encoded * float(rgba.a) + 0.5f), rgba.a);
        }
        """;
}
#endif
