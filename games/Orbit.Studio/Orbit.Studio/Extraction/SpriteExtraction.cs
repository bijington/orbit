using SkiaSharp;

namespace Orbit.Studio.Extraction;

internal readonly record struct Crop(int X, int Y, int Width, int Height)
{
    public bool Fits(int width, int height) =>
        X >= 0 && Y >= 0 && Width > 0 && Height > 0 &&
        X <= width - Width && Y <= height - Height;
}

internal sealed record ExtractionFrame(SKBitmap Pixels, int AnchorX, int AnchorY) : IDisposable
{
    public void Dispose() => Pixels.Dispose();
}

internal static class SpriteExtraction
{
    public const int CanvasSize = 256;
    public const int GroundX = 128;
    public const int GroundY = 218;

    public static SKBitmap Import(Stream png)
    {
        using var codec = SKCodec.Create(png);
        if (codec is null || codec.EncodedFormat != SKEncodedImageFormat.Png)
            throw new InvalidDataException("Select a readable PNG image.");
        if ((long)codec.Info.Width * codec.Info.Height > 16_000_000)
            throw new InvalidDataException("The PNG exceeds the 16 megapixel import limit.");

        using var srgb = SKColorSpace.CreateSrgb();
        var bitmap = new SKBitmap(new SKImageInfo(codec.Info.Width, codec.Info.Height,
            SKColorType.Rgba8888, SKAlphaType.Unpremul, srgb));
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) == SKCodecResult.Success)
            return bitmap;

        bitmap.Dispose();
        throw new InvalidDataException("The PNG could not be decoded.");
    }

    public static SKBitmap Extract(SKBitmap source, Crop crop, SKColor paper, int tolerance, int feather)
    {
        if (!crop.Fits(source.Width, source.Height))
            throw new ArgumentOutOfRangeException(nameof(crop), "Enter a positive crop inside the source image.");
        if (tolerance is < 0 or > 255 || feather is < 0 or > 255)
            throw new ArgumentException("Tolerance and feather must be between 0 and 255.");

        using var region = new SKBitmap();
        if (!source.ExtractSubset(region, new SKRectI(crop.X, crop.Y, crop.X + crop.Width, crop.Y + crop.Height)))
            throw new InvalidOperationException("Could not read the requested crop.");
        var pixels = region.Pixels;
        if (tolerance > 0 || feather > 0)
            MaskBackground(pixels, crop.Width, crop.Height, paper, tolerance, feather);

        var result = new SKBitmap(region.Info);
        result.Pixels = pixels;
        return result;
    }

    private static void MaskBackground(SKColor[] pixels, int width, int height, SKColor paper, int tolerance, int feather)
    {
        var visited = new bool[pixels.Length];
        var pending = new Queue<int>();

        void Visit(int index)
        {
            if (visited[index])
                return;
            visited[index] = true;
            var pixel = pixels[index];
            var distance = Math.Max(Math.Abs(pixel.Red - paper.Red),
                Math.Max(Math.Abs(pixel.Green - paper.Green), Math.Abs(pixel.Blue - paper.Blue)));
            if (pixel.Alpha == 0 || distance <= tolerance)
            {
                pixels[index] = pixel.WithAlpha(0);
                pending.Enqueue(index);
            }
            else if (distance < tolerance + feather)
            {
                // Feather the boundary without using partially matched colors as a flood-fill bridge.
                pixels[index] = pixel.WithAlpha((byte)(pixel.Alpha * (distance - tolerance) / feather));
            }
        }

        for (var x = 0; x < width; x++)
        {
            Visit(x);
            Visit((height - 1) * width + x);
        }
        for (var y = 0; y < height; y++)
        {
            Visit(y * width);
            Visit(y * width + width - 1);
        }
        while (pending.TryDequeue(out var index))
        {
            var x = index % width;
            if (x > 0) Visit(index - 1);
            if (x < width - 1) Visit(index + 1);
            if (index >= width) Visit(index - width);
            if (index < pixels.Length - width) Visit(index + width);
        }
    }

    public static SKBitmap Align(ExtractionFrame frame)
    {
        var offsetX = GroundX - frame.AnchorX;
        var offsetY = GroundY - frame.AnchorY;
        if (frame.AnchorX < 0 || frame.AnchorX > frame.Pixels.Width ||
            frame.AnchorY < 0 || frame.AnchorY > frame.Pixels.Height ||
            !new Crop(offsetX, offsetY, frame.Pixels.Width, frame.Pixels.Height).Fits(CanvasSize, CanvasSize))
            throw new ArgumentException("The crop and its ground anchor must fit on the 256 × 256 frame.");

        var aligned = new SKBitmap(frame.Pixels.Info.WithSize(CanvasSize, CanvasSize));
        var pixels = new SKColor[CanvasSize * CanvasSize];
        var source = frame.Pixels.Pixels;
        for (var y = 0; y < frame.Pixels.Height; y++)
        {
            Array.Copy(source, y * frame.Pixels.Width,
                pixels, (offsetY + y) * CanvasSize + offsetX, frame.Pixels.Width);
        }
        aligned.Pixels = pixels;
        return aligned;
    }

    public static void WritePng(SKBitmap bitmap, Stream output)
    {
        if (!bitmap.Encode(output, SKEncodedImageFormat.Png, 100))
            throw new IOException("Could not encode the sprite PNG.");
    }
}
