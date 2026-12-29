#if MACCATALYST || IOS || ANDROID || WINDOWS
using Microsoft.Maui.Graphics.Platform;
#endif

namespace Orbit.Engine;

internal sealed class SceneRenderer(GameSceneView view, IGameScene world) : IDrawable, IDisposable
{
#if MACCATALYST || IOS || ANDROID || WINDOWS
    private PlatformLightingSurface surface;
#endif
    private bool warned;
    private static readonly SceneLighting Unlit = new() { Enabled = false };

    public LightingStatus Status { get; private set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (view.RenderingSuspended) return;
        var observer = view.FrameObserver;
        var start = observer == null ? 0 : System.Diagnostics.Stopwatch.GetTimestamp();
        DrawWorld(canvas, dirtyRect);
        observer?.Invoke(System.Diagnostics.Stopwatch.GetElapsedTime(start));
    }

    private void DrawWorld(ICanvas canvas, RectF dirtyRect)
    {
        IDrawable scene = world;
        var game = world as GameScene;
        var lighting = game?.Lighting ?? Unlit;
        var logicalSize = game?.EffectiveSize;
        if (!lighting.Enabled && logicalSize is null && view.WorldRendererFactory == null)
        {
            Dispose();
            scene.Draw(canvas, dirtyRect);
            return;
        }

        // A damage rectangle may cover only part of the view.
        if (view.Width <= 0 || view.Height <= 0)
        {
            Dispose();
            Status = lighting.Enabled ? LightingStatus.Unavailable : LightingStatus.Inactive;
            scene.Draw(canvas, dirtyRect);
            return;
        }

        var viewport = LightingViewport.Fit(new SizeF((float)view.Width, (float)view.Height), logicalSize);
        var destination = viewport.Destination;
#if MACCATALYST || IOS || ANDROID || WINDOWS
        object platform = canvas;
#if ANDROID
        // MAUI wraps Android's native canvas to convert logical units to device pixels.
        if (canvas is ScalingCanvas scaled) platform = scaled.Wrapped;
#endif
        // Bound the backing bitmap to 32 MiB and limit row scratch storage.
        if ((lighting.Enabled || view.WorldRendererFactory != null) && platform is PlatformCanvas target
            && viewport.Width <= 16384 && viewport.Height <= 16384
            && viewport.Width * viewport.Height <= 8 * 1024 * 1024
            && PlatformLightingSurface.Supports(target, viewport))
        {
            if (surface == null || !surface.Matches(target, viewport))
            {
                Dispose();
                surface = new PlatformLightingSurface(target, viewport.Width, viewport.Height, view.LightingBackendFactory, view.WorldRendererFactory);
                view.Counters.Surfaces++;
            }

            var result = surface.Draw(view, world, lighting, target, destination);
            view.Counters.Record(result, viewport.Width, viewport.Height);
            // Recreate once on the next draw after a previously working device fails.
            // A fresh renderer that cannot initialise stays on CPU until the next lifecycle change.
            if (result == FrameResult.DeviceLost) Dispose();
            Status = lighting.Enabled ? LightingStatus.Active : LightingStatus.Inactive;
            return;
        }
#endif
        if (!warned && (lighting.Enabled || view.WorldRendererFactory != null))
        {
            Console.WriteLine($"Orbit surface unavailable: {canvas?.GetType().Name} {viewport.Width}x{viewport.Height}");
            warned = true;
        }
        Dispose();
        Status = lighting.Enabled ? LightingStatus.Unavailable : LightingStatus.Inactive;
        if (logicalSize is null)
        {
            scene.Draw(canvas, dirtyRect);
            return;
        }

        canvas.SaveState();
        try
        {
            canvas.ClipRectangle(destination.X, destination.Y, destination.Width, destination.Height);
            canvas.Translate(destination.X, destination.Y);
            canvas.Scale(destination.Width / viewport.Width, destination.Height / viewport.Height);
            scene.Draw(canvas, new RectF(0, 0, viewport.Width, viewport.Height));
        }
        finally
        {
            canvas.RestoreState();
        }
    }

    public void Dispose()
    {
#if MACCATALYST || IOS || ANDROID || WINDOWS
        surface?.Dispose();
        surface = null;
#endif
        Status = LightingStatus.Inactive;
    }
}
