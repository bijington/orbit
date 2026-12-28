#if MACCATALYST
using CoreGraphics;
using Microsoft.Maui.Graphics.Platform;
using UIKit;

namespace Orbit.Engine;

internal sealed class CatalystLightingSurface : IDisposable
{
    private readonly CGBitmapContext context;
    private readonly byte[] pixels;
    private readonly LightingCompositor compositor;

    public CatalystLightingSurface(int width, int height)
    {
        Width = width;
        Height = height;
        pixels = GC.AllocateArray<byte>(checked(width * height * 4), pinned: true);
        compositor = new LightingCompositor(width);
        using var colorSpace = CGColorSpace.CreateSrgb();
        context = new CGBitmapContext(pixels, width, height, 8, width * 4, colorSpace,
            CGImageAlphaInfo.PremultipliedLast);
        context.TranslateCTM(0, height);
        context.ScaleCTM(1, -1);
        context.InterpolationQuality = CGInterpolationQuality.None;
    }

    public int Width { get; }
    public int Height { get; }

    public void Draw(GameScene scene, SceneLighting lighting, CGContext target, RectF destination)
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

    public void Dispose() => context.Dispose();
}
#endif
