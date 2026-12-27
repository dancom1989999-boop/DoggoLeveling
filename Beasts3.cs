// The Wall Ripper: only in Shiganshina. It tears the back wall in two, roars so that every house flies to the walls, and titans pour in.
// It wears four slabs of the wall: both shoulders, chest and back. Blades bounce off them. Put both hooks into one slab and hold on, and it tears off:
// you rip its armour the way it ripped the wall. Under each slab is a wound, and only wounds can be cut. health[0..3]: 1 = that slab is on.
// A wound stays open for 16 seconds, then it slams a new piece of the wall on it. At three quarters, half and a quarter of its health it roars,
// all four slabs are back, and more titans come in through the hole.
// The same as beasts3.inc of the Quest version.
using System.Collections.Generic;
using AoQShared;
using UnityEngine;

namespace DoggoLeveling
{
    internal static partial class Beasts
    {
        // It walks up to the wall from outside; the wall starts to move; it is open; it stands in the town and roars, and the houses fly; the first titans come.
        private const float RipWalk = 4f, RipTear = 7f, RipOpen = 11f, RipIn = 14.5f, RipFlood = 16.5f;
        private static readonly string[] SlabNames = { "right shoulder", "left shoulder", "chest", "back" };
        private static readonly System.Reflection.FieldInfo fHookL = Safe.Field(typeof(GrapplingHook), "leftHook"), fHookR = Safe.Field(typeof(GrapplingHook), "rightHook");
        private const float RipHold = 3f, RipWound = 16f;        // how long both hooks have to stay in a slab; how long a wound stays open
        private static readonly float[] RipStreet = { -26f, -13f, 34f, -8f, 30f, -22f };      // streets just inside the hole
        private static readonly float[] ripBack = new float[4];
        private static int ripLatch = -1, ripRegrown, ripGate;
        private static bool ripFlooded;
        private static float ripHold, ripNextFlood, ripSaid;

        /// <summary>Where it stands when it is through the wall.</summary>
        internal static readonly Vector3 RipperHome = new Vector3(0f, 0f, -395f);

        private static int SlabsOn { get { int n = 0; for (int i = 0; i < 4; i++) if (health[i] > 0) n++; return n; } }

        private static string RipperStatus()
        {
            int p = health[Core] * 100 / Mathf.Max(1, Most(Core)), slabs = SlabsOn;
            if (act == Arrive) return "Wall Ripper: it is tearing the back wall apart!";
            if (slabs == 4) return $"Wall Ripper: {p}% left. Put both hooks into a slab of wall on it and hold on, to tear it off";
            return $"Wall Ripper: {p}% left. {4 - slabs} wound{(slabs == 3 ? " is" : "s are")} open: cut {(slabs == 3 ? "it" : "them")}! {slabs} slab{(slabs == 1 ? " is" : "s are")} still on it";
        }

        private static void RipperStart() { ripLatch = -1; ripHold = 0f; ripRegrown = ripGate = 0; ripFlooded = false; ripNextFlood = 0f; for (int i = 0; i < 4; i++) ripBack[i] = 0f; }

        /// <summary>Host: the game's own titans, big ones. They come in through the hole in the wall: the places are on the streets just inside it.</summary>
        private static void Flood(int n)
        {
            int have = Plugin.Alive().Count;
            for (int i = 0; i < n && have + i < 16; i++)
            {
                var at = new Vector3(RipStreet[ripGate % 6] + Random.Range(-2f, 2f), home.y, -428f + (ripGate / 3 % 2) * 9f);
                ripGate++;
                Spawner.MakeAt(i % 3 == 2 ? "Abnormal" : "Normal", Random.Range(7f, 10f), at);
                Dust(new Vector3(at.x, home.y + 20f, -440f), 30f);
            }
            Sfx.Play("step", new Vector3(0f, home.y, -440f), 1f, 500f, 0.5f);
        }

