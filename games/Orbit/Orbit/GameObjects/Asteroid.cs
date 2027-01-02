using Orbit.Engine;

namespace Orbit.GameObjects;

public class Asteroid : GameObject
{
    private readonly IGameSceneManager gameSceneManager;
    private readonly IServiceProvider serviceProvider;
    private readonly StatisticsManager statisticsManager;
    private readonly SettingsManager settingsManager;
    Microsoft.Maui.Graphics.IImage image;
    float x;
    float y;
    Movement movement;

    public Asteroid(
        IGameSceneManager gameSceneManager,
        IServiceProvider serviceProvider,
        StatisticsManager statisticsManager,
        SettingsManager settingsManager)
    {
        image = LoadImage("asteroid.png");

        this.gameSceneManager = gameSceneManager;
        this.serviceProvider = serviceProvider;
        this.statisticsManager = statisticsManager;
        this.settingsManager = settingsManager;
    }

    public void SetMovement(Movement movement)
    {
        this.movement = movement;
        x = movement.OriginX;
        y = movement.OriginY;
    }

    public override void Update(double millisecondsSinceLastUpdate)
    {
        base.Update(millisecondsSinceLastUpdate);

        var scale = Movement.FrameScale(millisecondsSinceLastUpdate);
        x += movement.SpeedX * scale;
        y += movement.SpeedY * scale;
    }

    internal void ResolveCollision(IReadOnlyList<IGameObject> objects, HashSet<IGameObject> removed)
    {
        var scene = CurrentScene;
        foreach (var other in objects)
        {
            if (other == this || removed.Contains(other) || other is not (Ship or Planet or Pulse or Asteroid)
                || !Intersects(Bounds, other.Bounds))
            {
                continue;
            }

            removed.Add(this);
            if (other is Pulse or Asteroid) removed.Add(other);
            scene.Remove(this);
            switch (other)
            {
                case Planet planet:
                    statisticsManager.RegisterScore(-25);
                    planet.OnHit(25);
                    break;
                case Pulse pulse:
                    scene.Remove(pulse);
                    statisticsManager.RegisterScore(25);
                    break;
                case Ship:
                    gameSceneManager.GameOver();
                    break;
                case Asteroid asteroid:
                    scene.Remove(asteroid);
                    break;
            }
            return;
        }

    }

    private static bool Intersects(RectF a, RectF b)
    {
        if (a.Width <= 0 || b.Width <= 0)
        {
            return false;
        }

        var dx = a.Center.X - b.Center.X;
        var dy = a.Center.Y - b.Center.Y;
        var radius = (a.Width + b.Width) / 2;
        return dx * dx + dy * dy <= radius * radius;
    }

    internal void Layout(RectF dimensions)
    {
        var size = Math.Min(dimensions.Width, dimensions.Height) / 16;

        Bounds = new RectF(
            (x * dimensions.Width) - size,
            (y * dimensions.Height) - size,
            size * 2,
            size * 2);
    }

    public override void Render(ICanvas canvas, RectF dimensions)
    {
        base.Render(canvas, dimensions);

        Layout(dimensions);
        canvas.DrawImage(image, Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height);

        if (settingsManager.ShowDebug)
        {
            canvas.StrokeColor = Colors.OrangeRed;
            canvas.StrokeSize = 4;
            canvas.DrawEllipse(Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height);

            canvas.StrokeColor = Colors.White;
            canvas.StrokeDashPattern = new[] { 1f, 2f };
            canvas.DrawLine(
                movement.OriginX * dimensions.Width,
                movement.OriginY * dimensions.Height,
                movement.DestinationX * dimensions.Width,
                movement.DestinationY * dimensions.Height);
        }
    }

    public override void OnRemoved()
    {
        base.OnRemoved();

        var remains = this.serviceProvider.GetRequiredService<AsteroidRemains>();
        remains.SetBounds(this.Bounds);
        CurrentScene.Add(remains);
    }
}
