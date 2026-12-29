using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>Runs the game: the commander's view from above, and the view from inside one trooper.</summary>
public partial class Main : Node3D
{
	const float Eye = 1.66f;
	public Battle Battle = null!;
	public Unit? Player;
	public readonly List<Unit> Picked = new();
	public bool Paused;
	/// <summary>What the mouse is placing: -1 nothing, 0 to 4 a Work, Hud.Mortars a barrage.</summary>
	public int Tool = -1;
	public int Rounds, Grenades;
	public Gear Gear => Gear.Of(Player?.Role ?? Role.Rifle);
	/// <summary>0..1, looking through the marksman's scope.</summary>
	public float Scope => Player?.Role == Role.Marksman ? aim : 0;
	public float Reload, Kick, HitMark, KillMark; bool stopped; public Ragdolls Dolls => view.Dolls;

	AudioStreamPlayer feet = null!; float stepLeft; int lastStep;
	static int seed = 7;
	readonly FastNoiseLite jitter = new() { Frequency = 0.012f };
	Terrain land = null!; BattleView view = null!; WorksView works = null!; DropsView drops = null!; FirstPerson hands = null!; AudioStreamPlayer tone = null!; World world = null!; Hud hud = null!; Camera3D cam = null!; Node3D gun = null!; OmniLight3D flash = null!;
	readonly Report report = new(); readonly System.Diagnostics.Stopwatch frame = new(), part = new(); float thinking;
	public Squads Squads = null!; int lastSquad = -1; ulong lastSquadAt;
	Vector3 focus = new(0, 0, 78); float around, distance = 62f, wantDistance = 62f;
	float yaw, pitch, jump, fall, trigger, aim, bob, blend = 1f;
	Vector3 stride; Transform3D blendFrom; Vector2? press, turnFrom; Vector3? lineFrom, turnAt; Demo? demo; Promo? promo; Menu? menu; bool scripted; static bool begun;
	/// <summary>The title screen is up: the camera circles the army and nobody fights yet.</summary>
	public bool Title;

	public override void _Ready()
	{
		land = new Terrain(seed); Battle = new Battle(land, seed); Squads = new Squads(Battle);
		var args = OS.GetCmdlineUserArgs();
		if (args.Contains("--test")) { SelfTest.Run(land); GetTree().Quit(SelfTest.Failed ? 1 : 0); return; }
		scripted = args.Contains("--demo") || args.Contains("--promo") || args.Contains("--bench") || args.Contains("--hits"); if (scripted) { Settings.Reset(); if (args.Contains("--simple")) Settings.Weapons.Value = 0; } else if (!begun) { if (args.Contains("--menus")) Settings.File = "user://settings_test.cfg"; Settings.Load(); } // films and measurements never depend on somebody's options
		foreach (string bus in new[] { "Battle", "Wind" }) if (AudioServer.GetBusIndex(bus) < 0) { AudioServer.AddBus(); AudioServer.SetBusName(AudioServer.BusCount - 1, bus); }
		ApplyWindow();
		AddChild(world = new World(land)); AddChild(view = new BattleView(Battle)); world.Bleed(view.Blood); view.Dolls.Floor = world.Ruins.Floor; AddChild(drops = new DropsView(Battle.Drops, land, view.Lying)); AddChild(works = new WorksView(Battle.Works, land));
		AddChild(cam = new Camera3D { Fov = 55, Near = 0.04f, Far = 700, Current = true });
		cam.AddChild(gun = new Node3D { Visible = false });
		gun.AddChild(hands = new FirstPerson());
		gun.AddChild(flash = new OmniLight3D { Position = new Vector3(0, 0.05f, -0.8f), LightColor = new Color(1f, 0.7f, 0.35f), OmniRange = 12f, LightEnergy = 0 });
		var layer = new CanvasLayer(); AddChild(layer); layer.AddChild(hud = new Hud { Game = this });
		if (Sfx.One("wind") is { } wind) { if (wind is AudioStreamOggVorbis ogg) ogg.Loop = true; var air = new AudioStreamPlayer { Stream = wind, VolumeDb = -8f, Bus = "Wind" }; AddChild(air); air.Play(); }
		AddChild(feet = new AudioStreamPlayer { Bus = "Battle", Stream = Sfx.One("steps"), VolumeDb = -9f });
		AddChild(tone = new AudioStreamPlayer { Bus = "Battle", VolumeDb = -7f });
		view.WarmUp(land.Snap(focus));
		RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
		Apply(); if (scripted) Begin(); else { AddChild(menu = new Menu(this)); if (begun) Begin(); else { Title = true; hud.Visible = false; around = 0.5f; menu.ShowTitle(); } }
		if (args.Contains("--menus") && !GetTree().Root.HasNode("MenuTest")) GetTree().Root.CallDeferred(Node.MethodName.AddChild, new MenuTest());
		if (args.Contains("--bench")) AddChild(new Bench(this));
		if (args.Contains("--hits")) AddChild(new HitTest(this));
		if (args.Contains("--demo")) demo = new Demo(this);
		if (args.Contains("--promo")) AddChild(promo = new Promo(this));
	}

