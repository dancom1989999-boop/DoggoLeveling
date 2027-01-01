// What all the bosses that come with a flare share: how they get you, how a cut looks and sounds, their voices, their glance, and where they stand when there are several at once.
// The same as kit.c of the Quest version.
using System;
using AoQShared;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Kit
    {
        // ---- they get you like one of the game's own bosses (NetworkArmouredTitanController.PlayerCrushed) ----
        internal static void Kills(string words, int boss)
        {
            var pm = PlayerManager.instance;
            Plugin.Show(words);
            if (boss > -2) Records.ByBoss(boss);                 // -2: not a boss, a flare
            if (pm.loadCurrentScene != null) pm.loadCurrentScene.ResetPlayer();
            try
            {
                var me = pm.networkPlayer;
                if (me == null) return;
                var a = me.GetComponent<NetworkAssign>(); if (a != null) a.KilledByBoss();      // blood, for everyone
                var b = me.GetComponent<NetworkBlades>(); if (b != null) b.grabbed(1);
            }
            catch (Exception e) { Safe.WarnOnce("kitkill", "a boss got you: " + e); }
        }

        // ---- a cut: blood where it is, and never the same sound twice in a row ----
        private static int lastCut;
        private static float cutAt, dullAt;
        /// <summary>SpearNow: a thunder spear goes off just now, and what it hurts shows the game's own number. SpearHit: it has hurt something.</summary>
        internal static bool SpearNow, SpearHit;
        internal static void Cut(Vector3 at, float amount)
        {
            if (SpearNow && !SpearHit) { SpearHit = true; Cuts.Number(Mathf.RoundToInt(amount)); }
            Ape.Blood(at, amount > 700f ? 12 : 5);
            if (Time.time - cutAt < 0.07f) return;                   // both blades at once
            cutAt = Time.time;
            int k = UnityEngine.Random.Range(1, 5); if (k == lastCut) k = 5; lastCut = k;
            Sfx.Play("cut" + k, at, 0.9f, 7f, UnityEngine.Random.Range(0.88f, 1.1f) * (amount > 700f ? 0.85f : 1f));
        }
        /// <summary>A place where nothing can hurt him.</summary>
        internal static void Dull(Vector3 at)
        {
            if (Time.time - dullAt < 0.25f) return;
            dullAt = Time.time;
            Sfx.Play("cutdull", at, 0.5f, 4f, UnityEngine.Random.Range(0.85f, 1.2f));
        }

        // ---- voices ----
        /// <summary>The voice of one of them. For everything he says there are several sounds, and he doesn't take the last one again.</summary>
        internal sealed class Voice
        {
            private readonly string[][] files; private readonly float[] loud, pitch; private readonly int[] last;
            private AudioSource from; private string name; private float free;
            internal Voice(string all, float[] loud, float[] pitch) { files = Array.ConvertAll(all.Split('|'), x => x.Split(',')); this.loud = loud; this.pitch = pitch; last = new int[files.Length]; }
            internal int Count => files.Length;
            internal bool Busy => Time.time < free;
            internal void Say(int what, Vector3 at, float near, float seconds = 1.2f)
            {
                var f = files[what];
                int k = f.Length < 2 ? 0 : (last[what] + UnityEngine.Random.Range(1, f.Length)) % f.Length;
                last[what] = k; Stop(); name = f[k]; free = Time.time + seconds;
                from = Sfx.Play(name, at, loud[what], near, pitch[what] * UnityEngine.Random.Range(0.95f, 1.05f));
            }
            internal void Follow(Vector3 at) { if (name != null) Sfx.Follow(from, name, at); }
            internal void Stop() { if (name != null) Sfx.Stop(from, name); name = null; }
        }

        // ---- his glance, his weight and how he takes a blow: on top of the moves ----
        internal sealed class Life
        {
            private Vector3 ahead = Vector3.forward; private bool known; private float up, side, lean, pitch, spin, was, look; private Vector3 bend, speed, last;
            internal void Clear() { known = false; up = side = lean = pitch = spin = look = 0f; bend = speed = Vector3.zero; }
            /// <summary>Something has hit him there: he gives way.</summary>
            internal void Struck(Transform root, Vector3 at, float how)
            {
                var way = root.InverseTransformPoint(at); way.y = 0f; way = way.sqrMagnitude < 0.01f ? Vector3.back : way.normalized;
                speed += new Vector3(-way.z, 0f, way.x) * how;
            }
            /// <param name="eyes">what he looks at</param><param name="looks">how much, 0 to 1</param><param name="gives">how much his back moves with his weight, 0 to 1</param><param name="slow">1 for 20 metres, more for a bigger one</param>
            internal void Move(Transform root, Transform[] bone, int[] parent, Quaternion[] rest, int chest, int neck, int head, Vector3 eyes, float looks, float gives, float slow, float dt)
            {
                if (!known)
                {
                    var q = Quaternion.identity; for (int b = head; b >= 0; b = parent[b]) q = rest[b] * q;
                    ahead = Quaternion.Inverse(q) * Vector3.forward; known = true; was = root.eulerAngles.y; last = root.position;
                }
                float turn = Mathf.DeltaAngle(was, root.eulerAngles.y) / dt; was = root.eulerAngles.y;
                var go = root.InverseTransformDirection(root.position - last) / dt; last = root.position;
                lean = Mathf.Lerp(lean, Mathf.Clamp(-turn * 0.09f, -8f, 8f), 1f - Mathf.Exp(-3f * dt / slow));
                float fast = Mathf.Clamp(go.z, -30f, 40f); pitch = Mathf.Lerp(pitch, Mathf.Clamp((fast - spin) * 0.9f, -9f, 9f), 1f - Mathf.Exp(-5f * dt / slow)); spin = Mathf.Lerp(spin, fast, 1f - Mathf.Exp(-2.5f * dt / slow));
                float stiff = 70f / slow; speed += (-bend * stiff - speed * (stiff * 0.055f + 2.2f)) * dt; bend = Vector3.ClampMagnitude(bend + speed * dt, 14f);
                int low = chest; while (parent[low] > 0) low = parent[low];      // the first bone above the hips
                if (gives > 0f) { var d = root.rotation * Quaternion.Euler(new Vector3(pitch, 0f, lean) * gives + bend) * Quaternion.Inverse(root.rotation); bone[low].rotation = d * bone[low].rotation; }
                look = Mathf.MoveTowards(look, looks, dt * 2.2f / slow);
                if (look <= 0f) { up = side = 0f; return; }
                var to = root.InverseTransformDirection(eyes - bone[head].position); var now = root.InverseTransformDirection(bone[head].rotation * ahead);
                float wantSide = Mathf.DeltaAngle(Mathf.Atan2(now.x, now.z) * Mathf.Rad2Deg, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), wantUp = Mathf.Atan2(now.y, new Vector2(now.x, now.z).magnitude) * Mathf.Rad2Deg - Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                if (Mathf.Abs(wantSide) > 115f) { wantSide = 0f; wantUp = 0f; }      // behind him
                float k = 1f - Mathf.Exp(-5.5f * dt / slow);
                side = Mathf.Lerp(side, Mathf.Clamp(wantSide, -68f, 68f), k); up = Mathf.Lerp(up, Mathf.Clamp(wantUp, -48f, 38f), k);
                Turns(root, bone[chest], 0.18f); Turns(root, bone[neck], 0.34f); Turns(root, bone[head], 0.48f);
            }
            private void Turns(Transform root, Transform b, float part) { b.rotation = root.rotation * Quaternion.Euler(0f, side * look * part, 0f) * Quaternion.Inverse(root.rotation) * b.rotation; var x = Vector3.Cross(Vector3.up, Flat(root, side * look)); b.rotation = Quaternion.AngleAxis(up * look * part, x) * b.rotation; }
            private static Vector3 Flat(Transform root, float side) => Quaternion.Euler(0f, root.eulerAngles.y + side, 0f) * Vector3.forward;
        }

        // ---- several at once ----
        private static readonly float[] wide = { 9f, 8f, 5f, 30f, 60f, 22f, 90f };           // Beast, Attack, Jaw, Colossal, Rod Reiss, Ymir, Eren
        internal const int Kinds = 7;
        // Rod Reiss, Ymir and Eren are like the two Jaw Titans: one flare, one place in the menu, and the host chooses who comes. Only one of them at a time.
        internal static readonly string[] Giants = { "Rod Reiss", "Ymir", "Eren" };
        internal static int Giant { get => Mathf.Clamp(Progress.Get("set_giant"), 0, 2); set => Progress.Put("set_giant", value); }
        internal static int GiantNow => Frost.RodTitan + Giant;
        internal static bool AGiant { get { for (int i = 4; i < Kinds; i++) if (Is(i) || Comes(i)) return true; return false; } }
        internal static bool Is(int i) => i == 0 ? Ape.Here : i == 1 ? Eren.Here : i == 2 ? Jaw.Here : i == 3 ? Colossal.Here : i == 4 ? Rod.Here : i == 5 ? Ymir.Here : Founder.Here;
        internal static Vector3 At(int i) => i == 0 ? Ape.At : i == 1 ? Eren.At : i == 2 ? Jaw.At : i == 3 ? Colossal.At : i == 4 ? Rod.At : i == 5 ? Ymir.At : Founder.At;
        internal static Vector3 Nearest(Vector3 me) { var p = Vector3.zero; float d = 1e9f; for (int i = 0; i < Kinds; i++) if (Is(i) && Vector3.Distance(At(i), me) < d) { d = Vector3.Distance(At(i), me); p = At(i); } return p; }
        internal static int Many { get { int n = 0; for (int i = 0; i < Kinds; i++) if (Is(i)) n++; return n; } }
        /// <summary>A part of one of them.</summary>
        internal static bool Part(Collider c) => Ape.Is(c) || Eren.Is(c) || Jaw.Is(c) || Colossal.Is(c) || Rod.Is(c) || Ymir.Is(c) || Founder.Is(c);
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        /// <summary>Where the next one can come: the place itself, or next to those who are there already.</summary>
        internal static Vector3 Free(int me, Vector3 place)
        {
            for (int ring = 0; ring < 4; ring++)
                for (int k = 0; k < (ring == 0 ? 1 : 12); k++)
                {
                    var p = place + Quaternion.Euler(0f, k * 30f + ring * 11f, 0f) * Vector3.forward * (ring * 32f);
                    bool ok = true;
                    for (int i = 0; i < Kinds && ok; i++) if (i != me && Is(i) && Flat(At(i), p) < wide[i] + wide[me] + 8f) ok = false;
                    if (!ok) continue;
                    if (ring == 0) return place;
                    p.y = Frost.Ground(p, place.y);
                    if (Mathf.Abs(p.y - place.y) < 7f && Ways.Ground(p)) return p;
                }
            return place;
        }
        /// <summary>For the host: two of them don't stand in one another.</summary>
        internal static Vector3 Apart(int me, Vector3 p, float dt)
        {
            for (int i = 0; i < Kinds; i++)
            {
                if (i == me || !Is(i)) continue;
                var d = p - At(i); d.y = 0f; float far = d.magnitude, least = (wide[i] + wide[me]) * 0.8f;
                if (far >= least || wide[me] > wide[i] * 2f) continue;      // the great one doesn't care
                p = Ways.Step(p, p + (far < 0.1f ? Vector3.right : d / far) * Mathf.Min(9f * dt, least - far));
            }
            return p;
        }

        // ---- how they come and how they go ----
        // First there are signs of it, 2.7 seconds, for everyone: the light on the ground, arcs, the air that is sucked in. Then the great bolt, and he grows out of the steam.
        // When he goes away: steam out of all of him, the bolt, and he shrinks into it. When he is beaten he turns into steam, slowly.
        internal const float Signs = 2.7f, Grows = 0.55f, Leaves = 1.9f, Fades = 4.5f;
        private sealed class Omen { internal int Which; internal Vector3 At; internal float From, Next, Bolt; internal bool Mine; }
        private static readonly System.Collections.Generic.List<Omen> omens = new System.Collections.Generic.List<Omen>();
        private static readonly float[] tall = { 22f, 22f, 10f, 107f, 40f, 80f, 120f };
        private static readonly Color32[] light = { new Color32(0xFF, 0xC8, 0x78, 0xFF), new Color32(0xFF, 0xE8, 0x9A, 0xFF), new Color32(0x9A, 0xCC, 0xFF, 0xFF), new Color32(0xFF, 0x9A, 0x50, 0xFF), new Color32(0xFF, 0x60, 0x20, 0xFF), new Color32(0xE8, 0xE0, 0xB0, 0xFF), new Color32(0xFF, 0xD0, 0xA0, 0xFF) };
        private static Color32 Faint(int i, float a) { var c = light[i]; c.a = (byte)Mathf.Clamp(a * 255f, 0f, 255f); return c; }
        internal static bool Comes(int i) { foreach (var o in omens) if (o.Which == i) return true; return false; }
        internal static bool AnyComes => omens.Count > 0;
        internal static void Clear() { omens.Clear(); flung = Vector3.zero; }

        // ---- a great blast: it tears you off your ropes and throws you far away, but it does not kill ----
        private static Vector3 flung; private const float Slows = 1.7f;
        /// <summary>I fly about so many metres, away from there. New hooks work at once: they stop the flight.</summary>
        internal static void Fling(Vector3 me, Vector3 from, float metres)
        {
            if (Gym.Inside || StaticVariables.killed || StaticVariables.grabbed) return;
            var away = me - from; away.y = 0f; if (away.sqrMagnitude < 0.01f) away = Around(1f);
            flung = away.normalized * metres * Slows + Vector3.up * Mathf.Min(26f, 8f + metres * 0.3f);
            var gh = PlayerManager.instance != null && PlayerManager.instance.player != null ? PlayerManager.instance.player.GetComponent<GrapplingHook>() : null;
            if (gh != null) try { if (StaticVariables.rightFired) gh.ReturnRightHook(); if (StaticVariables.leftFired) gh.ReturnLeftHook(); } catch (Exception e) { AoQShared.Safe.WarnOnce("flinghooks", "the hooks: " + e.Message); }
            Bits.Buzz(true, 1f, 0.5f); Bits.Buzz(false, 1f, 0.5f);
        }
        private static void Flies()
        {
            if (flung.sqrMagnitude < 1f || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed) { flung = Vector3.zero; return; }
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Bits.Push(flung * dt); flung *= Mathf.Exp(-Slows * dt);
        }
        /// <summary>For the host: he is on his way.</summary>
        internal static void Call(int which, Vector3 at)
        {
            at = Free(which, at);
            foreach (var o in omens) if ((o.At - at).magnitude < wide[which] + wide[o.Which]) at += Vector3.right * (wide[which] + wide[o.Which] + 8f);
            at.y = Frost.Ground(at, at.y);
            Link.SendOwn("kit", 0, which, at);
            Signs_(which, at, true);
        }
        internal static void Cancel(int which) { bool had = omens.RemoveAll(o => o.Which == which) > 0; if (had && Games.Host) Link.SendOwn("kit", 1, which); }
        private static void Signs_(int which, Vector3 at, bool mine)
        {
            omens.RemoveAll(o => o.Which == which);
            omens.Add(new Omen { Which = which, At = at, From = Time.time, Mine = mine });
            Ape.Borrow();
            Sfx.Play("bossomen", at + Vector3.up * 4f, 1f, which >= 3 ? 260f : 130f, which >= 3 ? 0.8f : which == 2 ? 1.2f : 1f);
            Plugin.Show(which == 6 ? "The ground is shaking... something enormous is coming!" : which == 5 ? "It is getting very quiet..." : which == 3 || which == 4 ? "The air is getting hot... get away!" : which == 2 ? "Something fast is coming..." : "Something great is coming...");
        }
        internal static bool Message(Photon.Realtime.Player from, string what, object[] d)
        {
            if (what != "kit") return false;
            if (!from.IsMasterClient || Games.Host || d.Length < 3 || !(d[1] is int op) || !(d[2] is int which) || which < 0 || which >= Kinds) return true;
            if (!Parts.Here(Parts.Bosses)) { Parts.Used(Parts.Bosses); return true; }
            if (op == 0) { if (d.Length > 3 && d[3] is Vector3 at && at.sqrMagnitude < 1e8f && !Is(which)) Signs_(which, at, false); }
            else if (op == 1) omens.RemoveAll(o => o.Which == which);
            return true;
        }
        /// <summary>Lightning out of light: a jagged line of it from the ground up, white inside and with the colour of the boss around it.</summary>
        private static void Arc(int which, Vector3 at, float high, float life)
        {
            int n = Mathf.Clamp(Detail.Much(26), 12, 40); float step = high / n; var p = at; var lean = UnityEngine.Random.insideUnitSphere * 0.35f; lean.y = 0f;
            for (int i = 0; i <= n; i++)
            {
                float thin = 1f - 0.55f * i / n;
                Air.Add(Air.Glow, true, p, Vector3.zero, life, step * 3.4f * thin, step * 2.4f * thin, 0f, 0f, 0f, new Color32(0xFF, 0xFF, 0xFA, 0xFF));
                if (i % 2 == 0) Air.Add(Air.Glow, true, p, Vector3.zero, life * 1.6f, step * 8f * thin, step * 6f * thin, 0f, 0f, 0f, Faint(which, 0.4f));
                var side = UnityEngine.Random.insideUnitSphere * step * 0.85f; side.y = 0f; p += Vector3.up * step + lean * step + side;
            }
        }
        private static Vector3 Around(float r) { float a = UnityEngine.Random.Range(0f, 6.283f); return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r; }
        internal static void Tick()
        {
            if (!Photon.Pun.PhotonNetwork.InRoom) { Clear(); return; }
            Flies();
            for (int i = omens.Count - 1; i >= 0; i--)
            {
                var o = omens[i]; float t = Time.time - o.From, k = Mathf.Clamp01(t / Signs), r = wide[o.Which] * 1.3f, high = tall[o.Which];
                if (t > Signs + (o.Mine ? 0f : 1.2f)) { omens.RemoveAt(i); if (o.Mine && Games.Host) Frost.Arrives(o.Which, o.At); continue; }
                if (t > Signs) continue;
                if (Time.time > o.Next)
                {
                    o.Next = Time.time + 0.06f;
                    Air.Add(Air.Glow, true, o.At + Vector3.up, Vector3.zero, 0.2f, r * (0.8f + 1.6f * k) * UnityEngine.Random.Range(0.85f, 1.15f), r * (0.8f + 1.6f * k), 0f, 0f, 0f, Faint(o.Which, 0.12f + 0.4f * k * k));      // the light on the ground
                    for (int n = Detail.Much(2); n > 0; n--)         // the air is sucked in and goes up
                    {
                        var off = Around(r * UnityEngine.Random.Range(1.5f, 3f));
                        Air.Smoke(o.At + off + Vector3.up * UnityEngine.Random.Range(0.5f, 3f), -off * (0.7f + 1.1f * k) + Vector3.up * (2f + high * 0.12f * k), r * 0.45f, 1.1f, new Color32(0xC8, 0xC0, 0xB6, (byte)(60 + 90 * k)));
                    }
                    Air.Add(Air.Star, true, o.At + Around(r * UnityEngine.Random.value * 1.6f) + Vector3.up * 0.3f, Vector3.up * (4f + 14f * k) + UnityEngine.Random.insideUnitSphere * 2f, UnityEngine.Random.Range(0.5f, 1.1f), 0.14f + high * 0.004f, 0.03f, 5f, 0.4f, -2f, light[o.Which]);
                }
                if (Time.time > o.Bolt)                              // small arcs, more and more of them
                {
                    o.Bolt = Time.time + Mathf.Lerp(0.5f, 0.09f, k);
                    var p = o.At + Around(r * UnityEngine.Random.Range(0.1f, 1.2f));
                    Arc(o.Which, p, Mathf.Lerp(0.25f, 0.8f, k) * high * UnityEngine.Random.Range(0.6f, 1.2f), 0.13f);
                    Air.Add(Air.Glow, true, p + Vector3.up, Vector3.zero, 0.16f, r * 0.9f, r * 0.3f, 0f, 0f, 0f, Faint(o.Which, 0.55f));
                    Sfx.Play("sparks", p, 0.35f + 0.4f * k, 30f, UnityEngine.Random.Range(0.8f, 1.5f));
                }
                if (k > 0.75f) { var pm = PlayerManager.instance; if (pm != null && pm.centerEyeAnchor != null && Vector3.Distance(pm.centerEyeAnchor.transform.position, o.At) < 60f) { Bits.Buzz(true, (k - 0.75f) * 2f, 0.05f); Bits.Buzz(false, (k - 0.75f) * 2f, 0.05f); } }
            }
        }

        /// <summary>The great bolt: a flash, a ring that runs over the ground, and a column of steam as high as he is.</summary>
        internal static void Burst(int which, Vector3 at, float how = 1f)
        {
            float r = wide[which] * how, high = tall[which] * how; var mid = at + Vector3.up * high * 0.5f;
            if (Ape.Fx("Lightning", at + Vector3.up * 0.03f, Mathf.Clamp(high / 6f, 2.5f, 12f), 6f) == null) Arc(which, at, high * 4f, 0.45f);
            for (int i = 0; i < 4; i++) Arc(which, at + Around(r * UnityEngine.Random.Range(0.4f, 1.3f)), high * UnityEngine.Random.Range(1.6f, 3f), UnityEngine.Random.Range(0.18f, 0.4f));
            Air.Add(Air.Glow, true, mid, Vector3.zero, 0.35f, high * 3.2f, high * 5f, 0f, 0f, 0f, new Color32(0xFF, 0xFF, 0xF4, 0xFF));
            Air.Add(Air.Glow, true, mid, Vector3.zero, 1.1f, high * 2f, high * 3f, 0f, 0f, 0f, Faint(which, 0.8f));
            int n = Detail.Much(26);
            for (int i = 0; i < n; i++)
            {
                var d = Quaternion.Euler(0f, i * 360f / n + UnityEngine.Random.Range(-7f, 7f), 0f) * Vector3.forward;
                Air.Smoke(at + d * r * 0.5f + Vector3.up * 1.5f, d * (18f + r * 2.2f) + Vector3.up * 1.5f, 5f + r * 0.7f, 1.7f, i % 3 == 0 ? new Color32(0xB4, 0xA4, 0x90, 0xB0) : new Color32(0xE8, 0xE4, 0xDE, 0xB4));
                Air.Smoke(at + d * r * UnityEngine.Random.Range(0.1f, 0.7f) + Vector3.up * high * UnityEngine.Random.Range(0.05f, 1f), d * UnityEngine.Random.Range(2f, 6f) + Vector3.up * high * 0.18f, 4f + high * 0.24f, UnityEngine.Random.Range(1.4f, 2.6f), new Color32(0xF2, 0xEE, 0xE8, 0xDC));
                if (i % 2 == 0) Air.Add(Air.Star, true, mid + UnityEngine.Random.insideUnitSphere * r, d * UnityEngine.Random.Range(10f, 26f) + Vector3.up * UnityEngine.Random.Range(4f, 18f), UnityEngine.Random.Range(0.7f, 1.6f), 0.3f + high * 0.006f, 0.04f, 6f, 0.5f, 9f, light[which]);
            }
            Ape.Torn(at, Mathf.Clamp(r * 0.12f, 0.7f, 3.2f));
            Sfx.Play("bossarrive", at + Vector3.up * 5f, 1f, which == 3 ? 400f : 200f, which == 3 ? 0.75f : which == 2 ? 1.25f : 1f);
        }

        /// <summary>One of them on his way in or out.</summary>
        internal sealed class Passage
        {
            private readonly int which; private float comes = -100f, goes = -100f, next; private bool bang;
            internal Passage(int which) { this.which = which; }
            internal void Clear() { comes = goes = -100f; bang = false; }
            /// <summary>He has not come out of his bolt yet.</summary>
            internal bool New => comes < 0f && goes < 0f;
            internal bool Going => goes > 0f;
            internal bool Gone => goes > 0f && Time.time > goes + Leaves;
            internal void Come(Vector3 at) { Clear(); comes = Time.time; Burst(which, at); }
            internal void Go(Vector3 at) { if (Going) return; comes = -100f; goes = Time.time; bang = false; Ape.Borrow(); Sfx.Play("bosssteam", at + Vector3.up * tall[which] * 0.5f, 1f, 120f, which == 3 ? 0.7f : 1f); }
            /// <summary>How big he is just now. over: so long he has been beaten, -1 not. lasts: when he is gone then.</summary>
            internal float Size(float over, float lasts)
            {
                float t = Time.time;
                if (Going) return Mathf.Lerp(1f, 0.02f, Mathf.InverseLerp(goes + 1.2f, goes + 1.2f + 0.35f, t));
                if (over >= 0f) return Mathf.Lerp(1f, 0.9f, Mathf.InverseLerp(lasts - Fades, lasts, over));
                float k = Mathf.Clamp01((t - comes) / Grows); return comes < 0f || k >= 1f ? 1f : Mathf.Lerp(0.12f, 1f, 1f - (1f - k) * (1f - k) * (1f - k)) + Mathf.Sin(k * Mathf.PI) * 0.05f;
            }
            /// <summary>So deep he has sunk while he turns into steam.</summary>
            internal float Sinks(float over, float lasts) => over < 0f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lasts - Fades, lasts, over)) * tall[which] * 0.16f;
            /// <summary>Steam out of all of him.</summary>
            internal void Steam(Transform[] bone, Vector3 at, float over, float lasts)
            {
                float t = Time.time, much = Going ? t < goes + 1.2f ? Mathf.InverseLerp(goes, goes + 0.7f, t) : 0f : over >= 0f ? 0.25f + 0.75f * Mathf.InverseLerp(lasts - Fades - 2f, lasts - 1f, over) : comes > 0f && t < comes + 2.6f ? 1f - (t - comes) / 2.6f : 0f;
                if (Going && !bang && t > goes + 1.2f) { bang = true; Burst(which, at, 0.75f); }
                if (much <= 0f || t < next || bone == null) return;
                next = t + 0.05f;
                float h = tall[which];
                for (int n = Detail.Much(3); n > 0; n--)
                {
                    if (UnityEngine.Random.value > much) continue;
                    var b = bone[UnityEngine.Random.Range(0, bone.Length)]; if (b == null) continue;
                    var away = UnityEngine.Random.onUnitSphere; away.y *= 0.3f;
                    Air.Smoke(b.position + away * h * 0.05f, away * h * 0.09f + Vector3.up * h * 0.16f, 2.2f + h * 0.17f, UnityEngine.Random.Range(1.2f, 2.3f), n % 2 == 0 ? new Color32(0xF0, 0xEC, 0xE6, 0xC8) : new Color32(0xE2, 0xDA, 0xD0, 0xA8));
                }
                if (Going && UnityEngine.Random.value < 0.3f) Arc(which, at + Around(wide[which] * 0.7f), h * UnityEngine.Random.Range(0.5f, 1.1f), 0.12f);
            }
        }
    }
}
