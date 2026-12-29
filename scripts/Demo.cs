using System.Linq;
using Godot;

namespace SMG;

/// <summary>`-- --demo`: plays the first minute by itself and leaves pictures in shots/. For checking looks.</summary>
public sealed class Demo
{
    public const int Hand = 7;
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
    /// <summary>`-- --demo --fires`: flamethrowers on both sides.</summary>
    readonly bool fires = OS.GetCmdlineUserArgs().Contains("--fires");
    /// <summary>`-- --demo --drops`: a drop zone, the dropship, and goo.</summary>
    readonly bool drops = OS.GetCmdlineUserArgs().Contains("--drops"); Dropship.Leg leg; float legged; readonly System.Collections.Generic.HashSet<string> heard = new();
    /// <summary>`-- --demo --crews`: crewed guns, inspired troopers, goo from near.</summary>
    readonly bool crews = OS.GetCmdlineUserArgs().Contains("--crews");
    readonly bool tour = OS.GetCmdlineUserArgs().Contains("--tour"); int place = -1;

    public void Tick(float dt)
    {
        if (controls)
        {
            // real mouse and key events, the way a player makes them
            if (script.Count == 0 && time == 0)
            {
                var b0 = game.Battle; int sites = 0; void Say(string what, bool ok) => GD.Print((ok ? "ok      " : "FAILED  ") + what); void At(float t, System.Action a) => script.Enqueue((t, a));
                void Mouse(Vector2 p, MouseButton? k = null, bool down = true) { Input.ParseInputEvent(k is { } key ? new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = key, Pressed = down } : new InputEventMouseMotion { Device = Hand, Position = p, GlobalPosition = p }); }
                void Key(Godot.Key k) { foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = down }); }
                Vector2 slot = new(692, 790), a = new(620, 420), c = new(980, 420);
                At(0.5f, () => { game.Watch(new(0, 0, 84), 34); }); At(1.5f, () => { Mouse(slot, MouseButton.Left); Mouse(slot, MouseButton.Left, false); }); At(1.8f, () => { Say("a click on the sandbags picks them", game.Tool == 1); Mouse(a, MouseButton.Left); }); At(2, () => Mouse(c)); At(2.2f, () => Snap("c1_outline"));
                At(2.4f, () => Mouse(c, MouseButton.Left, false)); At(2.7f, () => { sites = b0.Works.Sites.Count; Say($"a drag builds a line ({sites} pieces, {b0.Works.Salvage} salvage left)", sites >= 2 && b0.Works.Salvage < 100); Mouse(c, MouseButton.Right); }); At(3, () => { Say("a right click stops building", game.Tool == -1); Key(Godot.Key.F3); });
                At(3.3f, () => { Say($"F3 selects the marksmen ({game.Picked.Count})", game.Picked.Count == 16 && game.Picked.All(u => u.Role == Role.Marksman)); Key(Godot.Key.F); }); At(4.5f, () => { Say("F jumps in", game.Player?.Role == Role.Marksman); var p = game.Player!.Pos; game.AimAt(game.Battle.Ground.Snap(p + new Vector3(0, 0, -28))); });
                At(4.8f, () => Key(Godot.Key.X)); At(5.1f, () => { Say($"X calls mortars from first person ({b0.Shells.Count} shells)", b0.Barrage > 0 && b0.Shells.Count > 0); }); At(7.2f, () => Snap("c2_mortars_inside")); At(7.4f, () => Key(Godot.Key.Tab)); At(7.8f, () => { Say("Tab goes back", game.Player == null); Key(Godot.Key.Key3); });
                At(8.1f, () => { Say($"3 selects squad 3 ({game.Picked.Count})", game.Picked.Count > 15 && game.Picked.All(u => u.Squad == 3)); game.Select(game.Picked.Take(7).ToList(), false); foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { Keycode = Godot.Key.Key9, PhysicalKeycode = Godot.Key.Key9, Pressed = down, CtrlPressed = true }); });
                At(8.4f, () => { var q = game.Squads.All; Say($"Ctrl+9 forms a squad of 7, and squad 3 keeps the rest ({q[9].Left}, {q[3].Left}/{q[3].Formed})", q[9].Left == 7 && q[9].Formed == 7 && q[3].Formed == 13); Vector2 card = new(1480, 88); Mouse(card, MouseButton.Left); Mouse(card, MouseButton.Left, false); });
                At(8.7f, () => { Say($"a click on a card selects squad 2 ({game.Picked.Count})", game.Picked.Count > 15 && game.Picked.All(u => u.Squad == 2)); foreach (var u in game.Squads.Of(5).Take(12).ToList()) b0.Hurt(u, 999); });
                At(9.2f, () => { var q = game.Squads.All[5]; Say($"losses show: {q.Left}/{q.Formed}, {q.Doing}", q.Left == 8 && q.Doing == "Losing troopers"); Snap("c3_squads"); Key(Godot.Key.F9); }); At(9.6f, () => { Snap("c4_report"); Key(Godot.Key.Key3); });
                At(9.9f, () => { game.Watch(new(0, 0, 84), 34); }); At(10.6f, () => Mouse(a, MouseButton.Right)); At(10.8f, () => Input.ParseInputEvent(new InputEventMouseMotion { Device = Hand, Position = c, GlobalPosition = c, ButtonMask = MouseButtonMask.Right })); At(10.9f, () => Input.WarpMouse(c)); At(11.3f, () => Snap("c5_facing"));
                At(11.5f, () => { Say("nobody walks before the button is let go", game.Picked.All(u => u.Facing == null)); Mouse(c, MouseButton.Right, false); }); At(11.8f, () => { Say($"a dragged order sets where they look ({game.Picked.Count(u => u.Facing != null)} of {game.Picked.Count})", game.Picked.Count > 0 && game.Picked.All(u => u.Facing is { } f && Mathf.Abs(Mathf.AngleDifference(f, Side())) < 0.4f)); });
                At(19, () => { Snap("c6_faced"); Key(Godot.Key.C); });
                At(19.3f, () => { Say("C without a zone calls nothing", game.Calling == null && b0.Drops.Ship == null); var z = b0.Drops.Zones[0]; b0.Calm = true; int k = 0; foreach (var u in b0.Units.Where(u => u.Bug && u.Kind != Kind.Nest).ToList()) b0.Units.Remove(u); foreach (var u in game.Squads.Of(1)) { u.Leave(); u.Order = Order.Guard; u.Pos = u.Post = u.Goal = b0.Ground.Snap(z.Pos + new Vector3(k % 5 * 2 - 4, 0, -8 - k / 5 * 1.5f)); k++; } game.Watch(z.Pos, 34); });
                At(28, () => Key(Godot.Key.C)); At(28.3f, () => { Say("C opens the calls of a secured zone", game.Calling == b0.Drops.Zones[0]); Key(Godot.Key.Escape); }); At(28.6f, () => { Say("Esc closes them", game.Calling == null); var at = game.See(b0.Drops.Zones[0].Pos + Vector3.Up * 5)!.Value; Mouse(at, MouseButton.Left); Mouse(at, MouseButton.Left, false); });
                At(28.9f, () => { Say("a click on the zone opens them", game.Calling == b0.Drops.Zones[0]); Key(Godot.Key.Key2); }); At(29.2f, () => { Say("2 calls supplies", game.Calling == null && b0.Drops.Ship?.Load == SMG.Call.Supplies); Key(Godot.Key.B); }); At(29.4f, () => Key(Godot.Key.Key5)); At(29.6f, () => { Say("B, then 5 picks the mortar", game.Tool == (int)Work.Mortar); Key(Godot.Key.Escape); });
                At(30, () => { game.Enter(game.Squads.Of(1).First()); }); At(30.8f, () => { Say($"a player inspires the troopers around ({b0.Units.Count(u => u.Inspired)})", b0.Units.Count(u => u.Inspired) >= 15); Snap("c7_inspired"); });
                void Press(bool down) => Input.ParseInputEvent(new InputEventKey { Keycode = Godot.Key.V, PhysicalKeycode = Godot.Key.V, Pressed = down }); void Slide(float x, float y) => Input.ParseInputEvent(new InputEventMouseMotion { Device = Hand, Position = new(800, 450), Relative = new(x, y) });
                System.Collections.Generic.List<Unit> mine() => b0.Squad(game.Player!); Vector3 spot = Vector3.Zero, start = Vector3.Zero;
                At(31, () => { spot = b0.Ground.Snap(game.Player!.Pos + new Vector3(0, 0, -16)); game.AimAt(spot); }); At(31.3f, () => { game.AimAt(spot); Press(true); }); At(31.35f, () => Press(false)); At(31.6f, () => Say($"a tap on V sends the squad there ({mine().Count(u => u.Order == Order.Advance)} of {mine().Count})", mine().Count > 10 && mine().Count(u => u.Order == Order.Advance) >= mine().Count - 3 && mine().Count(u => Battle.Flat(u.Goal - spot).Length() < 14) >= mine().Count - 3));
                At(32, () => Press(true)); At(32.3f, () => Slide(0, 60)); At(32.5f, () => { Say("holding it opens the wheel", game.WheelOpen && game.Chosen == 2); Snap("c8_wheel"); Press(false); }); At(32.8f, () => { Say("down is follow me", mine().All(u => u.Guide == game.Player)); start = game.Player!.Pos; Input.ParseInputEvent(new InputEventKey { Keycode = Godot.Key.W, PhysicalKeycode = Godot.Key.W, Pressed = true }); });
                At(37, () => { Input.ParseInputEvent(new InputEventKey { Keycode = Godot.Key.W, PhysicalKeycode = Godot.Key.W, Pressed = false }); }); At(39.5f, () => { int near = mine().Count(u => Battle.Flat(u.Pos - game.Player!.Pos).Length() < 16); Say($"and they do: {Battle.Flat(game.Player!.Pos - start).Length():0} m on, {near} of {mine().Count} are with the player", near >= mine().Count - 2); Snap("c9_follow"); spot = b0.Ground.Snap(game.Player!.Pos + new Vector3(-14, 0, -12)); game.AimAt(spot); });
                At(39.8f, () => { game.AimAt(spot); Press(true); }); At(40.3f, () => { game.Wheel = new(-60, 0); Press(false); }); // set, not moved: a hand on the real mouse would spoil it
                 At(42, () => { Say($"left is shoot that area ({mine().Count(u => u.Fired < 1)} fire at nothing)", mine().Count(u => u.Fired < 1) > 9); Snap("c10_shoot"); }); At(42.2f, () => { game.AimAt(spot); Press(true); }); At(42.7f, () => { game.Wheel = new(60, 0); Press(false); }); At(43, () => { Say($"right is cover it ({mine().Count(u => u.Ward == null)} do not, {mine().Count(u => u.Suppress > 0)} still shoot, told {game.Told?.What})", mine().All(u => u.Ward != null && u.Suppress <= 0)); Press(true); }); At(43.3f, () => { game.Wheel = Vector2.Zero; Press(false); }); At(43.5f, () => { Say("letting go in the middle changes nothing", mine().All(u => u.Ward != null)); game.GetTree().Quit(); });
            }
            time += dt; while (script.Count > 0 && time >= script.Peek().At) script.Dequeue().Do(); return;
        }
        if (crews)
        {
            if (script.Count == 0 && time == 0)
            {
                var w = game.Battle; w.Calm = true; w.Works.Salvage = 5000; void At(float t, System.Action a) => script.Enqueue((t, a)); foreach (var u in w.Units.Where(u => u.Bug && u.Kind != Kind.Nest).ToList()) w.Units.Remove(u); Vector3 m = game.Squads.All[4].Middle;
                At(0.1f, () => { foreach (var (at, yaw) in w.Works.Line(Work.Sandbags, m + new Vector3(-10, 0, -9), m + new Vector3(10, 0, -9))) w.Works.Build(Work.Sandbags, at, yaw); w.Works.Build(Work.Turret, m + new Vector3(-5, 0, -5), Mathf.Pi); w.Works.Build(Work.Mortar, m + new Vector3(5, 0, -5), Mathf.Pi); game.Watch(m + new Vector3(0, 0, -6), 17); });
                At(8, () => { for (int i = 0; i < 40; i++) w.Spawn(i % 13 == 0 ? Kind.Brute : Kind.Skitter, m + new Vector3((i % 10 - 5) * 1.8f, 0, -62 - i / 10 * 2)).Roused = true; Snap("f1_crews"); }); At(8.1f, () => game.Watch(m + new Vector3(5, 0, -5), 7)); for (int i = 0; i < 5; i++) { int n = i; At(8.5f + i * 0.35f, () => Snap($"f2_mortar_{n}")); }
                At(12, () => { var me = game.Squads.Of(4).First(u => u.Cover == null); game.Enter(me); game.AimAt(m + new Vector3(0, 1, -12)); }); At(12.6f, () => Snap("f3_inspired"));
                At(18, () => { game.Leave(); foreach (var u in w.Units.Where(u => u.Bug && u.Kind != Kind.Nest).ToList()) w.Units.Remove(u); for (int i = 0; i < 9; i++) w.Spawn(i == 0 ? Kind.Brute : Kind.Skitter, m + new Vector3((i % 3 - 1) * 2, 0, -24 - i / 3 * 2)).Speed = 0.01f; game.Watch(m + new Vector3(0, 0, -25), 9); }); At(18.6f, () => { foreach (var u in w.Units.Where(u => u.Bug && u.Kind != Kind.Nest).ToList()) w.Hurt(u, 9999, new Vector3(0.3f, 0, -1)); }); At(19.3f, () => Snap("f4_goo_1s")); At(23, () => Snap("f5_goo_4s")); At(30, () => { Snap("f5_goo_11s"); var me = game.Squads.Of(4).First(u => u.Alive); me.Pos = w.Ground.Snap(m + new Vector3(0, 0, -16)); game.Enter(me); game.AimAt(w.Ground.Snap(m + new Vector3(0, 0, -23))); }); At(31, () => { Snap("f5_goo_near"); game.Leave(); game.Watch(m + new Vector3(0, 0, -25), 9); }); At(45, () => { Snap("f6_goo_26s"); game.GetTree().Quit(); });
            }
            time += dt; while (script.Count > 0 && time >= script.Peek().At) script.Dequeue().Do(); return;
        }
        if (drops)
        {
            // a zone gets secured, the ship lands and leaves; and goo on the way
            if (script.Count == 0 && time == 0)
            {
                var w = game.Battle; w.Calm = true; var z = w.Drops.Zones[0]; void At(float t, System.Action a) => script.Enqueue((t, a)); foreach (var u in w.Units.Where(u => u.Bug && u.Kind != Kind.Nest).ToList()) w.Units.Remove(u);
                var men = game.Squads.Of(7).Concat(game.Squads.Of(8)).ToList(); int k = 0; foreach (var u in men) { u.Pos = u.Post = u.Goal = w.Ground.Snap(z.Pos + new Vector3((k % 10 - 4.5f) * 2, 0, -9 - k / 10 * 2)); k++; }
                At(0.2f, () => { game.Select(System.Array.Empty<Unit>(), false); game.Watch(z.Pos, 34); }); At(4, () => Snap("d1_securing")); At(8, () => { game.OfferCalls(z); }); At(8.4f, () => { Snap("d2_calls"); game.MakeCall(SMG.Call.Troops); });
                At(8.8f, () => { w.Boost = 5; w.Drops.News.Add("Overdrive!"); }); At(9, () => { for (int i = 0; i < 46; i++) w.Spawn(i % 15 == 0 ? Kind.Brute : i % 9 == 0 ? Kind.Slinger : Kind.Skitter, z.Pos + new Vector3((i % 12 - 6) * 2.4f, 0, -46 - i / 12 * 3)).Roused = true; }); At(13.5f, () => { game.Watch(z.Pos + new Vector3(0, 0, -20), 15); Snap("d3_fight"); }); At(15.2f, () => Snap("d4_goo"));
                At(16, () => { foreach (var u in w.Units.Where(u => u.Bug && u.Kind != Kind.Nest).ToList()) w.Hurt(u, 9999, new Vector3(0, 0, -1)); }); At(16.12f, () => Snap("d5_goo_burst")); At(17, () => { Snap("d6_goo_wet"); game.Watch(z.Pos, 30); });
            }
            time += dt; while (script.Count > 0 && time >= script.Peek().At) script.Dequeue().Do();
            // which sounds really play
            foreach (var n in game.FindChildren("*", "", true, false)) if ((n is AudioStreamPlayer3D { Playing: true } p3 ? p3.Stream : n is AudioStreamPlayer { Playing: true } p2 ? p2.Stream : null) is { ResourcePath: var path } && path != "" && heard.Add(path)) GD.Print($"heard {System.IO.Path.GetFileName(path)} at {time:0.0}");
            if (time > 17 && game.Battle.Drops.Ship is { } s) { if (s.Now != leg) { leg = s.Now; legged = 0; GD.Print($"ship {leg} at {time:0.0}"); } float was = legged; legged += dt; foreach (float at in new[] { 0.5f, 2.2f, 6f }) if (was < at && legged >= at) Snap($"e{(int)leg}_{leg}_{at:0}"); if (leg == Dropship.Leg.Landed && was < 3 && legged >= 3) game.Watch(s.Pos + new Vector3(0, 0, 9), 15); }
            else if (time > 24) { Snap("e9_after"); game.GetTree().Quit(); }
            return;
        }
        if (fires)
        {
            // a flamer at work from outside and inside, a Scorcher, burning nests
            if (script.Count == 0 && time == 0)
            {
                var w = game.Battle; w.Calm = true; void At(float t, System.Action a) => script.Enqueue((t, a)); var f = w.Units.Where(u => u.Role == Role.Flamer).OrderBy(u => u.Pos.Length()).First(); Vector3 p = f.Pos;
                w.Units.RemoveAll(u => !u.Bug && u != f && u.Pos.DistanceTo(p) < 16); foreach (var u in w.Units.Where(u => u.Kind == Kind.Nest).Take(1)) w.Hurt(u, 5500); foreach (var u in w.Units.Where(u => u.Bug && u.Kind != Kind.Nest).ToList()) w.Units.Remove(u);
                At(0.2f, () => { game.Watch(p + new Vector3(0, 0, -6), 13); for (int i = 0; i < 14; i++) w.Spawn(i == 5 ? Kind.Brute : Kind.Skitter, p + new Vector3((i % 7 - 3) * 1.6f, 0, -26 - i / 7 * 3)).Roused = true; });
                At(1.6f, () => Snap("x1_flamer")); At(2.1f, () => Snap("x2_flamer")); At(3.4f, () => Snap("x3_burning")); At(5, () => { Snap("x4_after"); foreach (var u in w.Units.Where(u => u.Bug && u.Kind != Kind.Nest).ToList()) w.Hurt(u, 9999); var s = w.Spawn(Kind.Scorcher, p + new Vector3(2, 0, -16)); s.Roused = true; s.Hp = s.MaxHp = 4000; f.Hp = f.MaxHp = 4000; });
                for (int i = 0; i < 4; i++) { int k = i; At(6.6f + i * 0.8f, () => Snap($"x5_scorcher{k}")); } At(10, () => { foreach (var u in w.Units.Where(u => u.Kind == Kind.Scorcher).ToList()) w.Hurt(u, 9999); }); At(10.15f, () => Snap("x6_burst"));
                At(11, () => { game.Enter(f); }); At(12, () => { for (int i = 0; i < 6; i++) w.Spawn(Kind.Skitter, f.Pos + new Vector3((i - 3) * 1.5f, 0, -12)).Roused = true; game.AimAt(f.Pos + new Vector3(0, 0.8f, -9)); Firing = true; }); At(12.7f, () => Snap("x7_inside")); At(13.4f, () => { Snap("x8_inside"); Firing = false; game.Leave(); var n = w.Units.First(u => u.Kind == Kind.Nest); game.Watch(n.Pos, 26); }); At(15, () => { Snap("x9_nest"); game.GetTree().Quit(); });
            }
            time += dt; if (Firing && game.Player is { } me0) game.AimAt(me0.Pos + new Vector3(0, 0.8f, -9)); while (script.Count > 0 && time >= script.Peek().At) script.Dequeue().Do(); return;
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

    /// <summary>To the right on the screen, as a heading.</summary>
    float Side() { var x = game.GetViewport().GetCamera3D().GlobalBasis.X; return Mathf.Atan2(x.X, x.Z); }

    /// <summary>A bug near our lines, with company.</summary>
    static Vector3 Crowd(Battle b) { var men = b.Units.Where(u => !u.Bug && u.Alive).ToList(); return b.Units.Where(u => u.Bug && u.Alive && u.Kind != Kind.Nest).OrderBy(u => men.Min(m => m.Pos.DistanceSquaredTo(u.Pos))).Skip(12).First().Pos; }

    // saving the picture takes a moment, which is not the game's fault
    void Snap(string name) { skip = true; game.GetViewport().GetTexture().GetImage().SavePng($"res://shots/{name}.png"); }
}
