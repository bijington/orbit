#if MACCATALYST || IOS
using CoreGraphics;
using Microsoft.Maui.Graphics.Platform;
using UIKit;

namespace Orbit.Engine;

internal sealed class PlatformLightingSurface : IDisposable
{
    private readonly CGBitmapContext context;
    private readonly byte[] pixels;
    private readonly LightingCompositor compositor;
    private readonly string mode = Environment.GetEnvironmentVariable("ORBIT_LIGHTING");
    private MetalLighting metal;
    private bool metalFailed;

    public PlatformLightingSurface(PlatformCanvas canvas, int width, int height)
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

    public static bool Supports(PlatformCanvas canvas, LightingViewport size) =>
        canvas.Context != null;

    public bool Matches(PlatformCanvas canvas, LightingViewport size) =>
        Width == size.Width && Height == size.Height;

    public void Draw(GameScene scene, SceneLighting lighting, PlatformCanvas canvas, RectF destination)
    {
        var target = canvas.Context;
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
        Composite(lighting);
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

    private void Composite(SceneLighting lighting)
    {
        if (!metalFailed && (mode is "metal" or "compare"))
        {
            try
            {
                if (metal == null)
                {
                    metal = new MetalLighting(pixels.Length);
                    Console.WriteLine($"Orbit Metal initialized {Width}x{Height}");
                    if (mode == "compare" && pixels.Length <= 4 * 1024 * 1024)
                    {
                        LightingComparison.Run(pixels, Width, lighting, compositor, metal);
                    }
                }
                if (metal.TryApply(pixels, Width, lighting))
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                metalFailed = true;
                Console.WriteLine($"Orbit Metal unavailable, using CPU: {ex.Message}");
            }
        }
        compositor.Apply(pixels, lighting);
    }

    public void Dispose()
    {
        metal?.Dispose();
        context.Dispose();
    }
}
#endif
