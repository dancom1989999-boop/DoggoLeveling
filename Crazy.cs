// How a Super Abnormal moves: where every part of its body points, worked out from the time alone, so everybody sees the same madness.
// Then its bones are turned that way, after the game has moved them. The same as crazy.c and the end of titans.c of the Quest version.
using System;
using System.Collections.Generic;
using AoQShared;
using UnityEngine;

namespace DoggoLeveling
{
    /// <summary>Angles: forwards, round, to the side. Arms and legs are directions: x to its right, y up, z forwards. 0, 1 = left upper and lower part, 2, 3 = right.</summary>
    internal sealed class Crazy
    {
        internal const int Flail = 0, Sprint = 1, Freeze = 2, Spin = 3, Back = 4, Crab = 5, Clutch = 6, Drunk = 7, Gallop = 8, Puppet = 9, Modes = 10, Dance = 10;
        internal const double Slot = 2.8;                      // so long it does one thing
        internal Vector3 Hips, Chest, Head;
        internal readonly Vector3[] Arm = new Vector3[4], Leg_ = new Vector3[4];
        private static Crazy New() => new Crazy();
        private static float Sm(float x) => Mathf.SmoothStep(0f, 1f, x);

        private static float Hash(uint n) { unchecked { n ^= n >> 16; n *= 0x45D9F3Bu; n ^= n >> 16; n *= 0x45D9F3Bu; n ^= n >> 16; } return (n & 0xffff) / 65535f; }

        /// <summary>Jumps to somewhere else so many times a second, very fast, and stays there. From -1 to 1.</summary>
        private static float Snap(float t, float rate, int which)
        {
            float q = t * rate;
            int k = Mathf.FloorToInt(q);
            float a = Hash(unchecked((uint)(k * 31 + which * 977 + 5))), b = Hash(unchecked((uint)((k + 1) * 31 + which * 977 + 5)));
            return Mathf.Lerp(a, b, Sm((q - k - 0.75f) * 4f)) * 2f - 1f;
        }

        /// <summary>What it does now, and for how long already.</summary>
        internal static int Mode(int id, double time, out float since)
        {
            double at = time + id % 97 * 0.37;
            int slot = (int)Math.Floor(at / Slot);
            since = (float)(at - slot * Slot);
            int now = (int)(Hash(unchecked((uint)(slot * 7 + id * 131))) * 9.999f), was = (int)(Hash(unchecked((uint)((slot - 1) * 7 + id * 131))) * 9.999f);
            return now == was ? (now + 3) % Modes : now;       // never the same twice
        }

        private static Vector3 Dir(float x, float y, float z) => new Vector3(x, y, z).normalized;

        /// <summary>A leg: so far forwards, the knee bent by so much, and out to the side. In degrees.</summary>
        private static void Leg(Crazy c, int i, float fore, float knee, float side)
        {
            float s = i != 0 ? 1f : -1f, a = fore * Mathf.Deg2Rad, b = (fore - knee) * Mathf.Deg2Rad, o = side * Mathf.Deg2Rad;
            c.Leg_[i * 2] = new Vector3(s * Mathf.Sin(o), -Mathf.Cos(a) * Mathf.Cos(o), Mathf.Sin(a) * Mathf.Cos(o));
            c.Leg_[i * 2 + 1] = new Vector3(s * Mathf.Sin(o) * 0.25f, -Mathf.Cos(b), Mathf.Sin(b)).normalized;
        }

        /// <summary>Two legs that run: how far they swing, how much the knee comes up.</summary>
        private static void Run(Crazy c, float walk, float far, float lift, float from, float knee, float side)
        {
            for (int i = 0; i < 2; i++) { float p = walk + i * Mathf.PI; Leg(c, i, from + far * Mathf.Sin(p), knee + lift * Mathf.Max(0f, Mathf.Cos(p)), side); }
        }

