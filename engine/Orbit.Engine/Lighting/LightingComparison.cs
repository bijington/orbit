#if MACCATALYST || IOS
using System.Diagnostics;

namespace Orbit.Engine;

// Opt-in diagnostic. Replay the same bitmap synchronously before the first presentation.
internal static class LightingComparison
{
    internal static void Run(byte[] source, int width, SceneLighting scene, LightingCompositor cpu, MetalLighting gpu)
    {
        const int samples = 40;
        string[] names = ["General", "Solar", "Metal"];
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
                switch (index)
                {
                    case 0: cpu.ApplyGeneral(output, scene); break;
                    case 1: cpu.Apply(output, scene); break;
                    case 2: gpu.Apply(output, width, scene); break;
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
            Console.WriteLine($"Orbit {names[i]} {width}x{source.Length / 4 / width} " +
                $"median={median:F3} ms p95={p95:F3} ms maxDelta={maximum} errors={errors}");
        }
    }
}
#endif