        private static bool RipperHit(Vector3 p, float reach, int amount)
        {
            for (int k = 0; k < 4; k++)
            {
                if (Vector3.Distance(p, SpotAt(k)) > 9f + reach) continue;
                if (health[k] > 0) { Word("Your blade bounces off the stone! Put both hooks into this slab and hold on, to tear it off"); return false; }
                Plugin.Show("Wound hit! " + amount);
                Burst("bspark", p, 5, 9f, 1.4f);
                Sfx.Play("tink", p, 1f, 30f, Random.Range(0.6f, 0.8f));
                SayHit(k, amount);
                return true;
            }
            if (Flat(p, shown) < K.Wide + reach && p.y < shown.y + K.Top) Word(SlabsOn == 4 ? "Nothing cuts it. Tear a slab of wall off it with both hooks first" : "Only its open wounds can be cut");
            return false;
        }

        private static void RipperHeard(int what, int amount, int by)
        {
            if (what >= 300 && what < 304)               // someone tore a slab off
            {
                int k = what - 300;
                if (health[k] <= 0 || act == Arrive) return;
                health[k] = 0;
                ripBack[k] = Time.time + RipWound;
                Link.Announce($"{Games.Name(by)} tore the slab off its {SlabNames[k]}! Cut the wound under it, before it covers it again");
                Begin(HurtAct, pos);
                nextAttack = Time.time + Length[kind][HurtAct] + 0.5f;
                return;
            }
            if (what >= 0 && what < 4 && health[what] <= 0) Damage(Core, amount, by);
        }

        private static int RipperLead(float dt, Vector3 T, bool has, float d, float speed, ref Vector3 goal)
        {
            float now = Time.time, t = now - actAt, r = Random.value, age = now - born;
            int a = act;
            if (a == Arrive)
            {
                float z = t < RipWalk ? Mathf.Lerp(-560f, -500f, t / RipWalk) : t < RipOpen ? -500f : Mathf.Lerp(-500f, home.z, Sm((t - RipOpen) / (RipIn - RipOpen - 0.4f)));
                pos = new Vector3(0f, home.y, z);
                yaw = 0f;
                if (age > RipFlood && !ripFlooded) { ripFlooded = true; Flood(8); Link.Announce("Titans pour in through the hole in the wall!"); ripNextFlood = now + 25f; }
                return -1;
            }
            pos.y = gy;
            if (a < 0 && has && d > 6f) yaw = YawOf(T - pos);
            if (now > ripNextFlood && ripFlooded) { ripNextFlood = now + 18f; Flood(3); }
            for (int k = 0; k < 4; k++)
                if (health[k] <= 0 && now > ripBack[k])            // it slams a new piece of the wall on the wound
                {
                    health[k] = 1;
                    SendState(true);
                    Link.Announce($"The Wall Ripper covers its {SlabNames[k]} again");
                }
            int left = (int)(health[Core] * 4L / Mathf.Max(1, Most(Core))), step = left >= 3 ? 0 : 3 - left;      // 1, 2, 3: under three quarters, half, a quarter
            if (step > ripRegrown && health[Core] > 0 && (a < 0 || a == HurtAct || (a == Roar && t > 2f)))       // it tears new stone out of the wall
            {
                ripRegrown = step;
                for (int k = 0; k < 4; k++) health[k] = 1;
                if (a != Roar) { Begin(Roar, pos); nextAttack = now + Length[kind][Roar] + 0.5f; }
                Flood(4);
                SendState(true);
                Link.Announce(step == 3 ? "The Wall Ripper is nearly beaten: it is faster now, and all its slabs are back!" : "The Wall Ripper tears new slabs out of the wall, and more titans come in!");
                return -1;
            }
            if (a >= 0) return -1;
            float wait = ripRegrown >= 2 ? 0.5f : 1.2f;
            if (nextAttack > now + wait) nextAttack = now + wait;
            if (!(has && now > nextAttack))
            {
                if (has && d > 55f) { WalkTo(T, 10f * speed, dt); pos.x = Mathf.Clamp(pos.x, -300f, 300f); pos.z = Mathf.Clamp(pos.z, -420f, 380f); }
                return -1;
            }
            goal = new Vector3(T.x, gy, T.z);
            return d < 60f && lastAct != A2 && r < 0.55f ? A2 : d < 95f && lastAct != A3 && r < 0.7f ? A3 : A1;
        }

