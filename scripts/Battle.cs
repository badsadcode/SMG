using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

public enum Kind { Trooper, Skitter, Brute, Nest, Slinger, Scorcher, Moth }
/// <summary>Guard: look after this place, with some freedom. Hold: stand exactly here.</summary>
public enum Order { Guard, Hold, Advance, Run, Attack }

public sealed class Unit
{
    public Kind Kind;
    public Vector3 Pos, Goal;
    /// <summary>Thrown by a blast: Fling is the speed, Air the height above the ground.</summary>
    public Vector3 Fling; public float Air;
    /// <summary>Moths only: how high they fly, see Moths.cs.</summary>
    public float High;
    public float Yaw, Hp, MaxHp, Radius, Speed, Cooldown, Phase, Moving, Hurt, DeadFor, Think;
    public Order Order;
    /// <summary>Troopers only: what they do, and which of AvatarLab's soldiers they look like.</summary>
    public Role Role; public int Look;
    /// <summary>Number of its squad, -1 for none.</summary>
    public int Squad = -1;
    /// <summary>Standing in a trench, or kneeling behind sandbags.</summary>
    public bool Trenched, Kneel;
    /// <summary>Seconds since the last shot, time alive, and a number from 0 to 1 that makes this one different from the rest.</summary>
    public float Fired = 9, Age, Variety, Lob = 5;
    /// <summary>For whoever draws it: the clip that is showing, and the one before.</summary>
    public string Clip = "";
    /// <summary>For whoever draws a bug: how far a hit has knocked it over and turned it and how fast that goes, where on its body the last one struck, whether the player hit it, and where its ragdoll lies.</summary>
    public Vector3 Jolt, JoltGo, Turn, TurnGo, Struck, Blow; public bool Mine; public Vector3? Lies;
    public float Row, Was, Blend;
    public Unit? Target, Threat, Patient, Prey;
    /// <summary>The way to look at the post, if the commander gave one.</summary>
    public float? Facing;
    /// <summary>Fire: damage a second it stands in now, seconds it still burns, and whether fire killed it.</summary>
    public float Heat, Alight; public bool Charred;
    /// <summary>Troopers only, see Minds.cs. Post: the place it looks after. Nerve: 0 to 1; without it, it runs.</summary>
    public Vector3 Post, Last, Broke, Away; public Battle.March? March; public Cover? Cover; public Leap? Jump; public float Jumped, Stuck, Nerve = 1, Shaken = 9; public bool Backing, Direct, Panic;
    /// <summary>Seconds a fresh order keeps it from panicking, and seconds a player nearby still lifts its spirits.</summary>
    public float Steady, Spirit; public bool Inspired => Spirit > 0;
    /// <summary>Orders from a player on foot, see Leading.cs. Guide: whom it follows, Slot: its place beside him. Ward: the place it watches. Suppress: seconds it still fires at that.</summary>
    public Unit? Guide; public Vector3 Slot; public Vector3? Ward; public float Suppress;
    public void Leave() { if (Cover != null) Cover.Who = null; Cover = null; }
    /// <summary>Selected: the commander's choice. Possessed: a player is behind its eyes. Roused: a bug that has left its nest.</summary>
    public bool Selected, Possessed, Roused;
    /// <summary>See Cocoons.cs. Taken: a trooper the bugs have got, neither dead nor of any use. Prize: whom this bug drags. Might: how often this nest, or the nest of this bug, has fed.</summary>
    public Captive? Taken, Prize; public int Might;
    public bool Alive => Hp > 0 && Taken == null;
    public bool Bug => Kind != Kind.Trooper;
    public Vector3 Middle => Pos + Vector3.Up * (Kind switch { Kind.Trooper => 1.15f, Kind.Skitter => 0.55f, Kind.Brute => 1.5f, Kind.Slinger => 2f, Kind.Scorcher => 0.9f, Kind.Moth => High, _ => 2.5f });
}

public readonly record struct Shot(Vector3 From, Vector3 To, bool Player);
/// <summary>Somebody was hit. Way: where it pushed. Last: it killed. Player: a player's bullet did it.</summary>
public readonly record struct Bleed(Vector3 At, Vector3 Way, float Much, bool Last, Unit Who, bool Player);
public readonly record struct Blast(Vector3 At, float Size);

