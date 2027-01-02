using Orbit.Skia;
using SkiaSharp;

namespace Orbit.Engine.Skia;

internal sealed partial class GpuRenderer(LightingSurfaceInfo info) : IFrameRenderer
{
    private readonly SkiaWorldRenderer raster = new(info);
    private readonly SKImageInfo format = new(info.Width, info.Height,
        info.Format == LightingPixelFormat.Bgra8888 ? SKColorType.Bgra8888 : SKColorType.Rgba8888,
        SKAlphaType.Premul);
    private GRContext context;
    private SKSurface world;
    private SkiaLightingBackend shader;
    private bool disabled;
    private bool drawingScene;
    private FrameResult? lastGpuPath;

    public FrameResult Render(GameSceneView view, IDrawable scene, SceneLighting lighting,
        RectF destination, Span<byte> pixels)
    {
        if (disabled || view.LightingBackendFactory != null) return FrameResult.Fallback;
        drawingScene = false;
        try
        {
            var result = RenderFrame(view, scene, lighting, destination, pixels);
            if (result != FrameResult.Fallback && result != lastGpuPath)
            {
                Console.WriteLine($"Orbit Skia GPU {context.Backend} {format.Width}x{format.Height} {result}");
                lastGpuPath = result;
            }
            return result;
        }
        catch (Exception error) when (!drawingScene)
        {
            disabled = true;
            Console.WriteLine($"Orbit Skia GPU unavailable, using CPU: {error.Message}");
            Release();
            return lastGpuPath.HasValue ? FrameResult.DeviceLost : FrameResult.Fallback;
        }
    }

    private void Initialize()
    {
        if (context == null) throw new InvalidOperationException("No Skia GPU context");
        world = SKSurface.Create(context, false, format)
            ?? throw new InvalidOperationException("Cannot allocate world texture");
        shader = new SkiaLightingBackend(info, context);
    }

    private void DrawFrame(IDrawable scene, bool lit, SKCanvas target)
    {
        drawingScene = true;
        raster.Draw(scene, lit ? world.Canvas : target);
        drawingScene = false;
        if (!lit) return;
        using var image = world.Snapshot();
        if (!shader.Draw(image, target)) throw new InvalidOperationException("SkSL draw failed");
    }

    public void Draw(IDrawable scene, Span<byte> pixels) => raster.Draw(scene, pixels);

    private void ReleaseResources()
    {
        shader?.Dispose();
        world?.Dispose();
        context?.Dispose();
        context = null;
    }

    public void Dispose()
    {
        if (!disabled) Release();
        raster.Dispose();
    }
}
