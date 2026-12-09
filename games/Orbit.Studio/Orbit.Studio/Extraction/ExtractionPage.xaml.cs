using SkiaSharp;

namespace Orbit.Studio.Extraction;

public partial class ExtractionPage : ContentPage
{
    private static readonly Color[] Backdrops = [Colors.White, Colors.Black, Color.FromArgb("#4A624A")];
    private readonly List<WalkFrame> frames = [];
    private readonly IDispatcherTimer playback;
    private SKBitmap? source;
    private ProjectSheet? activeSheet;
    private ImageSource? clipOverlay;
    private int frameIndex = -1;
    private bool sideBySide;
    private Window? ownerWindow;
    private (double X, double Y)? dragOrigin;
    private Crop? dragCrop;
    private Crop? cropBeforeMove;
    private PointF? panGrab;
    private Point? pendingPanPosition;
    private bool scrollingSheet;

    public ExtractionPage()
    {
        InitializeComponent();
        Checkerboard.Drawable = new CheckerboardDrawable();
        AnchorGuide.Drawable = new AnchorGuideDrawable();
        Backdrop.ItemsSource = new[] { "Light", "Dark", "Woodland green", "Checkerboard" };
        Backdrop.SelectedIndex = 3;
        Direction.ItemsSource = ClipExport.Directions.ToArray();
        Direction.SelectedIndex = 0;

        playback = Dispatcher.CreateTimer();
        playback.Interval = TimeSpan.FromMilliseconds(ClipExport.FrameDurationMs);
        playback.Tick += AdvanceFrame;
        ReviewMode.ItemsSource = new[] { "Selected frame", "Overlay previous frame", "Overlay all frames" };
        ReviewMode.SelectedIndex = 0;
        Status.Text = "Import a PNG sprite sheet to get started.";
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        const double wideLayoutMinWidth = 1040;
        var wide = width >= wideLayoutMinWidth;
        if (Workspace is null || ReviewTools is null || sideBySide == wide)
            return;

        sideBySide = wide;
        if (wide)
            Workspace.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        Grid.SetColumn(ReviewTools, wide ? 1 : 0);
        Grid.SetRow(ReviewTools, wide ? 0 : 1);
        if (!wide)
            Workspace.ColumnDefinitions.RemoveAt(1);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (Window is { } window && ownerWindow != window)
        {
            if (ownerWindow is not null)
                ownerWindow.Destroying -= OnWindowDestroying;
            ownerWindow = window;
            window.Destroying += OnWindowDestroying;
        }
    }

    protected override void OnDisappearing()
    {
        StopPlayback();
        ClearCropDrag();
        CancelPanDrag();
        base.OnDisappearing();
    }

    private void OnWindowDestroying(object? sender, EventArgs args)
    {
        if (ownerWindow is not null)
            ownerWindow.Destroying -= OnWindowDestroying;
        ownerWindow = null;
        StopPlayback();
        source?.Dispose();
        source = null;
        activeSheet = null;
        foreach (var frame in frames)
            frame.Dispose();
        frames.Clear();
        FrameStrip.Children.Clear();
        clipOverlay = null;
        SourcePreview.Source = null;
        SelectFrame(-1);
    }

