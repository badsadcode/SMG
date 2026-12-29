using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

public enum Call { Troops, Supplies, Overdrive }

/// <summary>A place where the dropship can land, once enough troopers have held it without bugs for a moment.</summary>
public sealed class Zone
{
    public const float Radius = 11f; public const int Needed = 4;
    public string Name = ""; public Vector3 Pos; public float Hold; public bool Ours; public int Men, Bugs;
    public bool Contested => Men > 0 && Bugs > 0;
}

/// <summary>One dropship for the whole battle, so every call is a choice. It flies in, waits above a zone under attack, lands, unloads and leaves.</summary>
public sealed class Dropship
{
    public enum Leg { Called, Coming, Hover, Down, Landed, Up, Away }
    public Leg Now; public Zone To = null!; public Call Load; public Vector3 Pos, Speed; public float Yaw = Mathf.Pi, Aim, Age, Ramp, Fired = 9; public int Out; public bool Empty;
    /// <summary>Leaning into the flight: x = nose down, y = to the side. In radians.</summary>
    public Vector2 Lean; internal float Next, Shoot; internal readonly List<Stone> Stones = new(); internal readonly List<Vector3> Places = new();
    public Vector3 Ahead => new Basis(Vector3.Up, Yaw).Z;
}

/// <summary>Drop zones, the dropship and what it brings.</summary>
public sealed class Drops
{
    public const float Every = 65f, BoostTime = 45f; public const int Squad = 20, MostTroopers = 200, Boxes = 4;
    public static readonly (string Name, string What)[] Calls = { ("Troops", "Twenty fresh troopers"), ("Supplies", "Four crates of salvage, and everybody near gets patched up"), ("Overdrive", "Everybody fires much faster and fears nothing for 45 seconds") };
    public readonly List<Zone> Zones = new(); public Dropship? Ship; public float Ready;
    /// <summary>For the screen: what happened, and who just walked down the ramp. Whoever reads them clears them.</summary>
    public readonly List<string> News = new(); public readonly List<Unit> Recruits = new();
    readonly Battle battle; Terrain Ground => battle.Ground; float look; readonly List<(Vector3 At, float Till)> boxes = new();

    public Drops(Battle b)
    {
        battle = b; foreach (var (name, x, z) in new[] { ("Alpha", 66f, 62f), ("Bravo", -22f, 2f), ("Charlie", 96f, -14f) }) Zones.Add(new Zone { Name = name, Pos = Flattest(new Vector3(x, 0, z)) });
    }

    /// <summary>The most level spot near here without rocks on it.</summary>
    Vector3 Flattest(Vector3 near)
    {
        Vector3 best = near; float least = float.MaxValue;
        for (float x = -18; x <= 18; x += 2) for (float z = -18; z <= 18; z += 2)
        {
            Vector3 p = near + new Vector3(x, 0, z); float low = float.MaxValue, high = float.MinValue; for (int i = 0; i < 24; i++) { float a = i * 2.4f, d = 9f * MathF.Sqrt(i / 23f), h = Ground.Height(p.X + MathF.Sin(a) * d, p.Z + MathF.Cos(a) * d); low = MathF.Min(low, h); high = MathF.Max(high, h); }
            float bad = high - low + new Vector2(x, z).Length() * 0.02f; foreach (var s in Ground.Stones) { float gap = Battle.Flat(s.Pos - p).Length() - s.Radius; if (gap < 9.5f) bad += (9.5f - gap) * 0.6f; } if (bad < least) { least = bad; best = p; }
        }
        // whatever still lies about there is cleared away in thought: the ship lands on its own patch
        return Ground.Snap(best);
    }

    /// <summary>Why nothing can be called to this zone, or null.</summary>
    public string? Problem(Zone z, Call what) => !z.Ours ? $"{z.Name} is not secured: hold it with {Zone.Needed} troopers" : Ship != null ? "The dropship is busy" : Ready > 0 ? $"The dropship is back in {MathF.Ceiling(Ready):0} s" : what == Call.Troops && battle.Troopers >= MostTroopers ? "The army is at full strength" : null;

    public bool Request(Zone z, Call what)
    {
        if (Problem(z, what) != null) return false;
        Ship = new Dropship { To = z, Load = what, Pos = new Vector3(z.Pos.X * 0.5f, 62, 330) }; News.Add($"Dropship on its way to {z.Name}: hold the zone");
        foreach (var u in battle.Units) if (u.Bug && u.Alive && u.Kind != Kind.Nest && Battle.Flat(u.Pos - z.Pos).Length() < 60) u.Roused = true; // they hear it too
        return true;
    }

