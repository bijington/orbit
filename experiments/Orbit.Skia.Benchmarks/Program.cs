using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Foundation;
using Metal;
using Microsoft.Maui.Graphics;
using Orbit.Engine;
using Orbit.Skia;
using SkiaSharp;

using var pool = new NSAutoreleasePool();
var device = MTLDevice.SystemDefault ?? throw new Exception("No Metal device");
using var queue = device.CreateCommandQueue();
using var metal = new GRMtlBackendContext { Device = device, Queue = queue };
using var context = GRContext.CreateMetal(metal) ?? throw new Exception("Skia Metal unavailable");
Console.WriteLine($"Skia Metal ready on {device.Name}");

var solar = new SceneLighting
{
    Ambient = { Color = Color.FromRgb(148, 179, 233), Intensity = 0.35f },
    DirectionalLights = { new DirectionalLight(new Vector2(3, 2)) { Color = Color.FromRgb(255, 239, 209), Intensity = 1.35f } },
    Occluders = { new CircleOccluder(new PointF(327, 235.5f), 78.5f) { ShadeAsSphere = true } }
};
var lamps = new SceneLighting { Ambient = { Intensity = 0.28f } };
foreach (var (x, color) in new[] { (192, Colors.Orange), (448, Colors.CornflowerBlue) })
{
    lamps.PointLights.Add(new PointLight(new PointF(x, 144), 268) { Color = color, Intensity = 2.8f });
    lamps.EmissiveRegions.Add(new EmissiveRegion(new RectF(x - 12, 138, 24, 12)) { Color = color, Intensity = 1.5f });
}

Run("solar", 654, 471, solar);
solar.Occluders[0].Center = new PointF(523, 376.5f);
solar.Occluders[0].Radius = 125.5f;
Run("solar HD", 1046, 753, solar);
solar.DirectionalLights[0].ShadowSoftness = 0.12f;
Run("soft solar HD", 1046, 753, solar);
Run("lamps", 640, 360, lamps);
lamps.DirectionalLights.Add(new DirectionalLight(Vector2.UnitX) { Color = Colors.Red });
lamps.Occluders.Add(new CircleOccluder(new PointF(302, 180), 56) { ShadeAsSphere = true });
lamps.Occluders.Add(new CircleOccluder(new PointF(380, 180), 43));
lamps.PointLights[1].Falloff = LightFalloff.Linear;
Run("mixed", 640, 360, lamps);
Run("mixed BGRA", 640, 360, lamps, true);
lamps.DirectionalLights[0].ShadowSoftness = 0.12f;
lamps.PointLights[0].ShadowSoftness = 0.25f;
lamps.PointLights[1].ShadowSoftness = 0.08f;
Run("soft mixed", 640, 360, lamps);
Run("soft mixed BGRA", 640, 360, lamps, true);

