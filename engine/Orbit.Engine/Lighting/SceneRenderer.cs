namespace Orbit.Engine;

internal sealed class SceneRenderer(GameSceneView view, IGameScene scene) : IDrawable, IDisposable
{
#if MACCATALYST
    private CatalystLightingSurface surface;
#endif
    public LightingStatus Status { get; private set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (scene is not GameScene { Lighting: { } lighting } world ||
            (!lighting.Enabled && lighting.LogicalSize is null))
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
#if MACCATALYST
        // Bound the backing bitmap to 32 MiB and limit row scratch storage.
        if (lighting.Enabled && canvas is Microsoft.Maui.Graphics.Platform.PlatformCanvas { Context: { } target }
            && viewport.Width <= 16384 && viewport.Height <= 16384
            && viewport.Width * viewport.Height <= 8 * 1024 * 1024)
        {
            if (surface == null || surface.Width != viewport.Width || surface.Height != viewport.Height)
            {
                Dispose();
                surface = new CatalystLightingSurface(viewport.Width, viewport.Height);
            }

            surface.Draw(world, lighting, target, destination);
            Status = LightingStatus.Active;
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
#if MACCATALYST
        surface?.Dispose();
        surface = null;
#endif
        Status = LightingStatus.Inactive;
    }
}