    public void Step(float dt)
    {
        if (Ship == null) Ready = MathF.Max(0, Ready - dt);
        if ((look -= dt) <= 0)
        {
            look = 0.2f; foreach (var z in Zones) z.Men = z.Bugs = 0;
            foreach (var u in battle.Units) if (u.Alive && u.Kind != Kind.Nest) foreach (var z in Zones) if (Battle.Flat(u.Pos - z.Pos).LengthSquared() < Zone.Radius * Zone.Radius) { if (u.Bug) z.Bugs++; else z.Men++; }
        }
        foreach (var z in Zones)
        {
            if (z.Men >= Zone.Needed && z.Bugs == 0) z.Hold = MathF.Min(1, z.Hold + dt / 6); else if (z.Bugs > 0 && z.Men == 0) z.Hold = MathF.Max(0, z.Hold - dt / 8);
            if (!z.Ours && z.Hold >= 1) { z.Ours = true; News.Add($"Drop zone {z.Name} secured: {Keys.Name(Act.Dropship)} calls the dropship"); } else if (z.Ours && z.Hold <= 0) { z.Ours = false; News.Add($"Drop zone {z.Name} lost"); }
        }
        if (Ship is { } s) Fly(s, dt);
        // whoever holds the zone fetches the crates
        for (int i = boxes.Count - 1; i >= 0; i--) if (boxes[i].Till < battle.Time) { battle.Works.Collect(boxes[i].At); boxes.RemoveAt(i); }
    }

    void Fly(Dropship s, float dt)
    {
        s.Age += dt; s.Fired += dt; Vector3 pad = Ground.Snap(s.To.Pos); float home = Mathf.Pi; void Go(Dropship.Leg l) { s.Now = l; s.Age = 0; }
        float up = s.Pos.Y - pad.Y; bool safe = s.To.Ours && (s.To.Bugs == 0 || s.To.Men > s.To.Bugs);
        switch (s.Now)
        {
            case Dropship.Leg.Called: if (s.Age > 5) Go(Dropship.Leg.Coming); break;
            case Dropship.Leg.Coming: Steer(s, pad + Vector3.Up * 20, 46, 13, dt); Turn(s, Battle.Flat(s.Speed).Length() > 14 ? MathF.Atan2(s.Speed.X, s.Speed.Z) : home, dt); if (Battle.Flat(s.Pos - pad).Length() < 1.5f && s.Speed.Length() < 3) Go(Dropship.Leg.Hover); break;
            case Dropship.Leg.Hover:
                Steer(s, pad + Vector3.Up * 20, 8, 6, dt); Turn(s, home, dt); if (safe) { Go(Dropship.Leg.Down); break; }
                if (s.Age > 16) { News.Add($"{s.To.Name} is too hot: the dropship turns back"); s.Empty = true; Go(Dropship.Leg.Away); } break;
            case Dropship.Leg.Down:
                Steer(s, pad, Mathf.Clamp(up * 0.9f, 1.4f, 9), 9, dt); Turn(s, home, dt); s.Pos.X = Mathf.Lerp(s.Pos.X, pad.X, 1 - MathF.Exp(-dt * 2)); s.Pos.Z = Mathf.Lerp(s.Pos.Z, pad.Z, 1 - MathF.Exp(-dt * 2)); if (up < 5) Clear(s, dt);
                if (up < 0.12f) { s.Pos = pad; s.Speed = Vector3.Zero; foreach (var u in battle.Units) if (u.Bug && u.Alive && u.Kind != Kind.Nest && Under(s, u) < 1) battle.Hurt(u, 500); foreach (float z in new[] { -3.4f, 0f, 3.4f }) { Vector3 p = pad + s.Ahead * z; var k = new Stone(p, 1.7f, p.Y + 3.4f); s.Stones.Add(k); Ground.Add(k); } Prepare(s); Go(Dropship.Leg.Landed); } break;
            case Dropship.Leg.Landed:
                bool empty = s.Out >= s.Places.Count; s.Ramp = Mathf.MoveToward(s.Ramp, empty && s.Age > 2.2f ? 0 : 1, dt / 1.3f); s.Lean = s.Lean.Lerp(Vector2.Zero, 1 - MathF.Exp(-dt * 4));
                if (s.Ramp >= 1 && !empty && (s.Next -= dt) <= 0) Unload(s); if (empty && s.Ramp <= 0) { foreach (var k in s.Stones) Ground.Remove(k); s.Stones.Clear(); Go(Dropship.Leg.Up); } break;
            case Dropship.Leg.Up: Steer(s, pad + Vector3.Up * 34, 13, 8, dt); if (up > 16) Turn(s, 0, dt); if (up > 26) Go(Dropship.Leg.Away); break;
            case Dropship.Leg.Away: Steer(s, new Vector3(pad.X * 0.6f, 75, 400), 55, 12, dt); Turn(s, MathF.Atan2(s.Speed.X, s.Speed.Z), dt); if (s.Pos.Z > 300) { Ready = s.Empty ? 15 : Every; Ship = null; } break;
        }
        // the gun under the nose
        if (s.Now is Dropship.Leg.Called or Dropship.Leg.Away || up > 32 || (s.Shoot -= dt) > 0) return;
        Vector3 gun = s.Pos + s.Ahead * 5 + Vector3.Up * 0.6f; if (battle.Nearest(Battle.Flat(s.Pos), gun, 36, true) is not { } prey) { s.Shoot = 0.3f; return; }
        Vector3 to = prey.Middle - gun; s.Aim = Mathf.Clamp(Mathf.AngleDifference(s.Yaw, MathF.Atan2(to.X, to.Z)), -1.6f, 1.6f); if (MathF.Abs(Mathf.AngleDifference(s.Yaw + s.Aim, MathF.Atan2(to.X, to.Z))) > 0.1f) { s.Shoot = 0.2f; return; }
        s.Shoot = 0.09f; s.Fired = 0; battle.Shots.Add(new Shot(gun + to.Normalized(), prey.Middle, false)); battle.Hurt(prey, 9, to);
    }

