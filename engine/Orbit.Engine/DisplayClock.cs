#if IOS || MACCATALYST
using CoreAnimation;
using Foundation;
#elif ANDROID
using Android.Views;
#elif WINDOWS
using Microsoft.UI.Xaml.Media;
#endif

namespace Orbit.Engine;

// One subscription per active scene. Callbacks run on the UI thread and report
// monotonic display timestamps in milliseconds, independent of wall-clock changes.
internal sealed class DisplayClock :
#if ANDROID
    Java.Lang.Object, Choreographer.IFrameCallback
#else
    IDisposable
#endif
{
    private readonly Action<double> tick;
#if IOS || MACCATALYST
    private readonly CADisplayLink link;
#elif ANDROID
    private readonly Choreographer clock = Choreographer.Instance;
    private bool stopped;
#elif !WINDOWS
    private readonly IDispatcher dispatcher;
    private readonly TimeSpan interval;
    private readonly System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
#endif

    internal DisplayClock(IDispatcher dispatcher, double rate, Action<double> tick)
    {
        this.tick = tick;
#if IOS || MACCATALYST
        link = CADisplayLink.Create(OnFrame);
        float preferred = rate == 0 ? 120 : (float)Math.Clamp(rate, 60, 120);
        link.PreferredFrameRateRange = new CAFrameRateRange { Minimum = 30, Maximum = preferred, Preferred = preferred };
        link.AddToRunLoop(NSRunLoop.Main, NSRunLoopMode.Common);
#elif ANDROID
        clock.PostFrameCallback(this);
#elif WINDOWS
        CompositionTarget.Rendering += OnFrame;
#else
        this.dispatcher = dispatcher;
        interval = TimeSpan.FromMilliseconds(1000 / (rate == 0 ? 60 : Math.Clamp(rate, 1, 240)));
        dispatcher.DispatchDelayed(interval, OnFrame);
#endif
    }

#if IOS || MACCATALYST
    private void OnFrame() => tick(link.Timestamp * 1000);
#elif ANDROID
    public void DoFrame(long frameTimeNanos)
    {
        if (!stopped)
        {
            clock.PostFrameCallback(this);
            tick(frameTimeNanos / 1_000_000d);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !stopped)
        {
            stopped = true;
            clock.RemoveFrameCallback(this);
        }
        base.Dispose(disposing);
    }
#elif WINDOWS
    private void OnFrame(object sender, object args) =>
        tick(((RenderingEventArgs)args).RenderingTime.TotalMilliseconds);
#else
    private void OnFrame()
    {
        if (timer.IsRunning)
        {
            dispatcher.DispatchDelayed(interval, OnFrame);
            tick(timer.Elapsed.TotalMilliseconds);
        }
    }
#endif

#if !ANDROID
    public void Dispose()
    {
#if IOS || MACCATALYST
        link.Invalidate();
        link.Dispose();
#elif WINDOWS
        CompositionTarget.Rendering -= OnFrame;
#else
        timer.Stop();
#endif
    }
#endif
}