/// <summary>A grenade or a mortar shell on its way.</summary>
public sealed class Shell { public Vector3 Pos, Speed; public float Fuse, Wait, Size, Damage; public bool Bounces, Glob, Whistled; }

/// <summary>The whole fight as plain C#. It draws nothing, so a test can run it far faster than real time.</summary>
public sealed partial class Battle
{
    public const float RifleRange = 32f, BarrageEvery = 22f, SlingRange = 38f;
    const int MaxBugs = 520, Cells = 46;
    const float CellSize = 8f, Swarm = 26f, Rest = 24f;

    public readonly Terrain Ground;
    public readonly List<Unit> Units = new();
    public readonly List<Shot> Shots = new();
    public readonly List<Unit> Fallen = new();
    public readonly List<Blast> Blasts = new();
    public readonly List<Bleed> Bleeds = new();
    public readonly List<Shell> Shells = new();
    /// <summary>Where globs came down since the last look.</summary>
    public readonly List<Vector3> Splats = new();
    public readonly Works Works;
    public float Barrage;
    public int Troopers, Bugs, Nests, Kills, Wave;
    public float Time;
    public bool Won => Nests == 0;
    public bool Lost => Troopers == 0;

    readonly List<Unit>[] grid = new List<Unit>[Cells * Cells];
    readonly Random rng;
    float spawn, wave = 20f;
    /// <summary>Seconds left until the next wave, or 0 while one is on. In between the nests hardly hatch: that is the time to push.</summary>
    public float Quiet { get; private set; } = 20f;
    public bool Swarming { get; private set; }
    /// <summary>For tests: nothing hatches.</summary>
    public bool Calm;
    public Unit Spawn(Kind kind, Vector3 at) => Add(kind, at, 0);

    public Battle(Terrain ground, int seed, int troopers = 160)
    {
        Ground = ground; rng = new Random(seed); Works = new Works(this); Paths = new Paths(ground); Drops = new Drops(this);
        for (int i = 0; i < grid.Length; i++) grid[i] = new List<Unit>();
        for (int i = 0; i < troopers; i++)
        {
            // squads of ten, two ranks each: five rifles, a gunner, a marksman, a grenadier, a flamer and a medic
            int squad = i / 10, n = i % 10, column = squad % 8, row = squad / 8;
            Add(Kind.Trooper, new Vector3((column - 3.5f) * 14f + (n % 5 - 2) * 2.1f, 0, 88f + row * 12f + n / 5 * 2.6f), Mathf.Pi, Part(n));
        }
        foreach (float x in new[] { -80f, 0f, 80f }) Ground.Solid.Add((Add(Kind.Nest, new Vector3(x, 0, -98f + MathF.Abs(x) * 0.12f), 0).Pos, 7f));
        for (int i = 0; i < 170; i++) Hatch();
        Count();
    }

    Unit Add(Kind kind, Vector3 at, float yaw, Role role = Role.Rifle)
    {
        var (hp, radius, speed) = kind switch
        {
            Kind.Trooper => (Gear.Of(role).Hp, 0.45f, Gear.Of(role).Speed), Kind.Skitter => (46f, 0.7f, 10.5f), Kind.Brute => (900f, 1.9f, 5.4f), Kind.Slinger => (150f, 0.9f, 6.2f), Kind.Scorcher => (220f, 1.1f, 6.8f), Kind.Moth => (40f, 0.8f, 9.5f), _ => (9000f, 5f, 0f),
        };
        var u = new Unit { Kind = kind, Pos = Ground.Snap(at), Yaw = yaw, Hp = hp, MaxHp = hp, Radius = radius, Speed = speed * (0.92f + rng.NextSingle() * 0.16f), Phase = rng.NextSingle() * 6f, Think = rng.NextSingle() * 0.3f };
        if (u.Bug && kind != Kind.Nest) u.Hp = u.MaxHp = hp * (1 + Wave * 0.09f); // every wave is a little tougher
        u.Role = role; u.Variety = rng.NextSingle(); u.Look = role == Role.Rifle ? rng.Next(2) : (int)role + 1; u.Goal = u.Post = u.Last = u.Pos; Units.Add(u); return u;
    }

