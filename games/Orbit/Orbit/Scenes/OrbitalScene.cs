using System.Diagnostics;
using System.Numerics;
using Orbit.Engine;
using Orbit.GameObjects;

namespace Orbit.Scenes;

public abstract class OrbitalScene : GameScene, IDisposable
{
    private readonly Microsoft.Maui.Graphics.IImage stars;
    private readonly Sun sun;
    private readonly Planet planet;
    private readonly Stopwatch frames = Environment.GetEnvironmentVariable("ORBIT_FRAME_TIMING") == "1" ? new() : null;
    private readonly double[] intervals;
    private int frameCount;
    private double longestUpdate;

    protected OrbitalScene(Sun sun, Planet planet, VersionOverlay version)
    {
        if (frames != null)
        {
            intervals = new double[120];
        }
        stars = LoadImage("space.png");
        this.sun = sun;
        this.planet = planet;
        Lighting = new SceneLighting
        {
            Ambient = { Color = Color.FromRgb(148, 179, 233), Intensity = 0.35f },
            DirectionalLights = { sun.Light },
            Occluders = { planet.Occluder }
        };
        Add(sun);
        Hud.Add(version);
    }

    public Overlay Hud { get; } = new();
    public event Action HudChanged;

    public override void Update(double millisecondsSinceLastUpdate)
    {
        long start = frames == null ? 0 : Stopwatch.GetTimestamp();
        base.Update(millisecondsSinceLastUpdate);
        Hud.Update(millisecondsSinceLastUpdate);
        HudChanged?.Invoke();
        if (frames != null)
        {
            longestUpdate = Math.Max(longestUpdate, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
    }

    public override void Render(ICanvas canvas, RectF dimensions)
    {
        canvas.DrawImage(stars, 0, 0, dimensions.Width, dimensions.Height);
        sun.Layout(dimensions);
        planet.Layout(dimensions);
        sun.Light.Direction = new Vector2(
            planet.Bounds.Center.X - sun.Bounds.Center.X,
            planet.Bounds.Center.Y - sun.Bounds.Center.Y);
        base.Render(canvas, dimensions);

        if (frames == null)
        {
            return;
        }

        if (!frames.IsRunning)
        {
            frames.Start();
        }
        else
        {
            intervals[frameCount++] = frames.Elapsed.TotalMilliseconds;
            frames.Restart();
            if (frameCount == intervals.Length)
            {
                Array.Sort(intervals);
                Console.WriteLine($"Orbit {dimensions.Width}x{dimensions.Height} lighting={Lighting.Enabled} " +
                    $"mean draw interval {intervals.Average():F2} ms p95={intervals[113]:F2} ms max={intervals[^1]:F2} ms " +
                    $"maxUpdate={longestUpdate:F2} ms");
                longestUpdate = 0;
                frameCount = 0;
            }
        }
    }

    internal void ResetTiming()
    {
        frames?.Reset();
        longestUpdate = 0;
        frameCount = 0;
    }

    public void Dispose() => stars.Dispose();

    public sealed class Overlay : GameObject { }
}