    private async void Import(object? sender, EventArgs e)
    {
        ProjectTools.IsEnabled = false;
        Status.Text = "Choose a PNG sprite sheet.";
        try
        {
            var sheet = await OpenFileAsync(project: false, (name, input) =>
            {
                using var buffer = new MemoryStream();
                input.CopyTo(buffer);
                return new ProjectSheet(name, buffer.ToArray());
            });
            if (sheet is null)
            {
                Status.Text = "Import canceled.";
                return;
            }

            var bitmap = sheet.Decode();
            try
            {
                SetSource(sheet, bitmap, ToPreview(bitmap));
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
            Status.Text = "Draw around one pose to start your sequence.";
        }
        catch (Exception ex)
        {
            Status.Text = $"Could not import the PNG. {ex.Message}";
        }
        finally
        {
            ProjectTools.IsEnabled = true;
        }
    }

    private void SetSource(ProjectSheet sheet, SKBitmap bitmap, ImageSource preview)
    {
        source?.Dispose();
        source = bitmap;
        activeSheet = sheet;
        SourcePreview.Source = preview;
        SourceInfo.Text = $"{sheet.Name} · {bitmap.Width} × {bitmap.Height} pixels";
        SourcePane.IsVisible = true;
        SourceTools.IsVisible = true;
        SaveProjectButton.IsEnabled = true;
        SetCropMode(draw: true);
        UpdateSourceSize();
    }

    private void ZoomChanged(object? sender, ValueChangedEventArgs e)
    {
        ClearCropDrag();
        CancelPanDrag();
        UpdateSourceSize();
    }

    private void UpdateSourceSize()
    {
        if (source is null)
            return;
        SourceSurface.WidthRequest = source.Width * Zoom.Value;
        SourceSurface.HeightRequest = source.Height * Zoom.Value;
        UpdateCropOutline();
    }

    private void DrawModeClicked(object? sender, EventArgs e) => SetCropMode(draw: true);

    private void PanModeClicked(object? sender, EventArgs e) => SetCropMode(draw: false);

    private void ToggleCropSettings(object? sender, EventArgs e)
    {
        CropSettings.IsVisible = !CropSettings.IsVisible;
        CropSettingsButton.Text = CropSettings.IsVisible ? "Hide Crop Settings" : "Show Crop Settings";
    }

    private void SetCropMode(bool draw)
    {
        ClearCropDrag();
        CancelPanDrag();
        CropGestureLayer.InputTransparent = !draw;
        PanGestureLayer.InputTransparent = draw;
        DrawModeButton.IsEnabled = !draw;
        PanModeButton.IsEnabled = draw;
        CropInstructions.Text = draw
            ? "Drag inside the box to move it, or outside to draw a new crop."
            : "Drag to move around the sheet.";
    }

    private void PanDragStarted(object? sender, TouchEventArgs e)
    {
        if (e.Touches.Length > 0)
            panGrab = e.Touches[0];
    }

    private async void PanDragged(object? sender, TouchEventArgs e)
    {
        if (panGrab is not { } grab || e.Touches.Length == 0)
            return;

        // The gesture layer scrolls with the image, so first recover the pointer's viewport position.
        var pointer = e.Touches[0];
        var maxX = Math.Max(0, SourceSurface.Width - SourceViewport.Width);
        var maxY = Math.Max(0, SourceSurface.Height - SourceViewport.Height);
        pendingPanPosition = new Point(
            Math.Clamp(grab.X - (pointer.X - SourceViewport.ScrollX), 0, maxX),
            Math.Clamp(grab.Y - (pointer.Y - SourceViewport.ScrollY), 0, maxY));
        if (scrollingSheet)
            return;

        scrollingSheet = true;
        try
        {
            while (pendingPanPosition is { } target && SourceViewport.Handler is not null)
            {
                pendingPanPosition = null;
                await SourceViewport.ScrollToAsync(target.X, target.Y, animated: false);
            }
        }
        finally
        {
            scrollingSheet = false;
        }
    }

    private void PanDragEnded(object? sender, TouchEventArgs e)
    {
        PanDragged(sender, e);
        panGrab = null;
    }

    private void PanDragCanceled(object? sender, EventArgs e) => CancelPanDrag();

    private void CancelPanDrag()
    {
        panGrab = null;
        pendingPanPosition = null;
    }

    private void CropDragStarted(object? sender, TouchEventArgs e)
    {
        if (source is null || e.Touches.Length == 0)
            return;

        var point = ToSourcePoint(e.Touches[0]);
        if (point.X < 0 || point.X >= source.Width || point.Y < 0 || point.Y >= source.Height)
            return;

        dragOrigin = point;
        dragCrop = null;
        cropBeforeMove = TryReadBounds(out var existing) && existing.Fits(source.Width, source.Height) &&
            existing.Contains(point.X, point.Y) ? existing : null;
    }

    private void CropDragged(object? sender, TouchEventArgs e)
    {
        if (source is null || dragOrigin is not { } origin || e.Touches.Length == 0)
            return;

        var end = ToSourcePoint(e.Touches[0]);
        dragCrop = cropBeforeMove is { } existing
            ? existing.MoveBy(end.X - origin.X, end.Y - origin.Y, source.Width, source.Height)
            : Crop.FromDrag(origin.X, origin.Y, end.X, end.Y, source.Width, source.Height);
        UpdateCropOutline();
    }

    private void CropDragEnded(object? sender, TouchEventArgs e)
    {
        CropDragged(sender, e);
        var completed = dragCrop;
        ClearCropDrag();
        if (completed is not { } crop)
            return;

        CropX.Text = crop.X.ToString();
        CropY.Text = crop.Y.ToString();
        CropWidth.Text = crop.Width.ToString();
        CropHeight.Text = crop.Height.ToString();
    }

    private void CropDragCanceled(object? sender, EventArgs e) => ClearCropDrag();

    private (double X, double Y) ToSourcePoint(PointF viewportPoint) =>
        Crop.ToSourcePoint(viewportPoint.X, viewportPoint.Y, SourceViewport.ScrollX, SourceViewport.ScrollY, Zoom.Value);

    private void ClearCropDrag()
    {
        if (dragOrigin is null)
            return;
        dragOrigin = null;
        dragCrop = null;
        cropBeforeMove = null;
        UpdateCropOutline();
    }

    private void CropChanged(object? sender, TextChangedEventArgs e) => UpdateCropOutline();

    private void UpdateCropOutline()
    {
        if (source is null)
            return;

        var hasCrop = TryReadBounds(out var saved) && saved.Fits(source.Width, source.Height);
        var bounds = dragCrop ?? saved;
        CropActions.IsEnabled = hasCrop;
        SaveCropButton.IsEnabled = hasCrop;
        CropOutline.IsVisible = bounds.Fits(source.Width, source.Height);
        if (!CropOutline.IsVisible)
            return;

        var zoom = Zoom.Value;
        AbsoluteLayout.SetLayoutBounds(CropOutline,
            new Rect(bounds.X * zoom, bounds.Y * zoom, bounds.Width * zoom, bounds.Height * zoom));
    }

    private void BackdropChanged(object? sender, EventArgs e)
    {
        var index = Backdrop.SelectedIndex;
        Checkerboard.IsVisible = index == Backdrops.Length;
        PreviewHost.BackgroundColor = index >= 0 && index < Backdrops.Length
            ? Backdrops[index] : Colors.Transparent;
    }

    private void PreviewCrop(object? sender, EventArgs e) => Run(() =>
    {
        using var crop = ReadCrop();
        Preview.Source = ToPreview(crop);
        frameIndex = -1;
        UpdateReviewControls();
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
        var anchorX = string.IsNullOrWhiteSpace(GroundXEntry.Text) ? (int?)null : ReadInt(GroundXEntry, "Ground X");
        var anchorY = string.IsNullOrWhiteSpace(GroundYEntry.Text) ? (int?)null : ReadInt(GroundYEntry, "Ground Y");
        var sheet = activeSheet ?? throw new InvalidOperationException("Import a PNG first.");
        var recipe = ReadCropRecipe();
        var bitmap = recipe.Extract(source!);
        var crop = new ExtractionFrame(bitmap, anchorX ?? bitmap.Width / 2,
            anchorY ?? Math.Min(bitmap.Height, SpriteExtraction.GroundY));
        try
        {
            frames.Add(CreateWalkFrame(crop, sheet, recipe));
        }
        catch
        {
            crop.Dispose();
            throw;
        }
        clipOverlay = null;
        RebuildFrameStrip();
        SelectFrame(frames.Count - 1);
        Status.Text = $"{frames.Count} frames in the walk.";
    });

    private void RemoveFrame(object? sender, EventArgs e) => Run(() =>
    {
        if (frameIndex < 0)
            return;
        frames[frameIndex].Dispose();
        frames.RemoveAt(frameIndex);
        clipOverlay = null;
        RebuildFrameStrip();
        SelectFrame(Math.Min(frameIndex, frames.Count - 1));
        Status.Text = $"{frames.Count} frames in the walk.";
    });

    private void MoveEarlier(object? sender, EventArgs e) => Run(() => MoveFrame(-1));

    private void MoveLater(object? sender, EventArgs e) => Run(() => MoveFrame(1));

    private void MoveFrame(int offset)
    {
        var destination = frameIndex + offset;
        if (frameIndex < 0 || destination < 0 || destination >= frames.Count)
            return;

        (frames[frameIndex], frames[destination]) = (frames[destination], frames[frameIndex]);
        RebuildFrameStrip();
        SelectFrame(destination);
    }

    private void RebuildFrameStrip()
    {
        FrameStrip.Children.Clear();
        if (frames.Count == 0)
            return;

        var bounds = GetStripBounds();
        for (var index = 0; index < frames.Count; index++)
        {
            var position = index;
            using var subset = new SKBitmap();
            var bitmap = frames[index].Bitmap;
            var thumbnail = new ImageButton
            {
                Source = bitmap.ExtractSubset(subset, bounds) ? ToPreview(subset) : frames[index].Preview,
                Aspect = Aspect.AspectFit,
                HeightRequest = 82,
                WidthRequest = 82,
                BackgroundColor = Color.FromArgb("#737373"),
                Padding = 0
            };
            SemanticProperties.SetDescription(thumbnail, $"Select frame {index + 1}");
            thumbnail.Clicked += (_, _) => Run(() => SelectFrame(position));

            var tile = new VerticalStackLayout { Spacing = 2 };
            tile.Children.Add(thumbnail);
            tile.Children.Add(new Label { Text = (index + 1).ToString(), HorizontalTextAlignment = TextAlignment.Center });
            FrameStrip.Children.Add(new Border { Content = tile, Padding = 2, StrokeThickness = 2 });
        }
    }

    private SKRectI GetStripBounds()
    {
        const int padding = 4;
        var left = frames.Min(frame => SpriteExtraction.GroundX - frame.Crop.AnchorX);
        var top = frames.Min(frame => SpriteExtraction.GroundY - frame.Crop.AnchorY);
        var right = frames.Max(frame => SpriteExtraction.GroundX - frame.Crop.AnchorX + frame.Crop.Pixels.Width);
        var bottom = frames.Max(frame => SpriteExtraction.GroundY - frame.Crop.AnchorY + frame.Crop.Pixels.Height);
        return new SKRectI(Math.Max(0, left - padding), Math.Max(0, top - padding),
            Math.Min(SpriteExtraction.CanvasSize, right + padding),
            Math.Min(SpriteExtraction.CanvasSize, bottom + padding));
    }

    private void PreviousFrame(object? sender, EventArgs e) => Run(() =>
        SelectFrame(frameIndex < 0 ? frames.Count - 1 : Math.Max(0, frameIndex - 1)));

    private void NextFrame(object? sender, EventArgs e) => Run(() =>
        SelectFrame(Math.Min(frames.Count - 1, frameIndex + 1)));

    private void ApplyAnchor(object? sender, EventArgs e) => Run(() =>
    {
        if (frameIndex < 0)
            return;

        var current = frames[frameIndex];
        var crop = current.Crop with
        {
            AnchorX = ReadInt(ReviewAnchorX, "Frame anchor X"),
            AnchorY = ReadInt(ReviewAnchorY, "Frame anchor Y")
        };
        frames[frameIndex] = CreateWalkFrame(crop, current.Sheet, current.Recipe);
        current.Bitmap.Dispose();
        clipOverlay = null;
        RebuildFrameStrip();
        SelectFrame(frameIndex);
        Status.Text = $"Updated the ground anchor for frame {frameIndex + 1}.";
    });

    private static WalkFrame CreateWalkFrame(ExtractionFrame crop, ProjectSheet sheet, CropRecipe recipe)
    {
        var aligned = SpriteExtraction.Align(crop);
        try
        {
            return new WalkFrame(crop, aligned, ToPreview(aligned), sheet, recipe);
        }
        catch
        {
            aligned.Dispose();
            throw;
        }
    }

    private void SelectFrame(int index)
    {
        frameIndex = index;
        if (index < 0)
            Preview.Source = null;
        UpdateReviewControls();
    }

    private void UpdateReviewControls()
    {
        var editing = !playback.IsRunning;
        var selected = frameIndex >= 0;
        FrameReview.IsVisible = frames.Count > 0;
        ClipActions.IsVisible = FrameReview.IsVisible;
        PreviousButton.IsEnabled = editing && frames.Count > 0 && frameIndex != 0;
        NextButton.IsEnabled = editing && frameIndex < frames.Count - 1;
        MoveEarlierButton.IsEnabled = editing && frameIndex > 0;
        MoveLaterButton.IsEnabled = editing && selected && frameIndex < frames.Count - 1;
        RemoveButton.IsEnabled = editing && selected;
        ReviewMode.IsEnabled = editing && selected;
        for (var index = 0; index < FrameStrip.Children.Count; index++)
        {
            var tile = (Border)FrameStrip.Children[index];
            tile.Stroke = new SolidColorBrush(index == frameIndex ? Colors.Orange : Colors.Transparent);
        }
        FramePosition.Text = selected ? $"{frameIndex + 1} / {frames.Count}" : $"{frames.Count} frames";
        AnchorEditor.IsVisible = selected;
        AnchorEditor.IsEnabled = editing;
        if (selected && editing)
        {
            ReviewAnchorX.Text = frames[frameIndex].Crop.AnchorX.ToString();
            ReviewAnchorY.Text = frames[frameIndex].Crop.AnchorY.ToString();
        }
        UpdateOverlays();
    }

    private void OverlayChanged(object? sender, CheckedChangedEventArgs e)
    {
        // CheckedChanged can fire while InitializeComponent is still wiring up the page.
        if (playback is not null)
            UpdateOverlays();
    }

    private void ReviewModeChanged(object? sender, EventArgs e) => Run(UpdateOverlays);

    private void UpdateOverlays()
    {
        var reviewing = frameIndex >= 0 && !playback.IsRunning;
        var mode = (FrameReviewMode)ReviewMode.SelectedIndex;
        if (frameIndex >= 0)
        {
            Preview.Source = reviewing && mode == FrameReviewMode.AllFrames
                ? clipOverlay ??= CreateClipOverlay()
                : frames[frameIndex].Preview;
        }

        var previous = frameIndex == 0 && Loop.IsChecked ? frames.Count - 1 : frameIndex - 1;
        PreviousFrameOverlay.Source = reviewing && mode == FrameReviewMode.PreviousFrame &&
            previous >= 0 && previous != frameIndex ? frames[previous].Preview : null;
        AnchorGuide.IsVisible = reviewing && ShowAnchor.IsChecked;
    }

    private ImageSource CreateClipOverlay()
    {
        using var overlay = SpriteExtraction.Overlay(frames.Select(frame => frame.Bitmap).ToArray());
        return ToPreview(overlay);
    }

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
            var start = frameIndex < 0 || frameIndex == frames.Count - 1 ? 0 : frameIndex;
            PlayButton.Text = "Pause";
            playback.Start();
            SelectFrame(start);
        });
    }

    private void AdvanceFrame(object? sender, EventArgs e)
    {
        if (!playback.IsRunning)
            return;

        if (frameIndex == frames.Count - 1 && !Loop.IsChecked)
        {
            StopPlayback();
            return;
        }

        SelectFrame((frameIndex + 1) % frames.Count);
    }

    private void StopPlayback()
    {
        if (!playback.IsRunning)
            return;
        playback.Stop();
        PlayButton.Text = "Play Walk";
        UpdateReviewControls();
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
        return ReadCropRecipe().Extract(source);
    }

    private CropRecipe ReadCropRecipe()
    {
        if (!TryReadBounds(out var bounds))
            throw new ArgumentException("Enter whole numbers for the crop origin, width, and height.");
        return new CropRecipe(bounds, Paper.Text?.Trim().TrimStart('#') ?? "",
            ReadInt(Tolerance, "Tolerance"), ReadInt(Feather, "Feather"));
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

    private enum FrameReviewMode
    {
        SelectedFrame,
        PreviousFrame,
        AllFrames
    }

    private sealed record WalkFrame(ExtractionFrame Crop, SKBitmap Bitmap, ImageSource Preview,
        ProjectSheet Sheet, CropRecipe Recipe) : IDisposable
    {
        public void Dispose()
        {
            Crop.Dispose();
            Bitmap.Dispose();
        }
    }

    private sealed class AnchorGuideDrawable : IDrawable
    {
        public void Draw(ICanvas canvas, RectF bounds)
        {
            var center = bounds.X + bounds.Width * SpriteExtraction.GroundX / SpriteExtraction.CanvasSize;
            var ground = bounds.Y + bounds.Height * SpriteExtraction.GroundY / SpriteExtraction.CanvasSize;
            canvas.StrokeColor = Color.FromArgb("#F1A536");
            canvas.StrokeSize = 1;
            canvas.DrawLine(center, bounds.Top, center, bounds.Bottom);
            canvas.DrawLine(bounds.Left, ground, bounds.Right, ground);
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
