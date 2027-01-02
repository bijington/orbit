using Orbit.Engine;

using IImage = Microsoft.Maui.Graphics.IImage;

namespace Platformer.GameObjects;

public class FloorTile : GameObject
{
    private const int TileSize = 64;
    private readonly IImage image;

    internal static float Top(RectF dimensions) => dimensions.Height - TileSize;

    public FloorTile()
    {
        image = LoadImage("floor.png");
    }

    public override void Render(ICanvas canvas, RectF dimensions)
    {
        Bounds = new RectF(0, Top(dimensions), dimensions.Width, TileSize);
        
        var columns = Math.Ceiling(dimensions.Width / TileSize);
        
        for (int i = 0; i < columns; i++)
        {
            canvas.DrawImage(image, i * TileSize, Bounds.Top, TileSize, TileSize);
        }

        base.Render(canvas, dimensions);
    }
}