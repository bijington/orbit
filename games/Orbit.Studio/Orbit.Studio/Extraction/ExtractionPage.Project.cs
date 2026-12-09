using SkiaSharp;

namespace Orbit.Studio.Extraction;

public partial class ExtractionPage
{
    private async void SaveProject(object? sender, EventArgs e)
    {
        if (activeSheet is not { } sheet)
            return;

        StopPlayback();
        ProjectTools.IsEnabled = false;
        string? scratch = null;
        var shared = false;
        try
        {
            var sheets = new List<ProjectSheet> { sheet };
            var projectFrames = new ProjectFrame[frames.Count];
            for (var i = 0; i < frames.Count; i++)
            {
                var frame = frames[i];
                var index = sheets.IndexOf(frame.Sheet);
                if (index < 0)
                {
                    index = sheets.Count;
                    sheets.Add(frame.Sheet);
                }
                projectFrames[i] = new ProjectFrame(index, frame.Recipe, frame.Crop.AnchorX, frame.Crop.AnchorY);
            }

            var draft = new ProjectDraft(CropX.Text ?? "", CropY.Text ?? "", CropWidth.Text ?? "", CropHeight.Text ?? "",
                Paper.Text ?? "", Tolerance.Text ?? "", Feather.Text ?? "", GroundXEntry.Text ?? "", GroundYEntry.Text ?? "");
            var project = new StudioProject(StudioProject.CurrentVersion, sheets.ToArray(), 0, projectFrames, draft,
                (string)Direction.SelectedItem, Loop.IsChecked, frameIndex);
            scratch = Path.Combine(FileSystem.CacheDirectory, $"project-{Guid.NewGuid():N}");
            Directory.CreateDirectory(scratch);
            var name = Path.GetFileNameWithoutExtension(sheet.Name) + ".studio.json";
            var path = Path.Combine(scratch, name);
            using (var output = File.Create(path))
                project.Write(output);

#if MACCATALYST
            Status.Text = await SpriteSheetPicker.SaveAsync(path) ? $"Saved {name}." : "Save canceled.";
#else
            await Share.Default.RequestAsync(new ShareFileRequest("Save Studio project", new ShareFile(path)));
            shared = true;
            Status.Text = $"Project prepared as {name}.";
#endif
        }
        catch (Exception ex)
        {
            Status.Text = $"Could not save the project. {ex.Message}";
        }
        finally
        {
            ProjectTools.IsEnabled = true;
            // Share targets may still be reading the file after the sheet closes.
            if (!shared && scratch is not null && Directory.Exists(scratch))
            {
                try
                {
                    Directory.Delete(scratch, recursive: true);
                }
                catch (IOException ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex);
                }
                catch (UnauthorizedAccessException ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex);
                }
            }
        }
    }

    private async void OpenProject(object? sender, EventArgs e)
    {
        StopPlayback();
        ProjectTools.IsEnabled = false;
        try
        {
            var project = await OpenFileAsync(project: true, (_, input) => StudioProject.Read(input));
            if (project is null)
            {
                Status.Text = "Open canceled.";
                return;
            }

            if (activeSheet is not null && !await DisplayAlertAsync("Open Project",
                "Replace the sheet and sequence currently open in this window?", "Replace", "Cancel"))
                return;

            RestoreProject(project);
            Status.Text = $"Project opened with {frames.Count} frames.";
        }
        catch (Exception ex)
        {
            Status.Text = $"Could not open the project. {ex.Message}";
        }
        finally
        {
            ProjectTools.IsEnabled = true;
        }
    }

    private void RestoreProject(StudioProject project)
    {
        var sheet = project.Sheets[project.ActiveSheet];
        var restored = new WalkFrame?[project.Frames.Length];
        SKBitmap? bitmap = sheet.Decode();
        try
        {
            var preview = ToPreview(bitmap);
            foreach (var group in project.Frames.Select((frame, index) => (frame, index)).GroupBy(item => item.frame.Sheet))
            {
                var frameSheet = project.Sheets[group.Key];
                using var additional = group.Key == project.ActiveSheet ? null : frameSheet.Decode();
                foreach (var (frame, index) in group)
                {
                    var crop = new ExtractionFrame(frame.Crop.Extract(additional ?? bitmap), frame.AnchorX, frame.AnchorY);
                    try
                    {
                        restored[index] = CreateWalkFrame(crop, frameSheet, frame.Crop);
                    }
                    catch
                    {
                        crop.Dispose();
                        throw;
                    }
                }
            }

            foreach (var frame in frames)
                frame.Dispose();
            frames.Clear();
            frames.AddRange(restored.Select(frame => frame!));
            Array.Clear(restored);
            clipOverlay = null;
            SetSource(sheet, bitmap, preview);
            bitmap = null;
            var draft = project.Draft;
            CropX.Text = draft.X;
            CropY.Text = draft.Y;
            CropWidth.Text = draft.Width;
            CropHeight.Text = draft.Height;
            Paper.Text = draft.Paper;
            Tolerance.Text = draft.Tolerance;
            Feather.Text = draft.Feather;
            GroundXEntry.Text = draft.GroundX;
            GroundYEntry.Text = draft.GroundY;
            Direction.SelectedItem = project.Direction;
            frameIndex = -1;
            Loop.IsChecked = project.Loop;
            RebuildFrameStrip();
            SelectFrame(project.SelectedFrame);
        }
        finally
        {
            bitmap?.Dispose();
            foreach (var frame in restored)
                frame?.Dispose();
        }
    }

    private static async Task<T?> OpenFileAsync<T>(bool project, Func<string, Stream, T> read) where T : class
    {
#if MACCATALYST
        return await SpriteSheetPicker.OpenAsync(project, read);
#else
        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = project ? "Open Studio Project" : "Import PNG",
            FileTypes = project ? null : FilePickerFileType.Png
        });
        if (file is null)
            return null;

        await using var input = await file.OpenReadAsync();
        return read(file.FileName, input);
#endif
    }
}