        /// <summary>walk: goes on with every step, 2 pi = two steps.</summary>
        internal static Crazy Pose(int mode, float t, float w)
        {
            var c = Crazy.New();
            float s = Mathf.Sin(w);
            for (int i = 0; i < 2; i++) {                            // arms first: they differ the most
                float d = i == 1 ? 1f : -1f, o = i * 2.1f;
                Vector3 up = new Vector3(d * 0.3f, -1, 0), low = up;
                switch (mode) {
                case Flail:                                        // arms over its head, thrown around like wet ropes
                    up = Dir(d * (0.55f + 0.45f * Mathf.Sin(9 * t + o)), 0.45f + 0.8f * Mathf.Sin(7.1f * t + o), 0.55f * Mathf.Cos(8.3f * t + o));
                    low = Dir(d * Mathf.Cos(11 * t + o), 0.4f + Mathf.Sin(12.7f * t + o * 1.4f), 0.8f * Mathf.Sin(9.7f * t + o));
                    break;
                case Sprint:                                       // they trail behind it and flutter
                    up = Dir(d * 0.4f, 0.05f + 0.12f * Mathf.Sin(19 * t + o), -1); low = Dir(d * 0.25f, 0.3f + 0.3f * Mathf.Sin(23 * t + o * 2), -1);
                    break;
                case Freeze:                                       // stuck at a wrong angle, then at another one
                    up = Dir(d * (0.5f + 0.5f * Mathf.Abs(Snap(t, 2.6f, 1 + i))), Snap(t, 2.6f, 3 + i), 0.8f * Snap(t, 2.6f, 5 + i));
                    low = Dir(Snap(t, 2.6f, 7 + i) + 0.06f * Mathf.Sin(61 * t + o), Snap(t, 2.6f, 9 + i) + 0.06f * Mathf.Sin(67 * t), Snap(t, 2.6f, 11 + i));
                    break;
                case Spin:                                         // an aeroplane
                    up = Dir(d, 0.18f * Mathf.Sin(5 * t + o), 0); low = Dir(d, 0.3f * Mathf.Sin(5 * t + o - 0.9f), 0.15f);
                    break;
                case Back:                                         // it is bent over backwards: they hang down behind its head
                    up = Dir(d * 0.45f, -0.35f, -0.9f + 0.2f * Mathf.Sin(6 * t + o)); low = Dir(d * (0.15f + 0.3f * Mathf.Sin(7 * t + o)), -1, -0.35f + 0.3f * Mathf.Sin(5 * t + o));
                    break;
                case Crab: {                                       // claws up, open and shut
                    float snap_ = Mathf.Max(0, Mathf.Sin(11 * t + o));
                    up = Dir(d, 0.1f + 0.15f * Mathf.Sin(5.5f * t), 0.35f); low = Dir(-d * 0.55f * snap_ + d * 0.25f, 1, 0.35f);
                    break; }
                case Clutch:                                       // both hands on its head, elbows out
                    up = Dir(d * 0.95f, 0.42f + 0.1f * Mathf.Sin(16 * t), 0.35f); low = Dir(-d * 0.8f, 0.75f, -0.12f);
                    break;
                case Drunk: {                                      // windmills
                    float a = 5.2f * t + i * 2.4f, b = a - 0.7f;
                    up = Dir(d * 0.4f, Mathf.Cos(a), Mathf.Sin(a)); low = Dir(d * 0.15f, Mathf.Cos(b), Mathf.Sin(b));
                    break; }
                case Gallop: {                                     // they are its front legs
                    float p = w + 0.5f * i + Mathf.PI * 0.9f;
                    up = Dir(d * 0.22f, -1, 0.25f + 0.75f * Mathf.Sin(p)); low = Dir(d * 0.05f, -1, 0.1f + 0.45f * Mathf.Sin(p + 0.5f) + 0.25f * Mathf.Max(0, Mathf.Cos(p)));
                    break; }
                case Puppet: {                                     // elbows on strings, the rest dangles
                    float q = Mathf.Floor(t * 7) / 7;
                    up = Dir(d * 0.95f, 0.3f + 0.5f * Mathf.Sin(q * 5 + i * Mathf.PI), 0.1f); low = Dir(d * 0.35f * Mathf.Sin(q * 9 + o), -1, 0.35f * Mathf.Sin(q * 7.3f + o));
                    break; }
                }
                c.Arm[i * 2] = up; c.Arm[i * 2 + 1] = low;
            }
            switch (mode) {
            case Flail:
                c.Hips = new Vector3(16, 24 * s, 12 * s); c.Chest = new Vector3(26 + 14 * Mathf.Sin(6.3f * t), -34 * s, -16 * s + 12 * Mathf.Sin(4.7f * t));
                c.Head = new Vector3(10 + 32 * Mathf.Sin(8.7f * t), 40 * Mathf.Sin(5.3f * t), 46 * Mathf.Sin(6.1f * t));
                Run(c, w, 52, 85, 14, 18, 12 + 10 * Mathf.Sin(3.1f * t)); break;
            case Sprint:
                c.Hips = new Vector3(34, 8 * s, 0); c.Chest = new Vector3(56, -10 * s, 5 * s); c.Head = new Vector3(-8 + 6 * Mathf.Sin(31 * t), 0, 16 * Mathf.Sin(27 * t));
                Run(c, w, 66, 95, 14, 16, 4); break;
            case Freeze:
                c.Hips = new Vector3(14 * Snap(t, 1.8f, 20), 24 * Snap(t, 1.8f, 21), 12 * Snap(t, 1.8f, 22));
                c.Chest = new Vector3(26 * Snap(t, 2.6f, 23) + 2 * Mathf.Sin(59 * t), 46 * Snap(t, 2.6f, 24), 30 * Snap(t, 2.6f, 25) + 2 * Mathf.Sin(53 * t));
                c.Head = new Vector3(38 * Snap(t, 7, 26), 85 * Snap(t, 7, 27), 62 * Snap(t, 5, 28));
                for (int i = 0; i < 2; i++) Leg(c, i, 14 + 26 * Snap(t, 1.8f, 30 + i), 30 + 26 * Snap(t, 1.8f, 32 + i), 12 + 10 * Snap(t, 1.8f, 34 + i));
                break;
            case Spin:
                c.Hips = new Vector3(-6, 0, 8 * Mathf.Sin(5 * t)); c.Chest = new Vector3(-20, 0, 14 * Mathf.Sin(5 * t)); c.Head = new Vector3(-52 + 8 * Mathf.Sin(13 * t), 0, 24 * Mathf.Sin(6.7f * t));
                Run(c, w, 26, 70, 8, 10, 10); break;
            case Back:
                c.Hips = new Vector3(-34, 0, 6 * s); c.Chest = new Vector3(-86, 10 * s, 0); c.Head = new Vector3(-142 + 10 * Mathf.Sin(5 * t), 30 * Mathf.Sin(3.4f * t), 0);
                Run(c, w, 26, 40, 34, 62, 20); break;
            case Crab:
                c.Hips = new Vector3(10, 0, 7 * Mathf.Sin(11 * t)); c.Chest = new Vector3(26, 0, -10 * Mathf.Sin(11 * t)); c.Head = new Vector3(-10, 0, 48 * (Mathf.Sin(5.5f * t) > 0 ? 1 : -1) * Sm(Mathf.Abs(Mathf.Sin(5.5f * t)) * 3));
                for (int i = 0; i < 2; i++) { float p = Mathf.Max(0, Mathf.Sin(w * 1.4f + i * Mathf.PI)); Leg(c, i, 34 + 24 * p, 104 + 24 * p, 56 - 14 * p); }
                break;
            case Clutch:
                c.Hips = new Vector3(14 + 12 * Mathf.Sin(4.4f * t), 0, 0); c.Chest = new Vector3(34 + 26 * Mathf.Sin(4.4f * t), 16 * Mathf.Sin(16 * t), 0); c.Head = new Vector3(30 + 22 * Mathf.Sin(4.4f * t), 46 * Mathf.Sin(16 * t), 10 * Mathf.Sin(13 * t));
                for (int i = 0; i < 2; i++) { float p = Mathf.Max(0, Mathf.Sin(w + i * Mathf.PI)); Leg(c, i, 6 + 78 * p, 12 + 88 * p, 8); }
                break;
            case Drunk:
                c.Hips = new Vector3(10 * Mathf.Sin(1.7f * t), 18 * Mathf.Sin(1.3f * t), 16 * Mathf.Sin(2.3f * t)); c.Chest = new Vector3(8 + 26 * Mathf.Sin(1.7f * t + 0.5f), 0, 38 * Mathf.Sin(2.3f * t + 0.4f));
                c.Head = new Vector3(34 * Mathf.Sin(1.7f * t + 1), 0, 74 * Mathf.Sin(2.3f * t + 1));
                Run(c, w, 34, 55, 10, 26 + 18 * Mathf.Sin(3.7f * t), 6 + 14 * Mathf.Sin(2.3f * t)); break;
            case Gallop:
                c.Hips = new Vector3(74 + 8 * Mathf.Sin(w), 0, 5 * s); c.Chest = new Vector3(88 + 12 * Mathf.Sin(w + 0.6f), 0, -6 * s); c.Head = new Vector3(4 + 16 * Mathf.Sin(w), 22 * Snap(t, 3, 40), 55 * Snap(t, 3, 41));
                for (int i = 0; i < 2; i++) { float p = w + 0.45f * i; Leg(c, i, 52 + 42 * Mathf.Sin(p), 92 + 34 * Mathf.Cos(p), 14); }
                break;
            case Puppet: {
                float q = Mathf.Floor(t * 7) / 7, z = Mathf.Floor(w * 1.6f) / 1.6f;
                c.Hips = new Vector3(0, 14 * Mathf.Sin(q * 5), 10 * Mathf.Sin(q * 6)); c.Chest = new Vector3(14 * Mathf.Sin(q * 4.1f), 0, 16 * Mathf.Sin(q * 5));
                c.Head = new Vector3(14 + 22 * Mathf.Sin(q * 6.3f), 178, 34 * Mathf.Sin(q * 4.4f));      // its face is on its back
                for (int i = 0; i < 2; i++) { float p = Mathf.Sin(z + i * Mathf.PI); Leg(c, i, 62 * p, p > 0.3f ? 70 * p : 0, 10); }
                break; }
            case Dance: {                                          // four kinds of steps, four beats each
                float b = t / 0.44f, hit = 1 - Mathf.Pow(1 - b % 1f, 3), sway = Mathf.Sin(b * Mathf.PI), half = Mathf.Sin(b * Mathf.PI * 0.5f);
                int beat = (int)b, kind = beat / 4 % 4, left = beat & 1;
                for (int i = 0; i < 2; i++) {
                    float d = i == 1 ? 1f : -1f;
                    bool on = i == left;
                    Vector3 up, low;
                    if (kind == 0) {                                 // one finger to the sky, then to the ground
                        up = on ? Vector3.Lerp(Dir(d * 0.2f, -0.6f, 0.6f), Dir(d * 0.55f, 1, 0.2f), hit) : Dir(d * 0.9f, -0.55f, -0.1f); low = on ? up : Dir(-d * 0.75f, -0.35f, 0.5f);
                        Leg(c, i, on ? 6 : 24 * hit, on ? 8 : 40 * hit, 16);
                    } else if (kind == 1) {                          // squats and kicks
                        up = Dir(d * 0.9f, -0.2f, 0.6f); low = Dir(-d, 0.12f, 0.25f);
                        Leg(c, i, on ? 88 : 62, on ? 104 - 96 * hit : 128, on ? 4 : 26);
                    } else if (kind == 2) {                          // a wave goes through its arms
                        up = Dir(d, 0.55f * Mathf.Sin(b * Mathf.PI + i * Mathf.PI), 0.1f); low = Dir(d * 0.55f, Mathf.Sin(b * Mathf.PI + i * Mathf.PI + 1.1f), 0.1f);
                        Leg(c, i, 12 + 12 * sway * d, 34 + 20 * sway * d, 20);
                    } else {                                         // round and round over its head, and the knees knock
                        up = Dir(d * 0.3f, 1, 0.35f * Mathf.Sin(b * Mathf.PI * 2 + i)); low = Dir(Mathf.Cos(b * Mathf.PI * 2) * 0.8f, 0.75f, Mathf.Sin(b * Mathf.PI * 2) * 0.8f);
                        Leg(c, i, 26 + 14 * Mathf.Abs(sway), 60 + 30 * Mathf.Abs(sway), 24 * half);
                    }
                    c.Arm[i * 2] = up; c.Arm[i * 2 + 1] = low;
                }
                c.Hips = new Vector3(kind == 1 ? 14 : 4, 26 * half, 20 * sway); c.Chest = new Vector3(kind == 1 ? 18 : -6 + 10 * sway, -22 * half, -24 * sway);
                c.Head = new Vector3(12 - 34 * hit, 30 * half, 30 * sway);
                break; }
            }
            return c;
        }

