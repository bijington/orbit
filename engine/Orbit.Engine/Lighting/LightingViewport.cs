namespace Orbit.Engine;

internal readonly record struct LightingViewport(int Width, int Height, RectF Destination)
{
    internal bool TryMap(PointF point, out PointF world)
    {
        world = default;
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) ||
            point.X < Destination.Left || point.X >= Destination.Right ||
            point.Y < Destination.Top || point.Y >= Destination.Bottom) return false;
        world = new((point.X - Destination.X) * Width / Destination.Width,
            (point.Y - Destination.Y) * Height / Destination.Height);
        return true;
    }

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