        private static void RipperActs()
        {
            float now = Time.time, t = now - actAt;
            Vector3 gap = new Vector3(0f, home.y, -447f), chest = Up(shown, K.Middle), feet = new Vector3(shown.x, gy, shown.z);
            if (act == Arrive)
            {
                if (Cue(0, 0f)) Sfx.Play("rumble", gap, 1f, 500f, 0.45f);
                if (t < RipWalk && now > nextStep)
                {
                    nextStep = now + 1.05f;
                    Sfx.Play("step", gap, 1f, 500f, 0.4f);
                    Shake(0.15f);
                    for (int i = 0; i < 6; i++) Dust(new Vector3(Random.Range(-60f, 60f), home.y + Random.Range(0f, 80f), -446f), 10f);
                }
                if (Cue(1, RipWalk)) { Sfx.Play("slam", gap, 1f, 500f, 0.5f); for (int i = 0; i < 10; i++) Dust(new Vector3(Random.Range(-8f, 8f), home.y + i * 9f, -446f), 14f); }
                if (t > RipWalk && t < RipTear && now > nextDust)
                {
                    nextDust = now + 0.22f;
                    var p = new Vector3(Random.Range(-6f, 6f), home.y + Random.Range(0f, 90f), -446f);
                    Dust(p, 12f);
                    Burst("brock", p, 3, 14f, 2.5f);
                    Sfx.Play("break", p, 0.8f, 400f, Random.Range(0.4f, 0.7f));
                }
                if (Cue(2, RipTear)) { Sfx.Play("roar", gap, 1f, 600f, K.Pitch); Sfx.Play("break", gap, 1f, 600f, 0.3f); Shake(0.6f); }
                if (t > RipTear && t < RipOpen + 0.5f && now > nextDust)       // stones fall out of the tear
                {
                    float wide = 13f + 38f * Sm((t - RipTear) / (RipOpen - RipTear));
                    nextDust = now + 0.1f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var p = new Vector3(s * wide, home.y + Random.Range(5f, 88f), Random.Range(-462f, -448f));
                        AddBit(Random.value < 0.5f ? "brock" : "lump", p, new Vector3(-s * Random.Range(2f, 10f), Random.Range(-2f, 6f), Random.Range(2f, 14f)), 3f, Random.Range(2.5f, 6f), 0.02f, true);
                        Dust(p, 13f);
                    }
                    if (Random.value < 0.3f) Sfx.Play("rumble", gap, 0.9f, 500f, Random.Range(0.5f, 0.9f));
                }
                if (t > RipOpen && t < RipIn && now > nextStep) { nextStep = now + 0.9f; Sfx.Play("step", shown, 1f, 400f, 0.4f); Dust(shown, 30f); Shake(0.2f); }
                if (Cue(3, RipIn))                       // the roar that throws the houses
                {
                    Sfx.Play("roar", chest, 1f, 800f, K.Pitch * 0.8f);
                    Shake(1f);
                    for (int i = 0; i < 24; i++) AddBit("bdust", Up(shown, 2f), Ahead(i * 15f) * 60f, 2.2f, 8f, 14f, false);
                    if (Games.Host) Link.Announce("The Wall Ripper roars, and every house flies to the walls!");
                }
                return;
            }
            if (act == HurtAct) { if (Cue(0, 0f)) { Sfx.Play("break", chest, 1f, 300f, 0.4f); Sfx.Play("roar", chest, 0.8f, 300f, K.Pitch * 1.3f); Burst("brock", chest, 16, 20f, 4f); } }
            else if (act == Roar)
            {
                if (Cue(0, 0.6f)) { Sfx.Play("roar", chest, 1f, 600f, K.Pitch); Shake(0.8f); for (int i = 0; i < 16; i++) AddBit("bdust", Up(shown, 2f), Ahead(i * 22.5f) * 45f, 1.8f, 8f, 12f, false); }
                if (Cue(1, 2.2f)) for (int i = 0; i < 2; i++) { Burst("brock", SpotAt(i), 12, 14f, 3f); Sfx.Play("slam", SpotAt(i), 1f, 300f, 0.7f); }
            }
            else if (act == A1)                          // it throws pieces of the wall
            {
                if (!Cue(0, 0.7f)) return;
                Sfx.Play("rumble", chest, 1f, 300f, 0.8f);
                for (int i = 0; i < 9 + ripRegrown * 3; i++)
                {
                    float w = Rr() * 2f * Mathf.PI, far = i > 0 ? 12f + Rr() * 34f : 0f;
                    var b = new Vector3(aim.x + Mathf.Sin(w) * far, aim.y, aim.z + Mathf.Cos(w) * far);
                    Hazard(Shot, "lump", Up(shown, 62f), b, now + i * 0.16f, now + 2.3f + i * 0.16f, 0f, 9f, 34f, Vector3.one * 6f, "bmark", 0);
                }
            }
            else if (act == A2)                          // it stamps: be off the ground
            {
                if (Cue(0, 0f)) { Hazard(Zone, null, feet, shown, now, actAt + 1.7f, actAt + 2f, 75f, 9f, Vector3.one, "bmark", 0); Sfx.Play("rumble", shown, 1f, 300f, 0.6f); }
                if (Cue(1, 1.7f)) { Sfx.Play("slam", shown, 1f, 500f, 0.4f); Shake(0.4f); for (int i = 0; i < 20; i++) AddBit("bdust", Up(shown, 1f), Ahead(i * 18f) * 50f, 1.5f, 7f, 12f, false); }
            }
            else if (act == A3)                          // its claws sweep over the ground in front of it
            {
                if (Cue(0, 0.2f))
                {
                    float mid = YawOf(aim - shown);
                    for (int i = 0; i < 9; i++)
                    {
                        Vector3 p = feet + Ahead(mid - 64f + i * 16f) * (50f + i % 2 * 22f);
                        Hazard(Zone, null, p, p, now, actAt + 1.5f + i * 0.07f, actAt + 1.8f + i * 0.07f, 15f, 34f, Vector3.one, "bmark", 0);
                    }
                }
                if (Cue(1, 1.5f)) { Sfx.Play("slam", shown, 1f, 400f, 0.9f); Dust(shown + Ahead(facing) * 50f, 30f); }
            }
        }

