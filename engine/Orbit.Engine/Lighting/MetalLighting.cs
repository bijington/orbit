#if MACCATALYST || IOS
using System.Runtime.InteropServices;
using Metal;

namespace Orbit.Engine;

// Experimental compute path for a single sun and disk. Core Graphics still draws
// and presents the world. The CPU bitmap stays intact until the command succeeds.
internal sealed class MetalLighting : IDisposable
{
    private readonly IMTLCommandQueue queue;
    private readonly IMTLComputePipelineState pipeline;
    private readonly IMTLBuffer rgba;
    private readonly IMTLBuffer parameters;
    private readonly float[] values = new float[16];

    public MetalLighting(int length)
    {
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
            parameters = device.CreateBuffer(64, MTLResourceOptions.StorageModeShared)
                ?? throw new InvalidOperationException("No Metal parameter buffer");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Apply(byte[] pixels, int width, SceneLighting scene)
    {
        var sun = scene.DirectionalLights[0];
        var disk = scene.Occluders[0];
        scene.Ambient.Contribution.CopyTo(values, 0);
        sun.Contribution.CopyTo(values, 4);
        values[8] = disk.Center.X;
        values[9] = disk.Center.Y;
        values[10] = disk.Radius;
        values[11] = width;
        values[12] = sun.Direction.X;
        values[13] = sun.Direction.Y;
        int height = pixels.Length / 4 / width;
        values[14] = height;
        Marshal.Copy(values, 0, parameters.Contents, values.Length);
        Marshal.Copy(pixels, 0, rgba.Contents, pixels.Length);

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
        Marshal.Copy(rgba.Contents, pixels, 0, pixels.Length);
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

        kernel void illuminate(device uchar4* pixels [[buffer(0)]],
                               constant float4* p [[buffer(1)]],
                               uint2 id [[thread_position_in_grid]]) {
            uint width = uint(p[2].w);
            if (id.x >= width || id.y >= uint(p[3].z)) return;
            uint index = id.y * width + id.x;
            uchar4 rgba = pixels[index];
            if (rgba.a == 0) return;

            float2 delta = float2(id) + 0.5f - p[2].xy;
            float radius = p[2].z;
            float2 direction = p[3].xy;
            float along = dot(delta, direction);
            float across = dot(delta, float2(direction.y, -direction.x));
            float transmission = dot(delta, delta) <= radius * radius
                ? saturate(-along / radius)
                : (along > 0 && abs(across) < radius ? 0.0f : 1.0f);

            float3 rgb = float3(rgba.rgb) / float(rgba.a);
            float3 linear = select(pow((rgb + 0.055f) / 1.055f, 2.4f),
                                   rgb / 12.92f, rgb <= 0.04045f);
            linear = saturate(linear * (p[0].rgb + p[1].rgb * transmission));
            float3 encoded = select(1.055f * pow(linear, 1.0f / 2.4f) - 0.055f,
                                    linear * 12.92f, linear <= 0.0031308f);
            pixels[index] = uchar4(uchar3(encoded * float(rgba.a) + 0.5f), rgba.a);
        }
        """;
}
#endif
