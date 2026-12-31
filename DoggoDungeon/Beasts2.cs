// Four bosses that are not beaten by cutting weak spots one after the other. Each has its own moves and its own way:
// Kraken: nothing cuts it. It spits barrels of powder; hit one and it flies back into its mouth. Arms that slam, arms from under you, a whirl, a dive.
// Ember Dragon: it burns, so nothing cuts it. Stand behind a pillar of ice: it dives into that, lies on the ground, and its stone can be cut.
// Stone Golem: its five runes light up in an order. Cut them in the same order, three times. It cracks the ground, rolls and raises walls.
// Ghost Samurai: blades go through him. Swing hard just when he strikes and his guard breaks. Later there are four of him, and one has a shadow.
// The same as beasts2.inc of the Quest version. health[Core] is what the bar shows. The others: dragon: pillar 0 to 3 stands;
// golem: 0 = the number its order is made from, 3 = how many are right so far.
using System.Collections.Generic;
using UnityEngine;
using static DoggoLeveling.Bits;

namespace DoggoLeveling
{
    internal static partial class Beasts
    {
        private static bool OpenNow => act == HurtAct && (kind == Dragon || kind == Samurai);      // now it can be cut
        private sealed class Barrel { internal int Id, State, Amount; internal Vector3 A, B; internal float T0, T1; internal GameObject Go; }       // State: 1 flies here, 2 lies and burns, 3 flies back
        private static readonly List<Barrel> barrels = new List<Barrel>();
        private static readonly GameObject[] pillarGo = new GameObject[4], twin = new GameObject[3];
        private static readonly float[] pillarBack = new float[4];
        private static GameObject glow, shade;
        private static float glowEnds, nextWord, nextRune;
        private static bool parried;
        private static int crash = -1, sinceShow, glowAt, rightSeen;

        private static Vector3 PillarAt(int i)
        {
            float a = (i * 90f + 45f) * Mathf.Deg2Rad;
            var p = new Vector3(home.x + Mathf.Sin(a) * 25f, home.y, home.z + Mathf.Cos(a) * 25f);
            p.y = FloorAt(p, home.y);
            return p;
        }

        private static int OrderLength => 6 - Mathf.Clamp(health[Core], 1, 3);       // 3, 4, 5

        /// <summary>The k-th rune that lights up. Never the same one twice in a row, and the same on every machine.</summary>
        private static int OrderOf(int k)
        {
            uint x = unchecked((uint)health[0] * 2654435761u);
            int was = -1, now = 0;
            for (int i = 0; i <= k; i++)
            {
                x = unchecked(x * 1103515245u + 12345u);
                now = (int)(x >> 16) % 5;
                if (now == was) now = (now + 1 + (int)(x >> 8) % 4) % 5;
                if (now < 0) now += 5;
                was = now;
            }
            return now;
        }

        private static float ActLength(int a) => kind == Golem && a == A5 ? 1.4f + 0.95f * OrderLength : Length[kind][a];
        private static void Word(string s) { if (Time.time < nextWord) return; nextWord = Time.time + 4f; Plugin.Show(s); }

        private static string OwnStatus()
        {
            int p = (int)(health[Core] * 100L) / Mathf.Max(1, Most(Core));
            if (kind == Ripper) return RipperStatus();
            if (kind == Jack) return JackStatus();
            if (kind == Golem) return act == A6 ? $"Stone Golem: now you! {health[3]} of {OrderLength} right" : act == A5 ? "Stone Golem: watch its runes!" : $"Stone Golem: {health[Core]} more times its runes in the right order";
            if (kind == Kraken) return $"Kraken: {p}% left. Hit its powder barrels back at it";
            if (kind == Dragon) return OpenNow ? $"Ember Dragon: {p}% left. It is down! Cut the stone on its back" : $"Ember Dragon: {p}% left. Hide behind a pillar of ice when it dives";
            return OpenNow ? $"Ghost Samurai: {p}% left. His guard is broken! Cut him" : $"Ghost Samurai: {p}% left. Swing hard just when he strikes";
        }

        private static void OwnStart()
        {
            for (int i = 0; i < Core; i++) health[i] = 1;
            if (kind == Golem) health[3] = 0;
            crash = -1;
            sinceShow = 0;
            for (int i = 0; i < 4; i++) pillarBack[i] = 0f;
            RipperStart();
            JackStart();
        }

        private static void OwnGone()
        {
            foreach (var b in barrels) Away(b.Go);
            barrels.Clear();
            for (int i = 0; i < 4; i++) { Away(pillarGo[i]); pillarGo[i] = null; }
            for (int i = 0; i < 3; i++) { Away(twin[i]); twin[i] = null; }
            Away(glow); Away(shade);
            RipperGone();
            JackGone();
            glow = shade = null;
        }

        private static bool MyHead(out Vector3 at)
        {
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null;
            at = have ? pm.centerEyeAnchor.transform.position : Vector3.zero;
            return have;
        }

        private static void Shake(float time) { Bits.Buzz(true, 1f, time); Bits.Buzz(false, 1f, time); }

        // ---- the barrels of the Kraken ----

        private static Vector3 Mouth => Up(shown, 9f) + Ahead(facing) * 6f;

        private static void BlowUp(Vector3 p, float wide)
        {
            Sfx.Play("blast", p, 1f, 40f, 0.8f);
            Burst("burst", p, 5, 9f, 2.4f);
            Dust(p, wide);
            if (wide > 0f && MyHead(out var me) && Vector3.Distance(me, Up(p, 1f)) < wide) HurtMe(0, p);
        }

        private static void BarrelBack(int id, int amount)
        {
            foreach (var b in barrels)
            {
                if (b.State == 3 || b.Id != id) continue;
                b.State = 3;
                b.Amount = amount;
                b.A = b.Go != null ? b.Go.transform.position : b.B;
                b.B = Mouth;
                b.T0 = Time.time;
                b.T1 = Time.time + 0.9f;
                Sfx.Play("launch", b.A, 1f, 20f, 1.3f);
                if (amount > 0 && Games.Host) Link.SendOwn("beastbar", id);
                return;
            }
        }

