#if ORBIT_VALIDATION
using Orbit.Engine;

namespace Orbit;

public partial class MainPage
{
    // Exercise the actual XAML view without user input or changes to scores.
    private async void RunValidation(object sender, EventArgs args)
    {
        Loaded -= RunValidation;
        var window = Window;
        window.Stopped += ReportStop;
        window.Resumed += ReportResume;
        Unloaded += (_, _) =>
        {
            window.Stopped -= ReportStop;
            window.Resumed -= ReportResume;
        };
        await Task.Delay(1000);
        var scene = activeScene;
        var lighting = scene.Lighting;
        var enabled = lighting.Enabled;
        var lights = Enumerable.Range(0, 5).Select(_ => new PointLight(default, 1)).ToArray();
        try
        {
            lighting.Enabled = true;
            foreach (var phase in new[] { "normal", "resize", "overflow", "recover", "unlit", "restore" })
            {
                if (activeScene != scene || !IsLoaded) return;
                if (phase == "resize") lighting.LogicalSize = new SizeF(512, 288);
                if (phase == "overflow") foreach (var light in lights) lighting.PointLights.Add(light);
                if (phase == "recover") foreach (var light in lights) lighting.PointLights.Remove(light);
                if (phase == "unlit") lighting.Enabled = false;
                if (phase == "restore")
                {
                    lighting.Enabled = true;
                    ResizeWorld();
                }
                var start = GameView.RenderStatistics;
                var timer = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 90 && activeScene == scene && IsLoaded; i++)
                {
                    GameView.Invalidate();
                    await Task.Delay(16);
                }
                var end = GameView.RenderStatistics;
#if ANDROID
                if (end.DirectFrames > start.DirectFrames) CheckTexture();
#endif
                Console.WriteLine($"Orbit validation {phase} frames={end.Frames-start.Frames} direct={end.DirectFrames-start.DirectFrames} " +
                    $"readbacks={end.ReadbackFrames-start.ReadbackFrames} fallback={end.FallbackFrames-start.FallbackFrames} " +
                    $"surfaces={end.Surfaces} ms={timer.ElapsedMilliseconds} managed={GC.GetTotalMemory(false)}");
            }
        }
        finally
        {
            foreach (var light in lights) lighting.PointLights.Remove(light);
            lighting.Enabled = enabled;
            ResizeWorld();
        }
    }
    private void ReportStop(object sender, EventArgs args) =>
        Console.WriteLine($"Orbit validation stopped {GameView.RenderStatistics}");

    private async void ReportResume(object sender, EventArgs args)
    {
        var start = GameView.RenderStatistics;
        for (int i = 0; i < 45 && IsLoaded; i++)
        {
            GameView.Invalidate();
            await Task.Delay(32);
        }
        var end = GameView.RenderStatistics;
        Console.WriteLine($"Orbit validation resumed frames={end.Frames-start.Frames} direct={end.DirectFrames-start.DirectFrames} surfaces={end.Surfaces}");
    }

#if ANDROID
    private void CheckTexture()
    {
        if (GameView.Handler?.PlatformView is Android.Views.View host &&
            host.Parent is Android.Views.ViewGroup parent && parent.IndexOfChild(host) > 0 &&
            parent.GetChildAt(parent.IndexOfChild(host)-1) is Android.Views.TextureView texture)
        {
            using var sample = texture.GetBitmap(32, 16);
            if (sample == null) return;
            var colors = new int[512];
            sample.GetPixels(colors, 0, 32, 0, 0, 32, 16);
            Console.WriteLine($"Orbit texture {texture.Width}x{texture.Height} distinctColors={colors.Distinct().Count()}");
        }
    }
#endif
}
#endif
