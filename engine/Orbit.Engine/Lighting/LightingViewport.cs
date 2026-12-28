namespace Orbit.Engine;

internal readonly record struct LightingViewport(int Width, int Height, RectF Destination)
{
    public static LightingViewport Fit(SizeF view, SizeF? logical)
    {
        var size = logical ?? new SizeF(MathF.Ceiling(view.Width), MathF.Ceiling(view.Height));
        var scale = Math.Min(view.Width / size.Width, view.Height / size.Height);
        var w = size.Width * scale;
        var h = size.Height * scale;
        return new((int)size.Width, (int)size.Height,
            new RectF((view.Width - w) / 2, (view.Height - h) / 2, w, h));
    }
}