        private static void BarrelsTick()
        {
            float now = Time.time;
            for (int i = barrels.Count - 1; i >= 0; i--)
            {
                if (i >= barrels.Count) continue;        // the last hit ended the fight, and with it the list
                var b = barrels[i];
                if (b.Go == null) b.Go = Thing("propbarrel");
                float k = Mathf.Clamp01((now - b.T0) / Mathf.Max(0.01f, b.T1 - b.T0)), size = 1.9f;
                Vector3 p = b.B;
                if (b.State == 1)
                {
                    p = Up(Vector3.Lerp(b.A, b.B, k), 40f * k * (1f - k));
                    if (k >= 1f) { b.State = 2; b.T0 = now; b.T1 = now + (raged ? 7f : 10f); Sfx.Play("slam", b.B, 0.8f, 10f, 1.6f); }
                }
                else if (b.State == 2)                   // it burns down. Shortly before the end it shakes
                {
                    float left = b.T1 - now;
                    if (left < 2f) size *= 1f + 0.08f * Mathf.Sin(left * 30f);
                    if (Random.value < 0.16f) AddBit("bspark", Up(b.B, 2.3f), Up(Random.insideUnitSphere, 2f), 0.5f, 0.3f, 0.02f, false);
                    if (left < 0f) { BlowUp(b.B, 7f); Away(b.Go); barrels.RemoveAt(i); continue; }
                }
                else
                {
                    b.B = Mouth;
                    p = Up(Vector3.Lerp(b.A, b.B, k), 16f * k * (1f - k));
                    if (k >= 1f)
                    {
                        BlowUp(b.B, 0f);
                        Sfx.Play("pain", b.B, 1f, 70f, K.Pitch);
                        Away(b.Go);
                        barrels.RemoveAt(i);
                        if (Games.Host && b.Amount > 0) Damage(Core, b.Amount > 1000000000 ? 2000000000 : b.Amount * 2, Me);
                        if (!on) return;
                        continue;
                    }
                }
                if (b.Go == null) continue;
                b.Go.transform.SetPositionAndRotation(p, b.State == 2 ? Quaternion.Euler(0f, b.Id * 50f, 0f) : Quaternion.Euler(now * 400f, b.Id * 50f, 0f));
                b.Go.transform.localScale = Vector3.one * size;
            }
        }

        private static Barrel BarrelNear(Vector3 p, float reach)
        {
            foreach (var b in barrels)
            {
                if (b.State != 2 && !(b.State == 1 && Time.time > b.T1 - 0.35f) || b.Go == null) continue;
                if (Vector3.Distance(p, Up(b.Go.transform.position, 1f)) < 1.5f + reach) return b;
            }
            return null;
        }

        // ---- the four ghosts ----

        private static int RealOne => (int)(unchecked((uint)seq * 2654435761u) >> 13) & 3;
        private static Vector3 GhostAt(int i) { float a = (i * 90f + (Time.time - actAt) * 16f) * Mathf.Deg2Rad; return new Vector3(aim.x + Mathf.Sin(a) * 14f, aim.y, aim.z + Mathf.Cos(a) * 14f); }
        private static float Beside(Vector3 p, Vector3 feet, float tall) => p.y < feet.y - 1f || p.y > feet.y + tall ? 1e6f : Flat(p, feet);       // how far from his axis

        // ---- hitting them ----

        private static void SayHit(int what, int amount) { if (Games.Host) OwnHeard(what, amount, Me); else Link.SendOwn("beasthit", what, amount); }

        private static void HitShows(string text, Vector3 p, int amount)
        {
            Plugin.Show($"{text} {amount}");
            Burst("bspark", p, 5, 7f, 0.9f);
            Sfx.Play("tink", p, 1f, 8f, Random.Range(0.9f, 1.15f));
        }

        /// <summary>My blade, boomerang or spear is here. True = it hit something.</summary>
        private static bool OwnHit(Vector3 p, float reach, int amount)
        {
            float t = act >= 0 ? Time.time - actAt : 0f;
            if (!Alive || amount < 1) return false;
            if (kind == Ripper) return RipperHit(p, reach, amount);
            if (kind == Jack) return JackHit(p, reach, amount);
            if (kind == Kraken)
            {
                var b = BarrelNear(p, reach);
                if (b != null) { Plugin.Show("Barrel hit! " + amount); SayHit(1000 + b.Id, amount); return true; }
                if (Vector3.Distance(p, Up(shown, K.Middle)) < K.Wide + reach) Word("Your blade bounces off. Hit its barrels back at it");
                return false;
            }
            if (kind == Dragon)
            {
                if (Vector3.Distance(p, SpotAt(Core)) > Spots[Core].Reach + 1.5f + reach) return false;
                if (!OpenNow) { Word("It burns too hot! Make it dive into a pillar of ice"); return false; }
                HitShows("Stone hit!", p, amount);
                SayHit(Core, amount);
                return true;
            }
            if (kind == Golem)
            {
                int best = -1;                           // the closest one
                for (int k = 0; k < 5; k++)
                    if (Vector3.Distance(p, SpotAt(k)) < Spots[k].Reach + 0.4f + reach && (best < 0 || Vector3.Distance(p, SpotAt(k)) < Vector3.Distance(p, SpotAt(best)))) best = k;
                if (best < 0) return false;
                if (act != A6) { Word(act == A5 ? "Not yet! Watch the whole order first" : "Wait until its runes light up"); return false; }
                if (Time.time < nextRune) return false;
                nextRune = Time.time + 0.6f;
                SayHit(best, amount);
                return true;
            }
            if (act == A1 && t > 0.95f && t < 1.75f && !parried && amount >= 120 && MyHead(out var me) && Flat(me, aim) < 9f)      // the duel: swing when he strikes
            {
                parried = true;
                Sfx.Play("tink", p, 1f, 30f, 0.6f);
                Burst("bspark", p, 12, 12f, 1.2f);
                Shake(0.3f);
                SayHit(100, amount);
                return true;
            }
            if (act == A5 && t > 1f)
            {
                for (int i = 0; i < 4; i++) if (Beside(p, GhostAt(i), 17f) < 4.6f + reach) { SayHit(200 + i, amount); return true; }
                return false;
            }
            if (Beside(p, shown, 17f) > 4.6f + reach) return false;
            if (!OpenNow) { Word("Your blade goes right through him! Swing just when he strikes"); return false; }
            HitShows("Cut!", p, amount);
            SayHit(Core, amount);
            return true;
        }

