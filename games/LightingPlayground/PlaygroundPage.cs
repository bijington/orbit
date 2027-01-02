using Stopwatch = System.Diagnostics.Stopwatch;
using Orbit.Engine;

namespace LightingPlayground;

public sealed class PlaygroundPage : ContentPage
{
    private static readonly Color Ink = Color.FromArgb("#10141E"), Panel = Color.FromArgb("#191F2D"),
        Track = Color.FromArgb("#30394D"), Text = Color.FromArgb("#F4F6FF"),
        Muted = Color.FromArgb("#AAB6CF"), Mint = Color.FromArgb("#78E6C6");
    private readonly GameSceneView view = new();
    private readonly Grid body = new() { RowSpacing = 14, ColumnSpacing = 18 };
    private readonly Grid stage = new() { BackgroundColor = Ink };
    private readonly ScrollView inspector = new();
    private readonly VerticalStackLayout options = new() { Spacing = 12, Padding = 18 };
    private readonly Label status = Caption("MAUI · Idle", 13, Mint);
    private readonly Label hint = Caption("", 14, Muted);
    private readonly Button animate = ActionButton("Animate");
    private readonly IGameSceneManager manager;
    private readonly PlaygroundScene scene;
    private readonly IDispatcherTimer timer;
    private const int Frames = 90;
    private static readonly RendererChoice[] Choices = Enum.GetValues<RendererChoice>();
    private static readonly string[] Names = Choices.Select(choice => choice switch
    {
        RendererChoice.Maui => "MAUI",
        RendererChoice.SkiaCpu => "Skia CPU",
        RendererChoice.SkiaGpu => "Skia GPU",
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    }).ToArray();
    private readonly Button compare = ActionButton("Compare renderers");
    private readonly FrameSample sample = new(512);
    private CancellationTokenSource comparison;
    private int warmup;
    private string result;
    private int renderer;
    private bool playing;
    private bool? narrow;

