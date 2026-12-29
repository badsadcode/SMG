using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

public enum Work { Trench, Sandbags, Barrier, Turret, Mortar }

/// <summary>What can be built. Long is how much of a line one piece covers.</summary>
public sealed record Plan(string Name, string What, int Cost, float Long, float Hp)
{
    public static readonly Plan[] All =
    {
        new("Trench", "Dug into the ground. Whoever stands in it takes half the damage. Cannot be destroyed", 15, 5f, 1),
        new("Sandbags", "Troopers behind them kneel and take half the damage. Bugs have to chew through", 10, 3.2f, 320),
        new("Barrier", "Stops bugs and globs. Troopers walk and shoot through. Mends itself", 35, 6f, 800),
        new("Turret", "Shoots on its own. With a trooper at it: further and much faster", 80, 4f, 380),
        new("Mortar", "Needs a trooper to serve it. Shells crowds up to 75 m away, never close to your own", 90, 4f, 260),
    };
    public static Plan Of(Work w) => All[(int)w];
}

public sealed class Site
{
    public Work Kind; public Vector3 Pos; public float Yaw, Hp, Built, Hurt, Quiet, Cooldown, Think, Aim, Tilt, Fired = 9; public Unit? Target; public readonly List<Stone> Stones = new(); public readonly List<Cover> Covers = new();
    public bool Manned { get { foreach (var c in Covers) if (c.Crew && c.Manned) return true; return false; } }
    public Plan Plan => Plan.Of(Kind);
    public bool Done => Built >= 1; public bool Alive => Hp > 0;
    public Basis Turn => new(Vector3.Up, Yaw);
    /// <summary>Where a point is, seen from here: x along the piece, z across it.</summary>
    public Vector3 Local(Vector3 p) => Turn.Inverse() * (p - Pos);
}

/// <summary>Salvage and everything built with it.</summary>
public sealed class Works
{
    public const float BuildReach = 32f; const float BuildTime = 3f, TurretRange = 38f, MannedRange = 47f, MortarNear = 20f, MortarFar = 75f, MortarEvery = 4.5f;
    /// <summary>How far from the place it was sent to a trooper goes for cover, or to serve a gun. An order always comes first.</summary>
    const float ToCover = 8f, ToGun = 13f;
    public readonly List<Site> Sites = new(); public readonly List<Site> Lost = new();
    /// <summary>Crates among the ruins, for whoever gets there first. Found: picked up since the last look.</summary>
    public readonly List<Vector3> Crates = new(); public readonly List<Vector3> Found = new();
    public int Salvage = 100; public const int CrateWorth = 40;
    readonly Battle battle; Terrain Ground => battle.Ground; float look;

    public Works(Battle b) { battle = b; Crates.AddRange(b.Ground.Ruins.Crates); }

    public void Earn(Kind dead) => Salvage += dead switch { Kind.Skitter => 1, Kind.Moth => 2, Kind.Slinger => 3, Kind.Scorcher => 4, Kind.Brute => 8, Kind.Nest => 60, _ => 0 };

    /// <summary>Why it cannot go here, or null if it can.</summary>
    public string? Problem(Work w, Vector3 at, float yaw)
    {
        if (Salvage < Plan.Of(w).Cost) return "Not enough salvage";
        if (MathF.Abs(at.X) > Terrain.Playable - 5 || MathF.Abs(at.Z) > Terrain.Playable - 5) return "Off the battlefield";
        foreach (var z in battle.Drops.Zones) if (Battle.Flat(z.Pos - at).Length() < Zone.Radius - 1) return "The dropship lands here";
        bool near = false; foreach (var u in battle.Units) { if (!u.Alive) continue; if (!u.Bug && Battle.Flat(u.Pos - at).Length() < BuildReach) near = true; if (u.Kind == Kind.Nest && Battle.Flat(u.Pos - at).Length() < 22) return "Too close to a nest"; }
        if (!near) return "No trooper near enough to build";
        Vector3 along = new Basis(Vector3.Up, yaw).X; float half = Plan.Of(w).Long / 2;
        foreach (float t in w is Work.Turret or Work.Mortar ? new[] { 0f } : new[] { -0.8f, 0f, 0.8f }) { Vector3 p = at + along * half * t; foreach (var s in Ground.Near(p)) if (s.Owner == null && Battle.Flat(s.Pos - p).Length() < s.Radius + 0.7f) return "Rock in the way"; }
        foreach (var s in Sites) if (s.Alive && Battle.Flat(s.Pos - at).Length() < MathF.Min(s.Plan.Long, Plan.Of(w).Long) * 0.7f && (s.Kind == w || s.Kind != Work.Trench && w != Work.Trench)) return "Something stands here";
        return null;
    }

