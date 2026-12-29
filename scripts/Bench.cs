using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>
/// `-- --bench`: what every option costs. Fights for a while, sets off some shells, stops time in the middle of it, and measures that same
/// moment with each option changed, and right before each one the same moment on High. `--inside` looks through a trooper's eyes. Needs a real window, best with `--resolution 1920x1080`.
/// </summary>
public sealed partial class Bench : Node
{
    readonly Main game = null!; readonly List<(string What, Action Do)> runs = new(); float time; int run = -1, frames; double gpu, cpu, whole; double usual; bool own; readonly bool inside = OS.GetCmdlineUserArgs().Contains("--inside"); readonly System.Diagnostics.Stopwatch clock = new();
    public Bench() { }
    public Bench(Main g)
    {
        game = g; ProcessMode = ProcessModeEnum.Always; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); GD.Seed(4);
        runs.Add(("warming up", () => { })); runs.Add(("High", () => { }));
        foreach (var o in Settings.All) if (o.Levels != null) { var each = o.Levels.Concat(o.Words != null ? Enumerable.Range(0, o.Words.Length).Select(i => (float)i) : new[] { o.Min }).Distinct().Where(v => v != o.Usual).OrderBy(v => v); foreach (float v in each) runs.Add((o.Name, () => o.Value = v)); }
        for (int p = 0; p < Settings.Presets.Length; p++) { int q = p; runs.Add(("PRESET " + Settings.Presets[p], () => Settings.Preset = q)); } runs.Add(("High again", () => { }));
    }

    public override void _Process(double delta)
    {
        time += (float)delta; var b = game.Battle; Vector3 mid = new(0, 0, 60);
        if (run < 0)
        {
            game.Watch(mid, 40); if (inside && game.Player != null) { if (time < 10.5f) return; } else if (time < 9) return;
            if (!GetTree().Paused) { if (time < 9.3f) { if (inside && game.Player == null) { game.Enter(b.Units.Where(u => !u.Bug && u.Alive).OrderByDescending(u => u.Pos.Z).First()); game.AimAt(b.Ground.Snap(mid)); }  for (int i = 0; i < 4 && b.Blasts.Count < 4 && frames == 0; i++) b.Blasts.Add(new Blast(b.Ground.Snap(mid + new Vector3(i * 9 - 13, 0, i % 2 * 9 - 6)), 9)); frames = 1; return; } GetTree().Paused = true; GD.Print($"{b.Troopers} troopers, {b.Bugs} bugs, 4 explosions, {DisplayServer.WindowGetSize()}"); }
            Next(); return;
        }
        frames++; if (frames == 25) { gpu = cpu = 0; clock.Restart(); } if (frames <= 25) return;
        var id = GetViewport().GetViewportRid(); gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(id); cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(id) + RenderingServer.GetFrameSetupTimeCpu();
        if (frames < 105) return;
        gpu /= 80; cpu /= 80; whole = clock.Elapsed.TotalMilliseconds / 80; if (!own) { usual = gpu; own = true; Set(); return; } var o = Settings.All.Find(x => x.Name == runs[run].What);
        GD.Print(FormattableString.Invariant($"{runs[run].What,-28} {o?.Shown,-12} gpu {gpu,6:0.00} ms  {gpu - usual,6:+0.00;-0.00}   cpu {cpu,5:0.00}   frame {whole,6:0.00}   {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1000,6:0} k triangles, {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0} draws"));
        if (runs[run].What.StartsWith("PRESET") || runs[run].What == "High") GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath($"res://shots/q{(inside ? "i" : "")}_{runs[run].What.Replace(' ', '_')}.png"));
        Next();
    }

    void Next() { if (++run >= runs.Count) { GetTree().Quit(); return; } own = false; Set(); }
    void Set() { Settings.Reset(); if (own) runs[run].Do(); game.Apply(); frames = 0; }
}