        /// <summary>Host: what someone hit.</summary>
        private static void OwnHeard(int what, int amount, int by)
        {
            if (!on || amount < 1) return;
            if (kind == Ripper) { RipperHeard(what, amount, by); return; }
            if (kind == Jack) { JackHeard(what, amount, by); return; }
            if (kind == Kraken) { if (what >= 1000) BarrelBack(what - 1000, amount); return; }
            if (kind == Dragon) { if (OpenNow && what == Core) Damage(Core, amount, by); return; }
            if (kind == Samurai)
            {
                if (what == Core && OpenNow) Damage(Core, amount, by);
                if (what == 100 && act == A1) { Link.Announce($"{Games.Name(by)} broke his guard! Cut him now"); Begin(HurtAct, pos); }
                if (what < 200 || what > 203 || act != A5) return;
                if (what - 200 == RealOne) { Link.Announce($"{Games.Name(by)} found the real one! Cut him now"); pos = GhostAt(RealOne); Begin(HurtAct, pos); }
                else { Link.Announce("That was only a shadow! Look for the one that has a shadow"); Begin(Roar, pos); }
                return;
            }
            if (act != A6 || what < 0 || what > 4) return;
            int n = health[3];
            if (n > 0 && what == OrderOf(n - 1)) return;       // the same rune again: my other blade
            if (what != OrderOf(n)) { Link.Announce("The wrong rune! It starts over"); health[3] = 0; sinceShow = 1; Begin(Roar, pos); return; }
            health[3] = n + 1;
            Link.Announce($"Right! {health[3]} of {OrderLength}");
            if (health[3] < OrderLength) { SendState(true); return; }
            health[3] = 0;
            if (health[Core] <= 1) { Damage(Core, 100, by); return; }
            health[Core]--;
            health[0] = Random.Range(1, 30000);
            if (health[Core] == 1) { raged = true; Link.Announce(K.Furious); } else Link.Announce("A layer of stone falls off! Two more times");
            sinceShow = 0;
            Begin(HurtAct, pos);
        }

        private static bool OwnAim(Vector3 start, Vector3 dir, float far, out Vector3 found)
        {
            var list = new List<Vector3>();
            if (kind == Ripper) { for (int i = 0; i < 4; i++) if (health[i] <= 0) list.Add(SpotAt(i)); }
            else if (kind == Jack) JackAim(list);
            else if (kind == Kraken) { foreach (var b in barrels) if (b.State == 2) list.Add(Up(b.B, 1f)); }
            else if (kind == Dragon) { if (OpenNow) list.Add(SpotAt(Core)); }
            else if (kind == Golem) { if (act == A6) for (int i = 0; i < 5; i++) list.Add(SpotAt(i)); }
            else if (OpenNow) list.Add(Up(shown, 8f));
            else if (act == A5) for (int i = 0; i < 4; i++) list.Add(Up(GhostAt(i), 8f));
            found = Vector3.zero;
            bool any = false;
            float least = 0.8f;
            foreach (var p in list)
            {
                Vector3 way = p - start;
                if (way.magnitude > far || Vector3.Dot(way.normalized, dir) < least) continue;
                least = Vector3.Dot(way.normalized, dir);
                found = p;
                any = true;
            }
            return any;
        }

        // ---- the host moves them ----

        private static Vector3 FlatWay(Vector3 from, Vector3 to) { var w = new Vector3(to.x - from.x, 0f, to.z - from.z); return w.magnitude > 0.5f ? w.normalized : Vector3.forward; }

