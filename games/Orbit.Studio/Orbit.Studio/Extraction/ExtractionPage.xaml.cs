using SkiaSharp;

namespace Orbit.Studio.Extraction;

public partial class ExtractionPage : ContentPage
{
    private static readonly Color[] Backdrops = [Colors.White, Colors.Black, Color.FromArgb("#4A624A")];
    private readonly List<(SKBitmap Bitmap, ImageSource Preview)> frames = [];
    private readonly IDispatcherTimer playback;
    private SKBitmap? source;
    private int frameIndex;

    public ExtractionPage()
    {
        InitializeComponent();
        Checkerboard.Drawable = new CheckerboardDrawable();
        Backdrop.ItemsSource = new[] { "Light", "Dark", "Woodland green", "Checkerboard" };
        Backdrop.SelectedIndex = 3;
        Direction.ItemsSource = ClipExport.Directions.ToArray();
        Direction.SelectedIndex = 0;

        playback = Dispatcher.CreateTimer();
        playback.Interval = TimeSpan.FromMilliseconds(ClipExport.FrameDurationMs);
        playback.Tick += AdvanceFrame;
    }

    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        StopPlayback();
        source?.Dispose();
        source = null;
        foreach (var frame in frames)
            frame.Bitmap.Dispose();
        frames.Clear();
    }

    private async void Import(object? sender, EventArgs e)
    {
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Import PNG" });
            if (file is null)
                return;
            await using var input = await file.OpenReadAsync();
            var imported = SpriteExtraction.Import(input);
            ImageSource preview;
            try
            {
                preview = ToPreview(imported);
            }
            catch
            {
                imported.Dispose();
                throw;
            }
            source?.Dispose();
            source = imported;
            SourcePreview.Source = preview;
            SourceInfo.Text = $"{file.FileName} · {source.Width} × {source.Height} pixels";
            SourceViewport.IsVisible = true;
            UpdateSourceSize();
            Status.Text = "Enter crop bounds and select Preview Crop.";
        }
        catch (Exception ex)
        {
            Status.Text = ex.Message;
        }
    }

    private void ZoomChanged(object? sender, ValueChangedEventArgs e) => UpdateSourceSize();

    private void UpdateSourceSize()
    {
        if (source is null)
            return;
        SourceSurface.WidthRequest = source.Width * Zoom.Value;
        SourceSurface.HeightRequest = source.Height * Zoom.Value;
        UpdateCropOutline();
    }

    private void CropChanged(object? sender, TextChangedEventArgs e) => UpdateCropOutline();

    private void UpdateCropOutline()
    {
        if (source is null)
            return;
        var hasCrop = TryReadBounds(out var bounds) && bounds.Fits(source.Width, source.Height);
        CropOutline.IsVisible = hasCrop;
        if (!hasCrop)
            return;
        var zoom = Zoom.Value;
        AbsoluteLayout.SetLayoutBounds(CropOutline,
            new Rect(bounds.X * zoom, bounds.Y * zoom, bounds.Width * zoom, bounds.Height * zoom));
    }

    private void BackdropChanged(object? sender, EventArgs e)
    {
        var index = Backdrop.SelectedIndex;
        Checkerboard.IsVisible = index == Backdrops.Length;
        Preview.BackgroundColor = index >= 0 && index < Backdrops.Length
            ? Backdrops[index] : Colors.Transparent;
    }

    private void PreviewCrop(object? sender, EventArgs e) => Run(() =>
    {
        using var crop = ReadCrop();
        Preview.Source = ToPreview(crop);
        Status.Text = $"{crop.Width} × {crop.Height} pixel crop.";
    });

    private async void SaveCrop(object? sender, EventArgs e)
    {
        try
        {
            StopPlayback();
            using var crop = ReadCrop();
            var path = Path.Combine(FileSystem.AppDataDirectory, $"crop-{Guid.NewGuid():N}.png");
            using (var output = new FileStream(path, FileMode.CreateNew))
                SpriteExtraction.WritePng(crop, output);
            Status.Text = $"Saved {path}";
            await Share.Default.RequestAsync(new ShareFileRequest("Save crop PNG", new ShareFile(path)));
        }
        catch (Exception ex)
        {
            Status.Text = ex.Message;
        }
    }

    private void AppendFrame(object? sender, EventArgs e) => Run(() =>
    {
        var anchorX = ReadInt(GroundXEntry, "Ground X");
        var anchorY = ReadInt(GroundYEntry, "Ground Y");
        using var crop = new ExtractionFrame(ReadCrop(), anchorX, anchorY);
        var aligned = SpriteExtraction.Align(crop);
        try
        {
            frames.Add((aligned, ToPreview(aligned)));
        }
        catch
        {
            aligned.Dispose();
            throw;
        }
        Preview.Source = frames[^1].Preview;
        Status.Text = $"{frames.Count} frames in the walk.";
    });

    private void RemoveFrame(object? sender, EventArgs e) => Run(() =>
    {
        if (frames.Count == 0)
            return;
        frames[^1].Bitmap.Dispose();
        frames.RemoveAt(frames.Count - 1);
        Preview.Source = frames.Count == 0 ? null : frames[^1].Preview;
        Status.Text = $"{frames.Count} frames in the walk.";
    });

    private void TogglePlayback(object? sender, EventArgs e)
    {
        if (playback.IsRunning)
        {
            StopPlayback();
            return;
        }

        Run(() =>
        {
            if (frames.Count == 0)
                throw new InvalidOperationException("Add a frame before playing the walk.");
            frameIndex = 0;
            Preview.Source = frames[0].Preview;
            PlayButton.Text = "Pause";
            playback.Start();
        });
    }

    private void AdvanceFrame(object? sender, EventArgs e)
    {
        if (frameIndex == frames.Count - 1 && !Loop.IsChecked)
        {
            StopPlayback();
            return;
        }

        frameIndex = (frameIndex + 1) % frames.Count;
        Preview.Source = frames[frameIndex].Preview;
    }

    private void StopPlayback()
    {
        playback.Stop();
        PlayButton.Text = "Play Walk";
    }

    private void ExportWalk(object? sender, EventArgs e) => Run(() =>
    {
        var path = ClipExport.Write(FileSystem.AppDataDirectory, frames.Select(frame => frame.Bitmap).ToArray(),
            (string)Direction.SelectedItem, Loop.IsChecked);
        Status.Text = $"Exported walk to {path}";
    });

    private SKBitmap ReadCrop()
    {
        if (source is null)
            throw new InvalidOperationException("Import a PNG first.");
        if (Paper.Text?.Trim().TrimStart('#') is not { Length: 6 } hex || !SKColor.TryParse(hex, out var paper))
            throw new ArgumentException("Enter a six-digit paper color such as FFFFFF.");

        if (!TryReadBounds(out var bounds))
            throw new ArgumentException("Enter whole numbers for the crop origin, width, and height.");
        return SpriteExtraction.Extract(source, bounds, paper, ReadInt(Tolerance, "Tolerance"), ReadInt(Feather, "Feather"));
    }

    private bool TryReadBounds(out Crop bounds)
    {
        bounds = default;
        if (!int.TryParse(CropX.Text, out var x) || !int.TryParse(CropY.Text, out var y) ||
            !int.TryParse(CropWidth.Text, out var width) || !int.TryParse(CropHeight.Text, out var height))
            return false;
        bounds = new Crop(x, y, width, height);
        return true;
    }

    private static int ReadInt(Entry entry, string label) => int.TryParse(entry.Text, out var value)
        ? value : throw new ArgumentException($"Enter a whole number for {label}.");

    private static ImageSource ToPreview(SKBitmap bitmap)
    {
        using var png = new MemoryStream();
        SpriteExtraction.WritePng(bitmap, png);
        var bytes = png.ToArray();
        return ImageSource.FromStream(() => new MemoryStream(bytes, writable: false));
    }

    private void Run(Action action)
    {
        StopPlayback();
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Status.Text = ex.Message;
        }
    }

    private sealed class CheckerboardDrawable : IDrawable
    {
        public void Draw(ICanvas canvas, RectF bounds)
        {
            const int size = 16;
            canvas.FillColor = Colors.White;
            canvas.FillRectangle(bounds);
            canvas.FillColor = Colors.LightGray;
            for (var y = 0; y * size < bounds.Height; y++)
            {
                for (var x = y % 2; x * size < bounds.Width; x += 2)
                    canvas.FillRectangle(bounds.X + x * size, bounds.Y + y * size, size, size);
            }
        }
    }
}
