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
        // Keep a tiny pbuffer for headless rendering and cleanup between windows.
#if ANDROID
        if (egl == null)
        {
            try { egl = new EglContext(1, 1, window: true); }
            catch (InvalidOperationException)
            {
                readbackOnly = true;
                egl = new EglContext(1, 1);
            }
        }
        var target = PrepareWindow(view, destination);
        using var previous = egl.Enter(target);
#else
        egl ??= new EglContext(1, 1);
        using var previous = egl.Enter();
#endif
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
        }

        if (lighting.Enabled && !shader.Pack(lighting))
        {
#if ANDROID
            if (preview != null) preview.Alpha = 0;
#endif
            return FrameResult.Fallback;
        }
#if ANDROID
        if (target != 0)
        {
            // EGL's default framebuffer is bottom-left oriented RGBA8.
            using var buffer = new GRBackendRenderTarget(format.Width, format.Height,
                0, 8, new GRGlFramebufferInfo(0, 0x8058));
            using var screen = SKSurface.Create(context, buffer, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888)
                ?? throw new InvalidOperationException("Cannot wrap EGL window");
            DrawFrame(scene, lighting.Enabled, screen.Canvas);
            screen.Flush();
            context.Submit(false);
            egl.Present(target);
            preview.Alpha = 1;
            return FrameResult.Presented;
        }
#endif
#if WINDOWS
        if (deviceDisplay != 0)
        {
            using var buffer = new GRBackendRenderTarget(format.Width, format.Height,
                0, 8, new GRGlFramebufferInfo(0, 0x93A1)); // GL_BGRA8_EXT
            using var screen = SKSurface.Create(context, buffer, GRSurfaceOrigin.BottomLeft, SKColorType.Bgra8888)
                ?? throw new InvalidOperationException("Cannot wrap Win2D target");
            DrawFrame(scene, lighting.Enabled, screen.Canvas);
            screen.Flush();
            context.Submit(false);
            return FrameResult.Presented;
        }
#endif
        output ??= SKSurface.Create(context, false, format)
            ?? throw new InvalidOperationException("No GLES output texture");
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
#if ANDROID
            ReleaseWindow();
#endif
            egl.Dispose();
#if WINDOWS
            ReleaseDevice();
#endif
        }
    }
}
#endif