	public override void _Process(double delta)
	{
		if (view == null) return; Mouse();
		float dt = Math.Min((float)delta, 1 / 20f), last = (float)frame.Elapsed.TotalMilliseconds; frame.Restart(); part.Restart();
		bool stop = Paused; if (stop != stopped) PhysicsServer3D.SetActive(!(stopped = stop)); // Space stops falling things too
		if (Title) { around += dt * 0.05f; foreach (var u in Battle.Units) u.Age += dt; }
		else if (!Paused)
		{
			if (Player != null) Drive(Player, dt);
			bool swarm = Battle.Swarming; int nests = Battle.Nests; Battle.Step(dt); Squads.Tick(dt);
			if (Battle.Nests < nests && Battle.Nests > 0) hud.Say($"Nest destroyed, {Battle.Nests} left", 5f); else
			if (swarm != Battle.Swarming && !Battle.Won && !Battle.Lost) hud.Say(swarm ? "The hive is quiet: push now" : $"Wave {Battle.Wave} is coming", 3f);
			if (Player is { Alive: false }) { Leave(); hud.Say("Trooper lost. Pick another one."); }
		}
		thinking = (float)part.Elapsed.TotalMilliseconds; Picked.RemoveAll(u => !u.Alive);
		Aim(); view.Inside = Player != null; view.Draw(Paused ? 0 : dt);
		if (Battle.Works.Found.Count > 0) hud.Say($"{Battle.Works.Found.Count * Works.CrateWorth} salvage found", 2f);
		Landed(); drops.Draw(Paused ? 0 : dt); works.Draw(); Battle.Works.Found.Clear(); world.Tick(dt); Look(dt); Outline();
		if (last > 0) report.Note(last, thinking, (float)part.Elapsed.TotalMilliseconds - thinking, Situation);
		demo?.Tick((float)delta);
	}

	public override void _ExitTree() { if (stopped) PhysicsServer3D.SetActive(true); }

	/// <summary>On foot and not in the menu: then the mouse turns the view and its pointer has no business on the screen.</summary>
	public bool Caught => Player != null && !GetTree().Paused;
	bool away; int settle;
	/// <summary>
	/// Hides and catches the pointer, looked after in every frame. Only while the game is in front: caught too early, Windows shows it again and the engine does not notice.
	/// Test runs leave the mouse alone, somebody may be working with it, unless they are about the pointer (--pointer).
	/// </summary>
	void Mouse()
	{
		var args = OS.GetCmdlineUserArgs(); if (demo != null || promo != null || args.Any(x => x is "--menus" or "--bench" or "--hits") && !args.Contains("--pointer")) return;
		if (!DisplayServer.WindowIsFocused()) away = true; else if (away) { away = false; settle = 3; } // back again: give Windows a moment
		var want = Caught && !away && --settle <= 0 ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible; if (Input.MouseMode != want) Input.MouseMode = want;
	}

	// ---- menu and options ----

	/// <summary>From the title screen into the battle.</summary>
	public void Begin() { begun = true; if (Title) { Title = false; hud.Visible = true; hud.Intro = 0; around = 0; distance = wantDistance = 62; blendFrom = cam.GlobalTransform; blend = 0; } hud.Say("Destroy the three nests", 6f); }
	public void NewBattle(bool title = false) { seed++; if (title) begun = false; GetTree().Paused = false; Input.MouseMode = Input.MouseModeEnum.Visible; GetTree().ReloadCurrentScene(); }
	/// <summary>While the menu is open the whole tree stands still, so nobody dies behind it.</summary>
	public void Freeze(bool on)
	{
		GetTree().Paused = on; Asking = false; hud.Visible = !on; press = null; hud.Box = null; lineFrom = null; turnAt = null; Mouse(); if (!on) frame.Reset();
	}

