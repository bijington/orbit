using System.Text.Json;
using System.Text.Json.Serialization;
using SkiaSharp;

namespace Orbit.Studio.Extraction;

internal sealed record ProjectSheet(string Name, byte[] Png)
{
    public SKBitmap Decode()
    {
        using var stream = new MemoryStream(Png, writable: false);
        return SpriteExtraction.Import(stream);
    }
}

internal sealed record CropRecipe(Crop Bounds, string Paper, int Tolerance, int Feather)
{
    public SKBitmap Extract(SKBitmap sheet)
    {
        if (Paper is not { Length: 6 } || !SKColor.TryParse(Paper, out var paper))
            throw new InvalidDataException("Enter a six-digit paper color such as FFFFFF.");
        return SpriteExtraction.Extract(sheet, Bounds, paper, Tolerance, Feather);
    }
}

internal sealed record ProjectFrame(int Sheet, CropRecipe Crop, int AnchorX, int AnchorY);
internal sealed record ProjectDraft(string X, string Y, string Width, string Height,
    string Paper, string Tolerance, string Feather, string GroundX, string GroundY);

internal sealed record StudioProject(int Version, ProjectSheet[] Sheets, int ActiveSheet,
    ProjectFrame[] Frames, ProjectDraft Draft, string Direction, bool Loop, int SelectedFrame)
{
    public const int CurrentVersion = 1;
    public static StudioProject Read(Stream stream)
    {
        var project = JsonSerializer.Deserialize(stream, StudioProjectJsonContext.Default.StudioProject)
            ?? throw new InvalidDataException("The file does not contain a Studio project.");
        project.Validate();
        return project;
    }

    public void Write(Stream stream)
    {
        Validate();
        JsonSerializer.Serialize(stream, this, StudioProjectJsonContext.Default.StudioProject);
    }

    private void Validate()
    {
        if (Version != CurrentVersion)
            throw new InvalidDataException("This Studio project version is unsupported.");
        if (Sheets is null || Frames is null || Draft is null ||
            ActiveSheet < 0 || ActiveSheet >= Sheets.Length ||
            SelectedFrame < -1 || SelectedFrame >= Frames.Length ||
            !ClipExport.Directions.Contains(Direction) ||
            Sheets.Any(sheet => sheet is null || string.IsNullOrWhiteSpace(sheet.Name) || sheet.Png is not { Length: > 0 }) ||
            Frames.Any(frame => frame is null || frame.Sheet < 0 || frame.Sheet >= Sheets.Length || frame.Crop is null))
            throw new InvalidDataException("The Studio project has incomplete or invalid sheet and frame data.");
    }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(StudioProject))]
internal sealed partial class StudioProjectJsonContext : JsonSerializerContext;
