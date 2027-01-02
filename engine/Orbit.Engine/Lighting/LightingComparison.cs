#if MACCATALYST || IOS
using System.Diagnostics;
using System.Numerics;

namespace Orbit.Engine;

// Opt-in diagnostic. Replay the same bitmap synchronously before the first presentation.
internal static class LightingComparison
{
    internal static void Run(byte[] source, int width, SceneLighting scene, LightingCompositor cpu, MetalLighting gpu)
    {
        Compare(source, width, scene, cpu, gpu, "scene");

        // Exercise overlapping shadows and transparent pixels even when the
        // running sample only uses one light. Never modify the presented frame.
        const int w = 97, h = 67;
        if (source.Length < w * h * 4) return;
        var pixels = new byte[w * h * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte alpha = (byte)((i / 4) % 256);
            pixels[i] = alpha;
            pixels[i + 1] = (byte)(alpha / 2);
            pixels[i + 2] = (byte)(alpha / 3);
            pixels[i + 3] = alpha;
        }
        var mixed = new SceneLighting
        {
            Ambient = { Intensity = 0.08f },
            DirectionalLights =
            {
                new DirectionalLight(Vector2.UnitX) { Color = Colors.Red, Intensity = 0.7f },
                new DirectionalLight(new Vector2(-3, 2)) { Color = Colors.Blue, CastsShadows = false }
            },
            PointLights =
            {
                new PointLight(new PointF(8.5f, 31.5f), 93) { Color = Colors.Lime, Falloff = LightFalloff.Linear },
                new PointLight(new PointF(78, 60), 80) { Color = Colors.Orange }
            },
            Occluders =
            {
                new CircleOccluder(new PointF(34.5f, 31.5f), 10) { ShadeAsSphere = true },
                new CircleOccluder(new PointF(48.5f, 33.5f), 12)
            },
            EmissiveRegions =
            {
                new EmissiveRegion(new RectF(38.5f, 11.5f, 20, 18)) { Color = Colors.Pink, Intensity = 0.25f },
                new EmissiveRegion(new RectF(45, 22, 10, 20)) { Color = Colors.Cyan, Intensity = 0.15f }
            }
        };
        var reference = new LightingCompositor(w);
        Compare(pixels, w, mixed, reference, gpu, "mixed");
        mixed.PointLights[0].Position = mixed.Occluders[0].Center;
        mixed.Occluders[1].Enabled = false;
        mixed.DirectionalLights.Clear();
        mixed.EmissiveRegions.Clear();
        Compare(pixels, w, mixed, reference, gpu, "moved");
    }

    private static void Compare(byte[] source, int width, SceneLighting scene,
        LightingCompositor cpu, MetalLighting gpu, string label)
    {
        const int samples = 40;
        string[] names = LightingCompositor.IsSolarScene(scene) ? ["General", "Solar", "Metal"] : ["General", "Metal"];
        var outputs = names.Select(_ => new byte[source.Length]).ToArray();
        var times = names.Select(_ => new double[samples]).ToArray();
        for (int iteration = -3; iteration < samples; iteration++)
        {
            for (int i = 0; i < names.Length; i++)
            {
                int index = (iteration + 3 + i) % names.Length;
                byte[] output = outputs[index];
                source.CopyTo(output, 0);
                long start = Stopwatch.GetTimestamp();
                switch (names[index])
                {
                    case "General": cpu.ApplyGeneral(output, scene); break;
                    case "Solar": cpu.Apply(output, scene); break;
                    case "Metal":
                        if (!gpu.Compute(output, output, width, scene))
                        {
                            Console.WriteLine($"Orbit {label} exceeds Metal limits, CPU fallback");
                            return;
                        }
                        break;
                }
                if (iteration >= 0)
                {
                    times[index][iteration] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                }
            }
        }

        for (int i = 0; i < names.Length; i++)
        {
            var timings = times[i];
            Array.Sort(timings);
            int maximum = 0;
            int errors = 0;
            for (int j = 0; j < source.Length; j++)
            {
                int delta = Math.Abs(outputs[0][j] - outputs[i][j]);
                maximum = Math.Max(maximum, delta);
                if (delta > 1 || (j % 4 == 3 && delta != 0))
                {
                    errors++;
                }
            }
            double median = (timings[samples / 2 - 1] + timings[samples / 2]) / 2;
            double p95 = timings[(int)Math.Ceiling(samples * 0.95) - 1];
            Console.WriteLine($"Orbit {label} {names[i]} {width}x{source.Length / 4 / width} " +
                $"median={median:F3} ms p95={p95:F3} ms maxDelta={maximum} errors={errors}");
        }
    }
}
#endif
