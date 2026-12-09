using System.Security.Cryptography;
using System.Text.Json;
using Orbit.Studio.Extraction;
using SkiaSharp;

var dragStart = Crop.ToSourcePoint(40, 30, scrollX: 42, scrollY: 133, zoom: 0.5);
var dragEnd = Crop.ToSourcePoint(67, 80, scrollX: 42, scrollY: 133, zoom: 0.5);
Require(Crop.FromDrag(dragEnd.X, dragEnd.Y, dragStart.X, dragStart.Y, 1536, 1024) == new Crop(164, 326, 54, 100),
    "A reversed drag on a panned, zoomed sheet did not select the expected Bailey crop.");
Require(Crop.FromDrag(8.2, 4.3, 12, -2, 10, 10) == new Crop(8, 0, 2, 5),
    "Drag bounds did not clamp to the image and round out to whole pixels.");
Require(Crop.FromDrag(2.5, 3.5, 2.5, 3.5, 10, 10) is null,
    "Clicking without dragging should leave the current crop unchanged.");

var movableCrop = new Crop(164, 326, 54, 100);
var grab = Crop.ToSourcePoint(50, 40, scrollX: 42, scrollY: 133, zoom: 0.5);
var drop = Crop.ToSourcePoint(77, 41, scrollX: 42, scrollY: 133, zoom: 0.5);
Require(movableCrop.Contains(grab.X, grab.Y) && !movableCrop.Contains(218, 326),
    "The existing crop hit test should use half-open pixel bounds.");
Require(movableCrop.MoveBy(drop.X - grab.X, drop.Y - grab.Y, 1536, 1024) == new Crop(218, 328, 54, 100),
    "Moving a crop on a panned, zoomed sheet should preserve its size and grab offset.");
Require(movableCrop.MoveBy(-1000, 1000, 1536, 1024) == new Crop(0, 924, 54, 100),
    "Moving a crop past an image edge should clamp it without resizing.");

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
using var edited = SpriteExtraction.Align(crop with { AnchorX = 2, AnchorY = 5 });
using var restored = SpriteExtraction.Align(crop);
Require(edited.GetPixel(anchorX - 1, anchorY - 5) == new SKColor(225, 225, 225, 90),
    "Editing the anchor did not move the soft edge by exactly one pixel in each direction.");
Require(restored.Pixels.SequenceEqual(aligned.Pixels), "Applying a new anchor changed the retained crop.");
using var overlay = SpriteExtraction.Overlay([aligned, edited]);
using var reversedOverlay = SpriteExtraction.Overlay([edited, aligned]);
Require(overlay.GetPixel(anchorX - 2, anchorY - 6) == new SKColor(225, 225, 225, 45),
    "An edge present in only one frame should be shown at half its original alpha.");
Require(overlay.GetPixel(anchorX + 1, anchorY - 2) == SKColors.White,
    "An opaque highlight shared by both frames should stay opaque.");
Require(overlay.Pixels.SequenceEqual(reversedOverlay.Pixels), "Reordering frames changed their overlay.");
using var png = new MemoryStream();
SpriteExtraction.WritePng(aligned, png);
png.Position = 0;
using var decoded = SpriteExtraction.Import(png);
Require(decoded.GetPixel(anchorX - 2, anchorY - 6) == new SKColor(225, 225, 225, 90),
    "PNG round trip changed straight RGBA.");
Console.WriteLine("Crop drag mapping, edge mask, alignment, overlay, and PNG round-trip passed.");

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
    int[] bodyCenterX = [192, 248, 300, 354, 406, 462];
    int[] groundY = [421, 422, 422, 422, 421, 421];
    const int top = 326;
    const int bottom = 426;
    var frames = new List<SKBitmap>();
    var recipes = new List<ProjectFrame>();
    try
    {
        for (var i = 0; i < bodyCenterX.Length; i++)
        {
            var rect = new Crop(edges[i], top, edges[i + 1] - edges[i], bottom - top);
            var recipe = new CropRecipe(rect, "FFFFFF", 32, 32);
            var savedFrame = new ProjectFrame(i % 2, recipe, bodyCenterX[i] - rect.X, groundY[i] - rect.Y);
            recipes.Add(savedFrame);
            using var frame = new ExtractionFrame(recipe.Extract(source), savedFrame.AnchorX, savedFrame.AnchorY);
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
        var draft = new ProjectDraft("164", "326", "54", "100", "FFFFFF", "32", "32", "28", "95");
        var sourcePng = File.ReadAllBytes(sourcePath);
        var project = new StudioProject(StudioProject.CurrentVersion,
            [new ProjectSheet(Path.GetFileName(sourcePath), sourcePng), new ProjectSheet("second-sheet.png", sourcePng)],
            1, recipes.ToArray(), draft, "down", true, 2);
        using var projectData = new MemoryStream();
        project.Write(projectData);
        projectData.Position = 0;
        var reopened = StudioProject.Read(projectData);
        Require(reopened.Frames.SequenceEqual(recipes) && reopened.Draft == draft &&
                reopened.Direction == project.Direction && reopened.Loop && reopened.SelectedFrame == 2 &&
                reopened.ActiveSheet == 1 && reopened.Sheets.Select(sheet => sheet.Name)
                    .SequenceEqual(project.Sheets.Select(sheet => sheet.Name)) &&
                reopened.Sheets.All(sheet => SHA256.HashData(sheet.Png).SequenceEqual(before)),
            "Reopening the project changed the artwork or editable settings.");

        using var firstSheet = reopened.Sheets[0].Decode();
        using var secondSheet = reopened.Sheets[1].Decode();
        SKBitmap[] reopenedSheets = [firstSheet, secondSheet];
        var reopenedFrames = new List<SKBitmap>();
        try
        {
            foreach (var frame in reopened.Frames)
            {
                using var crop = new ExtractionFrame(frame.Crop.Extract(reopenedSheets[frame.Sheet]), frame.AnchorX, frame.AnchorY);
                reopenedFrames.Add(SpriteExtraction.Align(crop));
            }

            var reopenedOutput = ClipExport.Write(outputPath, reopenedFrames, reopened.Direction, reopened.Loop);
            foreach (var file in Directory.EnumerateFiles(output))
            {
                Require(File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(
                    Path.Combine(reopenedOutput, Path.GetFileName(file)))), "Reopening changed the exported clip.");
            }
        }
        finally
        {
            foreach (var frame in reopenedFrames)
                frame.Dispose();
        }

        Require(before.SequenceEqual(SHA256.HashData(File.ReadAllBytes(sourcePath))), "Source file changed.");
        Console.WriteLine($"Bailey six-frame project reopened with byte-identical PNG and manifest export. {output}");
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
