#if MACCATALYST || IOS || ANDROID || WINDOWS
using Microsoft.Maui.Graphics.Platform;
#endif

namespace Orbit.Engine;

internal sealed class SceneRenderer(GameSceneView view, GameScene world) : IDrawable, IDisposable
{
#if MACCATALYST || IOS || ANDROID || WINDOWS
    private PlatformLightingSurface surface;
#endif
    private static readonly SceneLighting Unlit = new() { Enabled = false };

    public LightingStatus Status { get; private set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        IDrawable scene = world;
        var lighting = world.Lighting ?? Unlit;
        if (!lighting.Enabled && lighting.LogicalSize is null && view.WorldRendererFactory == null)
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

        var viewport = LightingViewport.Fit(new SizeF((float)view.Width, (float)view.Height), lighting.LogicalSize);
        var destination = viewport.Destination;
#if MACCATALYST || IOS || ANDROID || WINDOWS
        // Bound the backing bitmap to 32 MiB and limit row scratch storage.
        if ((lighting.Enabled || view.WorldRendererFactory != null) && canvas is PlatformCanvas target
            && viewport.Width <= 16384 && viewport.Height <= 16384
            && viewport.Width * viewport.Height <= 8 * 1024 * 1024
            && PlatformLightingSurface.Supports(target, viewport))
        {
            if (surface == null || !surface.Matches(target, viewport))
            {
                Dispose();
                surface = new PlatformLightingSurface(target, viewport.Width, viewport.Height, view.LightingBackendFactory, view.WorldRendererFactory);
            }

            surface.Draw(view, world, lighting, target, destination);
            Status = lighting.Enabled ? LightingStatus.Active : LightingStatus.Inactive;
            return;
        }
#endif
        Dispose();
        Status = lighting.Enabled ? LightingStatus.Unavailable : LightingStatus.Inactive;
        if (lighting.LogicalSize is null)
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
            world.Render(canvas, new RectF(0, 0, viewport.Width, viewport.Height));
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
