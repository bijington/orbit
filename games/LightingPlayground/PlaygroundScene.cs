using System.Numerics;
using Orbit.Engine;
using IImage = Microsoft.Maui.Graphics.IImage;

namespace LightingPlayground;

public sealed class PlaygroundScene : GameScene, IDisposable
{
    public const int Width = 640, Height = 440;
    private IImage stars, planet, sun;
    private readonly PointLight warm = new(default, 460) { Color = Color.FromArgb("#FF9047") };
    private readonly PointLight cool = new(default, 460) { Color = Color.FromArgb("#42DBFF") };
    private readonly DirectionalLight sunlight = new(Vector2.UnitX) { Color = Color.FromArgb("#FFEDD2") };
    public CircleOccluder Disk { get; } = new(default, 60);
    public bool Solar { get; private set; }
    public bool SecondLight { get => cool.Enabled; set => cool.Enabled = value; }
    public float Range { get => warm.Radius; set => warm.Radius = cool.Radius = value; }
    public float Power { get => warm.Intensity; set => warm.Intensity = cool.Intensity = sunlight.Intensity = value; }
    public float Softness { get => warm.ShadowSoftness; set => warm.ShadowSoftness = cool.ShadowSoftness = sunlight.ShadowSoftness = value; }
    public bool Shadows { get => warm.CastsShadows; set => warm.CastsShadows = cool.CastsShadows = sunlight.CastsShadows = value; }

    public PlaygroundScene()
    {
        Reset(false);
    }

    public void Reset(bool solar)
    {
        Solar = solar;
        Disk.Center = new(320, 228);
        Disk.Radius = solar ? 78 : 58;
        Disk.ShadeAsSphere = solar;
        warm.Position = new(132, 128);
        cool.Position = new(508, 128);
        SecondLight = Shadows = true;
        Power = solar ? 1.4f : 3;
        Softness = solar ? 0.12f : 0.08f;
        Range = 460;
        Lighting = new SceneLighting
        {
            LogicalSize = new SizeF(Width, Height),
            Ambient = { Intensity = solar ? 0.18f : 0.07f, Color = Color.FromArgb("#A0B6ED") },
            Occluders = { Disk }
        };
        if (solar) Lighting.DirectionalLights.Add(sunlight);
        else
        {
            Lighting.PointLights.Add(warm);
            Lighting.PointLights.Add(cool);
        }
        AimSun();
        drag = Handle.None;
    }

    internal void AimSun()
    {
        var ray = new Vector2(Disk.Center.X - warm.Position.X, Disk.Center.Y - warm.Position.Y);
        if (ray.LengthSquared() > 0.001f) sunlight.Direction = ray;
    }

    private enum Handle { None, First, Second, Blocker }
    private Handle drag;
    private PointF offset;

    public bool BeginDrag(PointF p)
    {
        static float Distance(PointF a, PointF b) => MathF.Sqrt((a.X-b.X)*(a.X-b.X) + (a.Y-b.Y)*(a.Y-b.Y));
        var first = Distance(p, warm.Position);
        var second = Solar || !SecondLight ? float.MaxValue : Distance(p, cool.Position);
        drag = first <= (Solar ? 44 : 32) && first <= second ? Handle.First :
            second <= 32 ? Handle.Second :
            Distance(p, Disk.Center) <= Disk.Radius + 8 ? Handle.Blocker : Handle.None;
        var center = drag switch { Handle.First => warm.Position, Handle.Second => cool.Position, _ => Disk.Center };
        offset = new(center.X - p.X, center.Y - p.Y);
        return drag != Handle.None;
    }

    public void Move(PointF p)
    {
        var margin = drag == Handle.Blocker ? Disk.Radius : Solar ? 38 : 18;
        PointF target = new(Math.Clamp(p.X + offset.X, margin, Width - margin),
            Math.Clamp(p.Y + offset.Y, margin, Height - margin));
        switch (drag)
        {
            case Handle.First: warm.Position = target; break;
            case Handle.Second: cool.Position = target; break;
            case Handle.Blocker: Disk.Center = target; break;
            default: return;
        }
        AimSun();
    }

    public void EndDrag() => drag = Handle.None;

    public override void Update(double millisecondsSinceLastUpdate)
    {
        if (drag != Handle.None) return;
        var angle = Math.Atan2((warm.Position.Y - 220) / 157, (warm.Position.X - 320) / 243)
            + millisecondsSinceLastUpdate * Math.Tau / 16000;
        warm.Position = new(320 + 243 * (float)Math.Cos(angle), 220 + 157 * (float)Math.Sin(angle));
        AimSun();
    }