        private static int OwnLead(float dt, Vector3 T, bool has, float d, float speed, Vector3 O, ref Vector3 goal)
        {
            float now = Time.time, t = now - actAt, r = Random.value;
            int a = act, pick;
            bool ready = a < 0 && has && now > nextAttack;
            goal = T;
            goal.y = FloorAt(T, T.y - 1.5f);
            if (kind == Ripper) return RipperLead(dt, T, has, d, speed, ref goal);
            if (kind == Jack) return JackLead(dt, T, has, d, speed, ref goal);
            if (kind == Kraken)
            {
                if (a == Arrive) { pos = Up(home, -22f * (1f - Sm((t - 0.8f) / 2.4f))); return -1; }
                if (a == A5)                             // down, and up again right under you
                {
                    if (t < 1.1f) pos.y = from.y - 24f * Sm(t / 1.1f);
                    else pos = Up(aim, -24f * (1f - Sm((t - 2.4f) / 0.7f)));
                    return -1;
                }
                pos.y = gy;
                if (has && d > 3f) yaw = YawOf(T - pos);
                if (!ready) return -1;
                sinceShow++;
                if (d > 50f) return A5;
                if (lastAct != A2 && (sinceShow > 2 || r < 0.45f)) { sinceShow = 0; return A2; }
                if (d < 20f && lastAct != A4 && r < 0.7f) return A4;
                return r < 0.6f ? A1 : r < 0.85f ? A3 : A5;
            }
            if (kind == Dragon)
            {
                for (int i = 0; i < 4; i++)              // the ice grows back
                {
                    if (health[i] > 0) continue;
                    if (pillarBack[i] <= 0f) pillarBack[i] = now + 35f;
                    else if (now > pillarBack[i]) { pillarBack[i] = 0f; health[i] = 1; SendState(true); }
                }
                if (a == Arrive) pos = Up(O, 150f * (1f - Sm(t / 4f)));
                else if (a == HurtAct) pos = Vector3.Lerp(from, new Vector3(from.x, gy + 2f, from.z), Sm(t * 2f));
                else if (a == A1)
                {
                    if (t >= 0.6f) pos = t < 1.8f ? Vector3.Lerp(from, aim, Sm((t - 0.6f) / 1.2f)) : Vector3.Lerp(aim, O, Sm((t - 1.8f) / 1.6f));
                    if (t > 0.6f && t < 1.8f) yaw = YawOf(aim - from);
                    if (t >= 1.75f && crash >= 0)
                    {
                        health[crash] = 0;
                        crash = -1;
                        pos = aim + FlatWay(aim, from) * 6f;
                        Link.Announce("It crashed into the ice! Its fire is out. Cut the stone on its back");
                        lastAct = A1;
                        goal = pos;
                        return HurtAct;
                    }
                }
                else if (a == A3)
                {
                    Vector3 end = aim + FlatWay(from, aim) * 38f;
                    pos = Vector3.Lerp(from, end, Sm((t - 0.5f) / 3f));
                    pos.y = aim.y + 16f + (from.y - aim.y - 16f) * (1f - Sm(t));
                    yaw = YawOf(end - from);
                }
                else if (a == A4) { Vector3 back = FlatWay(aim, from); pos = Vector3.Lerp(from, Up(aim + back * 25f, 9f), Sm(t / 0.8f)); yaw = YawOf(-back); }
                else if (a == A6)
                {
                    var top = Roof(5f);
                    pos = t < 1.5f ? Vector3.Lerp(from, top, Sm(t / 1.5f)) : t < 4.8f ? top : Vector3.Lerp(top, O, Sm((t - 4.8f) / 1.2f));
                    yaw = YawOf(t < 1.5f ? top - from : aim - pos);
                }
                else
                {
                    pos = Vector3.Lerp(pos, O, 1f - Mathf.Exp(-1.5f * dt));
                    yaw = YawOf(new Vector3(-Mathf.Sin(orbit), 0f, Mathf.Cos(orbit)));
                    if (!ready) return -1;
                    pick = lastAct != A1 && r < 0.5f ? A1 : lastAct != A6 && r < 0.58f && Hunt(Ruins.Tallest(home, 75f)) ? A6 : r < 0.72f ? A2 : r < 0.87f ? A3 : A4;
                    if (pick != A1) return pick;
                    goal = T;
                    crash = -1;
                    for (int i = 0; i < 4; i++)          // someone stands behind the ice, seen from where it comes from
                    {
                        Vector3 p = PillarAt(i), mine = new Vector3(T.x - p.x, 0f, T.z - p.z);
                        if (health[i] > 0 && mine.magnitude < 10f && Vector3.Dot(mine, FlatWay(p, pos)) < 1.5f) { crash = i; goal = Up(p, 3f); }
                    }
                    return A1;
                }
                return -1;
            }
            if (kind == Golem)
            {
                if (a == Arrive) { pos = Up(home, -22f * (1f - Sm((t - 0.4f) / 2.6f))); if (has) yaw = YawOf(T - pos); return -1; }
                if (a == A2)
                {
                    Vector3 end = aim + FlatWay(from, aim) * 14f, p = Vector3.Lerp(from, end, Sm((t - 0.9f) / 2.1f));
                    pos = new Vector3(p.x, gy, p.z);
                    yaw = YawOf(end - from);
                    return -1;
                }
                pos.y = gy;
                if ((a < 0 || a == A5) && has && d > 3f) yaw = YawOf(T - pos);
                if (lastAct == A5 && a < 0) { lastAct = -1; health[3] = 0; Link.Announce("Now you! Cut the runes in the same order"); return A6; }
                if (lastAct == A6 && a < 0) { lastAct = -1; health[3] = 0; sinceShow = 1; Link.Announce("Too slow! It shows them again soon"); return -1; }
                if (!ready) { if (a < 0 && has && d > 20f) WalkTo(T, 7f * speed, dt); return -1; }
                if (sinceShow >= 2) { sinceShow = 0; health[0] = Random.Range(1, 30000); health[3] = 0; Link.Announce("Watch its runes!"); return A5; }
                sinceShow++;
                return d > 24f || lastAct != A2 && r < 0.35f ? A2 : d < 14f && lastAct != A4 && r < 0.6f ? A4 : lastAct != A1 && r < 0.8f ? A1 : A3;
            }
            // the samurai
            if (a == Arrive) { pos = home; if (has) yaw = YawOf(T - pos); return -1; }
            if (a == A1)
            {
                Vector3 way = FlatWay(aim, from);
                if (Vector3.Distance(from, aim) > 6f) pos = Vector3.Lerp(from, aim + way * 6f, Sm((t - 1f) / 0.35f));
                yaw = YawOf(-way);
                return -1;
            }
            if (a == A3)
            {
                if (!Cue(9, 0.9f)) return -1;
                Vector3 way = FlatWay(from, aim);
                pos = aim + way * 8f;
                pos.y = FloorAt(pos, aim.y);
                yaw = YawOf(-way);
                SendState(true);
                return -1;
            }
            if (a == A5) { pos = GhostAt(RealOne); yaw = YawOf(aim - pos); return -1; }
            pos.y = gy;
            if (a != HurtAct && has && d > 3f) yaw = YawOf(T - pos);
            if (!ready) { if (a < 0 && has && d > 24f) WalkTo(T, 13f * speed, dt); return -1; }
            if (raged && lastAct != A5 && r < 0.35f) return A5;
            return lastAct != A1 && r < 0.62f ? A1 : r < 0.75f ? A2 : r < 0.88f && lastAct != A3 ? A3 : A4;
        }

        // ---- what everyone sees ----

        private static void LineOf(string model, Vector3 a, Vector3 way, int n, float first, float step, float when, float each, float r, float lasts, float size, string mark)
        {
            for (int k = 0; k < n; k++)
            {
                Vector3 p = a + way * (first + k * step);
                p.y = FloorAt(p, a.y);
                Hazard(Zone, model, p, p, Time.time, when + k * each, when + k * each + lasts, r, 7f, Vector3.one * size, mark, 0);
            }
        }

        private static Vector3 Circle(int i, int of, float r) { float w = i * 2f * Mathf.PI / of; return new Vector3(Mathf.Sin(w) * r, 0f, Mathf.Cos(w) * r); }
        private static Vector3 Low(Vector3 p, float y) => new Vector3(p.x, y, p.z);
        private static void ShowGlow(int i, float seconds) { glowEnds = Time.time + seconds; glowAt = i; Sfx.Play("tink", SpotAt(i), 1f, 60f, 0.5f + 0.17f * i); }

        private static void OwnActing(Vector3 head, bool have)
        {
            if (kind == Ripper) RipperActs();
            else if (kind == Jack) JackActs(head, have);
            else if (kind == Kraken) KrakenActs();
            else if (kind == Dragon) DragonActs(head, have);
            else if (kind == Golem) GolemActs(head, have);
            else SamuraiActs(head, have);
        }

