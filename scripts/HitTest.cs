using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>`-- --hits`: shoots at bugs of every kind up close and leaves pictures, then kills hundreds with each ragdoll option and says what that costs.</summary>
public sealed partial class HitTest : Node
{
    readonly Main game = null!; readonly Queue<(float Wait, Action Do)> script = new(); float wait; readonly List<double> frames = new(); double physics; int most; bool measure; readonly System.Diagnostics.Stopwatch clock = new();
    string pose = ""; Unit[]? row; Action? then; int later; void Then2(Action a) { then = a; later = 25; }
    public HitTest() { }
    public HitTest(Main g)
    {
        game = g; var b = g.Battle; Vector3 m = b.Ground.Snap(new Vector3(0, 0, 84)); void Then(float after, Action a) => script.Enqueue((after, a)); void Clear() => b.Units.RemoveAll(u => u.Bug && u.Kind != Kind.Nest);
        void Snap(string n) => GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath($"res://shots/{n}.png"));
        b.Calm = true; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); var right = new Vector3(1, 0, 0); var hud = g.GetChildren().OfType<CanvasLayer>().SelectMany(l => l.GetChildren()).OfType<Hud>().First(); hud.Hide();
        Then(0.5f, () => { Clear(); b.Units.RemoveAll(u => !u.Bug); row = new[] { Kind.Skitter, Kind.Slinger, Kind.Scorcher, Kind.Brute, Kind.Moth }.Select((k, i) => { var u = b.Spawn(k, b.Ground.Snap(m + right * (i * 4.2f - 8))); if (k == Kind.Moth) u.High = 3; return u; }).ToArray(); foreach (var u in row!) u.Yaw = 0; game.Watch(m, 13); });
        Then(3, () => Snap("h0_before")); Then(0.1f, () => { foreach (var u in row!) { b.Hurt(u, 10, right); u.Mine = u.Kind is Kind.Skitter or Kind.Brute; } }); Then(0.07f, () => Snap("h1_hit"));
        Then(1, () => { foreach (var u in row!) b.Hurt(u, 9999, right); }); Then(0.15f, () => Snap("h2_dying")); Then(0.4f, () => Snap("h3_falling")); Then(1, () => Snap("h4_down")); Then(4, () => { Snap("h5_lying"); GD.Print($"after 5 s: {game.Dolls.Tumbling} tumble, {game.Dolls.Lying} lie still"); foreach (var u in row!) GD.Print($"  {u.Kind,-9} lies {(u.Lies is { } p ? $"{p.Y - b.Ground.Height(p.X, p.Z):0.00} m above the ground, {Battle.Flat(p - u.Pos).Length():0.0} m from where it died" : "NOT A RAGDOLL")}"); });
        void Trigger(bool down) => Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = new(800, 450) });
        Then(0.2f, () => { Clear(); hud.Show(); var me = b.Spawn(Kind.Trooper, b.Ground.Snap(m + new Vector3(0, 0, 9))); row = new[] { b.Spawn(Kind.Slinger, b.Ground.Snap(m + new Vector3(-1.5f, 0, -2))) }; row![0].Yaw = 0; row![0].Hp = row![0].MaxHp = 150; game.Enter(me); });
        Then(1.5f, () => { row![0].Pos = b.Ground.Snap(m + new Vector3(-1.5f, 0, -2)); game.AimAt(row![0].Middle); }); Then(0.3f, () => { game.AimAt(row![0].Middle); Trigger(true); }); Then(0.25f, () => { Snap("h7_shooting"); GD.Print($"player hits: {row![0].Hp:0} of 150 left, knocked {row![0].Jolt.Length():0.00}, flashes {row![0].Mine}"); }); float health = 0;
        for (int i = 0; i < 40; i++) Then(0.05f, () => { if (row![0].Alive) { game.AimAt(row![0].Middle); health = 0; } else if (health++ == 0) { Snap("h8_killed"); GD.Print($"player kills: red mark {game.KillMark:0.00}"); Trigger(false); } }); Then(0.6f, () => Snap("h9_after")); Then(0.1f, () => Trigger(false));
        if (OS.GetCmdlineUserArgs().Contains("--guns"))
        {
            // all seven troopers in a row, with both kinds of guns, standing and running
            script.Clear(); Unit[] men = null!; Then(0.5f, () => { Clear(); b.Units.RemoveAll(u => !u.Bug); men = Enumerable.Range(0, Soldier.Looks.Length).Select(i => { var u = b.Spawn(Kind.Trooper, b.Ground.Snap(m + right * (i * 1.3f - 3.9f))); u.Look = i; u.Yaw = 0.9f; u.Order = Order.Hold; u.Goal = u.Pos; return u; }).ToArray(); game.Watch(m, 6.5f); });
            foreach (int kind in new[] { 0, 1 }) foreach (string how in new[] { "ready", "aim", "run" })
                Then(1.6f, () => { Settings.Weapons.Value = kind; game.Apply(); foreach (var u in men) { u.Yaw = 0.9f; u.Fired = how == "aim" ? 0.2f : 9; u.Moving = how == "run" ? 1 : 0; } pose = how; row = men; Then2(() => Snap($"g_{how}{kind}")); });
            Then(1, () => GetTree().Quit()); return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--big"))
        {
            // a player's bullets on a brute, from the front and from the side, frame by frame; then moths
            script.Clear(); Unit big = null!; Then(0.5f, () => { Clear(); b.Units.RemoveAll(u => !u.Bug); hud.Show(); var me = b.Spawn(Kind.Trooper, b.Ground.Snap(m + new Vector3(0, 0, 9))); big = b.Spawn(Kind.Brute, b.Ground.Snap(m)); big.Hp = big.MaxHp = 90000; big.Speed = 0.01f; game.Enter(me); });
            foreach (float yaw in new[] { 0f, 1.5f })
            {
                void Hold() { big.Pos = b.Ground.Snap(m); big.Yaw = yaw; big.Target = null; big.Think = 9; game.AimAt(big.Middle + new Vector3(yaw > 0 ? 1.1f : 0.4f, 0.2f, 0)); }
                Then(1.2f, () => { Hold(); Snap($"b{yaw:0}_calm"); }); Then(0.1f, () => { Hold(); Trigger(true); }); float lean = 0, turn = 0; for (int i = 0; i < 24; i++) { int k = i; Then(0.03f, () => { Hold(); lean = MathF.Max(lean, big.Jolt.Length()); turn = MathF.Max(turn, big.Turn.Length()); if (k % 6 == 5) Snap($"b{yaw:0}_{k / 6}"); }); }
                Then(0.05f, () => { Trigger(false); GD.Print(FormattableString.Invariant($"brute: leans {Mathf.RadToDeg(lean):0.0} and turns {Mathf.RadToDeg(turn):0.0} degrees at most")); });
            }
            Then(0.3f, () => { Clear(); for (int i = 0; i < 7; i++) { var u = b.Spawn(Kind.Moth, b.Ground.Snap(m + new Vector3((i - 3) * 2.6f, 0, -6 - i % 3 * 3))); u.High = 5; u.Roused = true; u.Cooldown = i * 0.6f; u.Hp = u.MaxHp = 4000; } });
            for (int i = 0; i < 6; i++) { int k = i; Then(0.7f, () => { if (b.Units.Where(u => u.Kind == Kind.Moth).OrderBy(u => u.Pos.DistanceTo(game.Player?.Pos ?? m)).FirstOrDefault() is { } near) game.AimAt(near.Middle); }); Then(0.05f, () => Snap($"m{k}")); }
            Then(0.1f, () => { foreach (var u in b.Units.Where(u => u.Kind == Kind.Moth).ToList()) b.Hurt(u, 99999, right); }); Then(0.4f, () => Snap("m7_falling")); Then(2.5f, () => Snap("m8_down")); Then(0.1f, () => GetTree().Quit()); return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--cocoons"))
        {
            script.Clear(); Unit[] men = null!; Captive? c = null; Vector3 start = new(0, 0, -62); Then(0.5f, () => { Clear(); b.Units.RemoveAll(u => !u.Bug); men = Enumerable.Range(0, 3).Select(i => { var u = b.Spawn(Kind.Trooper, start + right * (i * 3 - 3)); u.Look = i * 2; u.Cooldown = 99; var s = b.Spawn(Kind.Moth, u.Pos + new Vector3(0, 0, 3)); s.High = 4; s.Roused = true; s.Hp = s.MaxHp = 9000; return u; }).ToArray(); game.Watch(start, 11); });
            Then(0.9f, () => { c = b.Captives.FirstOrDefault(); var me = b.Spawn(Kind.Trooper, start + new Vector3(4, 0, -8)); game.Enter(me); }); Then(0.6f, () => { }); for (int i = 0; i < 6; i++) { int k = i; Then(0.12f, () => { if (c != null) game.AimAt(c.Middle); }); Then(0.02f, () => Snap($"k0_{k}")); } Then(0.1f, () => { var me = game.Player!; game.Leave(); b.Units.Remove(me); }); Then(9, () => { if (c != null) game.Watch(c.Who.Pos, 9); }); Then(1, () => Snap("k2_cocoon"));
            Then(0.1f, () => { Clear(); hud.Show(); var me = b.Spawn(Kind.Trooper, c!.Who.Pos + new Vector3(1, 0, 8)); game.Enter(me); }); Then(1.3f, () => { game.AimAt(c!.Middle); }); Then(0.2f, () => { Snap("k3_inside"); Trigger(true); }); for (int i = 0; i < 40; i++) Then(0.05f, () => { if (c!.Shell > 0) game.AimAt(c.Middle); else Trigger(false); }); Then(0.1f, () => { Trigger(false); Snap("k4_free"); GD.Print($"cocoons: {b.Rescued} rescued, {b.Captives.Count} left"); }); Then(0.2f, () => GetTree().Quit()); return;
        }
        string? only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--level=")); if (only != null) script.Clear(); // one level at a time, or the bodies of the last one get in the way
        foreach (int level in only != null ? new[] { int.Parse(only[8..]) } : Array.Empty<int>())
        {
            Then(1, () => { Clear(); b.Units.RemoveAll(u => !u.Bug); Settings.Ragdolls.Value = level; for (int i = 0; i < 320; i++) b.Spawn(i % 16 == 0 ? Kind.Brute : i % 9 == 0 ? Kind.Slinger : Kind.Skitter, b.Ground.Snap(m + new Vector3((i % 20 - 9.5f) * 2.4f, 0, (i / 20 - 7.5f) * 2.4f))); game.Watch(m, 45); });
            Then(1.5f, () => { frames.Clear(); physics = 0; most = 0; measure = true; clock.Restart(); });
            for (int k = 0; k < 60; k++) { int now = k; Then(0.1f, () => { int n = 0; foreach (var u in b.Units.Where(u => u.Bug && u.Alive && u.Kind != Kind.Nest).OrderBy(u => u.Variety).Take(5).ToList()) { b.Hurt(u, 9999, right); if (now % 12 == 6 && n++ == 0) b.Explode(u.Pos, 5, 60); } }); }
            Then(0.1f, () => { measure = false; Snap($"h6_many{level}"); frames.Sort(); GD.Print(FormattableString.Invariant($"{Settings.Ragdolls.Shown,-7} {frames.Count / 6.0,5:0} fps   mean {frames.Average(),5:0.00} ms   slowest 1 in 100 {frames[(int)(frames.Count * 0.99)],6:0.0}   slowest {frames[^1],6:0.0}   physics {physics / frames.Count,5:0.00} ms a step   up to {most} tumbling, {game.Dolls.Lying} lie")); });
        }
        Then(0.5f, () => GetTree().Quit());
    }

    public override void _Process(double delta)
    {
        if (row != null && pose != "") foreach (var u in row!) { u.Yaw = 0.9f; if (pose == "aim") u.Fired = 0.2f; else if (pose == "run") { u.Moving = 1; u.Phase = 2 + u.Look; } }
        if (then != null && --later <= 0) { then(); then = null; }
        if (measure) { frames.Add(clock.Elapsed.TotalMilliseconds); clock.Restart(); physics += Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000; most = Math.Max(most, game.Dolls.Tumbling); }
        if (script.Count == 0 || (wait += (float)delta) < script.Peek().Wait) return; wait = 0; script.Dequeue().Do();
    }
}
