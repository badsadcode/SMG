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

    /// <summary>A battle with these troopers only, and no bugs but nests far away.</summary>
    static (Battle, System.Collections.Generic.List<Unit>) Quiet(int men) { var b = new Battle(new Terrain(7), 9); b.Units.RemoveAll(u => u.Kind is not (Kind.Trooper or Kind.Nest)); var keep = b.Units.Where(u => !u.Bug).Take(men).ToList(); b.Units.RemoveAll(u => !u.Bug && !keep.Contains(u)); b.Works.Salvage = 5000; b.Calm = true; return (b, keep); }
    static void Go(Battle b, float seconds, Action? each = null) { for (int i = 0; i < seconds * 30; i++) { b.Step(1 / 30f); each?.Invoke(); } }
    static float Off(Unit u, Vector3 p) => Battle.Flat(u.Pos - p).Length();

    static void Minds()
    {
        // vaulting: a long wall of sandbags between ten men and where they are sent
        var (b, men) = Quiet(10); Vector3 m = men.Aggregate(Vector3.Zero, (a, u) => a + u.Pos) / 10; Vector3 wall = m + new Vector3(0, 0, -12);
        foreach (var (at, yaw) in b.Works.Line(Work.Sandbags, wall + Vector3.Left * 22, wall + Vector3.Right * 22)) b.Works.Build(Work.Sandbags, at, yaw); int bags = b.Works.Sites.Count; Go(b, 4); int jumps = 0; var last = men.ToDictionary(u => u, u => u.Jump); b.Command(men, Order.Run, wall + new Vector3(0, 0, -12)); float took = b.Time;
        Go(b, 12, () => { foreach (var u in men) { if (u.Jump != null && last[u] == null) jumps++; last[u] = u.Jump; } }); int across = men.Count(u => u.Pos.Z < wall.Z - 4); Check($"troopers vault a wall of {bags} sandbags ({jumps} jumps, {across} of 10 across)", jumps >= 9 && across == 10);
        Check("and nobody ends up inside the bags", men.All(u => b.Works.Sites.All(s => MathF.Abs(s.Local(u.Pos).X) > 1.6f || MathF.Abs(s.Local(u.Pos).Z) > 0.4f)));
        // cover: whoever stands near it takes it
        (b, men) = Quiet(10); foreach (var (at, yaw) in b.Works.Line(Work.Sandbags, m + new Vector3(-5, 0, -5), m + new Vector3(5, 0, -5))) b.Works.Build(Work.Sandbags, at, yaw); Go(b, 9); int down = men.Count(u => u.Kneel); Check($"guards near sandbags take cover behind them ({down})", down >= 7);
        // the way round: straight ahead is a ridge and rocks, everybody has to arrive
        (b, men) = Quiet(40); foreach (Vector3 goal in new[] { new Vector3(-34, 0, -20), new Vector3(70, 0, 60), new Vector3(-100, 0, 0) }) { b.Command(men, Order.Run, goal); Go(b, 60); int here = men.Count(u => Off(u, goal) < 14); Check($"forty men find the way to {goal.X:0}, {goal.Z:0} ({here})", here >= 39); }
        // spacing: a brute walks up, and they give ground while shooting
        (b, men) = Quiet(10); var brute = b.Spawn(Kind.Brute, m + new Vector3(0, 0, -24)); brute.Hp = brute.MaxHp = 9000; brute.Roused = true; float nearest = 99, back = 0; Go(b, 6, () => { foreach (var u in men) if (u.Alive) { nearest = MathF.Min(nearest, Off(u, brute.Pos)); if (u.Backing) back++; } });
        Check($"troopers back away from a brute while shooting ({back / 1800 * 100:0} % of the time, {brute.MaxHp - brute.Hp:0} damage)", back > 60 && brute.Hp < brute.MaxHp - 500);
        // help: a fight round the corner brings the neighbours, but not too far
        (b, men) = Quiet(20); var posts = men.ToDictionary(u => u, u => u.Post); var far = b.Spawn(Kind.Slinger, m + new Vector3(0, 0, -36)); far.Hp = far.MaxHp = 5000; float most = 0; Go(b, 8, () => most = MathF.Max(most, men.Where(u => u.Alive).Max(u => Off(u, posts[u])))); far.Hp = 0; Go(b, 14); int home = men.Count(u => u.Alive && Off(u, posts[u]) < 3);
        Check($"guards go to help, {most:0} m at most, and {home} of {men.Count(u => u.Alive)} come back", most is > 1 and < Battle.Leash + 5 && home >= men.Count(u => u.Alive) - 1);
        // an order ends a panic
        (b, men) = Quiet(20); foreach (var u in men) { u.Panic = true; u.Nerve = 0; u.Broke = u.Pos; } b.Command(men, Order.Advance, m + new Vector3(0, 0, -20)); Go(b, 7); Check($"an order ends a panic ({men.Count(u => u.Pos.Z < m.Z - 8)} of 20 go)", men.All(u => !u.Panic) && men.Count(u => u.Pos.Z < m.Z - 8) >= 19);
        // a player among them: the same fight with and without
        float With(bool led) { var (q, who) = Quiet(20); foreach (var u in who) u.Squad = 1; if (led) { who[0].Possessed = true; q.Lead(who[0]); } var big = q.Spawn(Kind.Brute, m + new Vector3(0, 0, -22)); big.Hp = big.MaxHp = 90000; big.Speed = 0.01f; Go(q, 8); if (led) { foreach (var u in who.Skip(1).Take(9)) q.Hurt(u, 999); Go(q, 1); Check($"with a player among them nobody panics, and {q.Units.Count(u => u.Alive && u.Inspired)} are inspired", q.Units.All(u => !u.Panic) && q.Units.Count(u => u.Alive && u.Inspired) == 10); } return 90000 - big.Hp; }
        float alone = With(false), led = With(true); Check($"and the squad does more damage ({alone:0} alone, {led:0} led)", led > alone * 1.1f);
        // cover and guns are their own idea; an order is not
        (b, men) = Quiet(20); foreach (var (at, yaw) in b.Works.Line(Work.Sandbags, m + new Vector3(-8, 0, -4), m + new Vector3(8, 0, -4))) b.Works.Build(Work.Sandbags, at, yaw); b.Works.Build(Work.Turret, m + new Vector3(-13, 0, 2), Mathf.Pi); b.Works.Build(Work.Mortar, m + new Vector3(13, 0, 4), Mathf.Pi); Go(b, 10);
        Check($"they man the turret and the mortar and use the sandbags ({men.Count(u => u.Kneel)} behind them)", b.Works.Sites.Where(s => s.Kind is Work.Turret or Work.Mortar).All(s => s.Manned) && men.Count(u => u.Kneel) >= 12);
        var pack = Enumerable.Range(0, 12).Select(i => b.Spawn(Kind.Skitter, m + new Vector3(i % 4 * 1.5f - 2, 0, -38 - i / 4 * 1.5f))).ToList(); foreach (var u in pack) { u.Speed = 0.01f; u.Hp = u.MaxHp = 150; } int shells = 0; Go(b, 12, () => shells = Math.Max(shells, b.Shells.Count)); Check($"the mortar shells a crowd ({pack.Count(u => !u.Alive)} of 12 dead)", shells > 0 && pack.Count(u => !u.Alive) >= 6); foreach (var u in pack) b.Hurt(u, 9999);
        var covers = men.Where(u => u.Alive).ToDictionary(u => u, u => u.Pos); b.Command(men, Order.Advance, m + new Vector3(0, 0, 25)); bool went = men.All(u => u.Cover == null); Go(b, 1.5f); int moved = covers.Count(c => Battle.Flat(c.Key.Pos - c.Value).Length() > 2); Go(b, 14); int there = men.Count(u => u.Alive && u.Pos.Z > m.Z + 14); Check($"an order takes all of them out of cover at once ({moved} of {covers.Count} on their way, {there} arrive and stay)", went && moved >= covers.Count - 1 && there == covers.Count);
        (b, men) = Quiet(20); foreach (var (at, yaw) in b.Works.Line(Work.Sandbags, m + new Vector3(-8, 0, -4), m + new Vector3(8, 0, -4))) b.Works.Build(Work.Sandbags, at, yaw); b.Command(men, Order.Hold, m); var fixed_ = men.ToDictionary(u => u, u => u.Pos); Go(b, 10); Check("whoever is told to stand fast does not go for cover", men.All(u => Off(u, fixed_[u]) < 1.2f));
        // morale: deaths all round break them; they run a way, calm down and return
        (b, men) = Quiet(30); foreach (var u in men) u.Squad = 1; foreach (var u in men.Where((_, i) => i % 5 < 2).ToList()) b.Hurt(u, 999); posts = men.ToDictionary(u => u, u => u.Post); var bug = b.Spawn(Kind.Skitter, m + new Vector3(0, 0, -5)); bug.Hp = bug.MaxHp = 90000; bug.Speed = 0.01f; Go(b, 1); int ran = men.Count(u => u.Alive && u.Panic); float flight = 0; Go(b, 6, () => flight = MathF.Max(flight, men.Where(u => u.Alive).Max(u => Off(u, posts[u])))); bug.Hp = 0; Go(b, 25); int again = men.Count(u => u.Alive && !u.Panic && Off(u, posts[u]) < 3), alive = men.Count(u => u.Alive);
        Check($"deaths all around make them panic ({ran} of {alive}), they run {flight:0} m and {again} come back", ran >= 3 && flight is > 4 and < Battle.Flight + 8 && again >= alive - 1);
    }

    static void Landings()
    {
        var (b, men) = Quiet(20); var d = b.Drops; var z = d.Zones[0]; foreach (var q in d.Zones) { float low = 99, high = -99; for (int i = 0; i < 40; i++) { Vector3 p = b.Ground.Snap(q.Pos + new Vector3(MathF.Sin(i) * (i % 5) * 1.6f, 0, MathF.Cos(i) * (i % 5) * 1.6f)); low = MathF.Min(low, p.Y); high = MathF.Max(high, p.Y); } Check($"drop zone {q.Name} at {q.Pos.X:0}, {q.Pos.Z:0} is level ({high - low:0.0} m) and free of rocks", high - low < 1.3f && !b.Ground.Stones.Exists(k => Battle.Flat(k.Pos - q.Pos).Length() < k.Radius + 5)); }
        Check("nobody calls a ship to a zone that isn't theirs", !d.Request(z, Call.Troops)); b.Command(men, Order.Run, z.Pos); float t = 0; Go(b, 60, () => { if (!z.Ours) t += 1 / 30f; }); Check($"twenty troopers secure a drop zone ({t:0} s with the walk)", z.Ours);
        int before = b.Troopers; Check("then the dropship comes, one at a time", d.Request(z, Call.Troops) && !d.Request(z, Call.Supplies)); t = 0; float touch = 0; Go(b, 60, () => { if (d.Ship != null) { t += 1 / 30f; if (d.Ship.Now < Dropship.Leg.Landed) touch = t; } }); var fresh = b.Units.Where(u => !u.Bug && !men.Contains(u)).ToList();
        Check($"it lands after {touch:0} s, brings {fresh.Count} troopers and is gone after {t:0} s", fresh.Count == 20 && b.Troopers == before + 20 && d.Ship == null && touch < 30); Check("nobody is left under it or stuck", fresh.All(u => Off(u, u.Post) < 3) && !b.Ground.Stones.Exists(k => k.Radius == 1.7f && Battle.Flat(k.Pos - z.Pos).Length() < 5));
        Go(b, Drops.Every); int money = b.Works.Salvage; b.Hurt(men[0], 30); bool sent = d.Request(z, Call.Supplies); Go(b, 60); Check($"supplies bring salvage ({b.Works.Salvage - money}) and mend the wounded", sent && b.Works.Salvage >= money + 160 && men[0].Hp >= men[0].MaxHp - 1);
        Go(b, Drops.Every); sent = d.Request(z, Call.Overdrive); bool fast = false; Go(b, 80, () => fast |= b.Boost > 0); Check("Overdrive starts, and ends", sent && fast && b.Boost == 0);
        Go(b, Drops.Every); d.Request(z, Call.Troops); b.Units.RemoveAll(u => !u.Bug && u != men[0]); men[0].Pos = b.Ground.Snap(new Vector3(0, 0, 130)); men[0].Order = Order.Hold; for (int i = 0; i < 12; i++) { var u = b.Spawn(Kind.Brute, z.Pos + new Vector3(i % 4 * 3 - 4, 0, i / 4 * 3 - 3)); u.Hp = u.MaxHp = 90000; u.Speed = 0.01f; } int n = 1; Go(b, 70); Check("it does not land among bugs, and the zone is lost", b.Troopers == n && d.Ship == null && !z.Ours);
    }

    static void Kidnaps()
    {
        // a moth takes him along, healthy as he is. Everybody else is far away.
        (Battle, Unit, Unit) Taken() { var (q, who) = Quiet(12); var man = who[0]; Vector3 far = new(0, 0, -58); man.Pos = man.Post = man.Goal = q.Ground.Snap(far); man.Cooldown = 99; var bug = q.Spawn(Kind.Moth, far + new Vector3(0, 0, 4)); bug.Hp = bug.MaxHp = 9000; bug.High = 4; bug.Roused = true; for (int i = 0; i < 90 && q.Captives.Count == 0; i++) q.Step(1 / 30f); Go(q, 1); return (q, man, bug); }
        var (b, m, thief) = Taken(); Check($"a moth carries a trooper off ({m.High:0.0} m up)", b.Captives.Count == 1 && !m.Alive && thief.Prize != null && m.High > 1); b.Hurt(thief, 99999); Go(b, 0.2f); bool falls = !m.Alive && m.High > 0; Go(b, 2); Check("shoot it down, he falls and is free", falls && m.Alive && m.High == 0 && b.Captives.Count == 0 && b.Rescued == 1);
        var (o, crew) = Quiet(1); crew[0].Hp = 5; crew[0].Cooldown = 99; var biter = o.Spawn(Kind.Skitter, crew[0].Pos + new Vector3(0, 0, 1.4f)); biter.Roused = true; Go(o, 3); Check("no other bug takes prisoners", crew[0].Hp <= 0 && o.Captives.Count == 0);
        (o, crew) = Quiet(1); o.Lead(crew[0]); crew[0].Possessed = true; var fly = o.Spawn(Kind.Moth, crew[0].Pos + new Vector3(0, 0, 4)); fly.High = 4; fly.Roused = true; Go(o, 6); Check($"a player is only nipped ({crew[0].MaxHp - crew[0].Hp:0} damage in 6 s)", o.Captives.Count == 0 && crew[0].Hp < crew[0].MaxHp && crew[0].Hp > crew[0].MaxHp - 25);
        // without the thief, or it fetches the next one
        (b, m, thief) = Taken(); float t = 0; Go(b, 40, () => { if (!b.Captives.Exists(c => c.Wrapped)) t += 1 / 30f; else b.Units.Remove(thief); }); Check($"or it wraps him up next to a nest ({t:0} s)", b.Captives.Count == 1 && b.Captives[0].Wrapped && t < 30);
        var friend = b.Units.First(u => !u.Bug && u.Alive); friend.Pos = b.Ground.Snap(m.Pos + new Vector3(1.8f, 0, 0)); friend.Order = Order.Hold; friend.Goal = friend.Pos; Go(b, 4); Check("a friend next to the cocoon cuts him out", m.Alive && b.Rescued == 1);
        (b, m, thief) = Taken(); Go(b, 12); b.Units.Remove(thief); var cocoon = b.Captives[0]; float reach = 50; Vector3 eye = cocoon.Middle + new Vector3(0, 6, 9); bool seen = b.TraceCocoon(eye, (cocoon.Middle - eye).Normalized(), ref reach) == cocoon; Go(b, Battle.Digest + 20); var nest = cocoon.Nest;
        Check("a player can aim at a cocoon", seen && cocoon.Wrapped); Check($"too late: the nest has fed (might {nest.Might}) and he is dead", b.Eaten == 1 && nest.Might == 1 && !m.Alive && b.Captives.Count == 0);
        (b, m, thief) = Taken(); Go(b, 12); b.Units.Remove(thief); b.Hurt(b.Captives[0].Nest, 99999); Go(b, 2); Check("a dead nest lets go of him", b.Captives.Count == 0 && b.Rescued == 1);
    }

    static void Leads()
    {
        // follow me, all the way round a ridge; shoot there; watch there; and it ends when the player leaves
        var (b, men) = Quiet(11); var me = men[0]; me.Possessed = true; b.Lead(me); foreach (var u in men) u.Squad = 1; Vector3 start = me.Pos; b.Give(me, Shout.Follow, start); var way = b.Paths.To(new Vector3(-34, 0, -20)); float worst = 0;
        Go(b, 40, () => { b.Move(me, Battle.Flat(way.Next(me.Pos) - me.Pos).LimitLength(1) * 5.2f, 1 / 30f); worst = MathF.Max(worst, men.Average(u => Off(u, me.Pos))); }); Check($"the squad follows the player for {Off(me, start):0} m (at most {worst:0.0} m away on average)", men.All(u => Off(u, me.Pos) < 14) && worst < 15 && Off(me, start) > 80);
        Vector3 there = me.Pos + new Vector3(0, 0, -18); int shots = b.Shots.Count; b.Give(me, Shout.Shoot, there); Go(b, 5); Check($"they shoot at an empty place ({b.Shots.Count - shots} shots)", b.Shots.Count - shots > 60); Go(b, 8); shots = b.Shots.Count; Go(b, 3); Check("and stop by themselves", b.Shots.Count == shots);
        b.Give(me, Shout.Cover, there); Go(b, 1); int looking = men.Count(u => u != me && new Basis(Vector3.Up, u.Yaw).Z.Dot(Battle.Flat(there - u.Pos).Normalized()) > 0.9f); Check($"they watch a place ({looking} of 10 look there)", looking >= 9);
        b.Give(me, Shout.Follow, there); Go(b, 1); me.Possessed = false; Go(b, 1); Check("without a player they stay where they are", men.All(u => u.Guide == null));
    }

    static void Moths()
    {
        // a wall that stops everything on legs does not stop them, and riflemen can bring them down
        var (b, men) = Quiet(10); Vector3 m = men.Aggregate(Vector3.Zero, (x, u) => x + u.Pos) / 10; foreach (var (at, yaw) in b.Works.Line(Work.Sandbags, m + new Vector3(-9, 0, -5), m + new Vector3(9, 0, -5))) b.Works.Build(Work.Sandbags, at, yaw); Go(b, 9);
        var moth = b.Spawn(Kind.Moth, m + new Vector3(0, 0, -30)); moth.Hp = moth.MaxHp = 90000; moth.Roused = true; float top = 0, last = moth.Hp, lost = 0; Go(b, 6, () => { top = MathF.Max(top, moth.High); lost += MathF.Max(0, last - moth.Hp); last = moth.Hp; });
        Check($"a moth flies over sandbags and snatches somebody ({top:0.0} m high)", b.Captives.Count == 1 && moth.Prize != null && top > 4); Check($"the others shoot at it ({lost:0} damage)", lost > 60);
        b.Hurt(moth, 999999); Go(b, 4); Check("a dead one comes down, and he is back", !moth.Alive && moth.High == 0 && b.Rescued == 1);
    }

    static void Fires()
    {
        // both sides burn the other, and never themselves
        var (b, men) = Quiet(10); Vector3 m = men.Aggregate(Vector3.Zero, (x, u) => x + u.Pos) / 10; var flamer = men.First(u => u.Role == Role.Flamer); b.Units.RemoveAll(u => !u.Bug && u != flamer); var bug = b.Spawn(Kind.Brute, flamer.Pos + new Vector3(0, 0, -9)); bug.Speed = 0.01f; float alight = 0; Go(b, 4, () => alight = MathF.Max(alight, bug.Alight));
        Check($"a flamer sets a brute alight ({bug.MaxHp - bug.Hp:0} damage in 4 s, {b.Blazes.Count} fires on the ground)", alight > 1 && bug.Hp < bug.MaxHp - 120 && b.Blazes.Count > 0); Check("and does not burn himself", flamer.Alight <= 0 && flamer.Hp > flamer.MaxHp - 1 || bug.Pos.DistanceTo(flamer.Pos) < 5);
        (b, men) = Quiet(10); foreach (var (at, yaw) in b.Works.Line(Work.Sandbags, m + new Vector3(-9, 0, -5), m + new Vector3(9, 0, -5))) b.Works.Build(Work.Sandbags, at, yaw); Go(b, 9); var beast = b.Spawn(Kind.Scorcher, m + new Vector3(0, 0, -13)); beast.Hp = beast.MaxHp = 90000; beast.Roused = true; bool burnt = false; Go(b, 5, () => burnt |= men.Any(u => u.Alight > 0)); Check("a Scorcher burns troopers, sandbags or not", burnt);
        int fires = b.Blazes.Count; b.Hurt(beast, 99999); Check("and its tank bursts when it dies", b.Blasts.Count > 0 && b.Blazes.Count > 0); b.Units.RemoveAll(u => !u.Bug); Go(b, 9); Check("fires go out by themselves", b.Blazes.Count == 0 && b.Gulps.Count == 0);
        // nests are not made of stone
        (b, men) = Quiet(1); var nest = b.Units.First(u => u.Kind == Kind.Nest); int left = b.Nests; b.Hurt(nest, 4000); bool half = nest.Alive && nest.Hp < nest.MaxHp; b.Hurt(nest, 6000); b.Step(1 / 30f); Check("a nest takes damage and can be destroyed", half && !nest.Alive && b.Nests == left - 1);
        // an order with a facing
        (b, men) = Quiet(20); foreach (var way in new[] { Vector3.Right, new Vector3(-1, 0, 1).Normalized() }) { Vector3 to = m + new Vector3(4, 0, 6); b.Command(men, Order.Run, to, null, way * 9); Go(b, 14); int right = men.Count(u => new Basis(Vector3.Up, u.Yaw).Z.Dot(way) > 0.96f); var front = men.Where(u => u.Role is Role.Gunner or Role.Flamer).Average(u => u.Pos.Dot(way)); var rear = men.Where(u => u.Role is Role.Medic or Role.Marksman).Average(u => u.Pos.Dot(way)); Check($"a squad ends up facing where the order pointed ({right} of 20, front rank {front - rear:0.0} m ahead)", right >= 18 && front > rear); }
    }

    public static void Run(Terrain land)
    {
        if (OS.GetCmdlineUserArgs().Contains("--landings")) { Landings(); return; }
        // `-- --test --seed=5`: the same battles with other luck, for balance
        int seed = 1; foreach (string arg in OS.GetCmdlineUserArgs()) if (arg.StartsWith("--seed=")) seed = int.Parse(arg[7..]);
        foreach (string plan in new[] { "stand still", "rush the middle nest", "one nest after another, with mortars", "one nest after another, without", "dig in and hold" })
        {
            land = new Terrain(7); var b = new Battle(land, seed); var clock = System.Diagnostics.Stopwatch.StartNew(); int steps = 0, most = 0; long alive = 0, afraid = 0, back = 0; Unit? prey = null;
            while (b.Time < 600 && !b.Won && !b.Lost)
            {
                if (plan.StartsWith("dig") && steps % 150 == 0) Fortify(b);
                if (!plan.StartsWith("stand") && !plan.StartsWith("dig") && steps % 60 == 0)
                {
                    var men = b.Units.Where(u => !u.Bug && u.Alive).ToList(); var nests = b.Units.Where(u => u.Kind == Kind.Nest && u.Alive);
                    var next = plan.StartsWith("rush") ? nests.OrderBy(n => MathF.Abs(n.Pos.X)).First() : nests.OrderBy(n => n.Pos.X).First();
                    if (next != prey) { prey = next; b.Command(men, Order.Advance, next.Pos + new Vector3(0, 0, 22)); }
                }
                if (plan.EndsWith("mortars") && prey != null && b.Barrage <= 0 && b.Time > 15) b.Bombard(prey.Pos);
                b.Step(1 / 30f); land.Fresh.Clear(); b.Shots.Clear(); b.Blasts.Clear(); b.Splats.Clear(); b.Bleeds.Clear(); b.Fallen.Clear(); steps++; foreach (var u in b.Units) if (!u.Bug && u.Alive) { alive++; if (u.Panic) afraid++; else if (u.Backing) back++; } most = Math.Max(most, b.Units.Count);
            }
            GD.Print($"{plan}: {(b.Won ? "won" : b.Lost ? "lost" : "undecided")} after {b.Time:0} s, {b.Troopers} troopers left, {b.Nests} nests, {b.Kills} kills, {afraid * 100f / Math.Max(1, alive):0.0} % panicking, {back * 100f / Math.Max(1, alive):0.0} % backing away, {clock.Elapsed.TotalMilliseconds / steps:0.00} ms a step, {most} units at most");
            GD.Print($"   {b.Snatched} snatched, {b.Wrapped} in cocoons, {b.Rescued} rescued, {b.Eaten} eaten, nests fed {string.Join(" ", b.Units.Where(u => u.Kind == Kind.Nest).Select(u => u.Might))}"); Check("everybody is on the map and on the ground", b.Units.All(u => float.IsFinite(u.Pos.X) && MathF.Abs(u.Pos.X) <= Terrain.Playable && MathF.Abs(u.Pos.Z) <= Terrain.Playable && MathF.Abs(u.Pos.Y - land.Height(u.Pos.X, u.Pos.Z)) < 0.01f));
        }
        if (seed != 1) return;
        land = new Terrain(7); var c = new Battle(land, 2); var squad = c.Units.Where(u => !u.Bug).Take(20).ToList(); c.Command(squad, Order.Run, new Vector3(-60, 0, 110));
        for (int i = 0; i < 900; i++) { c.Step(1 / 30f); c.Shots.Clear(); }
        int there = squad.Count(u => u.Alive && Battle.Flat(u.Pos - new Vector3(-60, 0, 110)).Length() < 16); Check($"a squad arrives where it is sent ({there} of 20)", there >= 19);
        var g = new Battle(new Terrain(7), 4); var man = g.Units.First(u => !u.Bug); man.Variety = 0; // one who does not see it coming
         g.Shells.Add(new Shell { Pos = man.Pos + Vector3.Up * 4, Speed = Vector3.Down, Size = 2.8f, Damage = 38, Glob = true }); int bugs = g.Bugs; for (int i = 0; i < 40; i++) g.Step(1 / 30f);
        Check($"a glob hurts troopers and digs no hole ({man.Hp:0} health left)", man.Hp < 100 && g.Splats.Count == 1 && g.Blasts.Count == 0); Check("Slingers hatch", g.Units.Exists(u => u.Kind == Kind.Slinger));
        var pillar = land.Ruins.Slabs.First(s => s.Size.Y > 6 && !s.Lit); Vector3 beside = Vector3.Up * (land.Height(pillar.At.X, pillar.At.Z) + 1.4f - pillar.At.Y); Check("ruins stop bullets and sight", !land.Clear(pillar.At + beside + Vector3.Right * 6, pillar.At + beside + Vector3.Left * 6) && land.RockHit(pillar.At + beside + Vector3.Right * 6, Vector3.Left, 12) < 7);
        foreach (var u in c.Units.Where(u => u.Alive && u.High == 0 && u.Kind != Kind.Nest && u.Kind != Kind.Brute)) foreach (var k in land.Stones.Where(k => Battle.Flat(k.Pos - u.Pos).Length() < k.Radius * 0.6f)) GD.Print($"INSIDE {u.Kind} {u.Order} {u.Pos} panic {u.Panic} air {u.Air} moving {u.Moving} stone {k.Pos} r {k.Radius} slab {k.Slab}");
        Check($"nobody stands inside a stone ({land.Stones.Count} of them)", c.Units.Where(u => u.Alive && u.High == 0 && u.Kind != Kind.Nest && u.Kind != Kind.Brute).Count(u => land.Stones.Exists(k => Battle.Flat(k.Pos - u.Pos).Length() < k.Radius * 0.6f)) == 0);
        var h = new Battle(new Terrain(7), 5); var medic = h.Units.First(u => u.Role == Role.Medic && !u.Bug); var patient = h.Units.Where(u => !u.Bug && u != medic).OrderBy(u => u.Pos.DistanceTo(medic.Pos)).First(); h.Hurt(patient, 40); float weak = patient.Hp; for (int i = 0; i < 60; i++) h.Step(1 / 30f);
        Check($"a medic mends the wounded ({weak:0} to {patient.Hp:0})", patient.Hp > weak + 10 && patient.Hp <= patient.MaxHp); Check("a wound leaves blood", h.Bleeds.Count == 1 && !h.Bleeds[0].Last); Check("every squad has all six roles", Enum.GetValues<Role>().All(x => h.Units.Count(u => !u.Bug && u.Role == x) >= 16));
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
        Minds(); Fires(); Moths(); Kidnaps(); Leads(); Landings();
        var bug = c.Units.First(u => u.Alive && u.Kind == Kind.Skitter); float reach = 200; Vector3 from = bug.Middle + Vector3.Up * 20;
        var hit = c.Trace(from, Vector3.Down, ref reach); Check("a player's shot finds the bug under it", hit is { Bug: true }); c.Hurt(bug, 999); Check("and enough damage kills it", !bug.Alive);
    }
}