	/// <summary>Hands the options to everybody who draws or makes a sound. Works while the game stands still too.</summary>
	public void Apply()
	{
		Settings.Dirty = false; var v = GetViewport(); float share = Settings.Resolution.Share; v.Scaling3DMode = Settings.Upscale.On && share < 1 ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear; v.Scaling3DScale = share;
		int smooth = Settings.AntiAlias.Index; v.Msaa3D = smooth switch { 3 => Viewport.Msaa.Msaa2X, 4 => Viewport.Msaa.Msaa4X, _ => Viewport.Msaa.Disabled }; v.ScreenSpaceAA = smooth switch { 1 => Viewport.ScreenSpaceAAEnum.Fxaa, 2 => Viewport.ScreenSpaceAAEnum.Smaa, _ => Viewport.ScreenSpaceAAEnum.Disabled };
		world.Apply(); view.Apply(); hands.Apply();
		foreach (var n in FindChildren("*", "GPUParticles3D", true, false)) if (n is GpuParticles3D p) { p.AmountRatio = Settings.Particles.Share; p.Visible = Settings.Particles.Value > 0; }
		foreach (var n in FindChildren("*", "AudioStreamPlayer3D", true, false)) if (n is AudioStreamPlayer3D three) three.Bus = "Battle";
		foreach (var (bus, how) in new[] { ("Master", Settings.Volume), ("Battle", Settings.BattleVolume), ("Wind", Settings.WindVolume) }) { int i = AudioServer.GetBusIndex(bus); AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(MathF.Max(0.0001f, how.Share * how.Share))); AudioServer.SetBusMute(i, how.Value <= 0); }
		ApplyWindow(); if (GetTree().Paused) view.Draw(0);
	}

	void ApplyWindow()
	{
		if (scripted) return;
		var want = Settings.Window.Index switch { 1 => DisplayServer.WindowMode.Fullscreen, 2 => DisplayServer.WindowMode.ExclusiveFullscreen, _ => DisplayServer.WindowMode.Windowed }; var now = DisplayServer.WindowGetMode(); if (now != want && !(want == DisplayServer.WindowMode.Windowed && now == DisplayServer.WindowMode.Maximized)) DisplayServer.WindowSetMode(want);
		var sync = Settings.VSync.Index switch { 0 => DisplayServer.VSyncMode.Disabled, 2 => DisplayServer.VSyncMode.Adaptive, _ => DisplayServer.VSyncMode.Enabled }; if (DisplayServer.WindowGetVsyncMode() != sync) DisplayServer.WindowSetVsyncMode(sync);
		Engine.MaxFps = Settings.FpsLimit.Value >= Settings.FpsLimit.Max ? 0 : Settings.FpsLimit.Index;
	}

	// for Promo.cs, which films the game
	public bool Filming => promo != null; public Camera3D Eyes => cam; public Hud Screen => hud; public float Trauma => view.Trauma;
	public void Face(float yaw, float pitch) { this.yaw = yaw; this.pitch = pitch; }

	/// <summary>The zone whose calls are on offer, or null.</summary>
	public Zone? Calling;

	/// <summary>C: offers the calls of the nearest secured zone. From inside, nearest to the player.</summary>
	public void OfferCalls(Zone? zone = null)
	{
		if (Calling != null && (zone == null || zone == Calling)) { Calling = null; return; }
		Vector3 here = Player?.Pos ?? Ground(GetViewport().GetMousePosition()) ?? focus; zone ??= Battle.Drops.Zones.Where(z => z.Ours).OrderBy(z => z.Pos.DistanceTo(here)).FirstOrDefault();
		if (zone == null) hud.Say($"No drop zone yet: hold one with {Zone.Needed} troopers", 3f); else if (!zone.Ours) hud.Say($"{zone.Name}: bring {Zone.Needed} troopers and keep the bugs out", 3f); else { Pick(-1); Calling = zone; }
	}
	public void MakeCall(Call what) { if (Calling is not { } z) return; if (Battle.Drops.Problem(z, what) is { } no) hud.Say(no, 2.5f); else { Battle.Drops.Request(z, what); Calling = null; } }

	/// <summary>Who has just walked down the ramp gets a squad: a free number, or the weakest squad. And what there is to say.</summary>
	void Landed()
	{
		foreach (var u in Battle.Drops.Recruits) Squads.Reinforce(u, Battle.Drops.Ship); Battle.Drops.Recruits.Clear();
		foreach (string s in Battle.Drops.News) { hud.Say(s, 4f); if ((s.EndsWith("dropship") ? Sfx.One("secured") : s == "Overdrive!" ? Sfx.One("overdrive") : null) is { } sound) { tone.Stream = sound; tone.Play(); } }
		Battle.Drops.News.Clear(); if (Calling is { Ours: false }) Calling = null;
	}

	/// <summary>The battle in one line, for the F9 report.</summary>
	string Situation() => $"{Battle.Troopers} troopers, {Battle.Bugs} bugs, {Battle.Nests} nests, wave {Battle.Wave}, {Battle.Shells.Count} shells, {Battle.Works.Sites.Count} defences, {Rubble}, {(Player != null ? "first person" : $"camera {distance:0} m away")}{(Paused ? ", paused" : "")}";

	// ---- commander ----

	void Look(float dt)
	{
		Transform3D want;
		if (Player is { } p)
		{
			var turn = new Basis(Vector3.Up, yaw + Mathf.Pi) * new Basis(Vector3.Right, pitch + Kick * 0.4f * Settings.Recoil.Share);
			want = new Transform3D(turn, p.Pos + Vector3.Up * (Eye + jump + MathF.Sin(bob * 2) * 0.025f * p.Moving));
		}
		else
		{
			float K(Act a, Act b) => (Keys.Down(a) ? 1 : 0) - (Keys.Down(b) ? 1 : 0);
			if (Title) { focus = new Vector3(0, 0, 84); distance = wantDistance = 24; }
			else around += K(Act.TurnLeft, Act.TurnRight) * dt * 1.6f;
			if (!Title && !Input.IsKeyPressed(Key.Ctrl)) focus += new Basis(Vector3.Up, around) * new Vector3(K(Act.East, Act.West), 0, K(Act.South, Act.North)) * dt * distance * 0.9f;
			focus = land.Snap(focus.Clamp(new Vector3(-140, -99, -140), new Vector3(140, 99, 140)));
			distance = Mathf.Lerp(distance, wantDistance, 1 - MathF.Exp(-dt * 9f));
			float tilt = Mathf.DegToRad(Mathf.Lerp(24f, 60f, Mathf.Clamp((distance - 9f) / 90f, 0, 1)));
			var turn = new Basis(Vector3.Up, around) * new Basis(Vector3.Right, -tilt); Vector3 at = focus + Vector3.Up * 1.2f + turn.Z * distance;
			at.Y = Math.Max(at.Y, land.Height(at.X, at.Z) + 2f); want = new Transform3D(turn, at);
		}
		blend = Math.Min(1, blend + dt / 0.65f); float s = Mathf.SmoothStep(0, 1, blend);
		cam.GlobalTransform = blend < 1 ? blendFrom.InterpolateWith(want, s) : want;
		float shake = view.Trauma * view.Trauma * Settings.Shake.Share, now = Time.GetTicksMsec() / 1000f; float J(int n) => jitter.GetNoise2D(now * 900f, n * 77f) * shake;
		cam.GlobalTransform = cam.GlobalTransform with { Basis = cam.GlobalBasis * Basis.FromEuler(new Vector3(J(1) * 0.09f, J(2) * 0.09f, J(3) * 0.14f)), Origin = cam.GlobalPosition + cam.GlobalBasis * new Vector3(J(4), J(5), 0) * (Player == null ? distance * 0.02f : 0.12f) };
		cam.Fov = Mathf.Lerp(cam.Fov, Player == null ? 55 : Mathf.Lerp(Settings.Fov.Value, Gear.Zoom, aim), 1 - MathF.Exp(-dt * 14f));
		gun.Visible = Player != null && blend > 0.85f && Scope < 0.85f;
	}

	public override void _UnhandledInput(InputEvent e)
	{
		if (view == null || demo != null && e is InputEventMouseMotion { Device: not Demo.Hand }) return; // a real mouse would spoil a test run
		bool tapped = e is InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true }; if (tapped && !Title && Does(e)) return;
		if (e is InputEventKey { Pressed: true, Echo: false } k)
		{
			if (k.Keycode == Key.F9) { hud.Say(Report.Save(report.Text(Situation(), GetViewport())), 5f); return; }
			if (Title) return;
			if (k.Keycode == Key.Enter && (Battle.Won || Battle.Lost)) { NewBattle(); return; }
			if (Calling != null && k.Keycode is >= Key.Key1 and <= Key.Key3 && !k.CtrlPressed) { MakeCall((Call)(k.Keycode - Key.Key1)); return; }
			if (Calling != null && k.Keycode == Key.Escape) { Calling = null; return; }
			if (Player != null) { if (k.Keycode == Key.Escape) menu?.ShowPause(); return; }
			if (Tool >= 0 && k.Keycode is >= Key.Key1 and <= Key.Key5 && !k.CtrlPressed) { Pick((int)(k.Keycode - Key.Key1)); return; }
			if (k.Keycode == Key.Escape) { if (Tool >= 0 || turnAt != null) { Pick(-1); turnAt = null; } else menu?.ShowPause(); }
			else if (k.Keycode is >= Key.F1 and <= Key.F6) SelectRole((Role)(k.Keycode - Key.F1), k.ShiftPressed);
			else if (k.Keycode == Key.A && k.CtrlPressed) Select(Battle.Units.Where(u => !u.Bug && u.Alive), false);
			else if (k.Keycode is >= Key.Key0 and <= Key.Key9)
			{
				int number = (int)(k.Keycode - Key.Key0);
				if (!k.CtrlPressed) CallSquad(number, k.ShiftPressed); else if (Picked.Count > 0) { Squads.Form(number, Picked); hud.Say($"Squad {number}: {Picked.Count} troopers", 1.5f); }
			}
			return;
		}
		if (Title) return;
		if (Player != null)
		{
			if (Asking && e is InputEventKey { Pressed: false } or InputEventMouseButton { Pressed: false } && Keys.Is(e, Act.Orders)) { Tell(); return; }
			if (Asking && e is InputEventMouseMotion turn) { Wheel = (Wheel + turn.Relative).LimitLength(90); return; } // the mouse chooses, the eyes stay where they are
			if (Paused) return;
			if (e is InputEventMouseMotion m) { float speed = 0.0022f * Settings.MouseSpeed.Share * Mathf.Lerp(1, Gear.Zoom / 85f, aim); yaw = Mathf.Wrap(yaw - m.Relative.X * speed, -Mathf.Pi, Mathf.Pi); pitch = Mathf.Clamp(pitch - m.Relative.Y * speed * (Settings.MouseInvert.On ? -1 : 1), -1.45f, 1.45f); }
			return;
		}
		if (e is InputEventMouseMotion drag)
		{
			if ((drag.ButtonMask & MouseButtonMask.Middle) != 0) around -= drag.Relative.X * 0.006f;
			if (press is { } from && from.DistanceTo(drag.Position) > 6) hud.Box = new Rect2(from, drag.Position - from).Abs();
		}
		if (e is not InputEventMouseButton b) return;
		if (b.ButtonIndex == MouseButton.WheelUp) wantDistance = Math.Max(9, wantDistance * 0.88f);
		else if (b.ButtonIndex == MouseButton.WheelDown) wantDistance = Math.Min(130, wantDistance * 1.14f);
		else if (b is { ButtonIndex: MouseButton.Left, Pressed: true } && hud.Tool(b.Position) is >= 0 and var tool) Pick(Tool == tool ? -1 : tool);
		else if (b is { ButtonIndex: MouseButton.Left, Pressed: true } && hud.CallUnder(b.Position) is >= 0 and var call) MakeCall((Call)call);
		else if (b is { ButtonIndex: MouseButton.Left, Pressed: true } && Tool < 0 && hud.ZoneUnder(b.Position) is { } zone) OfferCalls(zone);
		else if (b is { ButtonIndex: MouseButton.Left, Pressed: true } && hud.RoleUnder(b.Position) is >= 0 and var role) SelectRole((Role)role, b.ShiftPressed);
		else if (b is { ButtonIndex: MouseButton.Left, Pressed: true } && hud.SquadUnder(b.Position) is >= 0 and var squad) CallSquad(squad, b.ShiftPressed);
		else if (Tool >= 0 && b.ButtonIndex == MouseButton.Left)
		{
			if (Tool == Hud.Mortars) { if (b.Pressed) { Mortars(); Pick(-1); } }
			else if (b.Pressed) lineFrom = Ground(b.Position);
			else if (lineFrom is { } start && Ground(b.Position) is { } end) { Lay((Work)Tool, start, end); lineFrom = null; }
		}
		else if (Tool >= 0 && b is { ButtonIndex: MouseButton.Right, Pressed: true }) Pick(-1);
		else if (b is { ButtonIndex: MouseButton.Left, Pressed: true })
		{
			if (b.DoubleClick && At(b.Position, false) is { } dive) { press = null; hud.Box = null; Enter(dive); } else press = b.Position;
		}
		else if (b.ButtonIndex == MouseButton.Left && press != null)
		{
			if (hud.Box is { } r) Select(Battle.Units.Where(u => !u.Bug && u.Alive && !cam.IsPositionBehind(u.Middle) && r.HasPoint(cam.UnprojectPosition(u.Middle))), b.ShiftPressed);
			else Select(At(b.Position, false) is { } one ? new[] { one } : Array.Empty<Unit>(), b.ShiftPressed);
			press = null; hud.Box = null;
		}
		else if (b is { ButtonIndex: MouseButton.Right, Pressed: true })
		{
			if (At(b.Position, true) is { } prey) { Battle.Command(Picked, Order.Attack, prey.Pos, prey); return; }
			if (Picked.Count > 0) { turnAt = Ground(b.Position); turnFrom = b.Position; }
		}
		else if (b.ButtonIndex == MouseButton.Right && turnAt is { } goal) { Battle.Command(Picked, b.ShiftPressed ? Order.Run : Order.Advance, goal, null, Turned(b.Position)); turnAt = null; }
	}

	/// <summary>Whatever can be put on another key, see Keys.cs. False: this key does nothing like that here.</summary>
	bool Does(InputEvent e)
	{
		bool On(Act a) => Keys.Is(e, a); if (e is InputEventKey { CtrlPressed: true }) return false;
		if (On(Act.Dropship)) { OfferCalls(); return true; }
		if (On(Act.Mortars)) { if (!Paused || Player == null) Mortars(); return true; }
		if (Player != null)
		{
			if (On(Act.Hush)) { Paused = !Paused; Asking = false; } else if (On(Act.Command)) Leave(); else if (On(Act.Orders)) { if (!Asking) Ask(); }
			else if (Paused) return false; else if (On(Act.Reload)) { if (Rounds < Gear.Magazine && Reload <= 0) Reload = Gear.Reload; } else if (On(Act.Grenade)) Lob(); else return false;
			return true;
		}
		if (On(Act.Pause)) Paused = !Paused; else if (On(Act.Build)) Pick(Tool >= 0 ? -1 : (int)Work.Sandbags); else if (On(Act.StandFast)) Battle.Command(Picked, Order.Hold, Vector3.Zero); else if (On(Act.JumpIn)) { if (Picked.Count > 0) Enter(Picked[0]); } else return false;
		return true;
	}

	/// <summary>The way a dragged order points, or null for a plain click.</summary>
	Vector3? Turned(Vector2 mouse) => turnAt is { } at && turnFrom is { } from && from.DistanceTo(mouse) > 12 && Ground(mouse) is { } to && Battle.Flat(to - at) is var way && way.Length() > 1.5f ? way : null;

	/// <summary>While the right button is held: where everybody will stand, and which way they will look.</summary>
	void Aim()
	{
		if (Player != null || Picked.Count == 0) turnAt = null;
		view.Plan.Clear(); view.Arrow = null; if (turnAt is not { } at || Turned(GetViewport().GetMousePosition()) is not { } way) return;
		foreach (var (_, place) in Battle.Formation(Picked, at, way)) view.Plan.Add(place);
		view.Arrow = (at, way);
	}

	/// <summary>The unit under the cursor, with some mercy for shaky hands.</summary>
	Unit? At(Vector2 mouse, bool bugs)
	{
		Unit? best = null; float near = float.MaxValue;
		foreach (var u in Battle.Units)
		{
			if (!u.Alive || u.Bug != bugs || cam.IsPositionBehind(u.Middle)) continue;
			Vector2 c = cam.UnprojectPosition(u.Middle), edge = cam.UnprojectPosition(u.Middle + cam.GlobalBasis.X * u.Radius);
			float d = c.DistanceTo(mouse) - Math.Max(14, c.DistanceTo(edge) * 1.4f);
			if (d < 0 && d < near) { near = d; best = u; }
		}
		return best;
	}

	/// <summary>The spot of ground under the mouse.</summary>
	Vector3? Ground(Vector2 mouse) { Vector3 o = cam.ProjectRayOrigin(mouse), d = cam.ProjectRayNormal(mouse); float t = land.Cast(o, d, 500); return t < 500 ? land.Snap(o + d * t) : null; }

	void Pick(int tool) { Tool = tool; Calling = null; lineFrom = null; works.NoGhost(); }

	// ---- orders on foot ----
	/// <summary>V is down: the wheel shows once it is held a moment. Wheel: how far the mouse has moved since, which chooses one of the four.</summary>
	public bool Asking { get; private set; } public Vector2 Wheel; Vector3? askAt; Unit? askPrey; ulong askedAt; public bool WheelOpen => Asking && Time.GetTicksMsec() - askedAt > 180;
	/// <summary>The last order given, for the marker on the ground, and how long it still shows.</summary>
	public (Shout What, Vector3 At)? Told; public float ToldFor;
	public static readonly string[] Shouts = { "Go there", "Cover that area", "Follow me", "Shoot that area" };
	/// <summary>Up, right, down, left. -1 while the mouse is still in the middle.</summary>
	public int Chosen => Wheel.Length() < 28 ? -1 : MathF.Abs(Wheel.Y) > MathF.Abs(Wheel.X) ? Wheel.Y < 0 ? 0 : 2 : Wheel.X > 0 ? 1 : 3;

	void Ask()
	{
		Asking = true; Wheel = Vector2.Zero; askedAt = Time.GetTicksMsec(); Vector3 from = cam.GlobalPosition, dir = -cam.GlobalBasis.Z; float reach = land.Cast(from, dir, 220); bool ground = reach < 220; askPrey = Battle.Trace(from, dir, ref reach); askAt = ground || askPrey != null ? land.Snap(from + dir * reach) : null;
	}

	void Tell()
	{
		bool tap = !WheelOpen; int pick = tap ? 0 : Chosen; Asking = false; if (pick < 0 || Player is not { } p) return; var what = (Shout)pick;
		if (what != Shout.Follow && askAt == null) { hud.Say("Look at the ground where you want it", 2f); return; }
		Vector3 at = askAt ?? p.Pos; var prey = what == Shout.Go && askPrey is { Alive: true } ? askPrey : null; int heard = Battle.Give(p, what, at, prey);
		if (heard == 0) { hud.Say("Nobody near to hear you", 2f); return; }
		hud.Say($"{(p.Squad >= 0 && Squads.All[p.Squad].Left > 1 ? $"Squad {p.Squad}" : $"{heard} troopers")}: {(prey != null ? "attack that one" : Shouts[pick].ToLower())}", 2f); Told = (what, prey?.Pos ?? at); ToldFor = what == Shout.Follow ? 0 : 4;
	}

	/// <summary>From above at the mouse, from inside a trooper at the crosshair.</summary>
	public void Mortars()
	{
		Vector2 m = Player != null ? GetViewport().GetVisibleRect().Size / 2 : GetViewport().GetMousePosition();
		if (Ground(m) is not { } at) { hud.Say("Nothing to hit there", 1.5f); return; }
		if (!Battle.Bombard(at)) hud.Say($"Mortars reload: {Battle.Barrage:0} s", 1.5f); else hud.Say(Player != null && Player.Pos.DistanceTo(at) < 22 ? "Danger close!" : "Shells on the way", 1.5f);
	}

	public void Lay(Work w, Vector3 from, Vector3 to)
	{
		int built = 0; string? why = null; foreach (var (at, yaw) in Battle.Works.Line(w, from, to)) { if (Battle.Works.Problem(w, at, yaw) is { } no) why = no; else if (Battle.Works.Build(w, at, yaw)) built++; }
		if (built == 0 && why != null) hud.Say(why, 1.5f);
	}

	void Outline()
	{
		if (Player != null || Tool < 0 || Tool == Hud.Mortars) { works.NoGhost(); return; }
		Vector2 m = GetViewport().GetMousePosition(); if (hud.Tool(m) < 0 && Ground(m) is { } at) works.Ghost((Work)Tool, Battle.Works.Line((Work)Tool, lineFrom ?? at, at)); else works.NoGhost();
	}

	/// <summary>Selects a squad. Twice in a row also takes the camera there.</summary>
	void CallSquad(int number, bool add)
	{
		var squad = Squads.All[number]; if (squad.Left == 0) { hud.Say(squad.Formed > 0 ? $"Squad {number} is gone" : $"No squad {number} yet: select troopers, then Ctrl+{number}", 2f); return; }
		ulong now = Time.GetTicksMsec(); if (lastSquad == number && now - lastSquadAt < 450) focus = squad.Middle;
		lastSquad = number; lastSquadAt = now; Select(Squads.Of(number), add);
	}

	/// <summary>Where a point is on the screen, if it is in view.</summary>
	public Vector2? See(Vector3 p) => cam.IsPositionBehind(p) ? null : cam.UnprojectPosition(p) is var at && GetViewport().GetVisibleRect().HasPoint(at) ? at : null;

	/// <summary>Where a squad's number floats on the screen, if it is in view.</summary>
	public Vector2? Tag(Squads.Squad s) { Vector3 p = s.Middle + Vector3.Up * 4.5f; if (s.Left == 0 || cam.IsPositionBehind(p)) return null; Vector2 at = cam.UnprojectPosition(p); return GetViewport().GetVisibleRect().HasPoint(at) ? at : null; }

	void SelectRole(Role r, bool add) => Select(Battle.Units.Where(u => !u.Bug && u.Alive && u.Role == r), add);

	public void Select(IEnumerable<Unit> units, bool add)
	{
		var chosen = units.ToList();
		if (!add) { foreach (var u in Picked) u.Selected = false; Picked.Clear(); }
		foreach (var u in chosen) if (!u.Selected) { u.Selected = true; Picked.Add(u); }
	}

	// ---- trooper ----

	public void Enter(Unit u)
	{
		if (!u.Alive) return;
		Pick(-1); turnAt = null; hud.Intro = 0; Player = u; u.Guide = null; u.Ward = null; Battle.Lead(u); u.Leave(); hands.Take(u.Look); aim = 0; u.Possessed = true; u.Kneel = false; Paused = false; Grenades = Gear.Grenades; yaw = u.Yaw; pitch = 0; jump = fall = 0; stride = Vector3.Zero; Rounds = Gear.Magazine; Reload = 0;
		blendFrom = cam.GlobalTransform; blend = 0; Mouse();
	}

	public void Leave()
	{
		if (Player is not { } p) return;
		Asking = false; Told = null; p.Possessed = false; p.Order = Order.Guard; p.Goal = p.Post = p.Pos; p.March = null; p.Facing = null; Player = null; focus = p.Pos; around = yaw + Mathf.Pi; wantDistance = distance = 34f;
		blendFrom = cam.GlobalTransform; blend = 0; Mouse();
	}

	public string Rubble => $"{world.Ruins.Rubble} pieces, {world.Ruins.Moving} moving";

	/// <summary>Puts the commander's camera somewhere, for the demo.</summary>
	public void Watch(Vector3 at, float from) { focus = at; distance = wantDistance = from; }

	public void AimAt(Vector3 at) { Vector3 d = at - cam.GlobalPosition; yaw = MathF.Atan2(d.X, d.Z); pitch = MathF.Atan2(d.Y, Battle.Flat(d).Length()); }

	void Drive(Unit u, float dt)
	{
		float ahead = (Keys.Down(Act.Forward) ? 1 : 0) - (Keys.Down(Act.Back) ? 1 : 0), side = (Keys.Down(Act.Right) ? 1 : 0) - (Keys.Down(Act.Left) ? 1 : 0); if (promo != null) (side, ahead) = (promo.Walk.X, promo.Walk.Y);
		bool scoped = (demo?.Scoped ?? promo?.Scoped ?? Keys.Down(Act.Aim)), sprint = Keys.Down(Act.Sprint) && ahead > 0 && !scoped;
		Vector3 want = (new Basis(Vector3.Up, yaw + Mathf.Pi) * new Vector3(side, 0, -ahead)).LimitLength(1) * (sprint ? 8.2f : scoped ? 2.8f : 5.2f) * Gear.Speed / 5.2f;
		stride = stride.Lerp(want, 1 - MathF.Exp(-dt * 11f)); u.Yaw = yaw; if (u.Jump == null) Battle.Move(u, stride, dt); bob += dt * stride.Length() * 1.7f; Step(dt);
		if (jump <= 0 && Keys.Down(Act.Jump) && u.Jump == null) fall = Battle.Vault(u, stride) ? 5.6f : 4.8f;
		jump += fall * dt; fall -= 14f * dt; if (jump <= 0) { jump = 0; fall = 0; }

		aim = Mathf.MoveToward(aim, scoped ? 1 : 0, dt * 7f); Kick = Mathf.Lerp(Kick, 0, 1 - MathF.Exp(-dt * 13f)); HitMark -= dt; KillMark -= dt; ToldFor -= dt; if (Battle.Seared) { HitMark = 0.1f; Battle.Seared = false; } trigger -= dt;
		flash.LightEnergy = Mathf.MoveToward(flash.LightEnergy, 0, dt * 90f);
		if (Reload > 0 && (Reload -= dt) <= 0) Rounds = Gear.Magazine;
		bool fire = demo?.Firing ?? promo?.Firing ?? Keys.Down(Act.Fire);
		if (fire && trigger <= 0 && Reload <= 0 && !sprint && blend >= 1) { trigger = Gear.MyEvery / Battle.Haste; Fire(); if (--Rounds <= 0) Reload = Gear.Reload; }
		float dip = Reload > 0 ? MathF.Sin(Reload / Gear.Reload * Mathf.Pi) : 0; Vector3 hip = new(0.2f, -0.27f, -hands.Ahead - 0.06f), eye = new(0, -hands.Sight - 0.025f, -hands.Ahead), sway = new Vector3(MathF.Cos(bob), -MathF.Abs(MathF.Sin(bob)), 0) * 0.012f * u.Moving * (1 - aim);
		gun.Position = hip.Lerp(eye, aim) + sway + new Vector3(0, -0.14f * dip, Kick * 1.3f * Settings.Recoil.Share); // AvatarLab's firing clip threw the gun about by 7 degrees with every shot
		gun.Rotation = new Vector3(Reload > 0 ? -0.5f * dip : sprint ? -0.35f : Kick * 0.5f * Settings.Recoil.Share, sprint ? 0.5f : 0, 0);
	}

	public void Lob()
	{
		if (Player == null || Grenades <= 0) return;
		Grenades--; Vector3 dir = -cam.GlobalBasis.Z; Battle.Throw(cam.GlobalPosition + dir * 0.6f, dir * 19f + Vector3.Up * 4.5f + stride);
	}

	// where each step starts in steps.ogg, in seconds
	static readonly float[] StepAt = { 0.13f, 1.07f, 1.91f, 2.88f, 3.70f, 4.63f, 5.55f, 6.42f, 7.33f, 8.30f };

	void Step(float dt)
	{
		if ((stepLeft -= dt) <= 0 && feet.Playing) feet.Stop();
		int now = (int)MathF.Floor(bob / Mathf.Pi); if (now == lastStep) return;
		lastStep = now; if (feet.Stream == null || jump > 0) return;
		feet.PitchScale = 0.92f + GD.Randf() * 0.16f; feet.Play(StepAt[GD.Randi() % (uint)StepAt.Length]); stepLeft = 0.4f;
	}

	void Fire()
	{
		if (Player!.Role == Role.Flamer) { Vector3 tip = gun.ToGlobal(new Vector3(0, -0.02f, -hands.Length)), at = cam.GlobalPosition - cam.GlobalBasis.Z * 12; Battle.Spray(tip, at - tip, 16, Battle.PlayerTouch, false, true, 0.035f); Player.Fired = 0; Kick = 0.008f; flash.LightEnergy = 0.8f; return; }
		float spread = Mathf.Lerp(Gear.MySpread, Gear.MySpread * 0.03f, aim) + Kick * 0.15f; Basis b = cam.GlobalBasis;
		Vector3 from = cam.GlobalPosition, dir = (-b.Z + b.X * (GD.Randf() - 0.5f) * 2 * spread + b.Y * (GD.Randf() - 0.5f) * 2 * spread).Normalized();
		float reach = land.Cast(from, dir, 220f); var hit = Battle.Trace(from, dir, ref reach);
		if (Battle.TraceCocoon(from, dir, ref reach) is { } cocoon) { hit = null; cocoon.Shell -= Gear.MyDamage; cocoon.Hurt = 1; HitMark = 0.14f; Battle.Splats.Add(from + dir * reach); }
		if (hit != null) { hit.Mine = true; Battle.Hurt(hit, Gear.MyDamage, dir, false, Battle.Skin(hit, from, dir)); HitMark = 0.14f; if (!hit.Alive) KillMark = 0.35f; }
		Battle.Shots.Add(new Shot(gun.ToGlobal(new Vector3(0, 0.03f, -hands.Length)), from + dir * reach, true));
		Kick += Player!.Role == Role.Marksman ? 0.05f : 0.011f; Player.Fired = 0; flash.LightEnergy = 6f;
	}
}