        private static void KrakenActs()
        {
            Vector3 body = Up(shown, K.Middle);
            int n;
            if (act == Arrive)
            {
                if (Cue(0, 0f)) { Sfx.Play("rumble", home, 1f, 120f, 0.8f); Hazard(Zone, null, home, home, Time.time, actAt + 1f, actAt + 2f, 13f, 14f, Vector3.one, "bmark", 0); }
                if (!Cue(1, 1f)) return;
                Ruins.Smash(Up(home, 2f), 14f, 6);
                Sfx.Play("roar", home, 1f, 250f, K.Pitch);
                Sfx.Play("blast", home, 1f, 80f, 0.5f);
                for (int i = 0; i < 12; i++) Dust(home + Ahead(i * 30f) * 11f, 9f);
                Burst("brock", home, 12, 18f, 0.8f);
            }
            else if (act == Roar) { for (int i = 0; i < 3; i++) if (Cue(i, 0.7f + i * 0.5f)) { RingAt(shown); Sfx.Play("slam", shown, 1f, 50f, 0.7f); } }
            else if (act == A1)                          // two or three arms come down in long lines
            {
                n = raged ? 3 : 2;
                for (int i = 0; i < n; i++) if (Cue(i, 0.1f + i * 0.35f)) LineOf(null, Low(shown, aim.y), Quaternion.Euler(0f, i == 0 ? 0f : i == 1 ? 28f : -28f, 0f) * FlatWay(shown, aim), 6, 12f, 6.2f, actAt + 1.3f + i * 0.35f, 0f, 4.2f, 0.25f, 1f, "bmark");
                for (int i = 0; i < n; i++)
                {
                    if (!Cue(4 + i, 1.3f + i * 0.35f)) continue;
                    Sfx.Play("slam", Vector3.Lerp(shown, aim, 0.6f), 1f, 70f, 0.8f);
                    Ruins.Smash(Up(aim, 2f), 6f, 2);
                    for (int k = 0; k < 4; k++) Dust(Vector3.Lerp(shown, aim, 0.3f + k * 0.25f), 6f);
                }
            }
            else if (act == A2)                          // powder barrels: they lie around you and burn down
            {
                n = raged ? 4 : 3;
                for (int i = 0; i < n; i++)
                {
                    if (!Cue(i, 0.7f + i * 0.5f)) continue;
                    Vector3 p = i == 0 ? Vector3.Lerp(aim, shown, 0.15f) : Around(Vector3.Lerp(aim, shown, 0.2f), 5f, 13f);
                    p.y = FloorAt(p, aim.y);
                    if (barrels.Count >= 8) { Away(barrels[0].Go); barrels.RemoveAt(0); }
                    barrels.Add(new Barrel { Id = seq * 4 + i, State = 1, A = Mouth, B = p, T0 = Time.time, T1 = Time.time + 1.3f });
                    Sfx.Play("throw", Mouth, 1f, 40f, 0.5f);
                }
            }
            else if (act == A3) { n = raged ? 9 : 6; if (Cue(0, 0.3f)) for (int i = 0; i < n; i++) Place("tentacle", i == 0 ? aim : Around(aim, 3f, 14f), actAt + 1.2f + i * 0.16f, 0.8f, 3.4f, 9f, Vector3.one * 3.4f, "bmark"); }
            else if (act == A4)
            {
                if (Cue(0, 0.2f)) Hazard(Zone, null, shown, shown, Time.time, actAt + 1.1f, actAt + 1.7f, 19f, 6f, Vector3.one, "bmark", 0);
                if (Cue(1, 1.1f)) { Sfx.Play("throw", body, 1f, 60f, 0.4f); RingAt(shown); for (int i = 0; i < 10; i++) Dust(shown + Ahead(i * 36f) * 16f, 6f); }
            }
            else if (act == A5)
            {
                if (Cue(0, 0f)) { Sfx.Play("rumble", shown, 1f, 80f, 1f); for (int i = 0; i < 8; i++) Dust(shown + Ahead(i * 45f) * 10f, 8f); }
                if (Cue(1, 1.1f)) { Hazard(Zone, null, aim, aim, Time.time, actAt + 2.4f, actAt + 3.1f, 12f, 16f, Vector3.one, "bmark", 0); Sfx.Play("rumble", aim, 1f, 80f, 0.8f); }
                if (!Cue(2, 2.4f)) return;
                Sfx.Play("blast", aim, 1f, 80f, 0.5f);
                Sfx.Play("roar", aim, 1f, 120f, K.Pitch);
                Burst("brock", aim, 10, 18f, 0.9f);
                for (int i = 0; i < 10; i++) Dust(aim + Ahead(i * 36f) * 9f, 9f);
                Ruins.Smash(Up(aim, 2f), 12f, 5);
            }
        }

