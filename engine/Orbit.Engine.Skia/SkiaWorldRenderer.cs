using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Skia;
using SkiaSharp;
using IImage = Microsoft.Maui.Graphics.IImage;

namespace Orbit.Engine.Skia;

internal sealed class SkiaWorldRenderer(LightingSurfaceInfo info) : IWorldRenderer
{
    private readonly SKImageInfo format = new(info.Width, info.Height,
        info.Format == LightingPixelFormat.Bgra8888 ? SKColorType.Bgra8888 : SKColorType.Rgba8888,
        SKAlphaType.Premul);
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<IImage, SkiaImage> images = new();

    public unsafe void Draw(IDrawable scene, Span<byte> pixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pixels.Length, checked(format.RowBytes * format.Height));
        fixed (byte* address = pixels)
        {
            using var surface = SKSurface.Create(format, (IntPtr)address, format.RowBytes);
            Draw(scene, surface.Canvas);
            surface.Canvas.Flush();
        }
    }

    internal void Draw(IDrawable scene, SKCanvas target)
    {
        int save = target.Save();
        try
        {
            target.Clear(SKColors.Transparent);
            using var canvas = new WorldCanvas(this) { Canvas = target };
            scene.Draw(canvas, new RectF(0, 0, format.Width, format.Height));
        }
        finally
        {
            target.RestoreToCount(save);
        }
    }

    // Scenes can also draw on the native canvas, so keep their original assets intact.
    private sealed class WorldCanvas(SkiaWorldRenderer owner) : SkiaCanvas, ICanvas
    {
        void ICanvas.DrawImage(IImage image, float x, float y, float width, float height)
        {
            var sprite = image as SkiaImage ?? owner.images.GetValue(image, static source =>
            {
                using var stream = new MemoryStream();
                source.Save(stream, ImageFormat.Png);
                stream.Position = 0;
                return new SkiaImage(SKBitmap.Decode(stream));
            });
            DrawImage(sprite, x, y, width, height);
        }
    }

    public void Dispose()
    {
        foreach (var image in images) image.Value.Dispose();
        images.Clear();
    }
}