        internal static Crazy Mix(Crazy a, Crazy b, float k)
        {
            var c = New();
            c.Hips = Vector3.Lerp(a.Hips, b.Hips, k); c.Chest = Vector3.Lerp(a.Chest, b.Chest, k); c.Head = Vector3.Lerp(a.Head, b.Head, k);
            for (int i = 0; i < 4; i++) { c.Arm[i] = Vector3.Lerp(a.Arm[i], b.Arm[i], k).normalized; c.Leg_[i] = Vector3.Lerp(a.Leg_[i], b.Leg_[i], k).normalized; }
            return c;
        }
    }

    /// <summary>The bones of one titan.</summary>
    internal sealed class CrazyBody
    {
        private static readonly string[] Names = { "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand",
            "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot", "LeftToeBase", "RightToeBase", "LeftShoulder", "RightShoulder" };
        private readonly Transform root;
        private readonly Transform[] bone = new Transform[Names.Length];
        private readonly Quaternion[] was = new Quaternion[Names.Length], wrote = new Quaternion[Names.Length];
        private Vector3 hipsWas, hipsWrote;
        private Quaternion hipsRest, chestRest;                // how these bones are turned when it stands straight
        private bool ready, began;
        private float foot;
        internal float Tall;                                   // how high its hips are