        private static void DragonActs(Vector3 head, bool have)
        {
            float now = Time.time, t = now - actAt;
            bool into = false;                           // it dives at a pillar: whoever stands behind it is safe
            if (act == A1) for (int i = 0; i < 4; i++) into |= Flat(aim, PillarAt(i)) < 1f;
            if (act == Arrive) { if (Cue(0, 0f)) Sfx.Play("roar", shown, 1f, 250f, K.Pitch); }
            else if (act == HurtAct)
            {
                if (!Cue(0, 0f)) return;
                Sfx.Play("break", shown, 1f, 60f, 0.6f);
                Sfx.Play("slam", shown, 1f, 80f, 0.6f);
                Burst("iceshard", Up(shown, 5f), 14, 18f, 3f);
                for (int i = 0; i < 8; i++) Dust(shown + Ahead(i * 45f) * 8f, 9f);
                for (int i = 0; i < 4; i++) AddBit("bfluff", Up(shown, 8f), Up(Random.insideUnitSphere, 5f), 2f, 3f, 5f, false);
            }
            else if (act == A1)
            {
                if (Cue(1, 1.7f) && !into) Ruins.Smash(shown, 7f, 3);
                if (Cue(0, 0.4f)) Sfx.Play("launch", shown, 1f, 80f, 0.7f);
                if (have && !into && t > 1f && t < 2.3f && Vector3.Distance(head, shown) < 9f) HurtMe(0, shown);
            }
            else if (act == A2)                          // a wall of fire all around you, with one way out
            {
                if (Cue(0, 0.4f))
                {
                    Sfx.Play("charge", shown, 1f, 120f, 1f);
                    int way = (int)(Rr() * 14f);
                    for (int i = 0; i < 14; i++) if (i != way && i != (way + 1) % 14) Place("fireblast", aim + Circle(i, 14, 11f), actAt + 1.3f, 3.2f, 3f, 9f, new Vector3(3f, 3.6f, 3f), "bmark");
                }
                if (Cue(1, 1.6f)) Throw("fireball", Up(shown, 8f), aim, 1.3f, 6f, 4f, 6f, "bmark", 0);
            }
            else if (act == A3)                          // it flies over you and leaves a burning line
            {
                if (!Cue(0, 0.2f)) return;
                Vector3 way = FlatWay(from, aim);
                Sfx.Play("roar", shown, 1f, 150f, K.Pitch);
                LineOf("fireblast", aim - way * 28f, way, 10, 0f, 6.4f, actAt + 1.3f, 0.16f, 3.6f, 1.8f, 3.6f, "bmark");
            }
            else if (act == A4 && t > 0.8f && t < 2.2f)  // it breathes fire
            {
                Vector3 f = Ahead(facing), to = Low(head - shown, 0f);
                if (have && t > 1.1f && to.magnitude < 30f && Vector3.Dot(to.normalized, f) > 0.86f && head.y < shown.y + 12f) HurtMe(0, shown);
                if (now > nextDust) { nextDust = now + 0.05f; AddBit("burst", Up(shown, 11f) + f * 9f + Random.insideUnitSphere, Up(f, -0.45f) * 40f, 1f, 1.5f, 5f, false); }
            }
            else if (act == A6)
            {
                if (Cue(0, 1.5f)) { Sfx.Play("slam", shown, 1f, 60f, 0.8f); for (int i = 0; i < 8; i++) Dust(shown + Ahead(i * 45f) * 7f, 6f); }
                if (Cue(1, 1.7f)) Sfx.Play("roar", shown, 1f, 150f, K.Pitch);
                for (int i = 0; i < 3; i++) if (Cue(2 + i, 2.1f + i * 0.8f)) for (int k = 0; k < (raged ? 7 : 5); k++) Throw("fireball", Up(shown, 8f), k == 0 ? aim : Around(aim, 4f, 10f + i * 6f), 1.2f, 3.6f, 6f, 4f, "bmark", 0);
                if (Cue(6, 4.8f)) { Sfx.Play("launch", shown, 1f, 80f, 0.7f); Ruins.Fell(prey); }
            }
        }

        private static void GolemActs(Vector3 head, bool have)
        {
            float now = Time.time, t = now - actAt;
            Vector3 body = Up(shown, K.Middle);
            if (act == Arrive)
            {
                if (Cue(0, 0f)) { Sfx.Play("rumble", home, 1f, 120f, 0.6f); Hazard(Zone, null, home, home, now, actAt + 0.8f, actAt + 2f, 10f, 14f, Vector3.one, "bmark", 0); }
                if (Cue(1, 1.4f)) { Sfx.Play("roar", home, 1f, 200f, K.Pitch); Burst("brock", home, 14, 16f, 1f); Ruins.Smash(Up(home, 2f), 12f, 6); for (int i = 0; i < 10; i++) Dust(home + Ahead(i * 36f) * 9f, 9f); }
            }
            else if (act == HurtAct) { if (Cue(0, 0f)) { Sfx.Play("break", body, 1f, 80f, 0.45f); Burst("brock", body, 22, 16f, 1.4f); Burst("lump", body, 6, 12f, 1.2f); } }
            else if (act == Roar) { if (Cue(0, 1f)) { RingAt(shown); Sfx.Play("slam", shown, 1f, 60f, 0.6f); } }
            else if (act == A1)                          // the ground cracks away from it in six lines
            {
                if (Cue(0, 0.2f)) for (int i = 0; i < 6; i++) LineOf("stone", Low(shown, gy), Ahead(facing + i * 60f), 5, 10f, 6f, actAt + 1.2f, 0.16f, 3f, 0.9f, 2.8f, "bmark");
                if (Cue(1, 1.1f)) { Sfx.Play("slam", shown, 1f, 60f, 0.6f); Dust(shown, 12f); Ruins.Smash(Up(shown, 2f), 10f, 4); }
            }
            else if (act == A2)                          // it curls up and rolls over you
            {
                if (Cue(0, 0f)) LineOf(null, Low(shown, aim.y), FlatWay(shown, aim), (int)Mathf.Clamp(Flat(aim, shown) / 7f + 3f, 3f, 10f), 5f, 7f, actAt + 0.9f, 0f, 5.5f, 0.01f, 1f, "bmark");
                if (t > 1f && t < 3f)
                {
                    if (have && Flat(head, shown) < 7f && head.y < shown.y + 13f) HurtMe(0, shown);
                    if (now > nextDust) { nextDust = now + 0.12f; Dust(shown, 9f); Sfx.Play("rumble", shown, 0.7f, 40f, 1.4f); Ruins.Smash(Up(shown, 2f), 8f, 3); }
                }
            }
            else if (act == A3)                          // a wall of stone around you, and one falls into the middle
            {
                if (Cue(0, 0.3f))
                {
                    int way = (int)(Rr() * 12f);
                    for (int i = 0; i < 12; i++) if (i != way && i != (way + 1) % 12) Place("stone", aim + Circle(i, 12, 9f), actAt + 1.1f, 3f, 2.6f, 9f, new Vector3(3.4f, 4.4f, 3.4f), "bmark");
                }
                if (Cue(1, 1.2f)) Throw("lump", Up(aim, 60f), aim, 1.7f, 7f, 0f, 5f, "bmark", 0);
            }
            else if (act == A4) { for (int i = 0; i < (raged ? 3 : 2); i++) if (Cue(i, 0.8f + i * 0.55f)) { RingAt(shown); Sfx.Play("slam", shown, 1f, 60f, 0.8f); Dust(shown, 11f); } }
            else if (act == A5) { for (int k = 0; k < OrderLength; k++) if (Cue(k, 0.8f + k * 0.95f)) ShowGlow(OrderOf(k), 0.7f); }
            else if (act == A6) for (int i = 0; i < 3; i++) if (Cue(i, 4.5f + i * 4f)) { RingAt(shown); Sfx.Play("slam", shown, 1f, 60f, 0.6f); }          // it does not just stand there
            if (act == A6) { if (health[3] > rightSeen) ShowGlow(OrderOf(health[3] - 1), 0.5f); rightSeen = health[3]; } else rightSeen = 0;
            if (moved > 3f && act != A2 && now > nextStep) { nextStep = now + 0.5f; Sfx.Play("step", shown, 1f, 35f, 0.5f); Dust(shown, 6f); }
        }