    private static readonly Color Floor = Color.FromArgb("#A9ADC0"), Line = Color.FromArgb("#83879B"),
        Rim = Color.FromArgb("#F1F4FF"), Face = Color.FromArgb("#44485B");

    public override void Render(ICanvas canvas, RectF bounds)
    {
        var p = Disk.Center;
        var radius = Disk.Radius;
        if (Solar)
        {
            stars ??= LoadImage("space.png");
            planet ??= LoadImage("planet.png");
            sun ??= LoadImage("sun.png");
            canvas.DrawImage(stars, 0, 0, Width, Height);
            canvas.DrawImage(planet, p.X-radius, p.Y-radius, 2*radius, 2*radius);
            canvas.DrawImage(sun, warm.Position.X-42, warm.Position.Y-42, 84, 84);
            return;
        }

        canvas.FillColor = Floor;
        canvas.FillRectangle(0, 0, Width, Height);
        canvas.StrokeColor = Line;
        canvas.StrokeSize = 1;
        for (int x = 0; x <= Width; x += 40) canvas.DrawLine(x, 0, x, Height);
        for (int y = 0; y <= Height; y += 40) canvas.DrawLine(0, y, Width, y);
        canvas.StrokeColor = Rim;
        for (int x = 40; x < Width; x += 80)
            for (int y = 40; y < Height; y += 80)
            {
                canvas.DrawLine(x-3, y, x+3, y);
                canvas.DrawLine(x, y-3, x, y+3);
            }
        canvas.FillColor = Rim;
        canvas.FillCircle(p.X, p.Y, radius);
        canvas.FillColor = Face;
        canvas.FillCircle(p.X, p.Y, radius-3);
        canvas.StrokeColor = Line;
        canvas.DrawCircle(p.X, p.Y, radius-9);
        canvas.StrokeColor = Rim;
        for (int i = -1; i <= 1; i++)
            canvas.DrawLine(p.X-9, p.Y+5*i, p.X+9, p.Y+5*i);

        DrawLamp(canvas, warm);
        if (SecondLight) DrawLamp(canvas, cool);
    }

    private static void DrawLamp(ICanvas canvas, PointLight lamp)
    {
        var p = lamp.Position;
        canvas.StrokeSize = 2;
        canvas.StrokeColor = Colors.White;
        canvas.DrawCircle(p.X, p.Y, 19);
        canvas.FillColor = Face;
        canvas.FillCircle(p.X, p.Y, 16);
        canvas.FillColor = lamp.Color;
        canvas.FillCircle(p.X, p.Y, 12);
        canvas.FillColor = Colors.White;
        canvas.FillCircle(p.X, p.Y, 7);
    }

    public string Export()
    {
        static string F(float value) => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "f";
        static string Position(PointF p) => $"new PointF({F(p.X)}, {F(p.Y)})";
        static string Flag(bool value) => value ? "true" : "false";
        string Settings(DirectLight light) =>
            $"Color = Color.FromArgb(\"{light.Color.ToHex()}\"), Intensity = {F(light.Intensity)}, " +
            $"ShadowSoftness = {F(light.ShadowSoftness)}, CastsShadows = {Flag(light.CastsShadows)}";
        string Lamp(PointLight light) => $"new PointLight({Position(light.Position)}, {F(light.Radius)}) " +
            $"{{ {Settings(light)}, Enabled = {Flag(light.Enabled)} }}";
        var ray = sunlight.Direction;
        var lights = Solar
            ? $"DirectionalLights = {{ new DirectionalLight(new System.Numerics.Vector2({F(ray.X)}, {F(ray.Y)})) {{ {Settings(sunlight)} }} }}"
            : $"PointLights =\n    {{\n        {Lamp(warm)},\n        {Lamp(cool)}\n    }}";
        return $$"""
            // Inside a GameScene with Orbit.Engine and Microsoft.Maui.Graphics in scope
            Lighting = new SceneLighting
            {
                Enabled = {{Flag(Lighting.Enabled)}},
                LogicalSize = new SizeF({{Width}}, {{Height}}),
                Ambient = { Color = Color.FromArgb("{{Lighting.Ambient.Color.ToHex()}}"), Intensity = {{F(Lighting.Ambient.Intensity)}} },
                Occluders = { new CircleOccluder({{Position(Disk.Center)}}, {{F(Disk.Radius)}}) { ShadeAsSphere = {{Flag(Solar)}} } },
                {{lights}}
            };
            """;
    }

    public void Dispose()
    {
        stars?.Dispose();
        planet?.Dispose();
        sun?.Dispose();
    }
}
