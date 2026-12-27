using System.Linq;
using Godot;

namespace SMG;

/// <summary>`-- --demo`: plays the first minute by itself and leaves pictures in shots/. For checking looks.</summary>
public sealed class Demo
{
    readonly Main game; float time; int stage; public bool Firing, Scoped;
    double worst; int frames; float counted;
    public Demo(Main g) { game = g; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); DirAccess.MakeDirAbsolute(ProjectSettings.GlobalizePath("res://shots")); }

    /// <summary>`-- --demo --tour`: only looks at places.</summary>
    static readonly (string Name, Vector3 At, float Far)[] Places = { ("s1_squad", new(0, 0, 90), 9), ("s2_near", new(0, 0, 89), 4.5f), ("s3_hands", new(0, 0, 89.5f), 2f), ("t1_gate", new(62, 0, 12), 30), ("t2_arch", new(-78, 0, 44), 34), ("t3_ribs", new(-48, 0, 20), 32), ("t4_avenue", new(6, 0, 46), 34), ("t5_field", new(0, 0, 10), 110), ("t6_obelisk", new(8, 0, -30), 26), ("t7_wall", new(-22, 0, -8), 22) };
    /// <summary>`-- --demo --fall`: shells the ruins and watches them come down.</summary>
    readonly bool ruin = OS.GetCmdlineUserArgs().Contains("--fall"); readonly System.Collections.Generic.Queue<(float At, System.Action Do)> script = new();
    /// <summary>`-- --demo --hands`: first person, every role.</summary>
    readonly bool hands = OS.GetCmdlineUserArgs().Contains("--hands"); int shots; bool skip;
    /// <summary>`-- --demo --controls`: checks building, roles and mortars with real clicks and keys.</summary>
    readonly bool controls = OS.GetCmdlineUserArgs().Contains("--controls");
    /// <summary>`-- --demo --minds`: what troopers do by themselves.</summary>
    Unit? jumper; int vaults; readonly bool minds = OS.GetCmdlineUserArgs().Contains("--minds");
    readonly bool tour = OS.GetCmdlineUserArgs().Contains("--tour"); int place = -1;

    public void Tick(float dt)
    {
        if (controls)
        {
            // real mouse and key events, the way a player makes them
            if (script.Count == 0 && time == 0)
            {
                var b0 = game.Battle; int sites = 0; void Say(string what, bool ok) => GD.Print((ok ? "ok      " : "FAILED  ") + what); void At(float t, System.Action a) => script.Enqueue((t, a));
                void Mouse(Vector2 p, MouseButton? k = null, bool down = true) { Input.WarpMouse(p); Input.ParseInputEvent(k is { } key ? new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = key, Pressed = down } : new InputEventMouseMotion { Position = p, GlobalPosition = p }); }
                void Key(Godot.Key k) { foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = down }); }
                Vector2 slot = new(728, 790), a = new(620, 420), c = new(980, 420);
                At(0.5f, () => { game.Watch(new(0, 0, 84), 34); }); At(1.5f, () => { Mouse(slot, MouseButton.Left); Mouse(slot, MouseButton.Left, false); }); At(1.8f, () => { Say("a click on the sandbags picks them", game.Tool == 1); Mouse(a, MouseButton.Left); }); At(2, () => Mouse(c)); At(2.2f, () => Snap("c1_outline"));
                At(2.4f, () => Mouse(c, MouseButton.Left, false)); At(2.7f, () => { sites = b0.Works.Sites.Count; Say($"a drag builds a line ({sites} pieces, {b0.Works.Salvage} salvage left)", sites >= 2 && b0.Works.Salvage < 100); Mouse(c, MouseButton.Right); }); At(3, () => { Say("a right click stops building", game.Tool == -1); Key(Godot.Key.F3); });
                At(3.3f, () => { Say($"F3 selects the marksmen ({game.Picked.Count})", game.Picked.Count == 16 && game.Picked.All(u => u.Role == Role.Marksman)); Key(Godot.Key.F); }); At(4.5f, () => { Say("F jumps in", game.Player?.Role == Role.Marksman); var p = game.Player!.Pos; game.AimAt(game.Battle.Ground.Snap(p + new Vector3(0, 0, -28))); });
                At(4.8f, () => Key(Godot.Key.X)); At(5.1f, () => { Say($"X calls mortars from first person ({b0.Shells.Count} shells)", b0.Barrage > 0 && b0.Shells.Count > 0); }); At(7.2f, () => Snap("c2_mortars_inside")); At(7.4f, () => Key(Godot.Key.Tab)); At(7.8f, () => { Say("Tab goes back", game.Player == null); Key(Godot.Key.Key3); });
                At(8.1f, () => { Say($"3 selects squad 3 ({game.Picked.Count})", game.Picked.Count > 15 && game.Picked.All(u => u.Squad == 3)); game.Select(game.Picked.Take(7).ToList(), false); foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { Keycode = Godot.Key.Key9, PhysicalKeycode = Godot.Key.Key9, Pressed = down, CtrlPressed = true }); });
                At(8.4f, () => { var q = game.Squads.All; Say($"Ctrl+9 forms a squad of 7, and squad 3 keeps the rest ({q[9].Left}, {q[3].Left}/{q[3].Formed})", q[9].Left == 7 && q[9].Formed == 7 && q[3].Formed == 13); Vector2 card = new(1480, 88); Mouse(card, MouseButton.Left); Mouse(card, MouseButton.Left, false); });
                At(8.7f, () => { Say($"a click on a card selects squad 2 ({game.Picked.Count})", game.Picked.Count > 15 && game.Picked.All(u => u.Squad == 2)); foreach (var u in game.Squads.Of(5).Take(12).ToList()) b0.Hurt(u, 999); });
                At(9.2f, () => { var q = game.Squads.All[5]; Say($"losses show: {q.Left}/{q.Formed}, {q.Doing}", q.Left == 8 && q.Doing == "Losing troopers"); Snap("c3_squads"); Key(Godot.Key.F9); }); At(9.6f, () => { Snap("c4_report"); game.GetTree().Quit(); });
            }
            time += dt; while (script.Count > 0 && time >= script.Peek().At) script.Dequeue().Do(); return;
        }
        if (minds)
        {
            // troopers on their own: over the sandbags, into cover, backing away, panic
            if (script.Count == 0 && time == 0)
            {
                var w = game.Battle; w.Calm = true; w.Works.Salvage = 900; var men = game.Squads.Of(4).Concat(game.Squads.Of(5)).ToList(); Vector3 line = new(0, 0, 76); void At(float t, System.Action a) => script.Enqueue((t, a));
                void Bugs(int n, float z) { for (int i = 0; i < n; i++) w.Spawn(i % 12 == 0 ? Kind.Brute : Kind.Skitter, new Vector3((i % 12 - 6) * 2.4f, 0, z - i / 12 * 3)).Roused = true; }
                At(0.2f, () => { foreach (var (at, yaw) in w.Works.Line(Work.Sandbags, line + Vector3.Left * 20, line + Vector3.Right * 20)) w.Works.Build(Work.Sandbags, at, yaw); game.Watch(line, 6); });
                At(4, () => w.Command(men.Where(u => u.Look == 0).OrderBy(u => u.Pos.Z).Take(2).ToList(), Order.Run, line + new Vector3(-6, 0, -9)));
                At(9, () => { game.Watch(line, 13); w.Command(men, Order.Advance, line + new Vector3(0, 0, 4)); }); At(15, () => { Snap("m2_cover"); w.Command(men, Order.Run, line + new Vector3(0, 0, -12)); game.Watch(line + new Vector3(0, 0, -14), 20); });
                At(19, () => Bugs(30, 40)); At(21.5f, () => Snap("m3_backing")); At(22.3f, () => { foreach (var u in men.Where(u => u.Alive).Where((_, i) => i % 2 == 0).ToList()) w.Hurt(u, 999); }); At(23.2f, () => Snap("m4_panic")); At(24.4f, () => { Snap("m5_panic_later"); game.GetTree().Quit(); });
            }
            time += dt; while (script.Count > 0 && time >= script.Peek().At) script.Dequeue().Do();
            if (time is > 4 and < 9 && vaults < 8) { jumper ??= game.Battle.Units.Find(u => u.Jump != null && u.Jumped < 0.1f); if (jumper is { } j) { if (vaults == 0 && j.Jump is { } leap) game.Watch(leap.Over, 5); if (j.Jumped >= vaults * 0.135f || j.Jump == null) Snap($"m1_vault{vaults++}"); } }
            return;
        }
        if (ruin)
        {
            if (script.Count == 0 && time == 0)
            {
                Vector3 g = new(62, 0, 12); void Hit(float x, float z, float up = 0.5f) => game.Battle.Explode(game.Battle.Ground.Snap(new Vector3(x, 0, z)) + Vector3.Up * up, 8.5f, 330);
                void At(float t, System.Action a) => script.Enqueue((t, a));
                At(0, () => game.Watch(g, 26)); At(3, () => Hit(66.5f, 9.5f)); At(3.35f, () => Snap("f1_break")); At(3.6f, () => Hit(65.5f, 11)); At(4.1f, () => Snap("f2_fall")); At(5, () => Snap("f3_later")); At(9, () => { Snap("f4_rubble"); game.Watch(new(6, 0, 46), 30); });
                At(10, () => { foreach (float z in new[] { 30f, 37.5f, 45f, 52.5f }) { Hit(-3.5f, z); Hit(15.5f, z); } }); At(10.5f, () => Snap("f5_avenue")); At(11.3f, () => Snap("f6_avenue_later")); At(16, () => { Snap("f7_avenue_rubble"); GD.Print($"fall: {frames / counted:0} fps, slowest {worst * 1000:0} ms, {game.Rubble}"); game.GetTree().Quit(); });
            }
            time += dt; if (time > 2.5f) { frames++; counted += dt; if (!skip) worst = Mathf.Max(worst, dt); skip = false; }
            while (script.Count > 0 && time >= script.Peek().At) script.Dequeue().Do(); return;
        }
        if (hands)
        {
            // every role from the inside: at the hip, aiming, then shooting a bug put in front of it
            var all = game.Battle.Units; if (place < 0) { place = 0; time = 0; shots = 0; game.Enter(all.First(u => !u.Bug && u.Look == 0)); }
            var me = game.Player; if (me == null) { game.GetTree().Quit(); return; }
            time += dt; string name = Soldier.Looks[place];
            if (shots == 0 && time > 1.1f) { shots++; Snap($"h{place}_{name}_1hip"); Scoped = true; }
            if (shots == 1 && time > 1.8f) { shots++; Snap($"h{place}_{name}_2aim"); Scoped = false; Vector3 ahead = me.Pos + new Basis(Vector3.Up, me.Yaw) * Vector3.Back * 5; int k = 0; foreach (var u in all.Where(u => u.Kind == Kind.Skitter && u.Alive).Take(6)) { u.Pos = game.Battle.Ground.Snap(ahead + new Vector3(k % 3 - 1, 0, k / 3) * 1.6f); k++; } game.AimAt(ahead); }
            if (shots == 2 && time > 2.2f) { shots++; foreach (var u in all.Where(u => u.Kind == Kind.Skitter && u.Alive && u.Pos.DistanceTo(me.Pos) < 9).ToList()) game.Battle.Hurt(u, 999, u.Pos - me.Pos); }
            if (shots == 3 && time > 2.34f) { shots++; Snap($"h{place}_{name}_3burst"); game.AimAt(me.Pos + new Basis(Vector3.Up, me.Yaw) * Vector3.Back * 3.2f); foreach (var u in all.Where(u => !u.Bug && u != me && u.Pos.DistanceTo(me.Pos) < 4).Take(1).ToList()) { u.Pos = game.Battle.Ground.Snap(me.Pos + new Basis(Vector3.Up, me.Yaw) * new Vector3(1.4f, 0, 3)); game.Battle.Hurt(u, 999, Vector3.Right); } }
            if (shots == 4 && time > 5f) { shots = 0; time = 0; Snap($"h{place}_{name}_4stain"); if (++place == Soldier.Looks.Length) { game.GetTree().Quit(); return; } game.Leave(); game.Enter(all.First(u => !u.Bug && u.Alive && u.Look == place)); }
            return;
        }
        if (tour)
        {
            if (place < 0) { place = 0; game.Watch(Places[0].At, Places[0].Far); }
            if ((time += dt) < 1.6f) return;
            Snap(Places[place].Name); time = 0; if (++place == Places.Length) { game.GetTree().Quit(); return; }
            game.Watch(Places[place].At, Places[place].Far); return;
        }
        time += dt; if (time > 4) { frames++; counted += dt; if (!skip) worst = Mathf.Max(worst, dt); skip = false; }
        var b = game.Battle;
        if (Firing && game.Player != null)
        {
            var near = b.Units.Where(u => u.Bug && u.Alive).OrderBy(u => u.Pos.DistanceSquaredTo(game.Player.Pos)).FirstOrDefault(); if (near != null) game.AimAt(near.Middle);
        }
        bool Next(int s, float at) { if (stage != s || time < at) return false; stage++; return true; }
        if (Next(0, 3)) { game.Select(b.Units.Where(u => !u.Bug), false); Snap("1_command"); }
        if (Next(1, 3.1f)) { var w = b.Works; w.Salvage = 900; game.Lay(Work.Sandbags, new(-16, 0, 80), new(4, 0, 79)); game.Lay(Work.Trench, new(8, 0, 80), new(24, 0, 82)); game.Lay(Work.Barrier, new(-34, 0, 78), new(-20, 0, 77)); game.Lay(Work.Turret, new(6, 0, 82), new(6, 0, 82)); game.Watch(new(-4, 0, 82), 24); }
        if (Next(2, 7)) Snap("1b_defences");
        if (Next(3, 7.2f)) b.Command(game.Picked, Order.Advance, new Vector3(0, 0, 10));
        if (Next(4, 18f)) { Vector3 fight = Crowd(b); b.Bombard(fight); game.Watch(fight, 34); }
        if (Next(5, 20.45f)) Snap("2_mortars");
        if (Next(6, 21.2f)) Snap("3_mortars_later");
        if (Next(7, 23.6f)) Snap("3b_craters");
        if (Next(8, 24f)) { Vector3 fight = Crowd(b); game.Enter(b.Units.Where(u => !u.Bug && u.Alive).OrderBy(u => u.Pos.DistanceSquaredTo(fight)).First()); Firing = true; }
        if (Next(9, 26f)) Snap("4_trooper");
        if (Next(10, 26.1f)) game.Lob();
        if (Next(11, 28.12f)) Snap("5_grenade");
        if (Next(12, 28.6f)) Snap("6_grenade_later");
        if (Next(13, 31f)) { Firing = false; game.Leave(); }
        if (Next(14, 33f)) Snap("7_back_in_command");
        if (Next(15, 34f)) { GD.Print($"demo: {frames / counted:0} fps on average, slowest frame {worst * 1000:0} ms, {b.Units.Count} units, {b.Kills} kills, {b.Troopers} troopers"); game.GetTree().Quit(); }
    }

    /// <summary>A bug near our lines, with company.</summary>
    static Vector3 Crowd(Battle b) { var men = b.Units.Where(u => !u.Bug && u.Alive).ToList(); return b.Units.Where(u => u.Bug && u.Alive && u.Kind != Kind.Nest).OrderBy(u => men.Min(m => m.Pos.DistanceSquaredTo(u.Pos))).Skip(12).First().Pos; }

    // saving the picture takes a moment, which is not the game's fault
    void Snap(string name) { skip = true; game.GetViewport().GetTexture().GetImage().SavePng($"res://shots/{name}.png"); }
}
