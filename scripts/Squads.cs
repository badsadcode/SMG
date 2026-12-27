using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>Numbered squads, 1 to 9 and 0, and what is happening to each. A trooper is in one squad at most. The battle starts with eight squads of twenty.</summary>
public sealed class Squads
{
    public sealed class Squad
    {
        /// <summary>How many it had when it was formed, how many live, and their health together, 0..1.</summary>
        public int Formed, Left; public float Health = 1;
        /// <summary>Seconds since somebody was hurt, since somebody died, and since somebody fired.</summary>
        public float Hurt = 99, Death = 99, Shot = 99; public bool Moving, Picked; public int Panic, Backing; public Vector3 Middle;
        public string Doing => Left == 0 ? "Wiped out" : Panic > Left * 0.4f ? "Panicking" : Death < 5 ? "Losing troopers" : Backing > Left * 0.3f ? "Falling back" : Hurt < 3 ? "Under attack" : Shot < 2 ? "Fighting" : Moving ? "Moving" : "Holding";
        public bool Alarm => Left > 0 && (Panic > Left * 0.4f || Death < 5 || Hurt < 3);
    }
    public readonly Squad[] All = Enumerable.Range(0, 10).Select(_ => new Squad()).ToArray();
    readonly Battle battle; float look;

    public Squads(Battle b)
    {
        battle = b; foreach (var u in b.Units) u.Squad = -1;
        foreach (var part in b.Units.Where(u => !u.Bug).GroupBy(u => (int)MathF.Round(u.Pos.X / 14 + 3.5f)).OrderBy(g => g.Key)) Form(part.Key + 1, part);
    }

    public IEnumerable<Unit> Of(int number) => battle.Units.Where(u => !u.Bug && u.Alive && u.Squad == number);

    /// <summary>These are squad `number` from now on. They leave the squads they were in.</summary>
    public void Form(int number, IEnumerable<Unit> who)
    {
        if (number is < 0 or > 9) return;
        var men = who.Where(u => !u.Bug && u.Alive).ToList(); foreach (var u in battle.Units) if (u.Squad == number) u.Squad = -1;
        foreach (var u in men) { if (u.Squad >= 0) All[u.Squad].Formed--; u.Squad = number; }
        All[number] = new Squad { Formed = men.Count }; Count(0);
    }

    Dropship? from; int fresh;
    /// <summary>A new trooper. All from one ship go to the same squad.</summary>
    public void Reinforce(Unit u, Dropship? ship)
    {
        if (ship == null || ship != from) { from = ship; Count(0); fresh = Array.FindIndex(All, 1, s => s.Left == 0); if (fresh < 0) fresh = All[0].Left == 0 ? 0 : Array.IndexOf(All, All.MinBy(s => s.Left)); All[fresh] = new Squad { Formed = All[fresh].Left }; }
        u.Squad = fresh; All[fresh].Formed++; Count(0);
    }

    public void Tick(float dt) { foreach (var s in All) { s.Hurt += dt; s.Death += dt; s.Shot += dt; } if ((look -= dt) > 0) return; look = 0.2f; Count(0.2f); }

    void Count(float passed)
    {
        Span<int> left = stackalloc int[10]; Span<float> sum = stackalloc float[10], full = stackalloc float[10], going = stackalloc float[10]; Span<int> picked = stackalloc int[10]; left.Clear(); sum.Clear(); full.Clear(); going.Clear(); picked.Clear(); var middle = new Vector3[10];
        foreach (var s in All) s.Panic = s.Backing = 0;
        foreach (var u in battle.Units)
        {
            if (u.Bug || !u.Alive || u.Squad < 0) continue;
            if (u.Panic) All[u.Squad].Panic++; if (u.Backing) All[u.Squad].Backing++;
            int k = u.Squad; left[k]++; sum[k] += u.Hp; full[k] += u.MaxHp; going[k] += u.Moving; middle[k] += u.Pos; if (u.Selected) picked[k]++; if (u.Fired < 0.4f) All[k].Shot = 0; if (u.Hurt > 0.2f) All[k].Hurt = 0;
        }
        for (int k = 0; k < 10; k++)
        {
            var s = All[k]; if (passed > 0 && left[k] < s.Left) s.Death = 0;
            s.Left = left[k]; s.Health = full[k] > 0 ? sum[k] / full[k] : 0; s.Moving = left[k] > 0 && going[k] / left[k] > 0.3f; s.Picked = left[k] > 0 && picked[k] == left[k]; if (left[k] > 0) s.Middle = middle[k] / left[k];
        }
    }
}
