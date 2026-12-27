using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>Runs the game: the commander's view from above, and the view from inside one trooper.</summary>
public partial class Main : Node3D
{
	public const int Magazine = 40;
	const float Eye = 1.66f;
	public Battle Battle = null!;
	public Unit? Player;
	public readonly List<Unit> Picked = new();
	public bool Paused;
	public int Rounds = Magazine, Grenades = 4;
	public float Reload, Kick, HitMark;

	AudioStreamPlayer feet = null!; float stepLeft; int lastStep;
	static int seed = 7;
	readonly FastNoiseLite jitter = new() { Frequency = 0.012f };
	Terrain land = null!; BattleView view = null!; World world = null!; Hud hud = null!; Camera3D cam = null!; Node3D gun = null!; OmniLight3D flash = null!;
	readonly List<Unit>[] groups = Enumerable.Range(0, 10).Select(_ => new List<Unit>()).ToArray();
	Vector3 focus = new(0, 0, 78); float around, distance = 62f, wantDistance = 62f;
	float yaw, pitch, jump, fall, trigger, aim, bob, blend = 1f;
	Vector3 stride; Transform3D blendFrom; Vector2? press; Demo? demo;

	public override void _Ready()
	{
		land = new Terrain(seed); Battle = new Battle(land, seed);
		var args = OS.GetCmdlineUserArgs();
		if (args.Contains("--test")) { SelfTest.Run(land); GetTree().Quit(SelfTest.Failed ? 1 : 0); return; }
		AddChild(world = new World(land)); AddChild(view = new BattleView(Battle));
		AddChild(cam = new Camera3D { Fov = 55, Near = 0.04f, Far = 700, Current = true });
		cam.AddChild(gun = new Node3D { Visible = false });
		var rifle = GD.Load<PackedScene>("res://assets/rifle.glb").Instantiate<Node3D>(); rifle.RotationDegrees = new Vector3(0, 180, 0); gun.AddChild(rifle); gun.AddChild(Arms()); // Noor files look along +Z, cameras along -Z
		gun.AddChild(flash = new OmniLight3D { Position = new Vector3(0, 0.05f, -0.8f), LightColor = new Color(1f, 0.7f, 0.35f), OmniRange = 12f, LightEnergy = 0 });
		var layer = new CanvasLayer(); AddChild(layer); layer.AddChild(hud = new Hud { Game = this });
		hud.Say("Destroy the three nests", 6f);
		if (Sfx.One("wind") is { } wind) { if (wind is AudioStreamOggVorbis ogg) ogg.Loop = true; var air = new AudioStreamPlayer { Stream = wind, VolumeDb = -8f }; AddChild(air); air.Play(); }
		AddChild(feet = new AudioStreamPlayer { Stream = Sfx.One("steps"), VolumeDb = -9f });
		view.WarmUp(land.Snap(focus));
		if (args.Contains("--demo")) demo = new Demo(this);
	}

	public override void _Process(double delta)
	{
		if (view == null) return;
		float dt = Math.Min((float)delta, 1 / 20f);
		if (!Paused || Player != null)
		{
			if (Player != null) Drive(Player, dt);
			Battle.Step(dt);
			if (Player is { Alive: false }) { Leave(); hud.Say("Trooper lost. Pick another one."); }
		}
		Picked.RemoveAll(u => !u.Alive);
		view.Draw(Paused && Player == null ? 0 : dt);
		world.Tick(); Look(dt);
		demo?.Tick((float)delta);
	}

	// ---- commander ----

	void Look(float dt)
	{
		Transform3D want;
		if (Player is { } p)
		{
			var turn = new Basis(Vector3.Up, yaw + Mathf.Pi) * new Basis(Vector3.Right, pitch + Kick);
			want = new Transform3D(turn, p.Pos + Vector3.Up * (Eye + jump + MathF.Sin(bob * 2) * 0.025f * p.Moving));
		}
		else
		{
			float K(Key a, Key b) => (Input.IsPhysicalKeyPressed(a) ? 1 : 0) - (Input.IsPhysicalKeyPressed(b) ? 1 : 0);
			around += K(Key.Q, Key.E) * dt * 1.6f;
			if (!Input.IsKeyPressed(Key.Ctrl)) focus += new Basis(Vector3.Up, around) * new Vector3(K(Key.D, Key.A), 0, K(Key.S, Key.W)) * dt * distance * 0.9f;
			focus = land.Snap(focus.Clamp(new Vector3(-140, -99, -140), new Vector3(140, 99, 140)));
			distance = Mathf.Lerp(distance, wantDistance, 1 - MathF.Exp(-dt * 9f));
			float tilt = Mathf.DegToRad(Mathf.Lerp(24f, 60f, Mathf.Clamp((distance - 9f) / 90f, 0, 1)));
			var turn = new Basis(Vector3.Up, around) * new Basis(Vector3.Right, -tilt); Vector3 at = focus + Vector3.Up * 1.2f + turn.Z * distance;
			at.Y = Math.Max(at.Y, land.Height(at.X, at.Z) + 2f); want = new Transform3D(turn, at);
		}
		blend = Math.Min(1, blend + dt / 0.65f); float s = Mathf.SmoothStep(0, 1, blend);
		cam.GlobalTransform = blend < 1 ? blendFrom.InterpolateWith(want, s) : want;
		float shake = view.Trauma * view.Trauma, now = Time.GetTicksMsec() / 1000f; float J(int n) => jitter.GetNoise2D(now * 900f, n * 77f) * shake;
		cam.GlobalTransform = cam.GlobalTransform with { Basis = cam.GlobalBasis * Basis.FromEuler(new Vector3(J(1) * 0.09f, J(2) * 0.09f, J(3) * 0.14f)), Origin = cam.GlobalPosition + cam.GlobalBasis * new Vector3(J(4), J(5), 0) * (Player == null ? distance * 0.02f : 0.12f) };
		cam.Fov = Mathf.Lerp(cam.Fov, Player == null ? 55 : Mathf.Lerp(78, 48, aim), 1 - MathF.Exp(-dt * 14f));
		gun.Visible = Player != null && blend > 0.85f;
	}

