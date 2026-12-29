using System.Numerics;
using Orbit.Engine;

namespace Orbit.GameObjects;

public class Sun : GameObject
{
    private readonly Microsoft.Maui.Graphics.IImage image;
    private double angle = Math.PI * 1.25;

    public Sun()
    {
        image = LoadImage("sun.png");
    }

    public DirectionalLight Light { get; } = new(Vector2.UnitX)
    {
        Color = Color.FromRgb(255, 239, 209),
        Intensity = 1.35f,
        ShadowSoftness = 0.12f
    };

    public override void Update(double millisecondsSinceLastUpdate)
    {
        angle = (angle + Math.Tau * millisecondsSinceLastUpdate / 36000) % Math.Tau;
    }

    public void Layout(RectF dimensions)
    {
        var radius = Math.Min(dimensions.Width, dimensions.Height) * 0.15f;
        var x = dimensions.Center.X + (float)Math.Cos(angle) * dimensions.Width * 0.42f;
        var y = dimensions.Center.Y + (float)Math.Sin(angle) * dimensions.Height * 0.42f;
        Bounds = new RectF(x - radius, y - radius, radius * 2, radius * 2);
    }

    public override void Render(ICanvas canvas, RectF dimensions)
    {
        canvas.DrawImage(image, Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height);
    }
}
