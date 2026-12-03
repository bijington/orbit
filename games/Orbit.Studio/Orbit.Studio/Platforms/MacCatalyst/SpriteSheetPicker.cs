using SkiaSharp;
using UIKit;
using UniformTypeIdentifiers;

namespace Orbit.Studio.Extraction;

internal static class SpriteSheetPicker
{
    public static async Task<(string Name, SKBitmap Bitmap)?> PickPngAsync()
    {
        var parent = Microsoft.Maui.ApplicationModel.Platform.GetCurrentUIViewController()
            ?? throw new InvalidOperationException("The sprite sheet editor is not ready to open a file.");

        // Ask the system for a local copy so the editor can read it without retaining access to the original.
        using var picker = new UIDocumentPickerViewController([UTTypes.Png], asCopy: true);
        var result = new TaskCompletionSource<(string, SKBitmap)?>(TaskCreationOptions.RunContinuationsAsynchronously);
        picker.DidPickDocumentAtUrls += (_, args) =>
        {
            if (args.Urls.FirstOrDefault()?.Path is not { } path)
            {
                result.TrySetResult(null);
                return;
            }

            try
            {
                using var input = File.OpenRead(path);
                result.TrySetResult((Path.GetFileName(path), SpriteExtraction.Import(input)));
            }
            catch (Exception ex)
            {
                result.TrySetException(ex);
            }
        };
        picker.WasCancelled += (_, _) => result.TrySetResult(null);
        parent.PresentViewController(picker, true, null);
        return await result.Task;
    }
}