void Run(string label, int width, int height, SceneLighting lighting, bool bgra = false)
{
    Console.WriteLine($"{label} {width}x{height}");
    var info = new LightingSurfaceInfo(width, height, bgra ? LightingPixelFormat.Bgra8888 : LightingPixelFormat.Rgba8888);
    var imageInfo = new SKImageInfo(width, height, bgra ? SKColorType.Bgra8888 : SKColorType.Rgba8888, SKAlphaType.Premul);
    var source = new byte[imageInfo.BytesSize];
    var random = new Random(713);
    for (int i = 0; i < source.Length; i += 4)
    {
        int alpha = i % 64 == 0 ? random.Next(256) : 255;
        source[i + 3] = (byte)alpha;
        for (int c = 0; c < 3; c++) source[i + c] = (byte)random.Next(alpha + 1);
    }

    var cpu = new LightingCompositor(width, bgra);
    using var native = bgra ? null : new MetalLighting(info, false);
    using var skia = new SkiaLightingBackend(info, context);
    using var target = SKSurface.Create(context, false, imageInfo);
    using var raster = SKImage.FromPixelCopy(imageInfo, source);
    using var texture = raster.ToTextureImage(context, false);
    Require(texture.IsTextureBacked);
    var expected = (byte[])source.Clone();
    cpu.ApplyGeneral(expected, lighting);
    var result = GC.AllocateArray<byte>(source.Length, pinned: true);
    var pointer = Marshal.UnsafeAddrOfPinnedArrayElement(result, 0);

    void Read() => Require(target.ReadPixels(imageInfo, pointer, imageInfo.RowBytes, 0, 0));
    void Draw() => Require(skia.TryDraw(texture, target.Canvas, lighting));
    void Resident()
    {
        Draw();
        target.Flush(submit: true, synchronous: true);
    }
    void Check(string path)
    {
        int max = 0, errors = 0;
        for (int i = 0; i < result.Length; i++)
        {
            int delta = Math.Abs(result[i] - expected[i]);
            max = Math.Max(max, delta);
            if (delta > (i % 4 == 3 ? 0 : 1)) errors++;
        }
        Console.WriteLine($"  {path} maxDelta={max} errors={errors}");
        if (errors != 0) Environment.ExitCode = 1;
    }

    var cases = new List<(string Name, Action Apply)> { ("CPU", () => cpu.Apply(result, lighting)) };
    if (native != null) cases.Add(("Metal", () => Require(native.TryApply(source, result, lighting))));
    cases.Add(("Skia buffers", () => Require(skia.TryApply(source, result, lighting))));
    cases.Add(("Skia resident", Resident));
    cases.Add(("Skia texture + read", () => { Draw(); Read(); }));
    cases.Add(("Read completed surface", Read));

    foreach (var test in cases)
    {
        source.CopyTo(result, 0);
        test.Apply();
        if (test.Name == "Skia resident") Read();
        Check(test.Name);
    }
    // Exercise the real O11 pipeline. A fifth lamp exceeds the prototype limit.
    // Its output must match general CPU lighting and the next frame must recover.
    if (bgra)
    {
        var overflow = new SceneLighting { Ambient = { Intensity = 0.1f } };
        for (int i = 0; i < 5; i++)
            overflow.PointLights.Add(new PointLight(new PointF(i * 100, 100), 125));
        Require(!skia.TryApply(source, result, overflow));
        using var pipeline = new LightingPipeline(info, surface => new SkiaLightingBackend(surface, context));
        source.CopyTo(result, 0);
        pipeline.Apply(result, overflow);
        var fallback = (byte[])source.Clone();
        cpu.ApplyGeneral(fallback, overflow);
        Require(result.AsSpan().SequenceEqual(fallback));
        source.CopyTo(result, 0);
        pipeline.Apply(result, lighting);
        Check("after fallback");
        Require(skia.TryApply(source, result, lighting));
        Check("reused adapter");
        return;
    }
    if (Environment.ExitCode != 0) return;

    const int samples = 40;
    var times = cases.Select(_ => new double[samples]).ToArray();
    for (int iteration = 0; iteration < samples + 5; iteration++)
    {
        for (int j = 0; j < cases.Count; j++)
        {
            using var frame = new NSAutoreleasePool();
            int index = (j + iteration) % cases.Count;
            var test = cases[index];
            if (index == 0) source.CopyTo(result, 0);
            long start = Stopwatch.GetTimestamp();
            test.Apply();
            if (iteration >= 5) times[index][iteration - 5] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
    }
    GC.KeepAlive(result);
    for (int i = 0; i < times.Length; i++)
    {
        var t = times[i];
        Array.Sort(t);
        Console.WriteLine($"  {cases[i].Name} median={(t[19] + t[20]) / 2:F3}ms p95={t[37]:F3}ms");
    }
}

static void Require(bool ok)
{
    if (!ok) throw new InvalidOperationException("Benchmark operation failed or requested fallback.");
}