    public bool Build(Work w, Vector3 at, float yaw)
    {
        if (Problem(w, at, yaw) != null) return false;
        Salvage -= Plan.Of(w).Cost; Sites.Add(new Site { Kind = w, Pos = Ground.Snap(at), Yaw = yaw, Aim = yaw, Hp = Plan.Of(w).Hp }); return true;
    }

    /// <summary>A line from a to b as pieces side by side, with their fronts towards the nearest nest.</summary>
    public List<(Vector3 At, float Yaw)> Line(Work w, Vector3 a, Vector3 b)
    {
        var list = new List<(Vector3, float)>(); Vector3 enemy = Vector3.Forward; float near = float.MaxValue; foreach (var u in battle.Units) if (u.Kind == Kind.Nest && u.Alive && u.Pos.DistanceTo(a) is var d && d < near) { near = d; enemy = Battle.Flat(u.Pos - a).Normalized(); }
        Vector3 way = Battle.Flat(b - a); float length = way.Length(), piece = Plan.Of(w).Long; bool line = length > 1.5f; way = line ? way / length : new Vector3(enemy.Z, 0, -enemy.X); float yaw = MathF.Atan2(-way.Z, way.X); if (new Basis(Vector3.Up, yaw).Z.Dot(enemy) < 0) yaw += Mathf.Pi;
        int n = line ? Math.Max(1, (int)MathF.Round(length / piece)) : 1; for (int i = 0; i < n; i++) list.Add((Ground.Snap(a + way * piece * (line ? i + 0.5f : 0)), yaw)); return list;
    }

    public void Step(float dt)
    {
        for (int i = Sites.Count - 1; i >= 0; i--)
        {
            var s = Sites[i]; s.Hurt = MathF.Max(0, s.Hurt - dt * 4); s.Quiet += dt; s.Fired += dt;
            if (!s.Alive) { Raze(s); Sites.RemoveAt(i); Lost.Add(s); if (s.Kind is Work.Turret or Work.Mortar) battle.Explode(s.Pos, 3.2f, 40); continue; }
            if (!s.Done) { s.Built = MathF.Min(1, s.Built + dt / BuildTime); if (s.Done) Finish(s); continue; }
            if (s.Kind == Work.Barrier && s.Quiet > 4) s.Hp = MathF.Min(s.Plan.Hp, s.Hp + 25 * dt);
            if (s.Kind == Work.Turret) Shoot(s, dt); else if (s.Kind == Work.Mortar) Shell(s, dt);
        }
        if ((look -= dt) > 0) return;
        look = 0.25f;
        foreach (var u in battle.Units)
        {
            if (u.Bug || !u.Alive) continue;
            u.Trenched = Ground.InTrench(u.Pos); u.Kneel = false; if (!u.Trenched && u.Moving < 0.2f) foreach (var s in Ground.Near(u.Pos)) if (s.Owner is { Kind: Work.Sandbags } wall && wall.Local(u.Pos) is var p && MathF.Abs(p.X) < wall.Plan.Long * 0.6f && MathF.Abs(p.Z) < 2f) { u.Kneel = true; break; }
            for (int i = Crates.Count - 1; i >= 0; i--) if (Battle.Flat(Crates[i] - u.Pos).Length() < 2.6f) Collect(Crates[i]);
        }
    }

