#if !IOS && !MACCATALYST
using System.Text;
using static Orbit.Engine.GlesNative;

namespace Orbit.Engine;

// A private ES 3 context keeps presentation and device ownership with MAUI.
// An RGBA8 pbuffer doubles as the output framebuffer. Upload and readback use
// the same row order, so the shader can interpret row zero as the top of the world.
internal sealed unsafe class GlesLighting : ILightingBackend
{
    private const int None = 0x3038, OpenGlesApi = 0x30A0, Draw = 0x3059, Read = 0x305A;
    private const int Texture2D = 0x0DE1, UniformBuffer = 0x8A11, Rgba = 0x1908, UnsignedByte = 0x1401;
    private readonly LightingParameters inputs = new();
    private readonly int width, height;
    private readonly nint display;
    private nint surface, context;

    internal GlesLighting(LightingSurfaceInfo info)
    {
        width = info.Width;
        height = info.Height;
        display = eglGetDisplay(0);
        CheckEgl(display != 0 && eglInitialize(display, 0, 0) != 0);
        try
        {
            // PBUFFER_BIT, OPENGL_ES3_BIT, 8 bits each of red, green, blue, alpha.
            int* configAttrs = stackalloc int[] { 0x3033, 1, 0x3040, 0x40, 0x3024, 8,
                0x3023, 8, 0x3022, 8, 0x3021, 8, None };
            CheckEgl(eglChooseConfig(display, configAttrs, out var config, 1, out int count) != 0 && count == 1);
            int* size = stackalloc int[] { 0x3057, width, 0x3056, height, None };
            surface = eglCreatePbufferSurface(display, config, size);
            CheckEgl(surface != 0);
            using var previous = new PreviousContext(display);
            int* version = stackalloc int[] { 0x3098, 3, None };
            context = eglCreateContext(display, config, 0, version);
            CheckEgl(context != 0 && eglMakeCurrent(display, surface, surface, context) != 0);
            Initialize(info.Format);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Initialize(LightingPixelFormat format)
    {
        uint program = glCreateProgram();
        Attach(program, 0x8B31, GlesShader.Vertex);
        Attach(program, 0x8B30, GlesShader.Fragment(format));
        glLinkProgram(program);
        glGetProgramiv(program, 0x8B82, out int linked);
        if (linked == 0) throw Failure(program, true);
        glUseProgram(program);
        glViewport(0, 0, width, height);
        glDisable(0x0BD0); // GL_DITHER
        glGenTextures(1, out uint texture);
        glBindTexture(Texture2D, texture);
        glTexParameteri(Texture2D, 0x2801, 0x2600); // nearest minification
        glTexParameteri(Texture2D, 0x2800, 0x2600); // nearest magnification
        glTexStorage2D(Texture2D, 1, 0x8058, width, height); // GL_RGBA8
        glGenBuffers(1, out uint buffer);
        glBindBufferBase(UniformBuffer, 0, buffer);
        glBufferData(UniformBuffer, LightingParameters.Capacity * sizeof(float), null, 0x88E8);
        CheckGl();
    }

    private static void Attach(uint program, int type, string source)
    {
        uint shader = glCreateShader(type);
        var bytes = Encoding.UTF8.GetBytes(source);
        fixed (byte* data = bytes)
        {
            byte* pointer = data;
            int length = bytes.Length;
            glShaderSource(shader, 1, &pointer, &length);
        }
        glCompileShader(shader);
        glGetShaderiv(shader, 0x8B81, out int compiled);
        if (compiled == 0) throw Failure(shader, false);
        glAttachShader(program, shader);
        glDeleteShader(shader);
    }

    private static Exception Failure(uint handle, bool program)
    {
        byte* log = stackalloc byte[2048];
        int length;
        if (program) glGetProgramInfoLog(handle, 2048, out length, log);
        else glGetShaderInfoLog(handle, 2048, out length, log);
        return new InvalidOperationException(Encoding.UTF8.GetString(log, length));
    }

    public bool TryApply(ReadOnlySpan<byte> source, Span<byte> destination, SceneLighting lighting)
    {
        if (source.Length != width * height * 4 || destination.Length != source.Length) return false;
        int count = inputs.Pack(lighting, width, height);
        if (count == 0) return false;

        using var previous = new PreviousContext(display);
        CheckEgl(eglMakeCurrent(display, surface, surface, context) != 0);
        fixed (float* data = inputs.Values)
            glBufferSubData(UniformBuffer, 0, count * sizeof(float), data);
        fixed (byte* pixels = source)
            glTexSubImage2D(Texture2D, 0, 0, 0, width, height, Rgba, UnsignedByte, pixels);
        glDrawArrays(4, 0, 3);
        fixed (byte* pixels = destination)
            glReadPixels(0, 0, width, height, Rgba, UnsignedByte, pixels);
        CheckGl();
        return true;
    }

    private static void CheckEgl(bool ok)
    {
        if (!ok) throw new InvalidOperationException($"EGL error 0x{eglGetError():X}");
    }

    private static void CheckGl()
    {
        int error = glGetError();
        if (error != 0) throw new InvalidOperationException($"OpenGL ES error 0x{error:X}");
    }

    private readonly ref struct PreviousContext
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