    public PlaygroundPage(IGameSceneManager manager)
    {
        this.manager = manager;
        BackgroundColor = Ink;
        manager.LoadScene<PlaygroundScene>(view);
        scene = (PlaygroundScene)view.Scene;
        if (manager is GameSceneManager engine) engine.FrameRate = 30;

        view.StartInteraction += (_, e) =>
        {
            if (e.Touches.Length > 0 && view.TryGetWorldPoint(e.Touches[0], out var p) && scene.BeginDrag(p))
                SetPlaying(false);
        };
        view.DragInteraction += (_, e) =>
        {
            if (e.Touches.Length > 0 && view.TryGetWorldPoint(e.Touches[0], out var p))
            {
                scene.Move(p);
                view.Invalidate();
            }
        };
        view.EndInteraction += (_, _) => scene.EndDrag();
        view.CancelInteraction += (_, _) => scene.EndDrag();

        var reset = ActionButton("Reset");
        reset.Clicked += (_, _) => SelectScene(scene.Solar);
        var copy = ActionButton("Copy C#", true);
        copy.Clicked += async (_, _) =>
        {
            try
            {
                await Clipboard.Default.SetTextAsync(scene.Export());
                copy.Text = "Copied";
                await Task.Delay(1500);
            }
            catch (Exception error)
            {
                await DisplayAlertAsync("Copy failed", error.Message, "Close");
            }
            finally { copy.Text = "Copy C#"; }
        };

        var header = new Grid { ColumnDefinitions = Columns(GridLength.Star, GridLength.Auto, GridLength.Auto), ColumnSpacing = 8 };
        header.Add(Caption("Lighting playground", 24, Text, true));
        header.Add(reset, 1);
        header.Add(copy, 2);
        var presets = Segments(["Twin lights", "Solar eclipse"], 0, i => SelectScene(i == 1));
        animate.Clicked += (_, _) => SetPlaying(!playing);
        var toolbar = new Grid { ColumnDefinitions = Columns(GridLength.Star, GridLength.Auto), ColumnSpacing = 12 };
        toolbar.Add(presets);
        toolbar.Add(animate, 1);
        var preview = new Grid { RowDefinitions = Rows(GridLength.Auto, GridLength.Star, GridLength.Auto, GridLength.Auto, GridLength.Auto), RowSpacing = 12 };
        preview.Add(toolbar);
        stage.Add(view);
        preview.Add(stage, 0, 1);
        preview.Add(hint, 0, 2);
        var renderers = Segments(Names, 0, SelectRenderer);
        preview.Add(renderers, 0, 3);
        preview.Add(status, 0, 4);
        compare.Clicked += async (_, _) => await Compare(header, toolbar, renderers);
        inspector.Content = new VerticalStackLayout { Children = { compare, options } };
        view.FrameDrawn += OnDraw;
        inspector.BackgroundColor = Panel;
        body.Add(preview);
        body.Add(inspector);
        var root = new Grid { RowDefinitions = Rows(GridLength.Auto, GridLength.Star), RowSpacing = 18, Padding = 20 };
        root.Add(header);
        root.Add(body, 0, 1);
        body.SizeChanged += (_, _) =>
        {
            comparison?.Cancel();
            bool stacked = body.Width < 740 && body.Height > body.Width;
            if (narrow == stacked) return;
            narrow = stacked;
            body.ColumnDefinitions = stacked ? Columns(GridLength.Star) : Columns(GridLength.Star, new GridLength(body.Width < 740 ? 235 : 286));
            body.RowDefinitions = stacked ? Rows(new GridLength(1.35, GridUnitType.Star), GridLength.Star) : Rows(GridLength.Star);
            Grid.SetRow(inspector, stacked ? 1 : 0);
            Grid.SetColumn(inspector, stacked ? 0 : 1);
        };
        Content = root;
        SelectScene(false);

        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(750);
        timer.Tick += (_, _) => Report();
        Loaded += (_, _) => { ResetSample(); timer.Start(); };
#if ORBIT_BENCHMARK
        Loaded += async (_, _) =>
        {
            if (benchmarkStarted) return;
            benchmarkStarted = true;
            var report = new List<string> { "Scene\tRequested\tActual\tSamples\tSummary" };
            foreach (var solar in new[] { false, true })
            {
                SelectScene(solar);
                await Task.Delay(1000);
                var rows = await Compare(header, toolbar, renderers);
                report.AddRange(rows ?? ["Comparison cancelled"]);
                if (rows?.Count != Choices.Length) break;
            }
            var path = Path.Combine(FileSystem.AppDataDirectory, "orbit-benchmark.txt");
#if WINDOWS
            path = Path.Combine(Path.GetTempPath(), "orbit-benchmark.txt");
#endif
            File.WriteAllLines(path + ".tmp", report);
            File.Move(path + ".tmp", path, true);
#if ANDROID
            foreach (var line in report) Android.Util.Log.Info("OrbitBenchmark", line);
#endif
            status.Text = "Benchmark complete";
        };
#endif
        Unloaded += (_, _) => { comparison?.Cancel(); timer.Stop(); };
    }

    private void SetPlaying(bool value)
    {
        if (value == playing) return;
        playing = value;
        if (playing) ResetSample();
        if (playing) manager.Start();
        else manager.Pause();
        animate.Text = playing ? "Pause" : "Animate";
    }

    private void SelectRenderer(int index)
    {
        renderer = index;
        ResetSample();
        status.Text = "Drawing…";
        view.WorldRendererFactory = Choices[index] == RendererChoice.Maui ? null : SkiaBuilderExtensions.CreateSkiaRenderer(Choices[index] == RendererChoice.SkiaGpu);
        view.Invalidate();
    }

    private void ResetSample() => sample.Reset(Stopwatch.GetTimestamp(), view.RenderStatistics);

