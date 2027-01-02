#if MACCATALYST || IOS
using CoreAnimation;
using CoreGraphics;
using Metal;
using SkiaSharp;
using UIKit;

namespace Orbit.Engine.Skia;

internal sealed partial class GpuRenderer
{
    private CAMetalLayer layer;
    private IMTLCommandQueue queue;
    private GRMtlBackendContext metal;

    private FrameResult RenderFrame(GameSceneView view, IDrawable scene, SceneLighting lighting,
        RectF destination, Span<byte> pixels)
    {
        if (view.Handler?.PlatformView is not UIView host) return FrameResult.Fallback;
        if (context == null)
        {
            var device = MTLDevice.SystemDefault ?? throw new InvalidOperationException("No Metal device");
            queue = device.CreateCommandQueue() ?? throw new InvalidOperationException("No Metal queue");
            metal = new GRMtlBackendContext { Device = device, Queue = queue };
            context = GRContext.CreateMetal(metal);
            Initialize();
            layer = new CAMetalLayer
            {
                Device = device, PixelFormat = MTLPixelFormat.BGRA8Unorm, FramebufferOnly = false,
                Opaque = false, MagnificationFilter = CALayer.FilterNearest
            };
        }
        if (lighting.Enabled && !shader.Pack(lighting))
        {
            layer.RemoveFromSuperLayer();
            return FrameResult.Fallback;
        }

        CATransaction.Begin();
        try
        {
            CATransaction.DisableActions = true;
            if (layer.SuperLayer != host.Layer) host.Layer.AddSublayer(layer);
            var frame = new CGRect(destination.X, destination.Y, destination.Width, destination.Height);
            if (layer.Frame != frame) layer.Frame = frame;
            var size = new CGSize(format.Width, format.Height);
            if (layer.DrawableSize != size) layer.DrawableSize = size;
        }
        finally
        {
            CATransaction.Commit();
        }

        using var drawable = layer.NextDrawable();
        if (drawable == null)
        {
            layer.RemoveFromSuperLayer();
            return FrameResult.Fallback;
        }
        using var texture = drawable.Texture;
        using var target = new GRBackendRenderTarget(format.Width, format.Height, new GRMtlTextureInfo(texture.Handle));
        using var output = SKSurface.Create(context, target, GRSurfaceOrigin.TopLeft, SKColorType.Bgra8888)
            ?? throw new InvalidOperationException("No Metal render target");
        DrawFrame(scene, lighting.Enabled, output.Canvas);
        output.Flush();
        context.Submit(false);
        using var commands = queue.CommandBuffer();
        commands.PresentDrawable(drawable);
        commands.Commit();
        return FrameResult.Presented;
    }

    private void Release()
    {
        layer?.RemoveFromSuperLayer();
        ReleaseResources();
        layer?.Dispose();
        metal?.Dispose();
        queue?.Dispose();
    }
}
#endif
