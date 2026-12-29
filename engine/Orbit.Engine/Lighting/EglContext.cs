#if !IOS && !MACCATALYST
using static Orbit.Engine.GlesNative;

namespace Orbit.Engine;

internal sealed unsafe class EglContext : IDisposable
{
    private const int None = 0x3038, OpenGlesApi = 0x30A0, Draw = 0x3059, Read = 0x305A;
    private readonly nint display, config;
    private nint surface, context;

    internal EglContext(int width, int height, bool window = false, nint deviceDisplay = 0, nint texture = 0)
    {
        display = deviceDisplay != 0 ? deviceDisplay : eglGetDisplay(0);
        CheckEgl(display != 0 && eglInitialize(display, 0, 0) != 0);
        try
        {
            // PBUFFER_BIT, OPENGL_ES3_BIT, 8 bits each of red, green, blue, alpha.
            int* configAttrs = stackalloc int[] { 0x3033, window ? 5 : 1, 0x3040, 0x40, 0x3024, 8,
                0x3023, 8, 0x3022, 8, 0x3021, 8, 0x3026, window || texture != 0 ? 8 : 0, None };
            CheckEgl(eglChooseConfig(display, configAttrs, out config, 1, out int count) != 0 && count == 1);
            int* size = stackalloc int[] { 0x3057, width, 0x3056, height, None };
#if WINDOWS
            const int D3DTextureAngle = 0x33A3;
            if (texture != 0)
                surface = eglCreatePbufferFromClientBuffer(display, D3DTextureAngle, texture, config, null);
            else
#endif
                surface = eglCreatePbufferSurface(display, config, size);
            CheckEgl(surface != 0);
            using var previous = new PreviousContext(display);
            int* version = stackalloc int[] { 0x3098, 3, None };
            context = eglCreateContext(display, config, 0, version);
            CheckEgl(context != 0 && eglMakeCurrent(display, surface, surface, context) != 0);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal nint CreateWindow(nint nativeWindow) =>
        eglCreateWindowSurface(display, config, nativeWindow, 0);

    internal void DestroyWindow(nint window) => eglDestroySurface(display, window);

    internal void Present(nint window) => CheckEgl(eglSwapBuffers(display, window) != 0);

    internal PreviousContext Enter(nint window = 0)
    {
        var previous = new PreviousContext(display);
        var target = window == 0 ? surface : window;
        if (eglMakeCurrent(display, target, target, context) != 0) return previous;
        int error = eglGetError();
        previous.Dispose();
        throw new InvalidOperationException($"EGL make current failed: 0x{error:X}");
    }

    private static void CheckEgl(bool ok)
    {
        if (!ok) throw new InvalidOperationException($"EGL error 0x{eglGetError():X}");
    }

    internal readonly ref struct PreviousContext
    {
        private readonly nint display, draw, read, context;
        private readonly int api;

        internal PreviousContext(nint fallback)
        {
            api = eglQueryAPI();
            CheckEgl(eglBindAPI(OpenGlesApi) != 0);
            context = eglGetCurrentContext();
            display = context == 0 ? fallback : eglGetCurrentDisplay();
            draw = eglGetCurrentSurface(Draw);
            read = eglGetCurrentSurface(Read);
        }

        public void Dispose()
        {
            int restored = eglMakeCurrent(display, draw, read, context);
            CheckEgl(eglBindAPI(api) != 0 && restored != 0);
        }
    }

    public void Dispose()
    {
        // All GL objects belong to this unshared context. The EGL display may
        // also belong to the host, so never terminate it here.
        if (context != 0) eglDestroyContext(display, context);
        if (surface != 0) eglDestroySurface(display, surface);
        context = surface = 0;
    }
}
#endif
