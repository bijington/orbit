#if ANDROID
using Android.Views;
using System.Runtime.InteropServices;

namespace Orbit.Engine.Skia;

internal sealed partial class GpuRenderer
{
    private TextureView preview;
    private ViewGroup container;
    private Surface nativeSurface;
    private Android.Graphics.SurfaceTexture boundTexture;
    private nint window;
    private bool readbackOnly;

    [DllImport("libandroid.so")]
    private static extern nint ANativeWindow_fromSurface(nint env, nint surface);
    [DllImport("libandroid.so")]
    private static extern void ANativeWindow_release(nint window);

    // The texture sits behind the GraphicsView while leaving its touch handling intact.
    private nint PrepareWindow(GameSceneView view, RectF destination)
    {
        if (readbackOnly || view.Handler?.PlatformView is not Android.Views.View host ||
            !host.IsHardwareAccelerated || host.Parent is not ViewGroup parent) return 0;

        if (preview == null)
        {
            preview = new TextureView(host.Context);
            preview.SetOpaque(false);
            container = parent;
            var pending = preview;
            host.Post(() =>
            {
                if (preview != pending) return;
                if (host.Parent != parent) return;
                parent.AddView(pending, parent.IndexOfChild(host));
                view.Invalidate();
            });
        }

        float density = host.Resources.DisplayMetrics.Density;
        int x = host.Left + (int)Math.Round(destination.X * density);
        int y = host.Top + (int)Math.Round(destination.Y * density);
        preview.Layout(x, y, x + (int)Math.Round(destination.Width * density),
            y + (int)Math.Round(destination.Height * density));
        var texture = preview.SurfaceTexture;
        if (texture != boundTexture) ReleaseSurface();
        if (!preview.IsAvailable || texture == null) return 0;
        if (window != 0) return window;
        boundTexture = texture;
        texture.SetDefaultBufferSize(format.Width, format.Height);
        nativeSurface = new Surface(texture);
        var handle = ANativeWindow_fromSurface(Android.Runtime.JNIEnv.Handle, nativeSurface.Handle);
        if (handle != 0)
        {
            try { window = egl.CreateWindow(handle); }
            finally { ANativeWindow_release(handle); }
        }
        if (window == 0)
        {
            readbackOnly = true;
            ReleaseWindow();
        }
        return window;
    }

    private void ReleaseSurface()
    {
        if (window != 0) egl.DestroyWindow(window);
        window = 0;
        nativeSurface?.Release();
        nativeSurface?.Dispose();
        nativeSurface = null;
        boundTexture = null;
    }

    private void ReleaseWindow()
    {
        ReleaseSurface();
        if (preview == null) return;
        var old = preview;
        var owner = container;
        preview = null;
        old.Alpha = 0;
        owner.Post(() => { owner.RemoveView(old); old.Dispose(); });
    }
}
#endif
