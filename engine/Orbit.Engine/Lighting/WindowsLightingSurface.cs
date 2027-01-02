#if WINDOWS
using Microsoft.Graphics.Canvas;
using Microsoft.Maui.Graphics.Platform;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.DirectX;
using Windows.Storage.Streams;
using Rect = Windows.Foundation.Rect;

namespace Orbit.Engine;

// The surface owns the bitmap. A renderer may bind its texture until disposal.
internal interface IWindowsTextureRenderer
{
    void Bind(CanvasRenderTarget target);
}

internal sealed class PlatformLightingSurface : IDisposable
{
    private readonly CanvasRenderTarget bitmap;
    private readonly IWorldRenderer renderer;
    private readonly LightingPipeline compositor;
    private readonly byte[] pixels;
    private readonly IBuffer buffer;

    public PlatformLightingSurface(PlatformCanvas canvas, int width, int height,
        Func<LightingSurfaceInfo, ILightingBackend> factory, Func<LightingSurfaceInfo, IWorldRenderer> renderFactory)
    {
        Width = width;
        Height = height;
        pixels = new byte[width * height * 4];
        buffer = pixels.AsBuffer();
        bitmap = new CanvasRenderTarget(canvas.Session.Device, width, height, 96,
            DirectXPixelFormat.B8G8R8A8UIntNormalized, CanvasAlphaMode.Premultiplied);
        var info = new LightingSurfaceInfo(width, height, LightingPixelFormat.Bgra8888);
        renderer = renderFactory?.Invoke(info);
        if (renderer is IWindowsTextureRenderer direct) direct.Bind(bitmap);
        compositor = new LightingPipeline(info, factory);
    }

    public int Width { get; }
    public int Height { get; }

    public static bool Supports(PlatformCanvas canvas, LightingViewport size) =>
        canvas.Session is { } session &&
        Math.Max(size.Width, size.Height) <= session.Device.MaximumBitmapSizeInPixels;

    public bool Matches(PlatformCanvas canvas, LightingViewport size) =>
        Width == size.Width && Height == size.Height && bitmap.Device == canvas.Session.Device;

    public FrameResult Draw(GameSceneView view, GameScene scene, SceneLighting lighting, PlatformCanvas canvas, RectF destination)
    {
        var frame = renderer is IFrameRenderer gpu
            ? gpu.Render(view, scene, lighting, destination, pixels)
            : FrameResult.Raster;
        if (frame == FrameResult.Presented)
        {
            Present(canvas, destination);
            return frame;
        }
        if (renderer != null)
        {
            if (frame != FrameResult.Composited) renderer.Draw(scene, pixels);
        }
        else
        {
            using (var session = bitmap.CreateDrawingSession())
            {
                session.Clear(Windows.UI.Color.FromArgb(0, 0, 0, 0));
                using var world = new PlatformCanvas { Session = session, CanvasSize = bitmap.Size };
                scene.Render(world, new RectF(0, 0, Width, Height));
            }

            bitmap.GetPixelBytes(buffer);
        }
        if (frame != FrameResult.Composited) compositor.Apply(pixels, lighting);
        bitmap.SetPixelBytes(buffer);
        Present(canvas, destination);
        return frame;
    }

    private void Present(PlatformCanvas canvas, RectF destination) =>
        canvas.Session.DrawImage(bitmap, new Rect(destination.X, destination.Y, destination.Width, destination.Height),
            new Rect(0, 0, Width, Height), 1, CanvasImageInterpolation.NearestNeighbor);

    public void Dispose()
    {
        renderer?.Dispose();
        compositor.Dispose();
        bitmap.Dispose();
    }
}
#endif
