#if !IOS && !MACCATALYST
using System.Runtime.InteropServices;

#if WINDOWS
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
#endif

namespace Orbit.Engine;

// Android exports ES 3 through libGLESv3. ANGLE exports ES 2 and 3 through libGLESv2.
internal static unsafe class GlesNative
{
#if ANDROID
    private const string Egl = "libEGL.so";
    private const string Gl = "libGLESv3.so";
#else
    private const string Egl = "libEGL";
    private const string Gl = "libGLESv2";
#endif

    [DllImport(Egl)] internal static extern nint eglGetProcAddress(string name);
    [DllImport(Egl)] internal static extern nint eglGetDisplay(nint nativeDisplay);
    [DllImport(Egl)] internal static extern int eglInitialize(nint display, nint major, nint minor);
    [DllImport(Egl)] internal static extern int eglChooseConfig(nint display, int* attributes, out nint config, int size, out int count);
#if WINDOWS
    [DllImport(Egl)] internal static extern nint eglCreatePbufferFromClientBuffer(nint display, int type, nint buffer, nint config, int* attributes);
    [DllImport(Egl)] internal static extern int eglTerminate(nint display);
#endif
    [DllImport(Egl)] internal static extern nint eglCreateWindowSurface(nint display, nint config, nint window, nint attributes);
    [DllImport(Egl)] internal static extern int eglSwapBuffers(nint display, nint surface);
    [DllImport(Egl)] internal static extern nint eglCreatePbufferSurface(nint display, nint config, int* attributes);
    [DllImport(Egl)] internal static extern nint eglCreateContext(nint display, nint config, nint share, int* attributes);
    [DllImport(Egl)] internal static extern int eglDestroySurface(nint display, nint surface);
    [DllImport(Egl)] internal static extern int eglDestroyContext(nint display, nint context);
    [DllImport(Egl)] internal static extern nint eglGetCurrentDisplay();
    [DllImport(Egl)] internal static extern nint eglGetCurrentContext();
    [DllImport(Egl)] internal static extern nint eglGetCurrentSurface(int which);
    [DllImport(Egl)] internal static extern int eglMakeCurrent(nint display, nint draw, nint read, nint context);
    [DllImport(Egl)] internal static extern int eglGetError();
    [DllImport(Egl)] internal static extern int eglQueryAPI();
    [DllImport(Egl)] internal static extern int eglBindAPI(int api);

    [DllImport(Gl)] internal static extern uint glCreateShader(int type);
    [DllImport(Gl)] internal static extern void glShaderSource(uint shader, int count, byte** source, int* lengths);
    [DllImport(Gl)] internal static extern void glCompileShader(uint shader);
    [DllImport(Gl)] internal static extern void glGetShaderiv(uint shader, int key, out int value);
    [DllImport(Gl)] internal static extern void glGetShaderInfoLog(uint shader, int length, out int written, byte* log);
    [DllImport(Gl)] internal static extern uint glCreateProgram();
    [DllImport(Gl)] internal static extern void glAttachShader(uint program, uint shader);
    [DllImport(Gl)] internal static extern void glLinkProgram(uint program);
    [DllImport(Gl)] internal static extern void glGetProgramiv(uint program, int key, out int value);
    [DllImport(Gl)] internal static extern void glGetProgramInfoLog(uint program, int length, out int written, byte* log);
    [DllImport(Gl)] internal static extern void glUseProgram(uint program);
    [DllImport(Gl)] internal static extern void glDeleteShader(uint shader);
    [DllImport(Gl)] internal static extern void glGenTextures(int count, out uint texture);
    [DllImport(Gl)] internal static extern void glBindTexture(int target, uint texture);
    [DllImport(Gl)] internal static extern void glTexParameteri(int target, int key, int value);
    [DllImport(Gl)] internal static extern void glTexStorage2D(int target, int levels, int format, int width, int height);
    [DllImport(Gl)] internal static extern void glTexSubImage2D(int target, int level, int x, int y, int width, int height, int format, int type, byte* pixels);
    [DllImport(Gl)] internal static extern void glGenBuffers(int count, out uint buffer);
    [DllImport(Gl)] internal static extern void glBindBufferBase(int target, uint index, uint buffer);
    [DllImport(Gl)] internal static extern void glBufferData(int target, nint size, void* data, int usage);
    [DllImport(Gl)] internal static extern void glBufferSubData(int target, nint offset, nint size, float* data);
    [DllImport(Gl)] internal static extern void glViewport(int x, int y, int width, int height);
    [DllImport(Gl)] internal static extern void glDisable(int capability);
    [DllImport(Gl)] internal static extern void glDrawArrays(int mode, int start, int count);
    [DllImport(Gl)] internal static extern void glReadPixels(int x, int y, int width, int height, int format, int type, byte* pixels);
    [DllImport(Gl)] internal static extern int glGetError();
}
#endif