    public void Collect(Vector3 crate) { if (Crates.Remove(crate)) { Found.Add(crate); Salvage += CrateWorth; } }

    void Finish(Site s)
    {
        void Post(float x, float r, float tall, bool field = false) { Vector3 p = Ground.Snap(s.Pos + s.Turn.X * x); var k = new Stone(p, r, p.Y + tall, true, s, field); s.Stones.Add(k); Ground.Add(k); }
        switch (s.Kind)
        {
            case Work.Trench: Ground.Trench(s.Pos, s.Yaw, s.Plan.Long); foreach (float x in new[] { -1.8f, -0.6f, 0.6f, 1.8f }) s.Covers.Add(new Cover { Site = s, Spot = s.Pos + s.Turn.X * x }); break;
            case Work.Sandbags: for (float x = -1.35f; x <= 1.36f; x += 0.45f) Post(x, 0.42f, 0.9f); foreach (float x in new[] { -1.05f, 0f, 1.05f }) s.Covers.Add(new Cover { Site = s, Spot = s.Pos + s.Turn.X * x - s.Turn.Z * 1.15f }); break;
            case Work.Barrier: for (float x = -2.8f; x <= 2.81f; x += 0.56f) Post(x, 0.42f, 2.6f, true); break;
            case Work.Turret: Post(0, 0.62f, 1.6f); s.Covers.Add(new Cover { Site = s, Spot = s.Pos - s.Turn.Z * 1.5f, Crew = true }); break;
            case Work.Mortar: Post(0, 0.55f, 1.3f); s.Covers.Add(new Cover { Site = s, Spot = s.Pos - s.Turn.Z * 1.35f, Crew = true }); break;
        }
    }
    /// <summary>Whoever guards a place near a free gun or free cover goes there: guns first. Nobody with an order still to carry out, and nobody told to stand fast.</summary>
    public void TakeCover() { Fill(true, ToGun); Fill(false, ToCover); }
    void Fill(bool crew, float reach)
    {
        foreach (var s in Sites) foreach (var c in s.Covers)
        {
            if (c.Crew != crew || c.Who is { Alive: true } w && w.Cover == c) continue;
            Unit? best = null; float near = reach; foreach (var u in battle.Units) if (!u.Bug && u.Alive && u.Order == Order.Guard && u.Guide == null && (u.Cover == null || crew && !u.Cover.Crew) && !u.Possessed && !u.Panic && u.Role != Role.Medic && Battle.Flat(u.Post - c.Spot).Length() is var d && d < near) { near = d; best = u; }
            c.Who = best; if (best != null) { best.Leave(); c.Who = best; best.Cover = c; }
        }
    }

    void Raze(Site s) { foreach (var c in s.Covers) c.Who?.Leave(); s.Covers.Clear(); foreach (var k in s.Stones) Ground.Remove(k); s.Stones.Clear(); }

    public void Hurt(Site s, float amount) { if (!s.Alive || s.Kind == Work.Trench) return; s.Hp -= amount; s.Hurt = 1; s.Quiet = 0; }

