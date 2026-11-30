using System.Text.Json;
using SkiaSharp;

namespace Orbit.Studio.Extraction;

internal static class ClipExport
{
    public const int FrameDurationMs = 125;
    public static IReadOnlyList<string> Directions { get; } = Array.AsReadOnly(new[] { "down", "right", "up", "left" });

    public static string Write(string parent, IReadOnlyList<SKBitmap> frames, string direction, bool loop)
    {
        if (frames.Count == 0 || !Directions.Contains(direction) ||
            frames.Any(frame => frame.Width != SpriteExtraction.CanvasSize || frame.Height != SpriteExtraction.CanvasSize))
            throw new ArgumentException("Add aligned frames and select a direction before exporting.");

        var clipId = $"walk.{direction}";
        var suffix = Guid.NewGuid().ToString("N");
        var staging = Path.Combine(parent, $".{clipId}-{suffix}");
        var destination = Path.Combine(parent, $"{clipId}-{suffix}");
        Directory.CreateDirectory(staging);
        try
        {
            var assets = new List<object>();
            var sequence = new List<object>();
            for (var index = 0; index < frames.Count; index++)
            {
                var id = FormattableString.Invariant($"{clipId}.{index:00}");
                var file = id + ".png";
                using (var output = File.Create(Path.Combine(staging, file)))
                    SpriteExtraction.WritePng(frames[index], output);
                assets.Add(new
                {
                    id, file,
                    rect = new { x = 0, y = 0, width = frames[index].Width, height = frames[index].Height },
                    anchor = new
                    {
                        x = (double)SpriteExtraction.GroundX / SpriteExtraction.CanvasSize,
                        y = (double)SpriteExtraction.GroundY / SpriteExtraction.CanvasSize
                    }
                });
                sequence.Add(new { assetId = id, durationMs = FrameDurationMs });
            }

            var manifest = new
            {
                schemaVersion = 1,
                assets,
                animations = new[] { new { id = clipId, direction, loop, frames = sequence } }
            };
            File.WriteAllText(Path.Combine(staging, "manifest.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            Directory.Move(staging, destination);
            return destination;
        }
        finally
        {
            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
        }
    }
}
