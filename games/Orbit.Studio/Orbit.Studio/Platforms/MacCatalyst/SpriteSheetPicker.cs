using Foundation;
using UIKit;
using UniformTypeIdentifiers;

namespace Orbit.Studio.Extraction;

internal static class SpriteSheetPicker
{
    public static Task<T?> OpenAsync<T>(bool project, Func<string, Stream, T> read) where T : class =>
        PickAsync(new UIDocumentPickerViewController([project ? UTTypes.Json : UTTypes.Png], asCopy: true),
            path =>
            {
                using var input = File.OpenRead(path);
                return read(Path.GetFileName(path), input);
            });

    public static async Task<bool> SaveAsync(string path)
    {
        using var url = NSUrl.FromFilename(path);
        return await PickAsync(new UIDocumentPickerViewController([url], asCopy: true), name => name) is not null;
    }

    private static async Task<T?> PickAsync<T>(UIDocumentPickerViewController picker, Func<string, T> read)
        where T : class
    {
        using var ownedPicker = picker;
        var parent = Microsoft.Maui.ApplicationModel.Platform.GetCurrentUIViewController()
            ?? throw new InvalidOperationException("The sprite sheet editor is not ready to open a file.");

        var result = new TaskCompletionSource<T?>(TaskCreationOptions.RunContinuationsAsynchronously);
        picker.DidPickDocumentAtUrls += (_, args) =>
        {
            if (args.Urls.FirstOrDefault()?.Path is not { } path)
            {
                result.TrySetResult(null);
                return;
            }

            try
            {
                result.TrySetResult(read(path));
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
