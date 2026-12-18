using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ShowdownPlus.NewLook;

/// <summary>
/// Small animations (one shared timer). Everything jumps straight to the end when Windows' "Animation effects"
/// setting is off, so the new look never moves for people who asked it not to.
/// </summary>
internal static class Motion
{
    /// <summary>For automated tests: no animations, every change happens at once.</summary>
    internal static bool Instant;

    private static readonly System.Windows.Forms.Timer Clock = new() { Interval = 15 };
    private static readonly List<Tween> Running = [];
    private static readonly Stopwatch Watch = Stopwatch.StartNew();

    static Motion() => Clock.Tick += (_, _) => Tick();

    /// <summary>Milliseconds since the program started; for drawing things that move on their own (shimmer).</summary>
    public static double Now => Watch.Elapsed.TotalMilliseconds;

    /// <summary>False when Windows says not to animate (Settings > Accessibility > Visual effects > Animation effects).</summary>
    public static bool Enabled
    {
        get
        {
            if (Instant || Shell.Answer is not null) // automated tests: everything at once
                return false;
            try
            {
                return SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, out bool on, 0) ? on : SystemInformation.UIEffectsEnabled;
            }
            catch
            {
                return true;
            }
        }
    }

    private sealed class Tween(object? key, double start, double ms, Action<float> step, Action? done)
    {
        public readonly object? Key = key;
        public readonly double Start = start, Ms = ms;
        public readonly Action<float> Step = step;
        public readonly Action? Done = done;
    }

    /// <summary>
    /// Runs <paramref name="step"/> with 0→1 (eased) over <paramref name="ms"/>, then <paramref name="done"/>.
    /// A new animation with the same <paramref name="key"/> replaces the old one. Without motion it runs step(1) at once.
    /// </summary>
    public static void Run(object? key, int ms, Action<float> step, Action? done = null, Func<float, float>? ease = null)
    {
        ease ??= EaseOut;
        if (key is not null)
            Running.RemoveAll(t => Equals(t.Key, key));
        if (!Enabled || ms <= 0)
        {
            step(1);
            done?.Invoke();
            return;
        }
        var e = ease;
        Running.Add(new Tween(key, Now, ms, t => step(e(t)), done));
        step(e(0));
        Clock.Start();
    }

    /// <summary>Stops an animation without finishing it.</summary>
    public static void Stop(object key) => Running.RemoveAll(t => Equals(t.Key, key));

    public static bool IsRunning(object key) => Running.Any(t => Equals(t.Key, key));

    /// <summary>Keeps calling <paramref name="frame"/> (for continuous effects) until it returns false.</summary>
    public static void Loop(object key, Func<bool> frame)
    {
        Running.RemoveAll(t => Equals(t.Key, key));
        if (!Enabled)
            return;
        Tween? self = null;
        self = new Tween(key, Now, double.MaxValue, _ =>
        {
            if (!frame())
                Running.Remove(self!);
        }, null);
        Running.Add(self);
        Clock.Start();
    }

    private static void Tick()
    {
        var now = Now;
        foreach (var t in Running.ToArray())
        {
            if (!Running.Contains(t))
                continue;
            float p = t.Ms == double.MaxValue ? 0 : (float)Math.Clamp((now - t.Start) / t.Ms, 0, 1);
            try { t.Step(p); }
            catch { Running.Remove(t); continue; }
            if (p >= 1)
            {
                Running.Remove(t);
                try { t.Done?.Invoke(); } catch { }
            }
        }
        if (Running.Count == 0)
            Clock.Stop();
    }

    public static float EaseOut(float t) => 1 - (1 - t) * (1 - t) * (1 - t);
    public static float EaseInOut(float t) => t < 0.5f ? 4 * t * t * t : 1 - MathF.Pow(-2 * t + 2, 3) / 2;
    public static float Linear(float t) => t;

    /// <summary>Overshoots a little and settles, like something springy.</summary>
    public static float Spring(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1;
        return 1 + c3 * MathF.Pow(t - 1, 3) + c1 * MathF.Pow(t - 1, 2);
    }

    public static float Lerp(float a, float b, float t) => a + (b - a) * t;

    public static RectangleF Lerp(RectangleF a, RectangleF b, float t) =>
        new(Lerp(a.X, b.X, t), Lerp(a.Y, b.Y, t), Lerp(a.Width, b.Width, t), Lerp(a.Height, b.Height, t));

    private const int SPI_GETCLIENTAREAANIMATION = 0x1042;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(int action, int param, out bool value, int winIni);
}
