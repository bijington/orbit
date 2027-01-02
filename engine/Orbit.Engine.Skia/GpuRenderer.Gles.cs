#if !IOS && !MACCATALYST
using SkiaSharp;

namespace Orbit.Engine.Skia;

internal sealed partial class GpuRenderer
{
    private EglContext egl;
#if !ANDROID
    private GRGlInterface gl;
#endif
    private SKSurface output;

    private unsafe FrameResult RenderFrame(GameSceneView view, IDrawable scene, SceneLighting lighting,
        RectF destination, Span<byte> pixels)
    {
        // Skia owns the textures. Only a tiny pbuffer is needed to bind the context.
        egl ??= new EglContext(1, 1);
        using var previous = egl.Enter();
        if (context == null)
        {
#if ANDROID
            context = GRContext.CreateGl();
#else
            gl = GRGlInterface.CreateGles(GlesNative.eglGetProcAddress)
                ?? throw new InvalidOperationException("Skia GLES interface unavailable");
            context = GRContext.CreateGl(gl);
#endif
            Initialize();
            output = SKSurface.Create(context, false, format)
                ?? throw new InvalidOperationException("No GLES output texture");
        }

        if (lighting.Enabled && !shader.Pack(lighting)) return FrameResult.Fallback;
        ArgumentOutOfRangeException.ThrowIfLessThan(pixels.Length, format.BytesSize);
        DrawFrame(scene, lighting.Enabled, output.Canvas);
        fixed (byte* address = pixels)
        {
            if (!output.ReadPixels(format, (IntPtr)address, format.RowBytes, 0, 0))
                throw new InvalidOperationException("GLES readback failed");
        }
        return FrameResult.Composited;
    }

    private void Release()
    {
        if (egl == null) return;
        try
        {
            using var previous = egl.Enter();
            output?.Dispose();
            ReleaseResources();
#if !ANDROID
            gl?.Dispose();
#endif
        }
        catch (Exception error)
        {
            // A lost device can also prevent rebinding during teardown.
            context?.AbandonContext();
            Console.WriteLine($"Orbit Skia GLES teardown failed: {error.Message}");
        }
        finally
        {
            egl.Dispose();
        }
    }
}
#endif
