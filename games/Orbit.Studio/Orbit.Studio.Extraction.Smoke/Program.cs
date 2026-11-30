using System.Security.Cryptography;
using System.Text.Json;
using Orbit.Studio.Extraction;
using SkiaSharp;

using var synthetic = new SKBitmap(10, 10, SKColorType.Rgba8888, SKAlphaType.Unpremul);
synthetic.Erase(SKColors.White);
var softEdge = new SKColor(225, 225, 225, 180);
synthetic.SetPixel(3, 2, softEdge);
for (var y = 3; y <= 7; y++)
{
    for (var x = 3; x <= 7; x++)
        synthetic.SetPixel(x, y, x is 3 or 7 || y is 3 or 7 ? SKColors.Black : SKColors.White);
}
var bounds = new Crop(2, 2, 7, 7);
using var raw = SpriteExtraction.Extract(synthetic, bounds, SKColors.White, 0, 0);
using var crop = new ExtractionFrame(SpriteExtraction.Extract(synthetic, bounds, SKColors.White, 20, 20), 3, 6);
Require(raw.GetPixel(1, 0) == softEdge, "Raw crop coordinates or original alpha changed.");
Require(crop.Pixels.GetPixel(0, 0).Alpha == 0, "Edge-connected paper survived.");
Require(crop.Pixels.GetPixel(1, 0).Alpha == 90, "Feather did not multiply existing alpha.");
Require(crop.Pixels.GetPixel(3, 3) == SKColors.White, "Enclosed pale interior was removed.");
Require(synthetic.GetPixel(2, 2) == SKColors.White, "Source bitmap changed.");
Require(!new Crop(8, 8, 3, 3).Fits(10, 10), "Out-of-bounds crop accepted.");
try
{
    using var invalid = SpriteExtraction.Extract(synthetic, new Crop(8, 8, 3, 3), SKColors.White, 20, 20);
    throw new InvalidOperationException("Extractor accepted an out-of-bounds crop.");
}
catch (ArgumentOutOfRangeException)
{
}
using var aligned = SpriteExtraction.Align(crop);
using var shiftedCrop = new ExtractionFrame(
    SpriteExtraction.Extract(synthetic, new Crop(1, 1, 8, 8), SKColors.White, 20, 20), 4, 7);
using var shifted = SpriteExtraction.Align(shiftedCrop);
var anchorX = SpriteExtraction.GroundX;
var anchorY = SpriteExtraction.GroundY;
Require(aligned.GetPixel(anchorX, anchorY - 3) == SKColors.White &&
        shifted.GetPixel(anchorX, anchorY - 3) == SKColors.White, "Crop offset moved the aligned interior.");
using var png = new MemoryStream();
SpriteExtraction.WritePng(aligned, png);
png.Position = 0;
using var decoded = SpriteExtraction.Import(png);
Require(decoded.GetPixel(anchorX - 2, anchorY - 6) == new SKColor(225, 225, 225, 90),
    "PNG round trip changed straight RGBA.");
Console.WriteLine("Synthetic crop, edge mask, alignment and PNG round-trip passed.");

if (args.Length == 2)
    VerifyBailey(args[0], args[1]);

static void VerifyBailey(string sourcePath, string outputPath)
{
    var before = SHA256.HashData(File.ReadAllBytes(sourcePath));
    using var input = File.OpenRead(sourcePath);
    using var source = SpriteExtraction.Import(input);
    Require(source.Width == 1536 && source.Height == 1024, "Unexpected Bailey sheet dimensions.");
    Require(Convert.ToHexStringLower(before) == "90716cf9bd9c1f10a957e70013d5c82f049f6298942fda7df3308df36b7cc66c",
        "Unexpected Bailey source hash.");

    int[] edges = [164, 218, 272, 325, 378, 432, 491];
    int[] footX = [192, 252, 304, 359, 408, 467];
    int[] footY = [421, 422, 422, 422, 421, 421];
    const int top = 326;
    const int bottom = 426;
    var frames = new List<SKBitmap>();
    try
    {
        for (var i = 0; i < footX.Length; i++)
        {
            var rect = new Crop(edges[i], top, edges[i + 1] - edges[i], bottom - top);
            using var frame = new ExtractionFrame(
                SpriteExtraction.Extract(source, rect, SKColors.White, 32, 32),
                footX[i] - rect.X, footY[i] - rect.Y);
            var pixels = frame.Pixels.Pixels;
            Require(pixels.Any(p => p.Alpha == 0) && pixels.Any(p => p.Alpha >= 240),
                $"Bailey frame {i} lacks either transparent or near-opaque pixels.");
            frames.Add(SpriteExtraction.Align(frame));
        }

        var output = ClipExport.Write(outputPath, frames, "down", loop: true);
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "manifest.json")));
        var assets = manifest.RootElement.GetProperty("assets");
        var clip = manifest.RootElement.GetProperty("animations")[0];
        var sequence = clip.GetProperty("frames");
        Require(manifest.RootElement.GetProperty("schemaVersion").GetInt32() == 1 &&
                clip.GetProperty("loop").GetBoolean() && clip.GetProperty("direction").GetString() == "down" &&
                assets.GetArrayLength() == frames.Count && sequence.GetArrayLength() == frames.Count,
            "Bailey manifest does not describe the exported walk.");
        var ids = new HashSet<string>();
        for (var i = 0; i < frames.Count; i++)
        {
            var asset = assets[i];
            var name = asset.GetProperty("file").GetString()!;
            var id = asset.GetProperty("id").GetString()!;
            var rect = asset.GetProperty("rect");
            var anchor = asset.GetProperty("anchor");
            Require(rect.GetProperty("x").GetInt32() == 0 && rect.GetProperty("y").GetInt32() == 0 &&
                    rect.GetProperty("width").GetInt32() == 256 && rect.GetProperty("height").GetInt32() == 256 &&
                    anchor.GetProperty("x").GetDouble() == 128d / 256 &&
                    anchor.GetProperty("y").GetDouble() == 218d / 256, "Unexpected manifest rectangle or anchor.");
            Require(name == Path.GetFileName(name) && ids.Add(id) &&
                    id == sequence[i].GetProperty("assetId").GetString() &&
                    sequence[i].GetProperty("durationMs").GetInt32() == 125,
                "Bailey manifest frame reference or duration is invalid.");
            using var file = File.OpenRead(Path.Combine(output, name));
            using var frame = SpriteExtraction.Import(file);
            Require(frame.Width == 256 && frame.Height == 256 &&
                    frame.Pixels.SequenceEqual(frames[i].Pixels), "Exported frame differs from the preview pixels.");
        }
        Require(before.SequenceEqual(SHA256.HashData(File.ReadAllBytes(sourcePath))), "Source file changed.");
        Console.WriteLine($"Bailey six-frame export passed. {output}");
    }
    finally
    {
        foreach (var frame in frames)
            frame.Dispose();
    }
}

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