	public override void _UnhandledInput(InputEvent e)
	{
		if (view == null) return;
		if (e is InputEventKey { Pressed: true, Echo: false } k)
		{
			if (k.Keycode == Key.Enter && (Battle.Won || Battle.Lost)) { seed++; Input.MouseMode = Input.MouseModeEnum.Visible; GetTree().ReloadCurrentScene(); return; }
			if (Player != null) { if (k.Keycode is Key.Tab or Key.Escape) Leave(); else if (k.Keycode == Key.R && Rounds < Magazine && Reload <= 0) Reload = 1.5f; else if (k.Keycode == Key.G) Lob(); return; }
			if (k.Keycode == Key.Space) Paused = !Paused;
			else if (k.Keycode == Key.X)
			{
				Vector2 m = GetViewport().GetMousePosition(); Vector3 o = cam.ProjectRayOrigin(m), d = cam.ProjectRayNormal(m); float t = land.Cast(o, d, 500);
				if (t < 500 && Battle.Bombard(land.Snap(o + d * t))) hud.Say("Shells on the way", 1.5f);
			}
			else if (k.Keycode == Key.H) Battle.Command(Picked, Order.Hold, Vector3.Zero);
			else if (k.Keycode == Key.F && Picked.Count > 0) Enter(Picked[0]);
			else if (k.Keycode == Key.A && k.CtrlPressed) Select(Battle.Units.Where(u => !u.Bug && u.Alive), false);
			else if (k.Keycode is >= Key.Key1 and <= Key.Key9)
			{
				var g = groups[k.Keycode - Key.Key0];
				if (k.CtrlPressed) { g.Clear(); g.AddRange(Picked); hud.Say($"Group {k.Keycode - Key.Key0} set", 1.2f); } else Select(g.Where(u => u.Alive), false);
			}
			return;
		}
		if (Player != null)
		{
			if (e is InputEventMouseMotion m) { float speed = 0.0022f * Mathf.Lerp(1, 0.55f, aim); yaw = Mathf.Wrap(yaw - m.Relative.X * speed, -Mathf.Pi, Mathf.Pi); pitch = Mathf.Clamp(pitch - m.Relative.Y * speed, -1.45f, 1.45f); }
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
			Vector3 o = cam.ProjectRayOrigin(b.Position), d = cam.ProjectRayNormal(b.Position); float t = land.Cast(o, d, 500);
			if (t < 500) Battle.Command(Picked, b.ShiftPressed ? Order.Run : Order.Advance, land.Snap(o + d * t));
		}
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
		Player = u; u.Possessed = true; Paused = false; Grenades = 4; yaw = u.Yaw; pitch = 0; jump = fall = 0; stride = Vector3.Zero; Rounds = Magazine; Reload = 0;
		blendFrom = cam.GlobalTransform; blend = 0; if (demo == null) Input.MouseMode = Input.MouseModeEnum.Captured;
	}

	public void Leave()
	{
		if (Player is not { } p) return;
		p.Possessed = false; p.Order = Order.Hold; p.Goal = p.Pos; Player = null; focus = p.Pos; around = yaw + Mathf.Pi; wantDistance = distance = 34f;
		blendFrom = cam.GlobalTransform; blend = 0; Input.MouseMode = Input.MouseModeEnum.Visible;
	}

	/// <summary>Puts the commander's camera somewhere, for the demo.</summary>
	public void Watch(Vector3 at, float from) { focus = at; distance = wantDistance = from; }

	public void AimAt(Vector3 at) { Vector3 d = at - cam.GlobalPosition; yaw = MathF.Atan2(d.X, d.Z); pitch = MathF.Atan2(d.Y, Battle.Flat(d).Length()); }