    void Hatch(Unit? nest = null)
    {
        var nests = Units.FindAll(u => u.Kind == Kind.Nest && u.Alive);
        if (nests.Count == 0) return;
        bool alarm = nest != null; nest ??= nests[rng.Next(nests.Count)];
        float a = rng.NextSingle() * Mathf.Tau, d = 6f + rng.NextSingle() * 16f;
        var u = Add(rng.Next(48) switch { < 3 => Kind.Brute, < 6 => Kind.Slinger, < 8 => Kind.Scorcher, > 44 when Wave > 0 => Kind.Moth, _ => Kind.Skitter }, nest.Pos + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * d, a); u.Roused = Swarming || alarm; if (u.Kind == Kind.Moth) Rise(u);
        u.Might = nest.Might; u.Hp = u.MaxHp *= 1 + u.Might * 0.12f; // well fed
    }

    public void Step(float dt)
    {
        Time += dt; Barrage = MathF.Max(0, Barrage - dt);
        foreach (var c in grid) c.Clear();
        foreach (var u in Units) if (u.Alive) grid[CellOf(u.Pos)].Add(u);

        if (!Won && !Lost && !Calm)
        {
            spawn -= dt;
            if (spawn <= 0 && Bugs < MaxBugs) { spawn = (Quiet > 0 ? 1.6f : MathF.Max(0.13f, 0.27f - Wave * 0.014f)) / Math.Max(1, Nests); Hatch(); }
            wave -= dt;
            if (Quiet > 0) Quiet = MathF.Max(0, wave);
            if (wave <= 0) { if (Swarming) { Swarming = false; wave = Quiet = Rest; } else { Swarming = true; Quiet = 0; wave = Swarm; Wave++; foreach (var u in Units) if (u.Bug && u.Variety < 0.7f) u.Roused = true; } } // the rest stay to guard the nests
        }
        Plan(dt); Heed(dt);
        for (int i = 0; i < Units.Count; i++)
        {
            var u = Units[i];
            if (u.Taken != null) continue;
            if (!u.Alive) { u.DeadFor += dt; u.Hurt = MathF.Max(0, u.Hurt - dt * 4f); Tumble(u, dt); if (u.High > 0) u.High = MathF.Max(0, u.High - 9 * MathF.Min(1, u.DeadFor * 2) * dt); if (u.Kind != Kind.Nest) u.Pos = Ground.Snap(u.Pos); continue; }
            u.Cooldown -= u.Bug ? dt : dt * Haste * (u.Inspired ? Cheer : 1); u.Hurt = MathF.Max(0, u.Hurt - dt * 4f); u.Think -= dt; u.Fired += dt; u.Age += dt; u.Lob -= dt;
            if (u.Kind == Kind.Trooper && u.Role == Role.Medic) Heal(u, dt);
            if (u.Kind == Kind.Nest) { if (u.Hurt > 0 && u.Cooldown <= 0 && Bugs < MaxBugs && !Calm) { u.Cooldown = 0.17f; Hatch(u); } continue; } // a nest under fire fights back
            if (!u.Bug) Courage(u, dt);
            if (u.Jump != null) { Leaping(u, dt); Tumble(u, dt); continue; }
            Vector3 want = u.Possessed ? Vector3.Zero : u.Bug ? ThinkBug(u, dt) : ThinkTrooper(u, dt);
            if (!u.Bug && !u.Possessed && !u.Backing && Vault(u, want)) continue;
            if (u.Kind == Kind.Moth) Glide(u, want, dt); else Move(u, want, dt); Tumble(u, dt);
        }
        Feed(dt); Works.Step(dt); Drops.Step(dt); Boost = MathF.Max(0, Boost - dt); Fly(dt); Burn(dt); Crush(); Land(dt);
        if (Ground.Fresh.Count > 0) foreach (var u in Units) if (u.Kind != Kind.Nest) u.Pos = Ground.Snap(u.Pos); // a crater just opened: nobody hovers
        Units.RemoveAll(u => u.DeadFor > 40f);
        Count();
    }

    void Count()
    {
        Troopers = Bugs = Nests = 0;
        foreach (var u in Units) if (u.Alive) { if (u.Kind == Kind.Trooper) Troopers++; else if (u.Kind == Kind.Nest) Nests++; else Bugs++; }
    }

