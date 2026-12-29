using Orbit.Engine;

using Platformer.GameObjects;

using IImage = Microsoft.Maui.Graphics.IImage;

namespace Platformer.GameScenes;

public class FirstScene : GameScene
{
    private readonly SettingsService settingsService;
    private readonly IImage tile;
    private static readonly Color Iron = Color.FromArgb("#272336");
    private static readonly Color Steel = Color.FromArgb("#675D7D");
    internal LightingDemo Demo { get; } = new();
    
    public FirstScene(
        PinkMan pinkMan,
        FloorTile floorTile,
        SettingsService settingsService)
    {
        this.settingsService = settingsService;
        
        LogicalSize = LightingDemo.WorldSize;
        Lighting = Demo.Lighting;
        Add(pinkMan);
        Add(floorTile);
        
        for (int i = 2; i < 12; i++)
        {
            var cherries = new Cherries(this.settingsService, i * 0.08f);
            
            Add(cherries);   
        }
        
        tile = LoadImage("purple.png");
    }

    public override void Render(ICanvas canvas, RectF dimensions)
    {
        var columns = dimensions.Width / 64;
        var rows = dimensions.Height / 64;
        
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                canvas.DrawImage(tile, x * 64, y * 64, 64, 64);
            }   
        }

        foreach (var bulb in Demo.Lighting.EmissiveRegions)
        {
            DrawLamp(canvas, bulb.Bounds);
        }

        if (this.settingsService.ShowDebug)
        {
            canvas.FontSize = 50;
            canvas.FontColor = Colors.Red;
            canvas.DrawString(
                GameObjectsSnapshot.Count.ToString(),
                dimensions,
                HorizontalAlignment.Right,
                VerticalAlignment.Top);   
        }
        
        base.Render(canvas, dimensions);
    }

    private static void DrawLamp(ICanvas canvas, RectF bulb)
    {
        float x = bulb.Center.X;
        float y = bulb.Center.Y;
        canvas.FillColor = Iron;
        canvas.FillRectangle(x - 2, 0, 4, y - 22);
        canvas.FillRectangle(x - 8, y - 24, 16, 8);
        canvas.FillRectangle(x - 16, y - 16, 32, 6);
        canvas.FillRectangle(x - 24, y - 10, 48, 6);
        canvas.FillRectangle(x - 16, y - 4, 32, 14);
        canvas.FillColor = Steel;
        canvas.FillRectangle(x - 12, y - 16, 16, 4);
        canvas.FillRectangle(x - 20, y - 10, 40, 2);
        canvas.FillColor = Colors.White;
        canvas.FillRectangle(bulb);
    }
}