    private void OnDraw(TimeSpan duration)
    {
        if (comparison == null)
        {
            sample.Add(duration);
            return;
        }
        if (warmup > 0)
        {
            if (--warmup == 0) ResetSample();
            return;
        }
        if (result != null) return;
        sample.Add(duration);
        if (sample.Count == Frames)
        {
            var choice = Choices[renderer];
            var counters = view.RenderStatistics;
            result = sample.Describe(choice, Stopwatch.GetTimestamp(), counters);
            if (benchmarkStarted)
            {
                var name = scene.Solar ? "Solar" : "Twin";
                result = $"{name}\t{choice}\t{sample.ActualPath(choice, counters)}\t{sample.Count}\t{result}";
            }
        }
    }

    private void Report()
    {
        if (comparison != null)
        {
            status.Text = $"{renderer + 1}/{Choices.Length}   {Names[renderer]}   ·   " +
                (warmup > 0 ? "Warming up…" : $"{sample.Count}/{Frames} frames");
            return;
        }
        if (view.LightingStatus == LightingStatus.Unavailable)
            status.Text = "Lighting unavailable on this surface";
        else if (sample.Count > 0)
            status.Text = sample.Describe(Choices[renderer], Stopwatch.GetTimestamp(), view.RenderStatistics);
        else if (playing)
            status.Text = $"{Names[renderer]} · 0 FPS";
        else
            status.Text = $"{Names[renderer]} · Idle";
        ResetSample();
    }

    private bool benchmarkStarted = false;

    private async Task<List<string>> Compare(Grid header, Grid toolbar, Grid renderers)
    {
        if (comparison != null)
        {
            comparison.Cancel();
            return null;
        }
        if (!scene.Lighting.Enabled)
        {
            await DisplayAlertAsync("Lighting disabled", "Enable lighting to compare lit frames.", "Close");
            return null;
        }
        var original = renderer;
        var resume = playing;
        SetPlaying(false);
        scene.EndDrag();
        using var cancel = new CancellationTokenSource();
        comparison = cancel;
        header.IsEnabled = toolbar.IsEnabled = renderers.IsEnabled = options.IsEnabled = false;
        view.InputTransparent = true;
        compare.Text = "Cancel comparison";
        var redraw = Dispatcher.CreateTimer();
        redraw.Interval = TimeSpan.FromMilliseconds(8);
        redraw.Tick += (_, _) => view.Invalidate();
        var results = new List<string>();
        string message;
        try
        {
            redraw.Start();
            for (int i = 0; i < Names.Length; i++)
            {
                warmup = 12;
                result = null;
                SelectRenderer(i);
                Report();
                var start = Stopwatch.GetTimestamp();
                while (result == null)
                {
                    await Task.Delay(40, cancel.Token);
                    if (view.LightingStatus == LightingStatus.Unavailable)
                        throw new InvalidOperationException("Lighting unavailable on this surface.");
                    if (Stopwatch.GetElapsedTime(start).TotalSeconds > 30)
                        throw new TimeoutException($"{Names[i]} did not complete within 30 seconds.");
                }
                results.Add(result);
            }
            message = string.Join("\n\n", results);
        }
        catch (OperationCanceledException) { return null; }
        catch (Exception error) { message = error.Message; results = [message]; }
        finally
        {
            redraw.Stop();
            comparison = null;
            SelectRenderer(original);
            header.IsEnabled = toolbar.IsEnabled = renderers.IsEnabled = options.IsEnabled = true;
            view.InputTransparent = false;
            compare.Text = "Compare renderers";
            if (resume && IsLoaded) SetPlaying(true);
        }
        if (IsLoaded && !benchmarkStarted)
            await DisplayAlertAsync($"{(scene.Solar ? "Solar eclipse" : "Twin lights")} · {Frames} frames each", message, "Close");
        return results;
    }

