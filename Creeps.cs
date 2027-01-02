// The monsters of Deep Caverns, from 70 metres below the old halls on. The Pale One crawls after you on the way you came, and stands still while you look at it. The Angler hangs
// from the ceiling with a lantern that is none. Made by quest/tools/cave/creeps.py (shapes) and cavesounds.py (sounds). Everyone who is down there has a Pale One of his own: his
// game leads it, the others see it and can cut it too. The Anglers hang at the same places for everyone. The same as creeps.c of the Quest version.
using System;
using System.Collections.Generic;
using System.IO;
using AoQShared;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Creeps
    {
        private const float Top = -70f, S = 1.45f, High = 0.92f * S;      // below this they live; how much bigger than in the file; how high its back is
        private const int Body = 0, Head = 1, Jaw = 2, Arm = 3, Fore = 4, Thigh = 5, Shin = 6, Sac = 7, Lip = 8, Lamp = 9, Tongue = 10, Shapes = 11;
        private const int Creeping = 0, Frozen = 1, Rising = 2, Charging = 3, Fleeing = 4, Dying = 5;
        internal static bool On { get => Progress.Get("off_creeps") != 1; set { Progress.Put("off_creeps", value ? 0 : 1); if (!value) Clear(); } }

        // ---- shapes ----

        private static readonly Mesh[] shape = new Mesh[Shapes * 2];      // the second half: the same in a mirror
        private static Material skin;
        private static bool read, bad;
        private static bool Ready()
        {
            if (bad) return false;
            if (!read) { read = true; try { Read(); } catch (Exception e) { bad = true; Safe.WarnOnce("creepread", "monsters: " + e); return false; } }
            if (skin != null) return true;
            var like = Pets.Paint(colours);
            if (like == null) return false;
            skin = new Material(like) { name = "DoggoLeveling_Creeps", hideFlags = HideFlags.HideAndDontSave };
            if (skin.HasProperty("_Illum"))                      // down there is no light: a little of its own, so that you just see it
            {
                var t = new Texture2D(colours.Parts.Count * 4, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
                for (int i = 0; i < t.width; i++) { var c = Skins.Rgb(colours.Parts[i / 4].Colour); c.a = i / 4 == 46 ? 1f : 0.20f; t.SetPixel(i, 0, c); }
                t.Apply(false);
                skin.SetTexture("_Illum", t); skin.SetTextureOffset("_Illum", Vector2.zero); skin.SetTextureScale("_Illum", Vector2.one);
            }
            return true;
        }
        private static Pet colours;
        private static void Read()
        {
            using (var st = typeof(Creeps).Assembly.GetManifestResourceStream("creeps.bin"))
            using (var r = new BinaryReader(st))
            {
                if (r.ReadInt32() != 0x31434744) throw new Exception("creeps.bin is another file");      // "DGC1"
                int parts = r.ReadInt32(), cn = r.ReadInt32();
                colours = new Pet { Id = "creeps", Name = "monsters", Moves = "walk" };
                for (int i = 0; i < cn; i++) { int a = r.ReadByte(), b = r.ReadByte(), c = r.ReadByte(); colours.Parts.Add(new Pet.Part { Shape = 'b', Group = 'b', Size = Vector3.one, Colour = a << 16 | b << 8 | c }); }
                for (int p = 0; p < parts && p < Shapes; p++)
                {
                    float k = r.ReadSingle() / 32767f; int vn = r.ReadInt32(), tn = r.ReadInt32();
                    Vector3[] v = new Vector3[vn], n = new Vector3[vn]; var uv = new Vector2[vn]; var t = new int[tn];
                    for (int i = 0; i < vn; i++) v[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * k;
                    for (int i = 0; i < vn; i++) n[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f;
                    for (int i = 0; i < vn; i++) uv[i] = new Vector2((r.ReadByte() + 0.5f) / cn, 0.75f);
                    for (int i = 0; i < tn; i++) t[i] = r.ReadUInt16();
                    shape[p] = Made(p, v, n, uv, t);
                    for (int i = 0; i < vn; i++) { v[i].x = -v[i].x; n[i].x = -n[i].x; }
                    for (int i = 0; i + 2 < tn; i += 3) { int x = t[i]; t[i] = t[i + 1]; t[i + 1] = x; }
                    shape[p + Shapes] = Made(p + Shapes, v, n, uv, t);
                }
            }
        }
        private static Mesh Made(int id, Vector3[] v, Vector3[] n, Vector2[] uv, int[] t) { var m = new Mesh { name = "DoggoLeveling_creep" + id, hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = n, uv = uv, triangles = t }; m.RecalculateBounds(); return m; }
        private static Transform Piece(int which, bool mirror, float size)
        {
            var g = new GameObject("DoggoLeveling_creep");
            g.AddComponent<MeshFilter>().sharedMesh = shape[which + (mirror ? Shapes : 0)];
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = skin; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            g.transform.localScale = Vector3.one * size;
            return g.transform;
        }
        /// <summary>The cave at this place: only rock and what we built, never players or titans.</summary>
        private static bool Ray(Vector3 from, Vector3 way, float far, out RaycastHit hit) => Physics.Raycast(from, way, out hit, far, 1, QueryTriggerInteraction.Ignore);
        /// <summary>The closest thing to stand on: the floor if there is one, else a wall or the ceiling.</summary>
        private static bool Stand(Vector3 p, Vector3 up, out Vector3 at, out Vector3 normal)
        {
            at = p; normal = Vector3.up;
            if (Ray(p, Vector3.down, 9f, out var h)) { at = h.point; normal = h.normal; return true; }
            float best = 1e9f;
            foreach (var d in new[] { -up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back, Vector3.up })
                if (Ray(p, d, d == Vector3.down ? 60f : 22f, out h) && h.distance < best) { best = h.distance; at = h.point; normal = h.normal; }
            return best < 1e8f;
        }

        // ---- the Pale One ----

        private sealed class Pale
        {
            internal Vector3 Pos, Up = Vector3.up, Fwd = Vector3.forward, Want, WantUp = Vector3.up, WantFwd = Vector3.forward, Look;
            internal int Act; internal float Since, Jaws, Rise, Heard, Hp = 1000f, Dead = -1f, Twitch, NextTwitch, Tilt;
            internal readonly Vector3[] Foot = new Vector3[4], From = new Vector3[4], To = new Vector3[4]; internal readonly float[] T = { 1f, 1f, 1f, 1f };
            internal Transform[] Go; internal bool Mine;
        }
        private static Pale mine;
        private static readonly Dictionary<int, Pale> others = new Dictionary<int, Pale>();
        private static readonly List<Vector3> trail = new List<Vector3>(), trailUp = new List<Vector3>();
        private static float comes = -1f, stare, nextSend, nextSound, nextGlow, breathed, quietUntil;
        private static int step;
        private static Vector3 leapFrom; private static float leap = -1f;
        private static readonly Vector3[] home = { new Vector3(0.66f, 0f, 1.12f), new Vector3(-0.66f, 0f, 1.12f), new Vector3(0.62f, 0f, -0.82f), new Vector3(-0.62f, 0f, -0.82f) };
        private static float Rnd(float a, float b) => UnityEngine.Random.Range(a, b);

        private static void Remove(Pale p) { if (p?.Go != null) foreach (var t in p.Go) if (t != null) Object.Destroy(t.gameObject); if (p != null) p.Go = null; }
        internal static void Clear()
        {
            Remove(mine); mine = null;
            foreach (var p in others.Values) Remove(p);
            others.Clear(); trail.Clear(); trailUp.Clear(); comes = -1f; stare = 0f; leap = -1f;
            AnglerAway(); dead.Clear();
        }

        private static Quaternion Basis(Vector3 y, Vector3 z) { y.Normalize(); z -= y * Vector3.Dot(y, z); if (z.sqrMagnitude < 1e-6f) z = Vector3.Cross(y, Mathf.Abs(y.x) < 0.9f ? Vector3.right : Vector3.forward); return Quaternion.LookRotation(z.normalized, y); }
        private static void Limb(Pale p, int k, Vector3 a, Vector3 foot, float l1, float l2, Vector3 pole, Vector3 outward, int go)
        {
            var d = foot - a; float l = Mathf.Min(d.magnitude, (l1 + l2) * 0.995f); d = d.normalized;
            float c = Mathf.Clamp((l1 * l1 + l * l - l2 * l2) / (2f * Mathf.Max(l, 0.01f)), -l1, l1), h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - c * c));
            pole -= d * Vector3.Dot(pole, d); pole.Normalize();
            Vector3 knee = a + d * c + pole * h, end = a + d * l;
            p.Go[go].SetPositionAndRotation(a, Basis(a - knee, outward)); p.Go[go + 1].SetPositionAndRotation(knee, Basis(knee - end, outward));
        }
        /// <summary>Puts every bone where it belongs. Its hands and feet stay where they stand until they have to take a step.</summary>
        private static void Pose(Pale p, float dt)
        {
            if (p.Go == null)
            {
                p.Go = new[] { Piece(Body, false, S), Piece(Head, false, S), Piece(Jaw, false, S), Piece(Jaw, true, S), Piece(Arm, false, S), Piece(Fore, false, S), Piece(Arm, true, S), Piece(Fore, true, S), Piece(Thigh, false, S), Piece(Shin, false, S), Piece(Thigh, true, S), Piece(Shin, true, S) };
                for (int i = 0; i < 4; i++) { p.Foot[i] = p.From[i] = p.To[i] = p.Pos + Basis(p.Up, p.Fwd) * home[i] * S; p.T[i] = 1f; }
            }
            bool charge = p.Act == Rising || p.Act == Charging;
            p.Rise = Mathf.MoveTowards(p.Rise, p.Act == Rising ? 1f : p.Act == Charging ? 0.35f : 0f, dt * 4f);
            p.Jaws = Mathf.MoveTowards(p.Jaws, p.Act == Dying ? 0.6f : charge ? 1f : p.Act == Frozen ? 0.30f + 0.08f * Mathf.Sin(Time.time * 3f) : 0.10f + 0.08f * Mathf.Sin(Time.time * 2.1f), dt * 5f);
            var q = Basis(p.Up, p.Fwd);
            float sink = p.Dead >= 0f ? Mathf.Clamp01((Time.time - p.Dead) * 2.2f) : 0f;
            Vector3 body = p.Pos + p.Up * (High * (1f - 0.80f * sink) + p.Rise * 0.55f * S + 0.03f * Mathf.Sin(Time.time * 5f) * (p.Act == Frozen ? 0f : 1f));
            var bq = q * Quaternion.Euler(-48f * p.Rise + 6f * sink, 0f, 70f * sink);
            p.Go[0].SetPositionAndRotation(body, bq);
            // hands and feet: two across from each other at a time
            for (int i = 0; i < 4; i++)
            {
                var want = p.Pos + q * (home[i] * S);
                if (p.T[i] >= 1f)
                {
                    int other = i == 0 ? 1 : i == 1 ? 0 : i == 2 ? 3 : 2;
                    float off = Vector3.Distance(want, p.Foot[i]);
                    if (off > 4f) { p.Foot[i] = want; continue; }
                    if (sink > 0f || off < 0.42f * S || p.T[other] < 0.6f) continue;
                    var aim = want + (want - p.Foot[i]).normalized * 0.34f * S;
                    p.From[i] = p.Foot[i]; p.To[i] = Ray(aim + p.Up * 1.4f, -p.Up, 3.4f, out var h) ? h.point : aim; p.T[i] = 0f;
                }
                p.T[i] = Mathf.Min(1f, p.T[i] + dt / (charge || p.Act == Fleeing ? 0.10f : 0.17f));
                p.Foot[i] = Vector3.Lerp(p.From[i], p.To[i], p.T[i]) + p.Up * Mathf.Sin(p.T[i] * Mathf.PI) * 0.34f * S;
                if (p.T[i] >= 1f) Sfx.Play("creepstep" + UnityEngine.Random.Range(1, 4), p.Foot[i], 0.8f, 4.5f, Rnd(0.85f, 1.15f));
            }
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? 1f : -1f;
                var hand = p.Foot[k] + p.Rise * (bq * new Vector3(s * 0.25f, 0.55f, 0.85f) * S);
                Limb(p, k, body + bq * new Vector3(s * 0.33f, 0.07f, 0.62f) * S, hand, 0.95f * S, 1.0f * S, p.Up + q * new Vector3(s * 0.55f, 0f, -0.35f), q * new Vector3(s * 0.25f, 0f, 1f), 4 + k * 2);
                Limb(p, k, body + bq * new Vector3(s * 0.20f, -0.01f, -0.62f) * S, p.Foot[2 + k], 0.80f * S, 0.86f * S, p.Up + q * new Vector3(s * 0.55f, 0f, 0.1f), q * new Vector3(s * 0.25f, 0f, 1f), 8 + k * 2);
            }
            // the head turns to you, in jerks
            if (Time.time > p.NextTwitch) { p.NextTwitch = Time.time + (charge ? 0.05f : Rnd(0.15f, 1.6f)); p.Tilt = charge ? Rnd(-25f, 25f) : UnityEngine.Random.value < 0.3f ? Rnd(-65f, 65f) : Rnd(-12f, 12f); }
            p.Twitch = Mathf.Lerp(p.Twitch, p.Tilt, 1f - Mathf.Exp(-28f * dt));
            Vector3 neck = body + bq * new Vector3(0f, 0.13f, 0.90f) * S, to = p.Look - neck;
            var hq = Quaternion.RotateTowards(bq, to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to.normalized, p.Up) : bq, 78f * (1f - sink)) * Quaternion.Euler(0f, 0f, p.Twitch);
            p.Go[1].SetPositionAndRotation(neck, hq);
            for (int k = 0; k < 2; k++) { float s = k == 0 ? 1f : -1f; p.Go[2 + k].SetPositionAndRotation(neck + hq * new Vector3(s * 0.062f, -0.03f, 0.10f) * S, hq * Quaternion.Euler(0f, s * p.Jaws * 52f, 0f)); }
        }

        private static bool Blocked(Vector3 eye, Vector3 to) { var d = to - eye; float l = d.magnitude; return l > 2f && Ray(eye, d / l, l - 1.6f, out _); }
        private static bool Safe_(Vector3 p, float far) { foreach (var s in safe) if ((s - p).sqrMagnitude < far * far) return true; return false; }
        private static void Do(Pale p, int act) { p.Act = act; p.Since = Time.time; }

        private static void Lead(Transform eye, Vector3 me, float dt)
        {
            float t = Time.time;
            // the way I came
            if (trail.Count == 0 || Vector3.Distance(trail[trail.Count - 1], me) > 2f)
            {
                if (trail.Count > 0 && Vector3.Distance(trail[trail.Count - 1], me) > 30f) { trail.Clear(); trailUp.Clear(); if (mine != null) { Remove(mine); mine = null; comes = t + 30f; } }      // I was put somewhere else
                trail.Add(me); trailUp.Add(Vector3.up);
                if (trail.Count > 160) { trail.RemoveRange(0, 40); trailUp.RemoveRange(0, 40); step = Mathf.Max(0, step - 40); }
            }
            bool rest = Safe_(me, 15f);
            if (comes < 0f) comes = t + Rnd(25f, 55f);
            if (t > nextSound && !rest)                          // something is down here
            {
                nextSound = t + Rnd(22f, 50f);
                var way = UnityEngine.Random.onUnitSphere; way.y *= 0.3f;
                Sfx.Play(UnityEngine.Random.value < 0.5f ? "cavemoan" : "cavewhisper", me + way.normalized * Rnd(14f, 26f), 0.8f, 9f, Rnd(0.85f, 1.1f));
            }
            if (mine == null)
            {
                if (rest) { comes = Mathf.Max(comes, t + 12f); return; }
                if (t < comes || trail.Count < 14) return;
                foreach (var o in others.Values) if (Vector3.Distance(o.Pos, me) < 60f) { comes = t + 15f; return; }      // one is enough
                float back = 0f; int i = trail.Count - 1;
                while (i > 0 && back < 42f) { back += Vector3.Distance(trail[i], trail[i - 1]); i--; }
                if (back < 26f || !Stand(trail[i], Vector3.up, out var at, out var up) || Vector3.Dot((at - eye.position).normalized, eye.forward) > 0.6f && !Blocked(eye.position, at + up)) { comes = t + 4f; return; }
                mine = new Pale { Mine = true, Pos = at, Up = up, Fwd = (me - at).normalized, Look = me }; step = i; stare = 0f; leap = -1f; breathed = 0f;
                Do(mine, Creeping);
            }
            var p = mine;
            Vector3 mid = p.Pos + p.Up * High; float far = Vector3.Distance(mid, me), since = t - p.Since;
            p.Look = me;
            bool seen = Vector3.Dot((mid - eye.position).normalized, eye.forward) > (far < 10f ? 0.62f : 0.80f) && far < 60f && !Blocked(eye.position, mid);
            switch (p.Act)
            {
                case Creeping:
                case Frozen:
                    if (rest || far > 110f || t < quietUntil) { Do(p, Fleeing); break; }
                    if (seen)
                    {
                        if (p.Act != Frozen) Do(p, Frozen);
                        stare += dt;
                        if (far < 11f && stare > 1.5f || far < 6f) { Do(p, Rising); Sfx.Play("creepscream", mid, 1f, 16f, Rnd(0.92f, 1.08f)); }
                        else if (stare > 7f) Do(p, Fleeing);
                        break;
                    }
                    stare = Mathf.Max(0f, stare - dt * 0.5f);
                    if (p.Act != Creeping) Do(p, Creeping);
                    if (far < 13f && t > breathed) { breathed = t + 7f; Sfx.Play("creepbreath", mid, 1f, 5f, Rnd(0.9f, 1.05f)); }
                    if (far < 5.5f) { Do(p, Rising); Sfx.Play("creepscream", mid, 1f, 16f, Rnd(0.92f, 1.08f)); break; }
                    Walk(p, me, far > 30f ? 11f : far > 15f ? 7.5f : 4.6f, dt, false);
                    break;
                case Rising: if (since > 0.55f) { Do(p, Charging); leap = -1f; } break;
                case Charging:
                    if (leap >= 0f)
                    {
                        leap += dt / 0.42f;
                        p.Pos = Vector3.Lerp(leapFrom, me - p.Up * High * 0.8f, leap * leap); p.Fwd = Vector3.Slerp(p.Fwd, (me - p.Pos).normalized, 0.3f);
                        if (leap >= 1f) { if (Vector3.Distance(p.Pos + p.Up * High, me) < 3f && !StaticVariables.killed) { Sfx.Play("anglersnap", me, 1f, 9f, 1.15f); Kit.Kills("The Pale One got you. Look behind you down there", -2); } leap = -1f; comes = t + Rnd(70f, 130f); Do(p, Fleeing); }
                        break;
                    }
                    if (far < 8.5f && !Blocked(mid, me)) { leap = 0f; leapFrom = p.Pos; break; }
                    if (since > 5f || rest) { Do(p, Fleeing); break; }
                    Walk(p, me, 15f, dt, far < 20f && !Blocked(mid, me));
                    break;
                case Fleeing:
                    step = Mathf.Clamp(step, 0, Mathf.Max(0, trail.Count - 1));
                    if (trail.Count > 0) { var there = trail[step]; if (Stand(there, p.Up, out var on, out _)) there = on; if (Vector3.Distance(there, p.Pos) < 2.5f && step > 0) step--; Go(p, there, 17f, dt); }
                    if (since > 6f || far > 48f || step == 0 && since > 1.5f) { Remove(p); mine = null; comes = Mathf.Max(comes, t + Rnd(45f, 100f)); return; }
                    break;
                case Dying: if (since > 4f) { p.Pos -= Vector3.up * dt * 0.8f; if (since > 7f) { Remove(p); mine = null; comes = t + Rnd(120f, 200f); return; } } break;
            }
            if (PhotonNetwork.InRoom && t > nextSend) { nextSend = t + 0.16f; Link.SendFast("creep", p.Pos, p.Up, p.Fwd, p.Act); }
        }
        /// <summary>Along the way I came; when it is close and sees me: straight to me.</summary>
        private static void Walk(Pale p, Vector3 me, float speed, float dt, bool straight)
        {
            var to = Stand(me, p.Up, out var under, out _) ? under : me;
            if (!straight)
            {
                step = Mathf.Clamp(step, 0, trail.Count - 1);
                Vector3 there = trail[step]; if (Stand(there, p.Up, out var at, out _)) there = at;
                while (step < trail.Count - 1 && Vector3.Distance(there, p.Pos) < 2.2f) { step++; there = trail[step]; if (Stand(there, p.Up, out at, out _)) there = at; }
                if (step < trail.Count - 1) to = there;
            }
            Go(p, to, speed, dt);
        }
        private static void Go(Pale p, Vector3 to, float speed, float dt)
        {
            var way = to - p.Pos;
            if (way.sqrMagnitude < 0.04f) return;
            var next = p.Pos + way.normalized * Mathf.Min(speed * dt, way.magnitude);
            if (Ray(next + p.Up * 1.6f, -p.Up, 4f, out var h)) { next = Vector3.Lerp(next, h.point, 1f - Mathf.Exp(-14f * dt)); p.Up = Vector3.Slerp(p.Up, h.normal, 1f - Mathf.Exp(-6f * dt)).normalized; }
            p.Pos = next;
            p.Fwd = Vector3.Slerp(p.Fwd, way.normalized, 1f - Mathf.Exp(-7f * dt)).normalized;
        }

        // ---- blades, and what the others see ----

        private static float Near(Vector3 p, Pale c) { var q = Basis(c.Up, c.Fwd); Vector3 b = c.Pos + c.Up * (High + c.Rise * 0.6f), a = b - q * Vector3.forward * 0.9f, e = b + q * Vector3.forward * 1.9f; float u = Mathf.Clamp01(Vector3.Dot(p - a, e - a) / (e - a).sqrMagnitude); return Vector3.Distance(p, Vector3.Lerp(a, e, u)); }
        private static void Hurt(Pale c, int owner, Vector3 at, float amount)
        {
            Kit.Cut(at, amount);
            if (!c.Mine) { Link.SendOwnTo(owner, "creephit", Mathf.RoundToInt(amount)); return; }
            Wound(amount, null);
        }
        private static void Wound(float amount, string who)
        {
            var c = mine;
            if (c == null || c.Dead >= 0f) return;
            c.Hp -= Mathf.Clamp(amount, 0f, 3000f);
            Sfx.Play("creephurt", c.Pos + c.Up * High, 1f, 12f, Rnd(0.9f, 1.1f));
            leap = -1f;
            if (c.Hp > 0f) { Do(c, Fleeing); comes = Time.time + Rnd(18f, 35f); return; }
            c.Dead = Time.time; Do(c, Dying);
            if (who == null) { Progress.Found(150); Plugin.Show("You killed a Pale One! +150 coins"); } else Plugin.Show(who + " killed your Pale One");
        }
        private static void Cut(PlayerManager pm)
        {
            for (int h = 0; h < 2; h++)
            {
                if (!Cuts.Edge(pm, h, out var edge)) continue;
                Pale c = null; int owner = 0; Vector3 at = Vector3.zero;
                foreach (var e in edge)
                {
                    if (c != null) break;
                    if (mine != null && mine.Dead < 0f && Near(e, mine) < 0.55f) { c = mine; at = e; }
                    foreach (var o in others) if (c == null && o.Value.Act != Dying && Near(e, o.Value) < 0.55f) { c = o.Value; owner = o.Key; at = e; }
                }
                bool lamp = false;
                if (c == null && hangs >= 0 && state < 3) foreach (var e in edge) if (Vector3.Distance(e, lampAt) < 0.75f || state == 2 && Vector3.Distance(e, mouthAt) < 1.6f) { lamp = true; at = e; break; }
                if (c == null && !lamp || !Cuts.In(Cuts.Who.Creep, h)) continue;
                int force = Cuts.Force(h);
                Cuts.Done(pm, h, force, Cuts.Weak);
                if (c != null) Hurt(c, owner, at, force); else LampCut(at);
            }
        }
        /// <summary>A boomerang came by here, or a thunder spear went off.</summary>
        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (mine != null && mine.Dead < 0f && Near(p, mine) < reach) Hurt(mine, 0, p, amount);
            foreach (var o in others) if (o.Value.Act != Dying && Near(p, o.Value) < reach) { Hurt(o.Value, o.Key, p, amount); break; }
            if (hangs >= 0 && state < 3 && (Vector3.Distance(p, lampAt) < reach || Vector3.Distance(p, mouthAt) < reach + 1f)) LampCut(lampAt);
        }
        private static bool Fine(Vector3 v) => v.sqrMagnitude < 1e10f && !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z);
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (what == "creep")
            {
                if (d.Length < 5 || !(d[1] is Vector3 at) || !(d[2] is Vector3 up) || !(d[3] is Vector3 fwd) || !(d[4] is int act) || act < 0 || act > Dying || !Fine(at) || !Fine(up) || !Fine(fwd) || up.sqrMagnitude < 0.1f || !On || !Link.Few(from, "creep", 12, 1f)) return true;
                if (!others.TryGetValue(from.ActorNumber, out var p)) { if (others.Count > 12) return true; others[from.ActorNumber] = p = new Pale { Pos = at, Up = up.normalized, Fwd = fwd }; }
                p.Want = at; p.WantUp = up.normalized; p.WantFwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward; p.Heard = Time.time;
                if (act != p.Act) { if (act == Rising) Sfx.Play("creepscream", at, 1f, 16f, 1f); if (act == Dying) p.Dead = Time.time; Do(p, act); }
                return true;
            }
            if (what == "creephit") { if (d.Length > 1 && d[1] is int n && n > 0 && Link.Few(from, "creephit", 4, 1f)) Wound(n, Plugin.Clean(from.NickName)); return true; }
            return false;
        }
        private static readonly List<int> gone = new List<int>();
        private static void Theirs(Vector3 me, float dt)
        {
            gone.Clear();
            foreach (var kv in others)
            {
                var p = kv.Value;
                if (Time.time - p.Heard > 1.5f) { gone.Add(kv.Key); continue; }
                float k = 1f - Mathf.Exp(-9f * dt);
                p.Pos = Vector3.Distance(p.Pos, p.Want) > 12f ? p.Want : Vector3.Lerp(p.Pos, p.Want, k); p.Up = Vector3.Slerp(p.Up, p.WantUp, k).normalized; p.Fwd = Vector3.Slerp(p.Fwd, p.WantFwd, k).normalized;
                p.Look = Games.HeadOf(kv.Key, out var who) ? who : p.Pos + p.Fwd * 5f;
                if (Vector3.Distance(p.Pos, me) > 90f || me.y > Top) { Remove(p); continue; }
                if (Ready()) Pose(p, dt);
            }
            foreach (int k in gone) { Remove(others[k]); others.Remove(k); }
        }

        // ---- the Angler: x, y, z of the ceiling, and how deep its lantern hangs ----

        private static readonly Vector4[] spots = { new Vector4(-189.7f, -314.2f, 10.6f, 12.0f), new Vector4(-138.3f, -162.0f, 124.2f, 11.4f), new Vector4(99.5f, -323.4f, -134.8f, 11.3f), new Vector4(326.0f, -328.8f, 168.6f, 11.4f), new Vector4(-245.9f, -162.9f, 362.7f, 9.8f), new Vector4(47.1f, -403.1f, 412.4f, 11.3f), new Vector4(197.3f, -325.1f, -26.2f, 11.7f), new Vector4(327.3f, -337.8f, 54.7f, 11.4f), new Vector4(-331.2f, -331.7f, -287.7f, 10.9f), new Vector4(116.4f, -240.5f, -80.7f, 11.5f), new Vector4(384.3f, -338.5f, 471.4f, 10.7f), new Vector4(138.2f, -434.0f, 378.8f, 11.7f), new Vector4(-251.0f, -391.0f, 300.0f, 9.7f), new Vector4(130.9f, -230.1f, 76.6f, 12.0f), new Vector4(-22.0f, -417.5f, 117.0f, 9.9f), new Vector4(293.0f, -336.6f, -65.7f, 12.0f), new Vector4(-223.0f, -317.5f, -133.6f, 11.5f), new Vector4(-25.6f, -321.9f, -166.4f, 11.7f), new Vector4(-92.5f, -415.4f, 416.0f, 11.4f), new Vector4(181.7f, -551.6f, 276.2f, 11.8f), new Vector4(-144.5f, -317.3f, -192.3f, 11.8f), new Vector4(211.4f, -176.0f, 115.8f, 10.2f), new Vector4(15.0f, -137.6f, 34.9f, 11.6f), new Vector4(-153.0f, -309.3f, 123.7f, 11.2f), new Vector4(-244.7f, -431.4f, 158.6f, 11.6f), new Vector4(-166.4f, -164.3f, 231.1f, 10.5f), new Vector4(-180.0f, -425.7f, 243.7f, 12.0f), new Vector4(-236.7f, -224.7f, -54.2f, 11.8f) };
        /// <summary>Stations and secret rooms: nothing comes there.</summary>
        private static readonly Vector3[] safe = { new Vector3(-256f, -94f, 99f), new Vector3(-62f, -94f, 95f), new Vector3(287f, -101f, 27f), new Vector3(170f, -89f, 551f), new Vector3(129f, -89f, 685f), new Vector3(-388f, -179f, 503f), new Vector3(375f, -197f, 412f), new Vector3(363f, -197f, 254f), new Vector3(-169f, -177f, -181f), new Vector3(45f, -177f, -170f), new Vector3(-486f, -271f, 130f), new Vector3(225f, -263f, 183f), new Vector3(43f, -261f, 791f), new Vector3(160f, -261f, 670f), new Vector3(-185f, -363f, 446f), new Vector3(-4f, -363f, 312f), new Vector3(375f, -351f, -121f), new Vector3(476f, -347f, 683f), new Vector3(77f, -449f, 404f), new Vector3(271f, -449f, 563f), new Vector3(-344f, -445f, 215f), new Vector3(-75f, -441f, -187f), new Vector3(73f, -351f, 190f), new Vector3(262f, -334f, 6f), new Vector3(152f, -343f, -95f), new Vector3(-175f, -332f, -221f), new Vector3(160f, -191f, 60f), new Vector3(-311f, -238f, 41f), new Vector3(-57f, -253f, -97f), new Vector3(44f, -438f, 67f), new Vector3(-67f, -69f, 645f), new Vector3(-271f, -180f, 400f), new Vector3(288f, -69f, 219f), new Vector3(-240f, -64f, 258f), new Vector3(-144f, -330f, 194f), new Vector3(-189f, -329f, -71f), new Vector3(181f, -99f, 316f), new Vector3(389f, -350f, 515f), new Vector3(285f, -347f, 301f), new Vector3(-279f, -442f, -27f), new Vector3(116f, -264f, 342f), new Vector3(92f, -264f, 535f), new Vector3(-31f, -91f, -63f), new Vector3(-211f, -91f, -49f), new Vector3(-309f, -194f, -243f), new Vector3(-416f, -264f, -87f), new Vector3(-319f, -339f, -177f), new Vector3(248f, -251f, -220f), new Vector3(-425f, -441f, -129f), new Vector3(34f, -589f, 312f), new Vector3(-407f, -585f, -17f), new Vector3(289f, -571f, -98f), new Vector3(-38f, -591f, 584f), new Vector3(-351f, -585f, 190f), new Vector3(-399f, -346f, -264f), new Vector3(423f, -572f, 22f), new Vector3(520f, -349f, 568f) };
        private static readonly HashSet<int> dead = new HashSet<int>();
        private static int hangs = -1, state;                    // state: 0 it waits, 1 it draws in, 2 it strikes, 3 it goes up again, 4 its lantern is cut off
        private static float stateAt, hang, drop, lips, spin;
        private static Vector3 lampAt, mouthAt;
        private static Transform[] ang;                          // the sac, what it hangs on, five lips, tongue, lamp
        private static void AnglerAway() { if (ang != null) foreach (var t in ang) if (t != null) Object.Destroy(t.gameObject); ang = null; hangs = -1; state = 0; drop = 0f; }
        private static void State(int s) { state = s; stateAt = Time.time; }
        private static void LampCut(Vector3 at)
        {
            Kit.Cut(at, 900f); Sfx.Play("creephurt", mouthAt, 1f, 12f, 0.7f);
            for (int i = 0; i < 10; i++) Air.Add(Air.Star, true, lampAt, UnityEngine.Random.insideUnitSphere * 5f, 0.8f, 0.35f, 0.05f, 4f, 0.5f, 7f, new Color32(0xFF, 0xB0, 0x50, 0xFF));
            dead.Add(hangs); State(4); Progress.Found(100); Plugin.Show("The lantern was bait. You cut it off! +100 coins");
        }
        private static void Anglers(Vector3 me, float dt)
        {
            float t = Time.time;
            if (hangs < 0 || (state == 0 || state == 4 && t - stateAt > 3f) && (Where(hangs) - me).sqrMagnitude > 75f * 75f || state == 4 && t - stateAt > 3f)
            {
                int best = -1; float near = 70f * 70f;
                for (int i = 0; i < spots.Length; i++) { float d = (Where(i) - me).sqrMagnitude; if (d < near && !dead.Contains(i)) { near = d; best = i; } }
                if (best != hangs) { AnglerAway(); hangs = best; State(0); lips = 0f; }
                if (best < 0) return;
                hang = spots[best].w;
            }
            if (ang == null)
            {
                ang = new[] { Piece(Sac, false, 1.15f), Piece(Tongue, false, 1f), Piece(Lip, false, 1.15f), Piece(Lip, false, 1.15f), Piece(Lip, false, 1.15f), Piece(Lip, false, 1.15f), Piece(Lip, false, 1.15f), Piece(Tongue, false, 1f), Piece(Lamp, false, 1f) };
            }
            var s = spots[hangs]; var top = new Vector3(s.x, s.y + 0.25f, s.z); float since = t - stateAt;
            float flat = new Vector2(me.x - s.x, me.z - s.z).magnitude, below = top.y - me.y;
            if (state == 0)
            {
                hang = Mathf.MoveTowards(hang, s.w, dt * 1.5f); drop = Mathf.MoveTowards(drop, 0f, dt * 3f); lips = Mathf.MoveTowards(lips, 0f, dt);
                if (flat < 4.2f && below > 0.5f && below < s.w + 5f && since > 2f && !StaticVariables.killed) { State(1); Sfx.Play("anglerdraw", lampAt, 1f, 7f); }
            }
            else if (state == 1) { hang = Mathf.Lerp(s.w, 2.6f, Mathf.Clamp01(since / 0.8f)); lips = Mathf.Clamp01(since / 0.5f); if (since > 0.85f) { State(2); Sfx.Play("creepscream", top, 0.8f, 12f, 0.62f); } }
            else if (state == 2)
            {
                float deep = Mathf.Min(s.w + 0.6f, Mathf.Max(3f, below - 1.2f));
                drop = Mathf.Lerp(0f, deep, Mathf.Clamp01(since / 0.20f));
                if (since > 0.22f && lips > 0f)
                {
                    lips = 0f; Sfx.Play("anglersnap", mouthAt, 1f, 12f);
                    if (flat < 3.1f && Mathf.Abs(top.y - drop - 1.6f - me.y) < 3.2f && !StaticVariables.killed) Kit.Kills("That was no lantern", -2);
                }
                if (since > 0.9f) State(3);
            }
            else if (state == 3) { drop = Mathf.MoveTowards(drop, 0f, dt * 4f); if (drop <= 0f && since > 5f) State(0); }
            else { drop = Mathf.MoveTowards(drop, 0f, dt * 6f); hang = Mathf.MoveTowards(hang, 1f, dt * 8f); lips = 0.5f + 0.5f * Mathf.Sin(t * 30f); top.y += Mathf.Max(0f, since - 0.6f) * 2.2f; }
            spin += dt * 6f;
            float pulse = 1f + 0.03f * Mathf.Sin(t * 1.9f);
            var at = top + Vector3.down * drop; var q = Quaternion.Euler(Mathf.Sin(t * 0.8f) * 2f, s.x * 7f, Mathf.Cos(t * 0.7f) * 2f);
            ang[0].SetPositionAndRotation(at, q); ang[0].localScale = new Vector3(1.15f / pulse, 1.15f * pulse, 1.15f / pulse);
            ang[1].SetPositionAndRotation(top, Quaternion.identity); ang[1].localScale = new Vector3(9f, Mathf.Max(0.05f, drop), 9f);
            for (int i = 0; i < 5; i++) { var w = q * Quaternion.Euler(0f, i * 72f, 0f); ang[2 + i].SetPositionAndRotation(at + w * new Vector3(0f, -1.09f, 0.58f), w * Quaternion.Euler(-14f - lips * 86f, 0f, 0f)); }
            var root = at + Vector3.down * 0.9f; var sway = Quaternion.Euler(Mathf.Sin(t * 0.9f + s.x) * 3f, 0f, Mathf.Cos(t * 1.1f) * 3f); float len = Mathf.Max(0.4f, hang - 1.3f - drop);
            ang[7].SetPositionAndRotation(root, sway); ang[7].localScale = new Vector3(0.8f, len, 0.8f);
            lampAt = root + sway * Vector3.down * (len + 0.32f); mouthAt = at + Vector3.down * 1.5f;
            ang[8].SetPositionAndRotation(lampAt, sway * Quaternion.Euler(0f, 20f, 0f)); ang[8].gameObject.SetActive(state < 4);
            if (state < 4 && t > nextGlow)                       // it shines like the real ones
            {
                nextGlow = t + 0.12f; bool red = state == 1 || state == 2;
                Air.Add(Air.Glow, true, lampAt, Vector3.zero, 0.34f, 2.6f, 2.3f, 0f, 0f, 0f, red ? new Color32(0xFF, 0x28, 0x10, 0x90) : new Color32(0xFF, 0xA0, 0x44, (byte)Rnd(0x50, 0x60)));
                Air.Add(Air.Glow, true, lampAt, Vector3.zero, 0.34f, 0.7f, 0.6f, 0f, 0f, 0f, red ? new Color32(0xFF, 0x50, 0x30, 0xFF) : new Color32(0xFF, 0xD8, 0x90, 0xE0));
            }
        }
        private static Vector3 Where(int i) => new Vector3(spots[i].x, spots[i].y - 4f, spots[i].z);

        // ---- every frame ----

        private static string level = "";
        internal static void Tick()
        {
            if (level != Plugin.Map) { level = Plugin.Map; Clear(); }
            if (!level.Contains("CrystalCaves")) return;
            var pm = PlayerManager.instance;
            if (pm == null || pm.centerEyeAnchor == null || !On) return;
            var eye = pm.centerEyeAnchor.transform; Vector3 me = eye.position; float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Theirs(me, dt);
            if (me.y > Top || Gym.Inside || !DeepCaves.Here) { if (mine != null || hangs >= 0 || trail.Count > 0) { Remove(mine); mine = null; trail.Clear(); trailUp.Clear(); comes = -1f; AnglerAway(); } return; }
            if (!Ready()) return;
            if (StaticVariables.killed) quietUntil = Time.time + 25f;
            Lead(eye, me, dt);
            if (mine != null) Pose(mine, dt);
            Anglers(me, dt);
            if (!StaticVariables.killed && !StaticVariables.grabbed && !QuestMenu.Points) Cut(pm);
        }
    }
}
