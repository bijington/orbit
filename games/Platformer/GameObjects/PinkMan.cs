using Orbit.Engine;

using IImage = Microsoft.Maui.Graphics.IImage;

namespace Platformer.GameObjects;

public class PinkMan : GameObject
{
    private readonly Sprite idleSprite;
    private readonly Sprite runSprite;
    private readonly SettingsService settingsService;
    private Sprite? activeSprite;
    private float position = 0f;
    private readonly JumpMotion motion = new();
    private readonly PlayerStateManager playerStateManager;
    private readonly IImage jump;

    private const double walkSpeed = 10000d;
    private const double runSpeed = 2000d;

    private void SetSprite(Sprite? sprite)
    {
        if (sprite == activeSprite)
        {
            return;
        }

        if (activeSprite != null)
        {
            activeSprite.Stop();
            Remove(activeSprite);
        }

        activeSprite = sprite;
        if (sprite != null)
        {
            Add(sprite);
            sprite.Start();
        }
    }

    public PinkMan(
        PlayerStateManager playerStateManager,
        SettingsService settingsService)
    {
        this.playerStateManager = playerStateManager;
        this.settingsService = settingsService;
        
        idleSprite = new Sprite(
            images: 
            [
                LoadImage("pink_man_idle_1.png"),
                LoadImage("pink_man_idle_2.png"),
                LoadImage("pink_man_idle_3.png"),
                LoadImage("pink_man_idle_4.png"),
                LoadImage("pink_man_idle_5.png"),
                LoadImage("pink_man_idle_6.png"),
                LoadImage("pink_man_idle_7.png"),
                LoadImage("pink_man_idle_8.png"),
                LoadImage("pink_man_idle_9.png"),
                LoadImage("pink_man_idle_10.png"),
                LoadImage("pink_man_idle_11.png")
            ],
            imageDisplayDuration: 50,
            autoStart: false);
        
        runSprite = new Sprite(
            images: 
            [
                LoadImage("pink_man_run_1.png"),
                LoadImage("pink_man_run_2.png"),
                LoadImage("pink_man_run_3.png"),
                LoadImage("pink_man_run_4.png"),
                LoadImage("pink_man_run_5.png"),
                LoadImage("pink_man_run_6.png"),
                LoadImage("pink_man_run_7.png"),
                LoadImage("pink_man_run_8.png"),
                LoadImage("pink_man_run_9.png"),
                LoadImage("pink_man_run_10.png"),
                LoadImage("pink_man_run_11.png"),
                LoadImage("pink_man_run_12.png")
            ],
            imageDisplayDuration: 50,
            autoStart: false);

        jump = LoadImage("pink_man_jump.png");
        
        SetSprite(idleSprite);

        this.Bounds = new RectF(0, 0, 64, 64);
    }

    public override void Render(ICanvas canvas, RectF dimensions)
    {
        this.Bounds = new RectF(position * dimensions.Width, FloorTile.Top(dimensions) - 64 - motion.Height * dimensions.Height, 64, 64);
        
        idleSprite.Bounds = this.Bounds;
        runSprite.Bounds = this.Bounds;

        if (motion.IsAirborne)
        {
            canvas.DrawImage(jump, this.Bounds.X, this.Bounds.Y, this.Bounds.Width, this.Bounds.Height);
        }

        if (this.settingsService.ShowDebug)
        {
            canvas.StrokeColor = Colors.Red;
            canvas.StrokeSize = 1;
            canvas.DrawRectangle(this.Bounds);
        }

        base.Render(canvas, dimensions);
    }

    public override void Update(double millisecondsSinceLastUpdate)
    {
        base.Update(millisecondsSinceLastUpdate);

        if (CurrentScene is not { } scene) return;
        var collisions = scene.GameObjectsSnapshot.OfType<Cherries>().Where(x => x.Bounds.IntersectsWith(this.Bounds)).ToList();

        foreach (var collision in collisions)
        {
            collision.Collide();
        }

        var input = playerStateManager.State;
        motion.Update(input.HasFlag(CharacterState.Jumping), millisecondsSinceLastUpdate);
        var moving = (input & (CharacterState.MovingRight | CharacterState.MovingLeft)) != 0;
        SetSprite(motion.IsAirborne ? null : (moving ? runSprite : idleSprite));

        var divisor = input.HasFlag(CharacterState.Running) ? runSpeed : walkSpeed;
        if (input.HasFlag(CharacterState.MovingRight))
        {
            position = Math.Clamp(position + (float)(millisecondsSinceLastUpdate / divisor), 0, 1);
        }
        else if (input.HasFlag(CharacterState.MovingLeft))
        {
            position = Math.Clamp(position - (float)(millisecondsSinceLastUpdate / divisor), 0, 1);
        }
    }
}
