using Orbit.Engine;

namespace Orbit.GameObjects;

public class Planet : GameObject
{
    Microsoft.Maui.Graphics.IImage image;
    float angle = 0;
    const float rotationIncrement = -0.25f;
    private readonly IGameSceneManager gameSceneManager;
    private readonly IVibration vibration;
    private readonly SettingsManager settingsManager;

    public float HealthPoints { get; private set; } = 100;

    public float MaxHealthPoints { get; private set; } = 100;

    public Planet(
        IGameSceneManager gameSceneManager,
        IVibration vibration,
        SettingsManager settingsManager)
    {
        image = LoadImage("planet.png");
        this.gameSceneManager = gameSceneManager;
        this.vibration = vibration;
        this.settingsManager = settingsManager;
    }

    public CircleOccluder Occluder { get; } = new(default, 1) { ShadeAsSphere = true };

    public void Layout(RectF dimensions)
    {
        var size = Math.Min(dimensions.Width, dimensions.Height) / 6;

        Bounds = new RectF(
            dimensions.Center.X - size,
            dimensions.Center.Y - size,
            size * 2,
            size * 2);

        Occluder.Center = Bounds.Center;
        Occluder.Radius = size;
    }

    public override void Render(ICanvas canvas, RectF dimensions)
    {
        canvas.Rotate(angle, dimensions.Center.X, dimensions.Center.Y);
        canvas.DrawImage(image, Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height);

        if (settingsManager.ShowDebug)
        {
            canvas.StrokeColor = Colors.OrangeRed;
            canvas.StrokeSize = 4;
            canvas.DrawEllipse(Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height);
        }
    }

    public override void Update(double millisecondsSinceLastUpdate)
    {
        base.Update(millisecondsSinceLastUpdate);

        angle += rotationIncrement * Movement.FrameScale(millisecondsSinceLastUpdate);
    }

    public void OnHit(int damage)
    {
        HealthPoints = Math.Max(HealthPoints - damage, 0);

        if (vibration.IsSupported)
        {
            vibration.Vibrate();
        }

        if (HealthPoints == 0)
        {
            gameSceneManager.GameOver();
        }
    }
}