    /// <summary>Speeds up and brakes like something heavy, and leans the way it is pushed.</summary>
    static void Steer(Dropship s, Vector3 goal, float most, float push, float dt)
    {
        Vector3 to = goal - s.Pos; float d = to.Length(); Vector3 want = d < 0.01f ? Vector3.Zero : to / d * MathF.Min(most, MathF.Sqrt(2 * push * 0.55f * d)), change = (want - s.Speed).LimitLength(push * dt); s.Speed += change; s.Pos += s.Speed * dt;
        Vector3 force = dt > 0 ? change / dt : Vector3.Zero; var side = new Basis(Vector3.Up, s.Yaw).X; s.Lean = s.Lean.Lerp(new Vector2(Mathf.Clamp(force.Dot(s.Ahead) * 0.02f + s.Speed.Dot(s.Ahead) * 0.002f, -0.3f, 0.35f), Mathf.Clamp(force.Dot(side) * 0.025f, -0.3f, 0.3f)), 1 - MathF.Exp(-dt * 2.5f));
    }
    static void Turn(Dropship s, float to, float dt) { float off = Mathf.AngleDifference(s.Yaw, to); s.Yaw += Mathf.Clamp(off * 1.6f, -1.1f, 1.1f) * dt; }

    /// <summary>Below 1: under the hull. Wide 3, long 7.5.</summary>
    static float Under(Dropship s, Unit u) { Vector3 p = new Basis(Vector3.Up, s.Yaw).Inverse() * Battle.Flat(u.Pos - s.Pos); return new Vector2(p.X / 3f, p.Z / 7.5f).Length(); }
    /// <summary>Everybody makes room.</summary>
    void Clear(Dropship s, float dt) { foreach (var u in battle.Units) if (u.Alive && u.Kind != Kind.Nest && Under(s, u) < 1.15f) { var turn = new Basis(Vector3.Up, s.Yaw); float x = (turn.Inverse() * (u.Pos - s.Pos)).X; battle.Move(u, turn.X * (x < 0 ? -7 : 7), dt); } }

    void Prepare(Dropship s)
    {
        s.Next = 0; s.Out = 0; s.Places.Clear(); Vector3 back = -s.Ahead, side = new Basis(Vector3.Up, s.Yaw).X;
        int n = s.Load == Call.Troops ? Math.Clamp(MostTroopers + 20 - battle.Troopers, 0, Squad) : s.Load == Call.Supplies ? Boxes : 1;
        for (int i = 0; i < n; i++) s.Places.Add(s.Load == Call.Troops ? s.Pos + back * (16 + i / 7 * 2.6f) + side * (i % 7 - 3) * 2.4f : Ground.Snap(s.Pos + back * (10 + i / 2 * 2.4f) + side * (i % 2 - 0.5f) * 4));
    }

    void Unload(Dropship s)
    {
        Vector3 place = s.Places[s.Out], ramp = s.Pos - s.Ahead * 8.2f;
        switch (s.Load)
        {
            case Call.Troops: Recruits.Add(battle.Enlist(ramp, s.Yaw + Mathf.Pi, s.Out, place)); s.Next = 0.34f; if (s.Out == s.Places.Count - 1) News.Add("Fresh troopers have landed"); break;
            case Call.Supplies: battle.Works.Crates.Add(place); boxes.Add((place, battle.Time + 5)); s.Next = 0.5f; if (s.Out == 0) { News.Add("Supplies have landed"); foreach (var u in battle.Units) if (!u.Bug && u.Alive && Battle.Flat(u.Pos - s.Pos).Length() < 26) { u.Hp = u.MaxHp; u.Alight = 0; } } break;
            case Call.Overdrive: battle.Boost = BoostTime; News.Add("Overdrive!"); break;
        }
        s.Out++;
    }
}

public sealed partial class Battle
{
    public Drops Drops = null!;
    /// <summary>Seconds of Overdrive left.</summary>
    public float Boost; public float Haste => Boost > 0 ? 1.6f : 1;

    /// <summary>A trooper who walks down a ramp and to his place.</summary>
    public Unit Enlist(Vector3 at, float yaw, int n, Vector3 place) { var u = Add(Kind.Trooper, at, yaw, Part(n)); u.Squad = -1; u.Order = Order.Run; u.Goal = u.Post = Paths.Free(place); u.Facing = Mathf.Pi; u.Think = 0; return u; }
    /// <summary>Who is who in ten: five rifles, a gunner, a marksman, a grenadier, a flamer and a medic.</summary>
    static Role Part(int n) => (n % 10) switch { 3 => Role.Flamer, 2 => Role.Gunner, 5 => Role.Marksman, 7 => Role.Medic, 9 => Role.Grenadier, _ => Role.Rifle };
}
