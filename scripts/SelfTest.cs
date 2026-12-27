using System;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>`-- --test`: fights whole battles without drawing them, and checks the rules hold.</summary>
public static class SelfTest
{
    public static bool Failed;
    static void Check(string what, bool ok) { GD.Print((ok ? "ok      " : "FAILED  ") + what); Failed |= !ok; }

    /// <summary>Spends what there is on a line in front of the troopers.</summary>
    static void Fortify(Battle b)
    {
        for (float x = -56; x <= 56; x += 14) { if (b.Works.Problem(Work.Turret, new(x, 0, 84), Mathf.Pi) == null) b.Works.Build(Work.Turret, new(x, 0, 84), Mathf.Pi); foreach (var (at, yaw) in b.Works.Line(Work.Sandbags, new(x - 6, 0, 85), new(x + 6, 0, 85))) b.Works.Build(Work.Sandbags, at, yaw); }
    }

    public static void Run(Terrain land)
    {
        foreach (string plan in new[] { "stand still", "rush the middle nest", "one nest after another, with mortars", "dig in and hold" })
        {
            land = new Terrain(7); var b = new Battle(land, 1); var clock = System.Diagnostics.Stopwatch.StartNew(); int steps = 0, most = 0; Unit? prey = null;
            while (b.Time < 600 && !b.Won && !b.Lost)
            {
                if (plan.StartsWith("dig") && steps % 150 == 0) Fortify(b);
                if (!plan.StartsWith("stand") && !plan.StartsWith("dig") && steps % 60 == 0)
                {
                    var men = b.Units.Where(u => !u.Bug && u.Alive).ToList(); var nests = b.Units.Where(u => u.Kind == Kind.Nest && u.Alive);
                    var next = plan.StartsWith("rush") ? nests.OrderBy(n => MathF.Abs(n.Pos.X)).First() : nests.OrderBy(n => n.Pos.X).First();
                    if (next != prey) { prey = next; b.Command(men, Order.Advance, next.Pos + new Vector3(0, 0, 22)); }
                }
                if (plan.StartsWith("one") && prey != null && b.Barrage <= 0 && b.Time > 15) b.Bombard(prey.Pos);
                b.Step(1 / 30f); land.Fresh.Clear(); b.Shots.Clear(); b.Blasts.Clear(); b.Splats.Clear(); b.Bleeds.Clear(); b.Fallen.Clear(); steps++; most = Math.Max(most, b.Units.Count);
            }
            GD.Print($"{plan}: {(b.Won ? "won" : b.Lost ? "lost" : "undecided")} after {b.Time:0} s, {b.Troopers} troopers left, {b.Nests} nests, {b.Kills} kills, {clock.Elapsed.TotalMilliseconds / steps:0.00} ms a step, {most} units at most");
            Check("everybody is on the map and on the ground", b.Units.All(u => float.IsFinite(u.Pos.X) && MathF.Abs(u.Pos.X) <= Terrain.Playable && MathF.Abs(u.Pos.Z) <= Terrain.Playable && MathF.Abs(u.Pos.Y - land.Height(u.Pos.X, u.Pos.Z)) < 0.01f));
        }
        land = new Terrain(7); var c = new Battle(land, 2); var squad = c.Units.Where(u => !u.Bug).Take(20).ToList(); c.Command(squad, Order.Run, new Vector3(-60, 0, 110));
        for (int i = 0; i < 900; i++) { c.Step(1 / 30f); c.Shots.Clear(); }
        int there = squad.Count(u => u.Alive && Battle.Flat(u.Pos - new Vector3(-60, 0, 110)).Length() < 16); Check($"a squad arrives where it is sent ({there} of 20)", there >= 17);
        var g = new Battle(new Terrain(7), 4); var man = g.Units.First(u => !u.Bug); g.Shells.Add(new Shell { Pos = man.Pos + Vector3.Up * 4, Speed = Vector3.Down, Size = 2.8f, Damage = 38, Glob = true }); int bugs = g.Bugs; for (int i = 0; i < 40; i++) g.Step(1 / 30f);
        Check($"a glob hurts troopers and digs no hole ({man.Hp:0} health left)", man.Hp < 100 && g.Splats.Count == 1 && g.Blasts.Count == 0); Check("Slingers hatch", g.Units.Exists(u => u.Kind == Kind.Slinger));
        var pillar = land.Ruins.Slabs.First(s => s.Size.Y > 6 && !s.Lit); Vector3 beside = Vector3.Up * (land.Height(pillar.At.X, pillar.At.Z) + 1.4f - pillar.At.Y); Check("ruins stop bullets and sight", !land.Clear(pillar.At + beside + Vector3.Right * 6, pillar.At + beside + Vector3.Left * 6) && land.RockHit(pillar.At + beside + Vector3.Right * 6, Vector3.Left, 12) < 7);
        Check($"nobody stands inside a stone ({land.Stones.Count} of them)", c.Units.Where(u => u.Alive && u.Kind != Kind.Nest && u.Kind != Kind.Brute).Count(u => land.Stones.Exists(k => Battle.Flat(k.Pos - u.Pos).Length() < k.Radius * 0.6f)) == 0);
        var h = new Battle(new Terrain(7), 5); var medic = h.Units.First(u => u.Role == Role.Medic && !u.Bug); var patient = h.Units.Where(u => !u.Bug && u != medic).OrderBy(u => u.Pos.DistanceTo(medic.Pos)).First(); h.Hurt(patient, 40); float weak = patient.Hp; for (int i = 0; i < 60; i++) h.Step(1 / 30f);
        Check($"a medic mends the wounded ({weak:0} to {patient.Hp:0})", patient.Hp > weak + 10 && patient.Hp <= patient.MaxHp); Check("a wound leaves blood", h.Bleeds.Count == 1 && !h.Bleeds[0].Last); Check("every squad has all five roles", Enum.GetValues<Role>().All(x => h.Units.Count(u => !u.Bug && u.Role == x) >= 16));
        var ground = new Terrain(7); var q = ground.Ruins; int post = q.Slabs.FindIndex(s => s.Size.Y > 6 && s.Size.X == 1.4f && !s.Lit); var pole = q.Slabs[post]; Vector3 foot = ground.Snap(pole.At), l = foot + Vector3.Up * 1.4f; bool before0 = ground.Clear(l + Vector3.Right * 5, l + Vector3.Left * 5);
        int top = q.Slabs.FindIndex(s => s.Size == new Vector3(1.8f, 0.6f, 1.8f) && Battle.Flat(s.At - pole.At).Length() < 0.1f); q.Collapse.Blast(foot, 6, 60); Check("a small blast leaves a pillar standing", !q.Collapse.Gone[post]); q.Collapse.Blast(foot, 8.5f, 330); q.Collapse.Blast(foot, 8.5f, 330);
        Check("mortars break it, and its top comes down too", q.Collapse.Gone[post] && q.Collapse.Gone[top] && !ground.Stones.Exists(k => k.Slab == post)); Check("then the view is free", !before0 && ground.Clear(l + Vector3.Right * 5, l + Vector3.Left * 5)); Check($"nothing falls by itself ({q.Collapse.Gone.Count(x => x)} of {q.Slabs.Count} fell)", q.Collapse.Gone.Count(x => x) < 25);
        var cells = Voronoi.Break(pole, foot, 14, new Random(1)); float bits = cells.Sum(k => Voronoi.Volume(k, k.SelectMany(f => f.Points).Aggregate(Vector3.Zero, (a, p) => a + p) / k.Sum(f => f.Points.Count))), full = pole.Size.X * pole.Size.Z * pole.Size.Y * (1 + pole.Taper + pole.Taper * pole.Taper) / 3; Check($"the pieces add up to the whole ({cells.Count} pieces, {bits / full * 100:0.0} %)", MathF.Abs(bits / full - 1) < 0.02f);
        var w = new Battle(new Terrain(7), 6); w.Works.Salvage = 500; int start = w.Works.Salvage; Vector3 line = new(0, 0, 80); foreach (var (at, yaw) in w.Works.Line(Work.Sandbags, line, line + Vector3.Right * 13)) w.Works.Build(Work.Sandbags, at, yaw); w.Works.Build(Work.Turret, new(-8, 0, 82), 0); w.Works.Build(Work.Trench, new(-20, 0, 80), 0); float flat = w.Ground.Height(-20, 80);
        for (int i = 0; i < 120; i++) w.Step(1 / 30f); Check($"defences cost salvage and get built ({w.Works.Sites.Count})", w.Works.Sites.Count == 6 && w.Works.Sites.All(s => s.Done) && w.Works.Salvage <= start - 135 + 30); Check($"a trench is a hole ({flat - w.Ground.Height(-20, 80):0.00} m)", flat - w.Ground.Height(-20, 80) > 0.8f && w.Ground.InTrench(new(-20, 0, 80)));
        Check("nothing gets built far from everybody, or in a nest", w.Works.Problem(Work.Turret, new(0, 0, 0), 0) != null && w.Works.Problem(Work.Turret, new(0, 0, -90), 0) != null);
        Check("nobody sees through a ridge", !land.Clear(land.Snap(new Vector3(48, 0, 62)) + Vector3.Up, land.Snap(new Vector3(48, 0, 26)) + Vector3.Up));
        var e = new Battle(land, 3); var spot = e.Units.First(u => u.Kind == Kind.Skitter && !land.Solid.Exists(s => Battle.Flat(s.Pos - u.Pos).Length() < s.Radius + 3)).Pos; int before = e.Kills; float level = land.Height(spot.X, spot.Z); Vector3 nest = e.Units.First(u => u.Kind == Kind.Nest).Pos; e.Explode(spot, 8, 300); Check($"a blast digs a crater ({level - land.Height(spot.X, spot.Z):0.00} m)", level - land.Height(spot.X, spot.Z) > 0.6f); for (int i = 0; i < 9; i++) e.Explode(nest, 14, 0); Check("but not under a nest", MathF.Abs(land.Height(nest.X, nest.Z) - nest.Y) < 0.01f); for (int i = 0; i < 30; i++) land.Dig(spot, 5, 2); Check("and never deeper than bedrock", level - land.Height(spot.X, spot.Z) < 4.6f); Check($"a blast kills what stands in it ({e.Kills - before})", e.Kills > before);
        Check("mortars fire once, then reload", e.Bombard(spot) && !e.Bombard(spot)); for (int i = 0; i < 240; i++) e.Step(1 / 30f); Check("every shell comes down", e.Shells.Count == 0);
        var bug = c.Units.First(u => u.Alive && u.Kind == Kind.Skitter); float reach = 200; Vector3 from = bug.Middle + Vector3.Up * 20;
        var hit = c.Trace(from, Vector3.Down, ref reach); Check("a player's shot finds the bug under it", hit is { Bug: true }); c.Hurt(bug, 999); Check("and enough damage kills it", !bug.Alive);
    }
}