    Vector3 ThinkBug(Unit u, float dt)
    {
        if (u.Prize is { } prize) return Haul(u, prize);
        if (u.Think <= 0)
        {
            u.Think = 0.5f + rng.NextSingle() * 0.3f;
            u.Target = Nearest(u.Pos, Eye(u), 40f, false);
            if (u.Target != null) u.Roused = true;
            else if (u.Roused) u.Target = NearestTrooperAnywhere(u.Pos);
            else if (rng.Next(6) == 0) u.Goal = u.Pos + new Vector3(rng.NextSingle() - 0.5f, 0, rng.NextSingle() - 0.5f) * 9f;
        }
        if (u.Kind == Kind.Moth) return ThinkMoth(u, dt);
        if (u.Target is not { Alive: true } t)
        {
            Vector3 stroll = Flat(u.Goal - u.Pos);
            return stroll.Length() < 1f || u.Roused ? Vector3.Zero : stroll.Normalized() * u.Speed * 0.25f;
        }
        Vector3 to = Flat(t.Pos - u.Pos);
        if (u.Kind == Kind.Slinger) return Sling(u, t, to);
        if (u.Kind == Kind.Scorcher && Sear(u, t, to) is { } stay) return stay;
        if (Works.Blocking(u, to) is { } wall)
        {
            Face(u, wall.Pos - u.Pos, 0.2f); if (u.Cooldown <= 0) { u.Cooldown = u.Kind == Kind.Brute ? 1.3f : 0.85f; Works.Hurt(wall, u.Kind == Kind.Brute ? 60f : 11f); }
            return Vector3.Zero;
        }
        if (to.Length() > u.Radius + t.Radius + 0.55f) return to.Normalized() * u.Speed;
        Face(u, to, 0.3f);
        if (u.Cooldown <= 0)
        {
            u.Cooldown = u.Kind == Kind.Brute ? 1.3f : 0.85f;
            float bite = (u.Kind == Kind.Brute ? 48f : 15f) * (t.Possessed ? 0.45f : 1f) * (1 + u.Might * 0.08f); // whoever plays gets time to react
            if (!Seize(u, t, bite)) Hurt(t, bite, to);
        }
        return Vector3.Zero;
    }

    /// <summary>Keeps its distance and lobs globs at where its target stands now, so whoever moves is safe.</summary>
    Vector3 Sling(Unit u, Unit t, Vector3 to)
    {
        float d = to.Length(); if (d > SlingRange) return to.Normalized() * u.Speed;
        if (d < 11f) return -to.Normalized() * u.Speed;
        Face(u, to, 0.15f);
        if (u.Cooldown > 0) return Vector3.Zero;
        if (!Ground.Clear(u.Pos + Vector3.Up * 5f, t.Middle)) return to.Normalized() * u.Speed * 0.6f;
        u.Cooldown = 4f + rng.NextSingle(); Vector3 from = u.Pos + Vector3.Up * 3.4f, way = t.Pos - from + new Vector3(rng.NextSingle() - 0.5f, 0, rng.NextSingle() - 0.5f) * 2.4f; float time = 0.5f + d / 21f;
        Shells.Add(new Shell { Pos = from, Speed = way / time + Vector3.Up * 7f * time, Size = 2.4f, Damage = 26f, Glob = true });
        return Vector3.Zero;
    }

    void Splash(Shell s)
    {
        Splats.Add(s.Pos);
        foreach (var u in Units) if (!u.Bug && u.Alive && u.Pos.DistanceTo(s.Pos) is var d && d < s.Size) Hurt(u, s.Damage * (1 - d / s.Size * 0.6f) * (u.Possessed ? 0.6f : 1f), u.Pos - s.Pos);
    }

    /// <summary>A medic mends whoever near is worst off.</summary>
    void Heal(Unit medic, float dt)
    {
        Unit? worst = null; float share = 0.95f; int ci = Axis(medic.Pos.X), cj = Axis(medic.Pos.Z);
        for (int j = Math.Max(0, cj - 1); j <= Math.Min(Cells - 1, cj + 1); j++) for (int i = Math.Max(0, ci - 1); i <= Math.Min(Cells - 1, ci + 1); i++)
            foreach (var o in grid[j * Cells + i]) if (o.Kind == Kind.Trooper && o != medic && o.Hp / o.MaxHp < share) { share = o.Hp / o.MaxHp; worst = o; }
        medic.Patient = worst; if (worst != null && worst.Pos.DistanceSquaredTo(medic.Pos) < 80f) worst.Hp = MathF.Min(worst.MaxHp, worst.Hp + 6f * dt);
    }