        internal CrazyBody(Component titan)
        {
            root = titan.transform;
            foreach (var t in titan.GetComponentsInChildren<Transform>(true))
            {
                int colon = t.name.LastIndexOf(':'), i = Array.IndexOf(Names, colon >= 0 ? t.name.Substring(colon + 1) : t.name);
                if (i >= 0 && bone[i] == null) bone[i] = t;
            }
            for (int i = 0; i < 18; i++) if (bone[i] == null) { Safe.WarnOnce("crazy", "titans have no " + Names[i] + ": Super Abnormals move like the others"); return; }
            var hips = Frame(bone[12].position, bone[15].position, bone[0].position, bone[1].position);
            int from = bone[20] != null && bone[21] != null ? 20 : 6;   // these two never move against the chest
            var chest = Frame(bone[from].position, bone[from == 20 ? 21 : 9].position, bone[3].position, bone[4].position);
            hipsRest = Quaternion.Inverse(hips) * bone[0].rotation;
            chestRest = Quaternion.Inverse(chest) * bone[3].rotation;
            Tall = Mathf.Max(0.5f, bone[0].position.y - root.position.y);
            foot = Mathf.Min(bone[14].position.y, bone[17].position.y) - root.position.y;
            ready = true;
        }

        private static Quaternion Frame(Vector3 left, Vector3 right, Vector3 low, Vector3 high) { var up = high - low; return Quaternion.LookRotation(Vector3.Cross(right - left, up), up); }
        private void Set(int i, Quaternion to, float k) { if (bone[i] != null) bone[i].rotation = k >= 0.999f ? to : Quaternion.Slerp(bone[i].rotation, to, k); }
        private void Aim(int i, int child, Vector3 to, float k) { if (bone[child] != null) Set(i, Quaternion.FromToRotation(bone[child].position - bone[i].position, to) * bone[i].rotation, k); }
        private float Lowest { get { return Mathf.Min(Mathf.Min(bone[14].position.y, bone[17].position.y), Mathf.Min(bone[8].position.y, bone[11].position.y)); } }