        /// <summary>Both of my hooks hold on to something: where.</summary>
        private static bool HooksAt(out Vector3 left, out Vector3 right)
        {
            left = right = Vector3.zero;
            var pm = PlayerManager.instance;
            var gh = pm != null && pm.player != null ? pm.player.GetComponent<GrapplingHook>() : null;
            if (gh == null || !StaticVariables.leftHooked || !StaticVariables.rightHooked) return false;
            GameObject a = Safe.Get<GameObject>(gh, fHookL), b = Safe.Get<GameObject>(gh, fHookR);
            if (a == null || b == null) return false;
            left = a.transform.position;
            right = b.transform.position;
            return true;
        }

        /// <summary>Everyone, every frame: the wall and the houses, its slabs, and my own hooks in a slab.</summary>
        private static void RipperTick()
        {
            float now = Time.time, age = now - born, dt = Mathf.Min(Time.deltaTime, 0.1f);
            Rip.Drive(Mathf.Clamp01((age - RipTear) / (RipOpen - RipTear)), age >= RipIn ? born + RipIn : 0f);
            for (int i = 0; i < 4; i++)
            {
                bool still = health[i] > 0;
                if (had[i] != still)
                {
                    Vector3 c = SpotAt(i);
                    had[i] = still;
                    Sfx.Play(still ? "slam" : "break", c, 1f, 300f, 0.5f);
                    Burst("brock", c, 14, 18f, 3f);
                    if (!still) AddBit("wallslab", c, (c - Up(shown, K.Middle)).normalized * 16f + Vector3.up * 6f, 4f, 14f, 0.02f, true);
                }
                if (still != legShown[i]) { legShown[i] = still; if (part.TryGetValue("5678"[i], out var slab) && slab != null) slab.gameObject.SetActive(still); }
            }
            if (act == Arrive || !HooksAt(out var l, out var r)) { ripLatch = -1; ripHold = 0f; return; }
            if (ripLatch < 0)
                for (int k = 0; k < 4; k++)
                    if (health[k] > 0 && Vector3.Distance(l, SpotAt(k)) < 13f && Vector3.Distance(r, SpotAt(k)) < 13f) { ripLatch = k; ripHold = 0f; Sfx.Me("tink", 0.6f); break; }
            if (ripLatch < 0) return;
            if (health[ripLatch] <= 0) { ripLatch = -1; return; }      // someone else was faster
            if (Vector3.Distance(l, SpotAt(ripLatch)) > 17f || Vector3.Distance(r, SpotAt(ripLatch)) > 17f) { ripLatch = -1; ripHold = 0f; Plugin.Show("A hook came loose: both hooks have to stay in the slab"); return; }
            ripHold += dt;
            if (now > ripSaid)
            {
                ripSaid = now + 0.5f;
                Shake(0.3f);
                Plugin.Show($"Tearing the slab off its {SlabNames[ripLatch]}... {Mathf.RoundToInt(Mathf.Clamp01(ripHold / RipHold) * 100f)}%");
                Burst("brock", SpotAt(ripLatch), 3, 8f, 1.5f);
            }
            if (ripHold < RipHold) return;
            SayHit(300 + ripLatch, 1);
            ripLatch = -1;
            ripHold = -1f;                               // not at once again
        }