    /// <summary>Does any trooper have an eye on this place? And is any of them within `reach` of it?</summary>
    public bool Spotted(Vector3 at) => Friends(at, 45);
    public bool Friends(Vector3 at, float reach) { foreach (var u in Units) if (!u.Bug && u.Alive && u.Pos.DistanceSquaredTo(at) < reach * reach) return true; return false; }
    public int Company(Vector3 at, float reach) { int n = 0; foreach (var o in grid[CellOf(at)]) if (o.Bug && o.Kind != Kind.Moth && o.Pos.DistanceTo(at) < reach) n++; return n; }

    /// <summary>Throws so that it lands there and goes off.</summary>
    void Lob(Unit u, Vector3 at)
    {
        Vector3 from = u.Pos + Vector3.Up * 1.7f, way = at - from; float time = 0.55f + way.Length() / 26f;
        Shells.Add(new Shell { Pos = from, Speed = way / time + Vector3.Up * 7f * time, Fuse = time + 0.05f, Size = 5f, Damage = 75f, Bounces = true });
    }

    public void Move(Unit u, Vector3 want, float dt)
    {
        Vector3 push = Vector3.Zero;
        int ci = Axis(u.Pos.X), cj = Axis(u.Pos.Z);
        for (int j = Math.Max(0, cj - 1); j <= Math.Min(Cells - 1, cj + 1); j++)
            for (int i = Math.Max(0, ci - 1); i <= Math.Min(Cells - 1, ci + 1); i++)
                foreach (var o in grid[j * Cells + i])
                {
                    if (o == u || (o.Kind == Kind.Moth) != (u.Kind == Kind.Moth)) continue; // one is above the other
                    Vector3 off = Flat(u.Pos - o.Pos);
                    float room = u.Radius + o.Radius, d = off.Length();
                    if (d >= room) continue;
                    float share = o.Kind == Kind.Nest ? 1f : o.Radius / room;
                    push += (d > 0.01f ? off / d : new Vector3(MathF.Sin(u.Phase), 0, MathF.Cos(u.Phase))) * (room - d) * share;
                }
        foreach (var k in Ground.Near(u.Pos))
        {
            if (k.Field && !u.Bug || u.Kind == Kind.Moth && u.Pos.Y + u.High > k.Top) continue;
            Vector3 off = Flat(u.Pos - k.Pos);
            float room = u.Radius + k.Radius, d = off.Length();
            if (d >= room || d < 0.01f) continue;
            push += off / d * (room - d) * 2f;
            want += new Vector3(-off.Z, 0, off.X) / d * want.Length() * 0.7f; // slide round it, not into it
        }
        Vector3 step = want * dt + push.LimitLength(1f) * MathF.Min(1f, dt * 9f), p = u.Pos + step;
        p.X = Math.Clamp(p.X, -Terrain.Playable, Terrain.Playable); p.Z = Math.Clamp(p.Z, -Terrain.Playable, Terrain.Playable);
        u.Pos = Ground.Snap(p);
        float speed = want.Length();
        u.Moving = Mathf.MoveToward(u.Moving, Math.Clamp(speed / u.Speed, 0, 1.3f), dt * 6f);
        u.Phase += dt * speed * (u.Kind switch { Kind.Trooper => 1.9f, Kind.Skitter => 2.6f, _ => 1.3f });
        if (speed > 0.1f && !u.Possessed && !u.Backing) Face(u, want, 0.18f);
    }

