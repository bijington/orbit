namespace Orbit.Engine;

// Keep the original frame available even when a backend fails mid-draw.
internal sealed class LightingPipeline : IDisposable
{
    private readonly LightingCompositor cpu;
    private ILightingBackend backend;
    private readonly byte[] output;

    internal LightingPipeline(LightingSurfaceInfo info, Func<LightingSurfaceInfo, ILightingBackend?>? factory)
    {
        cpu = new LightingCompositor(info.Width, info.Format == LightingPixelFormat.Bgra8888);
        try
        {
            if (factory != null)
            {
                backend = factory(info);
            }
            else
            {
                var mode = Environment.GetEnvironmentVariable("ORBIT_LIGHTING");
#if IOS || MACCATALYST
                if (mode is "metal" or "gpu" or "compare")
                {
                    backend = new MetalLighting(info, mode == "compare");
                }
#elif ANDROID || WINDOWS
                if (mode is "gles" or "gpu")
                {
                    backend = new GlesLighting(info);
                }
#endif
            }

            if (backend != null)
            {
                output = new byte[checked(info.Width * info.Height * 4)];
            }
        }
        catch (Exception error)
        {
            Disable(error);
        }
    }

    internal void Apply(byte[] pixels, SceneLighting lighting)
    {
        if (!lighting.Enabled) return;
        if (backend != null)
        {
            try
            {
                if (backend.TryApply(pixels, output, lighting))
                {
                    output.CopyTo(pixels, 0);
                    return;
                }
            }
            catch (Exception error)
            {
                Disable(error);
            }
        }
        cpu.Apply(pixels, lighting);
    }

    private void Disable(Exception error)
    {
        Console.WriteLine($"Orbit lighting backend unavailable, using CPU: {error.Message}");
        Dispose();
    }

    public void Dispose()
    {
        var current = backend;
        backend = null;
        try
        {
            current?.Dispose();
        }
        catch (Exception error)
        {
            Console.WriteLine($"Orbit lighting backend disposal failed: {error.Message}");
        }
    }
}
