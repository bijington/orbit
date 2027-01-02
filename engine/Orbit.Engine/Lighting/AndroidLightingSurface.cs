#if ANDROID
using System.Runtime.InteropServices;
using Android.Graphics;
using Microsoft.Maui.Graphics.Platform;
using RectF = Microsoft.Maui.Graphics.RectF;

namespace Orbit.Engine;

internal sealed class PlatformLightingSurface : IDisposable
{
    private readonly Bitmap bitmap;
    private readonly Canvas context;
    private readonly Android.Graphics.Paint paint = new() { FilterBitmap = false };
    private readonly Android.Graphics.RectF output = new();
    private readonly IWorldRenderer renderer;
    private readonly LightingPipeline compositor;
    private readonly byte[] pixels;

    public PlatformLightingSurface(PlatformCanvas canvas, int width, int height,
        Func<LightingSurfaceInfo, ILightingBackend> factory, Func<LightingSurfaceInfo, IWorldRenderer> renderFactory)
    {
        Width = width;
        Height = height;
        pixels = new byte[width * height * 4];
        bitmap = Bitmap.CreateBitmap(width, height, Bitmap.Config.Argb8888);
        context = new Canvas(bitmap);
        var info = new LightingSurfaceInfo(width, height, LightingPixelFormat.Rgba8888);
        renderer = renderFactory?.Invoke(info);
        compositor = new LightingPipeline(info, factory);
    }

    public int Width { get; }
    public int Height { get; }

    public static bool Supports(PlatformCanvas canvas, LightingViewport size) =>
        canvas.Canvas is { } target &&
        size.Width <= target.MaximumBitmapWidth && size.Height <= target.MaximumBitmapHeight;

    public bool Matches(PlatformCanvas canvas, LightingViewport size) =>
        Width == size.Width && Height == size.Height;

    public void Draw(GameSceneView view, GameScene scene, SceneLighting lighting, PlatformCanvas canvas, RectF destination)
    {
        var target = canvas.Canvas;
        var frame = renderer is IFrameRenderer gpu
            ? gpu.Render(view, scene, lighting, destination, pixels)
            : FrameResult.Fallback;
        if (frame == FrameResult.Presented) return;
        if (renderer != null)
        {
            if (frame == FrameResult.Fallback) renderer.Draw(scene, pixels);
        }
        else
        {
            bitmap.EraseColor(Android.Graphics.Color.Transparent);
            int saved = context.Save();
            try
            {
                using var world = new PlatformCanvas(Android.App.Application.Context) { Canvas = context };
                scene.Render(world, new RectF(0, 0, Width, Height));
            }
            finally
            {
                context.RestoreToCount(saved);
            }
        }

        // Android's native RGBA_8888 bytes are premultiplied. GetPixels would
        // convert to straight ARGB and lose precision on translucent edges.
        var data = bitmap.LockPixels();
        try
        {
            int stride = bitmap.RowBytes;
            int row = Width * 4;
            if (renderer == null && stride == row)
            {
                Marshal.Copy(data, pixels, 0, pixels.Length);
            }
            else if (renderer == null)
            {
                for (int y = 0; y < Height; y++)
                    Marshal.Copy(data + y * stride, pixels, y * row, row);
            }

            if (frame != FrameResult.Composited) compositor.Apply(pixels, lighting);
            if (stride == row)
            {
                Marshal.Copy(pixels, 0, data, pixels.Length);
            }
            else
            {
                for (int y = 0; y < Height; y++)
                    Marshal.Copy(pixels, y * row, data + y * stride, row);
            }
        }
        finally
        {
            bitmap.UnlockPixels();
        }

        output.Set(destination.Left, destination.Top, destination.Right, destination.Bottom);
        target.DrawBitmap(bitmap, null, output, paint);
    }

    public void Dispose()
    {
        renderer?.Dispose();
        compositor.Dispose();
        output.Dispose();
        paint.Dispose();
        context.Dispose();
        bitmap.Dispose();
    }
}
#endif