    public void Hurt(Unit u, float amount, Vector3 way = default, bool fire = false, Vector3? at = null)
    {
        if (!u.Alive) return;
        if (!fire && (u.Trenched || u.Kneel)) amount *= 0.5f;
        u.Hp -= amount; u.Hurt = MathF.Max(u.Hurt, fire ? 0.45f : 1f); u.Charred = fire && u.Hp <= 0; if (!fire) Bleeds.Add(new Bleed(at ?? (u.Bug && u.Hp > 0 && way != default ? Skin(u, u.Middle - way.Normalized() * 9, way) : u.Middle), way, MathF.Min(1, amount / 30f), u.Hp <= 0, u, at != null));
        if (u.Alive) return;
        u.Hp = 0; u.Selected = false; Fallen.Add(u);
        if (u.Bug) { Kills++; Works.Earn(u.Kind); } else { u.Leave(); u.Jump = null; Grieve(u); }
        if (u.Kind == Kind.Brute) Explode(u.Middle, 5f, 60f); // the lamps are full of something nasty
        if (u.Kind == Kind.Scorcher) { Explode(u.Middle, 3.4f, 45f); for (int i = 0; i < 4; i++) { float a = i * Mathf.Pi / 2 + u.Phase; Ignite(u.Pos + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * 1.5f, true); } } // a walking fuel tank
        if (u.Kind == Kind.Nest) for (int i = 0; i < 5; i++) Shells.Add(new Shell { Pos = u.Pos + new Vector3(rng.NextSingle() - 0.5f, 0.3f, rng.NextSingle() - 0.5f) * (i == 0 ? 0 : 9), Wait = i * 0.28f, Size = i == 0 ? 14 : 8, Damage = 120 });
    }

    /// <summary>Hurts and throws everyone near. Our own suits soak up most of it.</summary>
    public void Explode(Vector3 at, float size, float damage)
    {
        Blasts.Add(new Blast(at, size)); Ground.Dig(at, size * 0.42f, size * 0.17f); Ground.Ruins.Collapse.Blast(at, size, damage); Crush();
        foreach (var s in Works.Sites) if (s.Done && s.Pos.DistanceTo(at) < size) Works.Hurt(s, damage * 0.25f);
        foreach (var u in Units.ToArray())
        {
            Vector3 off = Flat(u.Pos - at); float d = off.Length() - u.Radius * 0.5f; if (d > size || u.DeadFor > 3f || u.High > size) continue;
            float near = 1 - Math.Max(0, d) / size;
            if (u.Kind != Kind.Nest && u.Kind != Kind.Brute) { u.Fling += (off.LengthSquared() > 0.01f ? off.Normalized() : Vector3.Right) * near * (u.Possessed ? 4f : 13f) + Vector3.Up * near * (u.Possessed ? 0 : 9f); }
            Hurt(u, damage * MathF.Sqrt(near) * (u.Bug ? 1f : 0.3f), off);
        }
    }

    readonly List<(Vector3 At, float Reach, float In, float Damage)> falling = new(); int fallen;

    /// <summary>Notes where big stones are about to land.</summary>
    void Crush()
    {
        var falls = Ground.Ruins.Collapse.Falls; if (falls.Count < fallen) fallen = 0;
        for (; fallen < falls.Count; fallen++) if (Ground.Ruins.Slabs[falls[fallen].Slab] is { Lit: false } s && s.At.Y - Ground.Height(s.At.X, s.At.Z) is var high && high > 1.5f) falling.Add((s.At, s.Size.Length() * 0.4f + 0.4f, MathF.Sqrt(high / 4.9f), MathF.Min(160, 20 * s.Size.X * s.Size.Y * s.Size.Z)));
    }

    void Land(float dt)
    {
        for (int i = falling.Count - 1; i >= 0; i--)
        {
            var f = falling[i]; f.In -= dt; falling[i] = f; if (f.In > 0) continue;
            falling.RemoveAt(i); foreach (var u in Units) if (u.Alive && u.Kind != Kind.Nest && Flat(u.Pos - f.At).Length() < f.Reach) Hurt(u, f.Damage * (u.Bug ? 1 : 0.4f), Flat(u.Pos - f.At));
        }
    }

    void Tumble(Unit u, float dt)
    {
        if (u.Fling == Vector3.Zero) return;
        u.Pos = Ground.Snap((u.Pos + Flat(u.Fling) * dt).Clamp(new Vector3(-Terrain.Playable, -99, -Terrain.Playable), new Vector3(Terrain.Playable, 99, Terrain.Playable)));
        u.Air += u.Fling.Y * dt; u.Fling.Y -= 22f * dt;
        if (u.Air > 0) return;
        u.Air = 0; u.Fling = Flat(u.Fling) * MathF.Exp(-dt * 9f); if (u.Fling.Length() < 0.2f) u.Fling = Vector3.Zero;
    }

