#if MACCATALYST || IOS
using CoreGraphics;
using Microsoft.Maui.Graphics.Platform;
using UIKit;

namespace Orbit.Engine;

internal sealed class PlatformLightingSurface : IDisposable
{
    private readonly CGBitmapContext context;
    private readonly byte[] pixels;
    private readonly IWorldRenderer renderer;
    private readonly LightingPipeline compositor;

    public PlatformLightingSurface(PlatformCanvas canvas, int width, int height,
        Func<LightingSurfaceInfo, ILightingBackend> factory, Func<LightingSurfaceInfo, IWorldRenderer> renderFactory)
    {
        Width = width;
        Height = height;
        pixels = GC.AllocateArray<byte>(checked(width * height * 4), pinned: true);
        using var colorSpace = CGColorSpace.CreateSrgb();
        context = new CGBitmapContext(pixels, width, height, 8, width * 4, colorSpace,
            CGImageAlphaInfo.PremultipliedLast);
        context.TranslateCTM(0, height);
        context.ScaleCTM(1, -1);
        context.InterpolationQuality = CGInterpolationQuality.None;
        var info = new LightingSurfaceInfo(width, height, LightingPixelFormat.Rgba8888);
        renderer = renderFactory?.Invoke(info);
        compositor = new LightingPipeline(info, factory);
    }

    public int Width { get; }
    public int Height { get; }

    public static bool Supports(PlatformCanvas canvas, LightingViewport size) =>
        canvas.Context != null;

    public bool Matches(PlatformCanvas canvas, LightingViewport size) =>
        Width == size.Width && Height == size.Height;

    public void Draw(GameScene scene, SceneLighting lighting, PlatformCanvas canvas, RectF destination)
    {
        var target = canvas.Context;
        if (renderer != null)
        {
            renderer.Draw(scene, pixels);
        }
        else
        {
            context.SaveState();
            UIGraphics.PushContext(context);
            try
            {
                context.ClearRect(new CGRect(0, 0, Width, Height));
                using var colorSpace = CGColorSpace.CreateSrgb();
                using var world = new PlatformCanvas(() => colorSpace) { Context = context };
                scene.Render(world, new RectF(0, 0, Width, Height));
            }
            finally
            {
                UIGraphics.PopContext();
                context.RestoreState();
            }

            context.Flush();
        }
        compositor.Apply(pixels, lighting);
        using var image = context.ToImage();
        target.SaveState();
        try
        {
            target.InterpolationQuality = CGInterpolationQuality.None;
            target.TranslateCTM(destination.X, destination.Bottom);
            target.ScaleCTM(1, -1);
            target.DrawImage(new CGRect(0, 0, destination.Width, destination.Height), image);
        }
        finally
        {
            target.RestoreState();
        }
    }

    public void Dispose()
    {
        renderer?.Dispose();
        compositor.Dispose();
        context.Dispose();
    }
}
#endif