        /// <summary>After the game has moved it. k: how much of it is mad, arms: how much of its arms.</summary>
        internal void Put(Crazy c, float k, float arms)
        {
            if (!ready || root == null || bone[0] == null) return;
            for (int i = 0; i < bone.Length; i++)              // when the game did not move a bone since last time: from where it was, not from where I put it
            {
                if (bone[i] == null) continue;
                if (began && bone[i].localRotation == wrote[i]) bone[i].localRotation = was[i]; else was[i] = bone[i].localRotation;
            }
            if (began && bone[0].localPosition == hipsWrote) bone[0].localPosition = hipsWas; else hipsWas = bone[0].localPosition;
            float stands = Mathf.Min(bone[14].position.y, bone[17].position.y) - root.position.y;
            if (stands < Tall) foot = Mathf.Lerp(foot, stands, 0.1f);
            var q = Quaternion.Euler(0f, root.eulerAngles.y, 0f);
            Quaternion hips = q * Quaternion.Euler(c.Hips) * hipsRest, chest = q * Quaternion.Euler(c.Chest) * chestRest, head = q * Quaternion.Euler(c.Head) * chestRest;
            Set(0, hips, k);
            Set(1, q * Quaternion.Euler(Vector3.Lerp(c.Hips, c.Chest, 0.33f)) * chestRest, k); Set(2, q * Quaternion.Euler(Vector3.Lerp(c.Hips, c.Chest, 0.67f)) * chestRest, k); Set(3, chest, k);
            Set(4, q * Quaternion.Euler(Vector3.Lerp(c.Chest, c.Head, 0.45f)) * chestRest, k); Set(5, head, k);
            var toes = q * Quaternion.Euler(0f, c.Hips.y, 0f) * new Vector3(0f, -0.3f, 1f);
            for (int i = 0; i < 2; i++)
            {
                int a = 6 + i * 3, l = 12 + i * 3;
                Aim(a, a + 1, q * c.Arm[i * 2], arms); Aim(a + 1, a + 2, q * c.Arm[i * 2 + 1], arms);
                Aim(l, l + 1, q * c.Leg_[i * 2], k); Aim(l + 1, l + 2, q * c.Leg_[i * 2 + 1], k); Aim(l + 2, 18 + i, toes, k * 0.8f);
            }
            bone[0].position += Vector3.up * ((root.position.y + foot - Lowest) * k);      // something of it always stands on the ground
            for (int i = 0; i < bone.Length; i++) if (bone[i] != null) wrote[i] = bone[i].localRotation;
            hipsWrote = bone[0].localPosition;
            began = true;
        }
    }
}
