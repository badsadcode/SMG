using System;
using Godot;

namespace SMG;

/// <summary>
/// Lantern moths, the bugs that fly. They circle over the troopers, dive at one, sting and climb away. Walls, sandbags and trenches do not stop them.
/// A flyer's Pos is the spot on the ground below it, like everybody's, and High says how far above it flies.
/// </summary>
public sealed partial class Battle
{
    const float Sting = 13f, Ring = 10f; bool met;
    static float Cruise(Unit u) => 4.6f + u.Variety * 2.4f;

    Vector3 ThinkMoth(Unit u, float dt)
    {
        float high = Cruise(u); Vector3 want;
        if (u.Target is { Alive: true } t)
        {
            Vector3 to = Flat(t.Pos - u.Pos); float d = to.Length(); Vector3 way = d > 0.1f ? to / d : Vector3.Right;
            if (u.Cooldown > 0)
            {
                // round and round until it is time to dive, each its own way
                var side = new Vector3(-way.Z, 0, way.X) * (u.Variety < 0.5f ? 1 : -1); want = (side + way * Math.Clamp((d - Ring) * 0.25f, -1, 1)).Normalized() * u.Speed * 0.8f;
            }
            else
            {
                want = way * u.Speed * 1.15f; if (d < Ring) high = 1.1f + (high - 1.1f) * MathF.Max(0, d - 1.5f) / Ring;
                if (d < 1.4f && u.High < 2.3f)
                {
                    u.Cooldown = 2.8f + rng.NextSingle() * 1.6f; bool low = t.Trenched || t.Kneel; // cover halves what comes from the front, but this comes from above
                    Hurt(t, Sting * (low ? 2 : 1) * (t.Possessed ? 0.6f : 1), to);
                }
            }
        }
        else { Vector3 stroll = Flat(u.Goal - u.Pos); want = stroll.Length() < 1 ? Vector3.Zero : stroll.Normalized() * u.Speed * 0.4f; }
        foreach (var k in Ground.Near(u.Pos + want * 0.5f)) if (!k.Low && !k.Field && k.Top - u.Pos.Y < 9) high = MathF.Max(high, k.Top - u.Pos.Y + 1); // over rocks and low walls, round towers
        u.High = Mathf.MoveToward(u.High, high, dt * (high < u.High ? 7 : 5)); return want;
    }

    /// <summary>Flies level while the ground goes up and down under it.</summary>
    void Glide(Unit u, Vector3 want, float dt)
    {
        float before = u.Pos.Y; Move(u, want, dt); u.High = Math.Clamp(u.High + before - u.Pos.Y, 0.7f, 14); u.Moving = 1; u.Phase += dt * 30;
    }

    /// <summary>For tests and for the first one that hatches: up in the air at once.</summary>
    void Rise(Unit u)
    {
        u.High = Cruise(u); if (met || !u.Roused) return; met = true; Drops.News.Add("Lantern moths! They fly over your defences");
    }
}