    private void SelectScene(bool solar)
    {
        SetPlaying(false);
        scene.Reset(solar);
        hint.Text = solar ? "Drag the sun or planet to change the light direction." : "Drag either light or the central blocker.";
        options.Clear();
        options.Add(Caption("SCENE CONTROLS", 12, Mint, true));
        Toggle("Lighting", true, value => scene.Lighting.Enabled = value);
        Toggle("Cast shadows", scene.Shadows, value => scene.Shadows = value);
        if (!solar) Toggle("Blue light", scene.SecondLight, value => scene.SecondLight = value);
        Control("Intensity", 0, 5, scene.Power, value => scene.Power = value);
        Control("Ambient", 0, 1, scene.Lighting.Ambient.Intensity, value => scene.Lighting.Ambient.Intensity = value);
        Control("Shadow softness", 0, 1, scene.Softness, value => scene.Softness = value);
        if (!solar) Control("Light radius", 100, 720, scene.Range, value => scene.Range = value);
        Control(solar ? "Planet radius" : "Blocker radius", 24, 106, scene.Disk.Radius, value =>
        {
            scene.Disk.Radius = value;
            var p = scene.Disk.Center;
            scene.Disk.Center = new(Math.Clamp(p.X, value, PlaygroundScene.Width-value),
                Math.Clamp(p.Y, value, PlaygroundScene.Height-value));
            scene.AimSun();
        });
        view.Invalidate();
    }

    private void Control(string title, double min, double max, double initial, Action<float> change)
    {
        string Format(double value) => value.ToString(max > 10 ? "0" : "0.00");
        var number = Caption(Format(initial), 14, Mint, true);
        var row = new Grid { ColumnDefinitions = Columns(GridLength.Star, GridLength.Auto) };
        row.Add(Caption(title, 15, Text));
        row.Add(number, 1);
        var slider = new Slider { Maximum = max, Minimum = min, Value = initial,
            MinimumTrackColor = Mint, MaximumTrackColor = Track, ThumbColor = Text };
        SemanticProperties.SetDescription(slider, title);
        slider.ValueChanged += (_, e) =>
        {
            change((float)e.NewValue);
            number.Text = Format(e.NewValue);
            view.Invalidate();
        };
        options.Add(new VerticalStackLayout { Children = { row, slider } });
    }

    private void Toggle(string title, bool initial, Action<bool> change)
    {
        var toggle = new Switch { IsToggled = initial, OnColor = Mint };
        SemanticProperties.SetDescription(toggle, title);
        toggle.Toggled += (_, e) => { change(e.Value); view.Invalidate(); };
        var row = new Grid { ColumnDefinitions = Columns(GridLength.Star, GridLength.Auto) };
        row.Add(Caption(title, 15, Text));
        row.Add(toggle, 1);
        options.Add(row);
    }

    private static Grid Segments(string[] names, int selected, Action<int> choose)
    {
        var row = new Grid { ColumnSpacing = 5 };
        var buttons = new List<Button>();
        for (int i = 0; i < names.Length; i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var button = ActionButton(names[i], i == selected);
            int index = i;
            button.Clicked += (_, _) =>
            {
                if (index == selected) return;
                StyleButton(buttons[selected], false);
                StyleButton(button, true);
                selected = index;
                choose(index);
            };
            buttons.Add(button);
            row.Add(button, i);
        }
        return row;
    }

    private static Button ActionButton(string title, bool selected = false)
    {
        var button = new Button { Text = title, FontSize = 14, FontAttributes = FontAttributes.Bold,
            Padding = new Thickness(12, 7), CornerRadius = 9, MinimumHeightRequest = 40 };
        StyleButton(button, selected);
        return button;
    }

    private static void StyleButton(Button button, bool selected)
    {
        button.BackgroundColor = selected ? Mint : Track;
        button.TextColor = selected ? Ink : Text;
    }

    private static Label Caption(string title, double size, Color color, bool bold = false) =>
        new() { Text = title, FontSize = size, TextColor = color, VerticalOptions = LayoutOptions.Center,
            FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None };

    private static RowDefinitionCollection Rows(params GridLength[] sizes) =>
        new(sizes.Select(s => new RowDefinition(s)).ToArray());

    private static ColumnDefinitionCollection Columns(params GridLength[] sizes) =>
        new(sizes.Select(s => new ColumnDefinition(s)).ToArray());
}