    void Shoot(Site s, float dt)
    {
        s.Cooldown -= dt; s.Think -= dt; bool manned = s.Manned; Vector3 eye = s.Pos + Vector3.Up * 1.3f; if (s.Target is { Alive: false }) s.Target = null;
        if (s.Think <= 0) { s.Think = 0.25f; s.Target = battle.Nearest(s.Pos, eye, manned ? MannedRange : TurretRange, true); }
        if (s.Target is not { } t) { s.Tilt = Mathf.MoveToward(s.Tilt, 0, dt); return; }
        Vector3 to = t.Middle - eye; float want = MathF.Atan2(to.X, to.Z), turn = Mathf.AngleDifference(s.Aim, want); s.Aim += Math.Clamp(turn, -dt * 4.5f, dt * 4.5f); s.Tilt = Mathf.MoveToward(s.Tilt, MathF.Atan2(to.Y, Battle.Flat(to).Length()), dt * 3);
        if (s.Cooldown > 0 || MathF.Abs(turn) > 0.12f) return;
        s.Cooldown = manned ? 0.07f : 0.12f; s.Fired = 0; battle.Shots.Add(new Shot(eye + to.Normalized() * 0.9f, t.Middle, false)); battle.Hurt(t, 4.5f, to);
    }

    /// <summary>A crewed mortar looks for the thickest crowd that somebody can see. A nest will do if there is no crowd.</summary>
    void Shell(Site s, float dt)
    {
        s.Cooldown -= dt; s.Think -= dt; s.Tilt = 0; if (!s.Manned) return;
        if (s.Think <= 0 && s.Cooldown < 1)
        {
            s.Think = 0.5f; s.Target = null; int most = 2; Unit? nest = null; int step = Math.Max(1, battle.Bugs / 60), k = 0;
            foreach (var u in battle.Units)
            {
                if (!u.Bug || !u.Alive || u.Kind == Kind.Moth || u.Kind != Kind.Nest && k++ % step != 0 || Battle.Flat(u.Pos - s.Pos).Length() is var d && (d < MortarNear || d > MortarFar) || !battle.Spotted(u.Pos)) continue;
                if (u.Kind == Kind.Nest) { nest ??= u; continue; }
                int many = battle.Company(u.Pos, 6) + (u.Kind == Kind.Brute ? 3 : 0); if (many > most) { most = many; s.Target = u; }
            }
            s.Target ??= nest;
        }
        if (s.Target is not { Alive: true } t) return;
        Vector3 way = Battle.Flat(t.Pos - s.Pos); float time = 1.7f + way.Length() / 45, turn = Mathf.AngleDifference(s.Aim, MathF.Atan2(way.X, way.Z)); s.Aim += Math.Clamp(turn, -dt * 1.8f, dt * 1.8f); if (s.Cooldown > 0 || MathF.Abs(turn) > 0.06f) return;
        Vector3 at = battle.Ground.Snap(t.Pos + new Vector3(MathF.Sin(t.Yaw), 0, MathF.Cos(t.Yaw)) * MathF.Min(1, t.Moving) * t.Speed * time * 0.8f); if (battle.Friends(at, 9)) { s.Target = null; return; }
        Vector3 from = s.Pos + new Vector3(MathF.Sin(s.Aim) * 0.8f, 1.75f, MathF.Cos(s.Aim) * 0.8f); s.Cooldown = MortarEvery; s.Fired = 0;
        battle.Shells.Add(new SMG.Shell { Pos = from, Speed = (at - from) / time + Vector3.Up * 7f * time, Size = 6f, Damage = 190f });
    }

    /// <summary>The thing a bug on its way to `to` is stuck at.</summary>
    public Site? Blocking(Unit bug, Vector3 to)
    {
        foreach (var k in Ground.Near(bug.Pos)) if (k.Owner is { Alive: true } s && Battle.Flat(k.Pos - bug.Pos) is var off && off.Length() < bug.Radius + k.Radius + 0.35f && off.Dot(to) > 0.35f * off.Length() * to.Length()) return s;
        return null;
    }

    /// <summary>Does a glob hit a barrier here?</summary>
    public Site? Shield(Vector3 p) { foreach (var s in Sites) if (s is { Kind: Work.Barrier, Done: true, Alive: true } && s.Local(p) is var l && MathF.Abs(l.Z) < 0.8f && MathF.Abs(l.X) < s.Plan.Long / 2 + 0.2f && l.Y < 3.2f) return s; return null; }
}