    void Fly(float dt)
    {
        for (int i = Shells.Count - 1; i >= 0; i--)
        {
            var s = Shells[i]; if ((s.Wait -= dt) > 0) continue;
            s.Fuse -= dt; s.Speed += Vector3.Down * 14f * dt; s.Pos += s.Speed * dt; float floor = Ground.Height(s.Pos.X, s.Pos.Z) + 0.08f; bool down = s.Pos.Y <= floor;
            if (down && s.Bounces) { s.Pos.Y = floor; s.Speed = new Vector3(s.Speed.X * 0.55f, MathF.Abs(s.Speed.Y) * 0.35f, s.Speed.Z * 0.55f); }
            if (s.Glob && Works.Shield(s.Pos) is { } field) { Works.Hurt(field, 60); Splats.Add(s.Pos); Shells.RemoveAt(i); continue; }
            if (s.Bounces ? s.Fuse > 0 : !down) continue;
            Shells.RemoveAt(i); if (s.Glob) { Splash(s); continue; }
            Explode(Ground.Snap(s.Pos), s.Size, s.Damage);
        }
    }

    public void Throw(Vector3 from, Vector3 speed) => Shells.Add(new Shell { Pos = from, Speed = speed, Fuse = 1.9f, Size = 6.5f, Damage = 190f, Bounces = true });

    /// <summary>Nine mortar shells round a spot. False while the mortars reload.</summary>
    public bool Bombard(Vector3 at)
    {
        if (Barrage > 0) return false;
        Barrage = BarrageEvery;
        for (int i = 0; i < 9; i++)
        {
            float a = rng.NextSingle() * Mathf.Tau, d = i == 0 ? 0 : 3f + rng.NextSingle() * 11f; Vector3 spot = Ground.Snap(at + new Vector3(MathF.Sin(a) * d, 0, MathF.Cos(a) * d)), speed = new(6f, -46f, -16f);
            Shells.Add(new Shell { Pos = spot - speed * 1.4f + Vector3.Up * 14f, Speed = speed, Wait = 0.5f + i * 0.24f, Size = 8.5f, Damage = 330f });
        }
        return true;
    }

    /// <summary>What a ray hits first among the bugs.</summary>
    public Unit? Trace(Vector3 from, Vector3 dir, ref float reach)
    {
        Unit? best = null;
        foreach (var u in Units)
        {
            if (!u.Alive || !u.Bug) continue;
            float t = Terrain.Sphere(from, dir, u.Middle, u.Kind switch { Kind.Skitter => 0.8f, Kind.Brute => 1.9f, Kind.Slinger => 1.1f, Kind.Scorcher => 1.2f, Kind.Moth => 0.9f, _ => 4.6f }, reach);
            if (t < reach) { reach = t; best = u; }
        }
        return best;
    }

    /// <summary>Where a shot enters the body: bugs are egg-shaped for this. Trace is more generous, so one that just misses the egg takes the nearest spot.</summary>
    public static Vector3 Skin(Unit u, Vector3 from, Vector3 dir)
    {
        Vector3 size = u.Kind switch { Kind.Skitter => new(0.4f, 0.3f, 0.7f), Kind.Brute => new(1.35f, 1f, 2f), Kind.Slinger => new(0.4f, 0.5f, 0.7f), Kind.Scorcher => new(0.8f, 0.65f, 1.1f), Kind.Moth => new(0.35f, 0.3f, 0.7f), Kind.Nest => new(4.6f, 4, 4.6f), _ => Vector3.One * 0.4f };
        var turn = new Basis(Vector3.Up, u.Yaw); Vector3 a = (from - u.Middle) * turn / size, d = (dir * turn / size).Normalized(); float b = a.Dot(d), c = b * b - a.LengthSquared() + 1;
        Vector3 at = c > 0 ? a + d * (-b - MathF.Sqrt(c)) : (a - d * b).Normalized(); return u.Middle + turn * (at * size);
    }

    static Vector3 Eye(Unit u) => u.Middle + Vector3.Up * 0.35f;