	void Drive(Unit u, float dt)
	{
		bool Down(Key k) => Input.IsPhysicalKeyPressed(k);
		float ahead = (Down(Key.W) ? 1 : 0) - (Down(Key.S) ? 1 : 0), side = (Down(Key.D) ? 1 : 0) - (Down(Key.A) ? 1 : 0);
		bool scoped = Input.IsMouseButtonPressed(MouseButton.Right) && demo == null, sprint = Down(Key.Shift) && ahead > 0 && !scoped;
		Vector3 want = (new Basis(Vector3.Up, yaw + Mathf.Pi) * new Vector3(side, 0, -ahead)).LimitLength(1) * (sprint ? 8.2f : scoped ? 2.8f : 5.2f);
		stride = stride.Lerp(want, 1 - MathF.Exp(-dt * 11f)); u.Yaw = yaw; Battle.Move(u, stride, dt); bob += dt * stride.Length() * 1.7f; Step(dt);
		if (jump <= 0 && Down(Key.Space)) fall = 4.8f;
		jump += fall * dt; fall -= 14f * dt; if (jump <= 0) { jump = 0; fall = 0; }

		aim = Mathf.MoveToward(aim, scoped ? 1 : 0, dt * 7f); Kick = Mathf.Lerp(Kick, 0, 1 - MathF.Exp(-dt * 13f)); HitMark -= dt; trigger -= dt;
		flash.LightEnergy = Mathf.MoveToward(flash.LightEnergy, 0, dt * 90f);
		if (Reload > 0 && (Reload -= dt) <= 0) Rounds = Magazine;
		bool fire = demo?.Firing ?? Input.IsMouseButtonPressed(MouseButton.Left);
		if (fire && trigger <= 0 && Reload <= 0 && !sprint && blend >= 1) { trigger = 0.095f; Fire(); if (--Rounds <= 0) Reload = 1.5f; }
		Vector3 hip = new(0.15f, -0.17f, -0.36f), eye = new(0, -0.112f, -0.26f), sway = new Vector3(MathF.Cos(bob), -MathF.Abs(MathF.Sin(bob)), 0) * 0.012f * u.Moving * (1 - aim);
		gun.Position = hip.Lerp(eye, aim) + sway + new Vector3(0, Reload > 0 ? -0.14f * MathF.Sin(Reload / 1.5f * Mathf.Pi) : 0, Kick * 1.6f);
		gun.Rotation = new Vector3(Reload > 0 ? -0.5f * MathF.Sin(Reload / 1.5f * Mathf.Pi) : sprint ? -0.35f : 0, sprint ? 0.5f : 0, 0);
	}

	public void Lob()
	{
		if (Player == null || Grenades <= 0) return;
		Grenades--; Vector3 dir = -cam.GlobalBasis.Z; Battle.Throw(cam.GlobalPosition + dir * 0.6f, dir * 19f + Vector3.Up * 4.5f + stride);
	}

	/// <summary>The suit's sleeves and gloves, holding the rifle.</summary>
	static MeshInstance3D Arms()
	{
		var k = new MeshKit(); Color ivory = new(0.78f, 0.74f, 0.64f), glove = new(0.13f, 0.14f, 0.16f);
		foreach (var (elbow, hand) in new[] { (new Vector3(0.13f, -0.3f, 0.34f), new Vector3(0.012f, -0.075f, 0.03f)), (new Vector3(-0.26f, -0.32f, 0.12f), new Vector3(-0.02f, -0.035f, -0.27f)) })
		{
			Vector3 wrist = hand.Lerp(elbow, 0.3f); k.Set(ivory, 0.5f).Limb(elbow, wrist, 0.07f, 0.05f, 12); k.Set(new Color(0.72f, 0.3f, 0.14f), 0.5f).Limb(wrist, wrist.Lerp(hand, 0.18f), 0.053f, 0.05f, 12);
			k.Set(glove, 0.85f).Limb(wrist, hand, 0.038f, 0.042f, 10).Ball(hand, new Vector3(0.048f, 0.042f, 0.055f));
		}
		return new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Mesh = k.Build(new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.6f }) };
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
		float spread = Mathf.Lerp(0.011f, 0.002f, aim) + Kick * 0.15f; Basis b = cam.GlobalBasis;
		Vector3 from = cam.GlobalPosition, dir = (-b.Z + b.X * (GD.Randf() - 0.5f) * 2 * spread + b.Y * (GD.Randf() - 0.5f) * 2 * spread).Normalized();
		float reach = land.Cast(from, dir, 220f); var hit = Battle.Trace(from, dir, ref reach);
		if (hit != null) { Battle.Hurt(hit, 24f); HitMark = 0.12f; }
		Battle.Shots.Add(new Shot(gun.ToGlobal(new Vector3(0, 0.04f, -0.75f)), from + dir * reach, true));
		Kick += 0.011f; flash.LightEnergy = 6f;
	}
}