        private static void SamuraiActs(Vector3 head, bool have)
        {
            float now = Time.time, t = now - actAt;
            Vector3 body = Up(shown, K.Middle);
            if (act == Arrive)
            {
                if (Cue(0, 0f)) Sfx.Play("charge", home, 1f, 120f, 0.5f);
                if (t < 2.6f && now > nextDust) { nextDust = now + 0.05f; AddBit("bfluff", Up(home, Random.Range(0f, 16f)) + Random.insideUnitSphere * 5f, Random.insideUnitSphere * 2f, 1f, 2f, 2f, false); }
                if (Cue(1, 2.4f)) Sfx.Play("roar", body, 1f, 150f, K.Pitch);
            }
            else if (act == Roar) { if (Cue(0, 0.8f)) { Sfx.Play("slam", shown, 1f, 50f, 1.2f); RingAt(shown); } }
            else if (act == HurtAct) { if (Cue(0, 0f)) { Burst("iceshard", body, 10, 14f, 1.6f); parried = false; } }
            else if (act == A1)                          // the duel
            {
                if (Cue(0, 0f)) { parried = false; Sfx.Play("charge", body, 1f, 80f, 1.4f); }
                if (Cue(1, 0.95f))
                {
                    Sfx.Play("tink", Up(shown, 14f), 1f, 80f, 1.9f);
                    AddBit("burst", Up(shown, 14f), Vector3.zero, 0.35f, 1f, 14f, false);
                    if (have && Flat(head, aim) < 9f) { Plugin.Show("NOW!"); Shake(0.15f); }
                }
                if (!Cue(2, 1.75f)) return;
                Sfx.Play("throw", shown, 1f, 40f, 0.5f);
                if (have && !parried && (Flat(head, shown) < 9f || Flat(head, aim) < 5f) && head.y < shown.y + 16f) HurtMe(0, shown);
                Ruins.Smash(Up(aim, 2f), 7f, 3);
            }
            else if (act == A2)
            {
                if (!Cue(0, 0.8f)) return;
                int many = raged ? 2 : 1;
                Sfx.Play("throw", body, 1f, 40f, 0.7f);
                for (int j = -many; j <= many; j++) LineOf("slash", Low(shown, aim.y), Quaternion.Euler(0f, j * 22f, 0f) * FlatWay(shown, aim), 9, 8f, 5.5f, actAt + 1.1f, 0.07f, 3.3f, 0.25f, 3.2f, "zmark");
            }
            else if (act == A3)                          // he is gone, and stands behind you
            {
                if (Cue(0, 0.7f)) { Sfx.Play("launch", body, 1f, 40f, 1.8f); for (int i = 0; i < 12; i++) AddBit("bfluff", Up(shown, i * 1.4f) + Random.insideUnitSphere, Random.insideUnitSphere * 4f, 0.8f, 2f, 2f, false); }
                if (Cue(1, 1.05f)) { Sfx.Play("tink", body, 1f, 40f, 1.6f); Hazard(Zone, "slash", aim, aim, now, actAt + 1.9f, actAt + 2.15f, 8.5f, 9f, new Vector3(7f, 4f, 7f), "zmark", 0); }
                if (Cue(2, 1.9f)) Sfx.Play("throw", aim, 1f, 40f, 0.6f);
            }
            else if (act == A4)
            {
                for (int i = 0; i < (raged ? 14 : 9); i++)
                {
                    if (!Cue(i, 0.6f + i * 0.14f)) continue;
                    var p = new Vector3(aim.x + Mathf.Sin(i * 1.9f) * i * 1.1f, aim.y, aim.z + Mathf.Cos(i * 1.9f) * i * 1.1f);
                    Throw("iceshard", Up(p, 38f), p, 1.1f, 3.4f, 0f, 8f, "zmark", 0);
                }
            }
            else if (act == A5)
            {
                if (Cue(0, 0f)) { Sfx.Play("charge", Up(aim, 5f), 1f, 80f, 0.7f); Plugin.Show("Four of him! Only the real one has a shadow. Cut that one"); }
                if (Cue(1, 6f)) for (int i = 0; i < 4; i++) Hazard(Zone, "slash", GhostAt(i), GhostAt(i), now, actAt + 7f, actAt + 7.3f, 11f, 9f, new Vector3(8f, 4f, 8f), "zmark", 0);
                if (Cue(2, 7f)) Sfx.Play("throw", aim, 1f, 60f, 0.5f);
            }
        }

