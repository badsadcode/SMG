using System;
using System.Globalization;
using System.Text;
using Godot;

namespace SMG;

/// <summary>
/// F9 writes a text file with what we need to make the game faster, and nothing about whoever plays: no names, no folders, no serial
/// numbers, no date. It stays on the computer. The game never sends anything anywhere.
/// </summary>
public sealed class Report
{
    const int Kept = 6000; readonly float[] frames = new float[Kept], thinking = new float[Kept], drawing = new float[Kept]; int next, count;
    float worst, played; int slow; string worstWhen = "";

    /// <summary>Once a frame: how long it took, and how much of that went into the battle and into preparing the picture (milliseconds).</summary>
    public void Note(float frame, float battle, float view, Func<string> when)
    {
        played += frame / 1000; if (played < 3) return; // loading is not the game's speed
        frames[next] = frame; thinking[next] = battle; drawing[next] = view; next = (next + 1) % Kept; count = Math.Min(Kept, count + 1);
        if (frame > 33.4f) slow++;
        if (frame > worst) { worst = frame; worstWhen = when(); }
    }

    static float Mean(float[] a, int n) { double s = 0; for (int i = 0; i < n; i++) s += a[i]; return n == 0 ? 0 : (float)(s / n); }

    public string Text(string now, Viewport view)
    {
        var t = new StringBuilder(); void Line(string name, FormattableString what) => t.AppendLine($"{name,-22}{what.ToString(CultureInfo.InvariantCulture)}");
        var sorted = frames.AsSpan(0, count).ToArray(); Array.Sort(sorted); float At(float share) => count == 0 ? 0 : sorted[Math.Min(count - 1, (int)(count * share))]; float mean = Mean(frames, count), fps = mean > 0 ? 1000 / mean : 0;
        double gpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(view.GetViewportRid()); var os = OS.GetMemoryInfo(); double M(Performance.Monitor m) => Performance.GetMonitor(m); var screen = DisplayServer.ScreenGetSize(); var size = view.GetVisibleRect().Size; var window = DisplayServer.WindowGetSize();
        t.AppendLine("LANTERN WAR PERFORMANCE REPORT").AppendLine("This file is only on your computer. The game does not send it anywhere.").AppendLine("It holds no names, folders or dates. Read it, then share it if you like.").AppendLine();
        Line("Game version", $"{ProjectSettings.GetSetting("application/config/version")}"); Line("Godot", $"{Engine.GetVersionInfo()["string"]}"); t.AppendLine();
        t.AppendLine("COMPUTER"); Line("Graphics card", $"{RenderingServer.GetVideoAdapterName()}"); Line("Graphics API", $"{RenderingServer.GetVideoAdapterApiVersion()}"); var driver = OS.GetVideoAdapterDriverInfo(); Line("Graphics driver", $"{(driver.Length > 1 ? driver[1] : "unknown")}");
        Line("Processor", $"{OS.GetProcessorName().Trim()}, {OS.GetProcessorCount()} threads"); Line("Memory", $"{os["physical"].AsInt64() / 1073741824.0:0} GB"); Line("System", $"{OS.GetName()} {OS.GetVersion()}"); Line("Screen", $"{screen.X} x {screen.Y}, {DisplayServer.ScreenGetRefreshRate():0} Hz"); Line("Game window", $"{window.X} x {window.Y}, interface {size.X:0} x {size.Y:0}, vsync {DisplayServer.WindowGetVsyncMode()}"); t.AppendLine();
        t.AppendLine("SETTINGS").AppendLine(Settings.Text()); t.AppendLine($"SPEED (last {count} frames)"); Line("Average", $"{fps:0} fps, {mean:0.0} ms a frame"); Line("Slowest 1 in 100", $"{At(0.99f):0.0} ms"); Line("Slowest 1 in 1000", $"{At(0.999f):0.0} ms"); Line("Battle, thinking", $"{Mean(thinking, count):0.00} ms a frame"); Line("Preparing the picture", $"{Mean(drawing, count):0.00} ms a frame"); Line("Graphics card busy", $"{gpu:0.0} ms, this moment"); Line("Frames over 33 ms", $"{slow} in {played / 60:0.0} minutes"); Line("Worst frame", $"{worst:0} ms"); Line("  what was going on", $"{(worstWhen == "" ? "-" : worstWhen)}"); t.AppendLine();
        t.AppendLine("RIGHT NOW"); Line("Battle", $"{now}"); Line("Draw calls", $"{M(Performance.Monitor.RenderTotalDrawCallsInFrame):0}"); Line("Triangles", $"{M(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1000:0} thousand"); Line("Video memory used", $"{M(Performance.Monitor.RenderVideoMemUsed) / 1048576:0} MB"); Line("Memory used", $"{GC.GetTotalMemory(false) / 1048576.0:0} MB game code, {M(Performance.Monitor.MemoryStatic) / 1048576:0} MB engine"); Line("Garbage collections", $"{GC.CollectionCount(0)} / {GC.CollectionCount(1)} / {GC.CollectionCount(2)}"); Line("Objects", $"{M(Performance.Monitor.ObjectNodeCount):0} nodes, {M(Performance.Monitor.Physics3DActiveObjects):0} moving stones");
        return t.ToString();
    }

    /// <summary>Saves it in `reports` next to the game, or in the game's own data folder if that is not allowed. Says where in words, because a full path on a stream shows somebody's user name.</summary>
    public static string Save(string text)
    {
        string beside = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://reports") : System.IO.Path.Combine(System.IO.Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "reports");
        foreach (var (folder, words) in new[] { (beside, "in the reports folder, next to the game"), (ProjectSettings.GlobalizePath("user://reports"), "in the game's data folder") })
            try
            {
                System.IO.Directory.CreateDirectory(folder); if (OS.HasFeature("editor")) System.IO.File.WriteAllText(System.IO.Path.Combine(folder, ".gdignore"), "");
                int n = 1; while (System.IO.File.Exists(System.IO.Path.Combine(folder, $"lantern-war-report-{n}.txt"))) n++;
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder, $"lantern-war-report-{n}.txt"), text); return $"Report {n} saved {words}";
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { }
        return "The report could not be saved";
    }
}
