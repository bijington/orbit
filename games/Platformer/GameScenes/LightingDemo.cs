using Microsoft.Maui.Graphics;
using Orbit.Engine;

namespace Platformer.GameScenes;

internal enum LightingMode { Normal, Neon, Dim, Off }

internal sealed class LightingDemo
{
    private readonly PointLight left = new(new PointF(192, 144), 268);
    private readonly PointLight right = new(new PointF(448, 144), 268);
    private readonly EmissiveRegion leftBulb;
    private readonly EmissiveRegion rightBulb;

    public SceneLighting Lighting { get; } = new() { LogicalSize = new SizeF(640, 360) };

    public LightingDemo()
    {
        Lighting.PointLights.Add(left);
        Lighting.PointLights.Add(right);
        leftBulb = new EmissiveRegion(BulbBounds(left));
        rightBulb = new EmissiveRegion(BulbBounds(right));
        Lighting.EmissiveRegions.Add(leftBulb);
        Lighting.EmissiveRegions.Add(rightBulb);
        SetMode(LightingMode.Normal);
    }

    private static RectF BulbBounds(PointLight light) =>
        new(light.Position.X - 12, light.Position.Y - 6, 24, 12);

    public void SetMode(LightingMode mode)
    {
        Lighting.Enabled = mode != LightingMode.Off;
        var neon = mode == LightingMode.Neon;
        var dim = mode == LightingMode.Dim;
        Lighting.Ambient.Intensity = dim ? 0.025f : neon ? 0.09f : 0.28f;
        left.Color = leftBulb.Color = Color.FromArgb(neon ? "#FF3192" : "#FFAD53");
        right.Color = rightBulb.Color = Color.FromArgb(neon ? "#24ECFF" : "#73AFFF");
        left.Intensity = right.Intensity = dim ? 0.85f : 2.8f;
        leftBulb.Intensity = rightBulb.Intensity = 1.5f;
    }

    // Touch coordinates are local to the MAUI view, including its letterbox margins.
    public void MoveNearestLamp(PointF touch, SizeF view)
    {
        var size = Lighting.LogicalSize!.Value;
        var scale = Math.Min(view.Width / size.Width, view.Height / size.Height);
        if (scale <= 0) return;
        float x = (touch.X - (view.Width - size.Width * scale) / 2) / scale;
        float y = (touch.Y - (view.Height - size.Height * scale) / 2) / scale;
        if (x < 0 || x >= size.Width || y < 0 || y >= size.Height) return;

        bool moveLeft = x <= (left.Position.X + right.Position.X) / 2;
        var light = moveLeft ? left : right;
        var bulb = moveLeft ? leftBulb : rightBulb;
        float min = moveLeft ? 28 : left.Position.X + 56;
        float max = moveLeft ? right.Position.X - 56 : size.Width - 28;
        light.Position = new PointF(Math.Clamp(MathF.Round(x), min, max), light.Position.Y);
        bulb.Bounds = BulbBounds(light);
    }
}