        /// <summary>Pillars, barrels, ghosts and glowing runes: every frame.</summary>
        private static void OwnTick()
        {
            float now = Time.time;
            if (kind == Ripper) { RipperTick(); return; }
            if (kind == Jack) { JackTick(); return; }
            if (kind == Kraken) { BarrelsTick(); return; }
            if (kind == Dragon)
                for (int i = 0; i < 4; i++)
                {
                    if (health[i] <= 0) { if (pillarGo[i] != null) { Burst("iceshard", Up(PillarAt(i), 6f), 12, 14f, 2.6f); Away(pillarGo[i]); pillarGo[i] = null; } continue; }
                    if (pillarGo[i] != null || now - born < 1f) continue;
                    var g = pillarGo[i] = Frost.IceSpike();
                    if (g == null) continue;
                    g.transform.SetPositionAndRotation(PillarAt(i), Quaternion.Euler(0f, i * 70f, 0f));
                    g.transform.localScale = new Vector3(3.6f, 3.8f, 3.6f);
                    Frost.Capsule(g.transform, Vector3.zero, new Vector3(0f, 3.6f, 0f), 0.8f);
                    Sfx.Play("spikes", PillarAt(i), 1f, 40f, 0.7f);
                }
            if (kind == Golem)
            {
                if (now >= glowEnds) { if (glow != null) { Away(glow); glow = null; } }
                else
                {
                    if (glow == null) glow = Thing("lightball");
                    if (glow != null) { glow.transform.position = SpotAt(glowAt); glow.transform.localScale = Vector3.one * (9f + 2f * Mathf.Sin(now * 20f)); }
                }
            }
            if (kind != Samurai) return;
            bool four = act == A5 && now - actAt < 7.6f;
            int real = RealOne, at = 0;
            for (int i = 0; i < 4; i++)
            {
                if (i == real) continue;
                int k = at++;
                if (!four) { if (twin[k] != null) { Away(twin[k]); twin[k] = null; } continue; }
                if (twin[k] == null) twin[k] = Thing("samurai");
                if (twin[k] == null) continue;
                Vector3 p = GhostAt(i);
                twin[k].transform.SetPositionAndRotation(Up(p, 0.3f * Mathf.Sin(now * 3f + i)), Quaternion.Euler(0f, YawOf(aim - p), 0f));
                twin[k].transform.localScale = Vector3.one * K.Scale;
            }
            if (!four) { if (shade != null) { Away(shade); shade = null; } return; }
            if (shade == null) shade = Thing("bmark");
            if (shade == null) return;
            shade.transform.position = Up(GhostAt(real), 0.15f);
            shade.transform.localScale = new Vector3(5f, 1f, 5f);
        }

        /// <summary>Golem and samurai: arms, legs and how they stand.</summary>
        private static void OwnLimbs(float t, float w, ref float sl, ref float sr, ref float el, ref float er, ref float zl, ref float zr, ref float hl, ref float hr, ref float kl, ref float kr, ref float pitch, ref float roll, ref float lift, ref float nod)
        {
            if (kind == Ripper) { RipperLimbs(t, w, ref sl, ref sr, ref el, ref er, ref zl, ref zr, ref hl, ref hr, ref kl, ref kr, ref pitch, ref roll, ref lift, ref nod); return; }
            if (kind == Jack) { JackLimbs(t, w, ref sl, ref sr, ref el, ref er, ref zl, ref zr, ref hl, ref hr, ref kl, ref kr, ref pitch, ref roll, ref lift, ref nod); return; }
            if (kind == Golem)
            {
                if (act == A1 || act == A4)
                {
                    float up = t < 1.1f ? Sm(t / 0.8f) : 0f, down = t < 1.9f ? Mathf.Clamp01((t - 1.1f) / 0.12f) : 0f;
                    sl = sr = -165f * up + 20f * down; el = er = -20f * up; pitch = -14f * up + 16f * down;
                }
                else if (act == A2)
                {
                    float k = Sm((t - 0.3f) / 0.5f) * (1f - Sm((t - 3.1f) / 0.4f));
                    sl = sr = -95f * k; el = er = -110f * k; hl = hr = -110f * k; kl = kr = 125f * k; nod = 40f * k;
                    if (t > 0.9f) lift = 0.35f * k;
                    pitch = t > 0.9f && t < 3.1f ? Mathf.Repeat((t - 0.9f) * 520f, 360f) : 0f;
                }
                else if (act == A3) { float k = t < 2.4f ? Sm(t / 0.5f) : 0f; sl = sr = -120f * k; zl = 25f * k; zr = -25f * k; el = er = -20f * k; }
                else if (act == A5) { sl = sr = -30f; zl = -42f; zr = 42f; el = er = -14f; nod = -8f; }          // so all its runes can be seen
                else if (act == A6) { sl = sr = 14f; zl = -26f; zr = 26f; el = er = -10f; hl = hr = -72f; kl = kr = 98f; lift = -0.42f; pitch = 16f; nod = 12f + 3f * Mathf.Sin(w * 0.4f); }          // on its knees: the runes are lower
                else if (act == HurtAct) { pitch = 10f * Mathf.Sin(t * 11f) * (1f - t / 3f); roll = 12f * Mathf.Sin(t * 8f) * (1f - t / 3f); sl = sr = -50f; el = er = -90f; }
                else if (act == Roar) { sl = sr = -150f; zl = 20f; zr = -20f; pitch = -12f; nod = -25f; }
                return;
            }
            if (act == A1)
            {
                float up = t < 1.62f ? Sm(t / 0.6f) : 0f, cut = Mathf.Clamp01((t - 1.62f) / 0.12f);
                sr = -165f * up + 25f * cut; er = -30f * up; sl = -110f * up + 10f * cut; el = -50f * up; zr = 14f * up; pitch = t > 1f && t < 1.6f ? 20f : 14f * cut; hl = -30f * up; hr = 20f * up;
            }
            else if (act == A2)
            {
                float up = t < 0.95f ? Sm(t / 0.6f) : 0f, cut = Mathf.Clamp01((t - 0.95f) / 0.15f);
                zr = 95f * up - 40f * cut; sr = -80f * up - 40f * cut; er = -20f; roll = 8f * up - (t < 1.6f ? 8f * cut : 0f);
            }
            else if (act == A3)
            {
                float up = t > 1f && t < 1.85f ? Sm((t - 1f) / 0.4f) : 0f, cut = Mathf.Clamp01((t - 1.85f) / 0.12f);
                sr = -170f * up + 20f * cut; er = -25f * up; pitch = 16f * cut;
            }
            else if (act == A4 || act == A5 || act == Arrive) { sr = -168f; er = -6f; sl = -25f; el = -60f; nod = -10f; }
            else if (act == HurtAct)
            {
                float k = Sm(t / 0.3f) * (1f - Sm((t - 5.4f) / 0.5f));
                hl = -80f * k; kl = 95f * k; hr = 5f * k; kr = 90f * k; lift = -0.4f * k; pitch = 18f * k; sr = -20f * k; zr = 30f * k; nod = 24f * k;
            }
            else if (act == Roar) { zl = -60f; zr = 60f; sl = sr = -30f; nod = -25f; pitch = -10f; }
            lift += 0.02f * Mathf.Sin(w * 0.5f);         // he floats a little
        }
    }
}