    public Unit? Nearest(Vector3 at, Vector3 eye, float range, bool bugs)
    {
        Unit? best = null; float near = range;
        int reach = (int)MathF.Ceiling(range / CellSize), ci = Axis(at.X), cj = Axis(at.Z);
        for (int j = Math.Max(0, cj - reach); j <= Math.Min(Cells - 1, cj + reach); j++)
            for (int i = Math.Max(0, ci - reach); i <= Math.Min(Cells - 1, ci + reach); i++)
                foreach (var o in grid[j * Cells + i])
                {
                    if (o.Bug != bugs || !o.Alive) continue;
                    float d = at.DistanceTo(o.Pos) - (o.Kind == Kind.Nest ? o.Radius : 0);
                    if (d < near && (!bugs || Ground.Clear(eye, o.Middle))) { near = d; best = o; }
                }
        return best;
    }

    bool Sees(Unit u, Unit o) => Ground.Clear(Eye(u), o.Middle);

    Unit? NearestTrooperAnywhere(Vector3 p)
    {
        Unit? best = null; float near = float.MaxValue;
        foreach (var u in Units) if (!u.Bug && u.Alive && u.Pos.DistanceSquaredTo(p) is var d && d < near) { near = d; best = u; }
        return best;
    }

    /// <summary>Who stands where in a loose block at a spot. The sturdy ones stand in front, marksmen and medics behind. Without a facing it looks the way they came.</summary>
    public static List<(Unit Who, Vector3 At)> Formation(List<Unit> units, Vector3 at, Vector3? facing = null)
    {
        var places = new List<(Unit, Vector3)>(units.Count); if (units.Count == 0) return places;
        Vector3 centre = Vector3.Zero; foreach (var u in units) centre += u.Pos; centre /= units.Count;
        Vector3 ahead = Flat(facing ?? at - centre); ahead = ahead.Length() > (facing == null ? 1 : 0.01f) ? ahead.Normalized() : Vector3.Forward;
        Vector3 side = new(-ahead.Z, 0, ahead.X);
        int wide = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(units.Count * 2.5f)));
        var sorted = new List<Unit>(units); sorted.Sort((a, b) => a.Pos.Dot(side).CompareTo(b.Pos.Dot(side)));
        int deep = (int)MathF.Ceiling(sorted.Count / (float)wide);
        for (int i = 0; i < sorted.Count; i += deep) sorted.Sort(i, Math.Min(deep, sorted.Count - i), Comparer<Unit>.Create((a, b) => Rank(a).CompareTo(Rank(b))));
        for (int i = 0; i < sorted.Count; i++) places.Add((sorted[i], at + side * ((i / deep - (wide - 1) / 2f) * 2.4f) - ahead * (i % deep * 2.6f)));
        return places;
    }

    /// <summary>Sends units to a spot in formation. With a facing they look that way once they are there.</summary>
    public void Command(List<Unit> units, Order order, Vector3 at, Unit? target = null, Vector3? facing = null)
    {
        if (units.Count == 0) return;
        March? march = order == Order.Hold ? null : new March { Way = Paths.To(at), Left = float.MaxValue, Count = units.Count }; if (march != null) marches.Add(march);
        foreach (var (u, place) in Formation(units, at, facing))
        {
            if (u.Possessed) continue;
            u.Leave(); Forget(u); u.Order = order; u.Target = target; u.Think = 0; u.March = march; u.Direct = false; u.Stuck = 0; u.Patient = null; u.Panic = false; u.Nerve = MathF.Max(u.Nerve, 0.7f); u.Steady = 10; // an order pulls everybody together
            u.Goal = order == Order.Hold ? u.Pos : Paths.Free(place); u.Post = u.Goal; u.Facing = facing is { } way ? MathF.Atan2(way.X, way.Z) : null;
        }
    }
    static int Rank(Unit u) => u.Role switch { Role.Gunner or Role.Flamer => 0, Role.Rifle => 1, Role.Grenadier => 2, _ => 3 };

    public static Vector3 Muzzle(Unit u) => u.Pos + new Basis(Vector3.Up, u.Yaw) * new Vector3(-0.12f, u.Kneel ? 0.95f : 1.28f, 0.95f);
    public static Vector3 Flat(Vector3 v) => new(v.X, 0, v.Z);
    static void Face(Unit u, Vector3 to, float ease) => u.Yaw = Mathf.LerpAngle(u.Yaw, MathF.Atan2(to.X, to.Z), ease);
    static int Axis(float v) => Math.Clamp((int)((v + Cells * CellSize / 2) / CellSize), 0, Cells - 1);
    static int CellOf(Vector3 p) => Axis(p.Z) * Cells + Axis(p.X);
}