        private static void RipperLimbs(float t, ref float sl, ref float sr, ref float el, ref float er, ref float zl, ref float zr, ref float hr, ref float kr, ref float pitch, ref float roll, ref float nod)
        {
            if (act == Arrive)
            {
                if (t > RipWalk && t < RipOpen)          // its claws are in the wall, and it pulls it apart
                {
                    float pull = Sm((t - RipTear) / (RipOpen - RipTear));
                    sl = sr = -95f; el = er = -18f - 30f * pull; zl = 8f - 62f * pull; zr = -8f + 62f * pull; pitch = 10f - 14f * pull + (t < RipTear ? 2f * Mathf.Sin(t * 14f) : 0f); nod = -6f;
                }
                else if (t >= RipIn) { float k = Sm((t - RipIn) / 0.5f); sl = sr = -40f * k; zl = -60f * k; zr = 60f * k; el = er = -30f * k; pitch = -14f * k; nod = -28f * k; }
            }
            else if (act == HurtAct) { pitch = 8f * Mathf.Sin(t * 9f) * (1f - t / 3f); roll = 9f * Mathf.Sin(t * 7f) * (1f - t / 3f); sl = sr = -40f; el = er = -70f; nod = 14f; }
            else if (act == Roar) { float k = Sm(t / 0.6f) * (1f - Sm((t - 4f) / 0.8f)); sl = sr = -40f * k; zl = -60f * k; zr = 60f * k; el = er = -30f * k; pitch = -14f * k; nod = -28f * k; }
            else if (act == A1) { float up = t < 0.9f ? Sm(t / 0.6f) : 0f, down = t < 2f ? Mathf.Clamp01((t - 0.9f) / 0.2f) : 0f; sl = sr = -170f * up - 40f * down; el = er = -30f * up; pitch = -10f * up + 18f * down; }
            else if (act == A2) { float up = t < 1.6f ? Sm(t / 1.2f) : 0f, down = t < 2.4f ? Mathf.Clamp01((t - 1.6f) / 0.12f) : 0f; hr = -70f * up; kr = 80f * up; pitch = -6f * up + 10f * down; roll = -5f * up; sl = sr = -20f * down; }
            else if (act == A3) { float back = t < 1.4f ? Sm(t / 1.2f) : 0f, sweep = t < 2.6f ? Mathf.Clamp01((t - 1.4f) / 0.5f) : 0f; sr = -70f * (back + sweep); zr = 70f * back - 80f * sweep; er = -15f; pitch = 22f * (back + sweep); roll = 10f * back - 14f * sweep; sl = -20f; }
        }
    }
}
