// How a Super Abnormal moves: where every part of its body points, worked out from the time alone, so everybody sees the same madness.
// Then its bones are turned that way, after the game has moved them. The same as crazy.c and the middle of titans.c of the Quest version.
using System;
using System.Collections.Generic;
using AoQShared;
using UnityEngine;

namespace DoggoLeveling
{
    /// <summary>Angles: forwards, round, to the side. Arms and legs are directions: x to its right, y up, z forwards. 0, 1 = left upper and lower part, 2, 3 = right.
    /// Look: how much its face follows you. Jaw: how far its mouth is open. Reach: the hand that holds somebody, 1 = in front of its face, 2 = in its mouth.</summary>
    internal sealed class Crazy
    {
        internal const int Flail = 0, Sprint = 1, Freeze = 2, Spin = 3, Back = 4, Crab = 5, Clutch = 6, Drunk = 7, Gallop = 8, Puppet = 9, Stare = 10, Stalk = 11, Loom = 12, Dance = 13, Eat = 14, Chew = 15,
            Plain = 16;                                        // every now and then it is a titan like any other, so you can hit it
        internal const float Slot = 5.4f, Beat = 0.6f;         // so long it does one thing; one beat of its dance
        internal Vector3 Hips, Chest, Head;
        internal readonly Vector3[] Arm = new Vector3[4], Leg_ = new Vector3[4];
        internal float Look, Jaw, Reach;
        private static float Sm(float x) => Mathf.SmoothStep(0f, 1f, x);

        private static float Hash(uint n) { unchecked { n ^= n >> 16; n *= 0x45D9F3Bu; n ^= n >> 16; n *= 0x45D9F3Bu; n ^= n >> 16; } return (n & 0xffff) / 65535f; }

        /// <summary>Goes to somewhere else so many times a second. hold: how much of that time it stays where it is. From -1 to 1.</summary>
        private static float Drift(float t, float rate, float hold, int which)
        {
            float q = t * rate;
            int k = Mathf.FloorToInt(q);
            float a = Hash(unchecked((uint)(k * 31 + which * 977 + 5))), b = Hash(unchecked((uint)((k + 1) * 31 + which * 977 + 5)));
            return Mathf.Lerp(a, b, Sm((q - k - hold) / (1f - hold))) * 2f - 1f;
        }

        // when it is mad: every third thing or so is quiet, and that is worse
        private static readonly int[] things = { Stare, Sprint, Flail, Stalk, Back, Puppet, Loom, Gallop, Freeze, Stare, Crab, Spin, Stalk, Clutch, Drunk, Loom };
        private static int Does(int slot, int id) => Hash(unchecked((uint)(slot * 13 + id * 57 + 3))) < 0.4f ? Plain : things[(int)(Hash(unchecked((uint)(slot * 7 + id * 131))) * 15.999f)];

        /// <summary>What it does now, and for how long already.</summary>
        internal static int Mode(int id, double time, out float since)
        {
            double at = time + id % 97 * 0.37;
            int slot = (int)Math.Floor(at / 5.4), now = Does(slot, id);
            since = (float)(at - slot * 5.4);
            return now == Does(slot - 1, id) ? Plain : now;    // never the same madness twice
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
            for (int i = 0; i < 2; i++) { float p = walk + i * Mathf.PI, up = 0.5f + 0.5f * Mathf.Cos(p); Leg(c, i, from + far * Mathf.Sin(p), knee + lift * up * up, side); }
        }

        /// <summary>walk: goes on with every step, 2 pi = two steps. side: 1 = it holds somebody in its right hand.</summary>
        internal static Crazy Pose(int mode, float t, float w, int side)
        {
            var c = new Crazy();
            float s = Mathf.Sin(w);
            for (int i = 0; i < 2; i++) {                            // arms first: they differ the most. The lower part always comes a moment after the upper one
                float d = i != 0 ? 1f : -1f, o = i * 2.1f;
                Vector3 up = new Vector3(d * 0.3f, -1, 0), low = up;
                switch (mode) {
                case Flail:                                        // arms over its head, thrown around like wet ropes
                    up = Dir(d * (0.6f + 0.4f * Mathf.Sin(4.3f * t + o)), 0.4f + 0.8f * Mathf.Sin(3.5f * t + o), 0.6f * Mathf.Cos(3.9f * t + o));
                    low = Dir(d * (0.35f + 0.8f * Mathf.Sin(4.3f * t + o - 1)), 0.4f + 1.1f * Mathf.Sin(3.5f * t + o - 1.1f), 0.9f * Mathf.Cos(3.9f * t + o - 1));
                    break;
                case Sprint:                                       // they trail behind it and sway
                    up = Dir(d * 0.42f, 0.08f + 0.14f * Mathf.Sin(6 * t + o), -1); low = Dir(d * (0.25f + 0.15f * Mathf.Sin(6 * t + o - 0.9f)), 0.25f + 0.3f * Mathf.Sin(6 * t + o - 1.2f), -1);
                    break;
                case Freeze:                                       // twists into a wrong shape, slowly, then into another one
                    up = Dir(d * (0.5f + 0.5f * Mathf.Abs(Drift(t, 0.8f, 0.35f, 1 + i))), Drift(t, 0.8f, 0.35f, 3 + i), 0.8f * Drift(t, 0.8f, 0.35f, 5 + i));
                    low = Dir(Drift(t - 0.15f, 0.8f, 0.35f, 7 + i), Drift(t - 0.15f, 0.8f, 0.35f, 9 + i) + 0.03f * Mathf.Sin(15 * t), Drift(t - 0.15f, 0.8f, 0.35f, 11 + i));
                    break;
                case Spin:                                         // an aeroplane
                    up = Dir(d, 0.1f + 0.2f * Mathf.Sin(2.6f * t + o), -0.1f); low = Dir(d, 0.1f + 0.34f * Mathf.Sin(2.6f * t + o - 0.9f), -0.3f);
                    break;
                case Back:                                         // it is bent over backwards: they hang down behind its head
                    up = Dir(d * 0.45f, -0.35f, -0.9f + 0.2f * Mathf.Sin(3 * t + o)); low = Dir(d * (0.15f + 0.3f * Mathf.Sin(3 * t + o - 0.8f)), -1, -0.35f + 0.3f * Mathf.Sin(2.6f * t + o - 0.8f));
                    break;
                case Crab: {                                       // claws up, open and shut
                    float shut = 0.5f + 0.5f * Mathf.Sin(5 * t + o);
                    up = Dir(d, 0.1f + 0.15f * Mathf.Sin(2.5f * t), 0.35f); low = Dir(-d * 0.6f * shut + d * 0.25f, 1, 0.35f);
                    break; }
                case Clutch:                                       // both hands on its head, elbows out
                    up = Dir(d * 0.95f, 0.42f + 0.08f * Mathf.Sin(5 * t), 0.35f); low = Dir(-d * 0.8f, 0.75f, -0.12f);
                    break;
                case Drunk: {                                      // windmills
                    float a = 2.9f * t + i * 2.4f, b = a - 0.8f;
                    up = Dir(d * 0.45f, Mathf.Cos(a), Mathf.Sin(a)); low = Dir(d * 0.2f, Mathf.Cos(b), Mathf.Sin(b));
                    break; }
                case Gallop: {                                     // they are its front legs
                    float p = w + 0.5f * i + Mathf.PI * 0.9f;
                    up = Dir(d * 0.22f, -1, 0.25f + 0.75f * Mathf.Sin(p)); low = Dir(d * 0.05f, -1, 0.1f + 0.45f * Mathf.Sin(p - 0.5f) + 0.2f * Mathf.Cos(p));
                    break; }
                case Puppet: {                                     // elbows on strings, the rest dangles after them
                    float e = Drift(t, 1.5f, 0.3f, 50 + i), f = Drift(t - 0.22f, 1.5f, 0.1f, 50 + i);
                    up = Dir(d * 0.95f, 0.3f + 0.55f * e, 0.1f); low = Dir(d * 0.5f * f, -1, 0.4f * Drift(t - 0.22f, 1.5f, 0.1f, 52 + i));
                    break; }
                case Stare:                                        // they just hang there, a bit too long
                    up = Dir(d * 0.2f, -1, 0.06f); low = Dir(d * 0.06f, -1, 0.16f + 0.03f * Mathf.Sin(1.3f * t + o));
                    break;
                case Stalk:                                        // hands half up, ready
                    up = Dir(d * 0.5f, -0.7f, 0.5f + 0.1f * Mathf.Sin(1.8f * t + o)); low = Dir(d * (0.05f + 0.12f * Mathf.Sin(1.8f * t + o - 0.8f)), 0.2f + 0.14f * Mathf.Sin(1.4f * t + o - 0.8f), 1);
                    break;
                case Loom: {                                       // pulls itself together, grows, and opens its arms over you
                    float grow = Sm((t - 0.9f) / 1.5f), lean = Sm((t - 2.5f) / 1.3f);
                    up = Vector3.Normalize(Vector3.Lerp(Dir(-d * 0.1f, -0.8f, 0.6f), Dir(d, 0.55f - 0.1f * lean + 0.06f * Mathf.Sin(1.7f * t + o), 0.1f + 0.35f * lean), grow));
                    low = Vector3.Normalize(Vector3.Lerp(Dir(-d * 0.7f, 0.2f, 0.6f), Vector3.Lerp(Dir(d * 0.55f, 1, 0.1f), Dir(d * 0.25f, 0.15f + 0.1f * Mathf.Sin(1.7f * t + o - 0.8f), 1), lean), Sm((t - 1.1f) / 1.5f)));
                    break; }
                case Eat:                                          // the hand that holds somebody goes to its mouth (see reach); the other one shakes with greed
                    up = Dir(d * 0.55f, -0.75f, 0.4f); low = Dir(-d * (0.25f + 0.1f * Mathf.Sin(3 * t)), 0.35f + 0.12f * Mathf.Sin(4.1f * t), 0.9f);
                    break;
                case Chew: {                                       // stuffs it in with both hands, then lets them sink
                    float stuff = 1 - Sm((t - 1.5f) / 0.9f);
                    up = Vector3.Normalize(Vector3.Lerp(Dir(d * 0.3f, -1, 0.1f), Dir(d * 0.55f, -0.25f + 0.06f * Mathf.Sin(5 * t + i * Mathf.PI), 0.8f), stuff)); low = Vector3.Normalize(Vector3.Lerp(Dir(d * 0.12f, -1, 0.25f), Dir(-d * 0.62f, 0.75f, 0.22f), stuff));
                    break; }
                }
                c.Arm[i * 2] = up; c.Arm[i * 2 + 1] = low;
            }
            switch (mode) {
            case Flail:
                c.Hips = new Vector3(14, 20 * s, 10 * s); c.Chest = new Vector3(24 + 12 * Mathf.Sin(2.9f * t), -30 * s, -14 * s + 10 * Mathf.Sin(2.3f * t));
                c.Head = new Vector3(6 + 24 * Mathf.Sin(3.4f * t), 32 * Mathf.Sin(2.5f * t), 38 * Mathf.Sin(2.9f * t)); c.Jaw = 0.5f + 0.4f * Mathf.Sin(2.3f * t);
                Run(c, w, 48, 78, 12, 14, 10); break;
            case Sprint:                                           // low, straight at you, and its face never leaves yours
                c.Hips = new Vector3(32, 8 * s, 0); c.Chest = new Vector3(54, -10 * s, 5 * s); c.Head = new Vector3(-6, 0, 9 * Mathf.Sin(3 * t)); c.Look = 0.8f; c.Jaw = 0.8f * Sm(t / 2);
                Run(c, w, 60, 88, 12, 12, 4); break;
            case Freeze:
                c.Hips = new Vector3(12 * Drift(t, 0.6f, 0.3f, 20), 22 * Drift(t, 0.6f, 0.3f, 21), 10 * Drift(t, 0.6f, 0.3f, 22));
                c.Chest = new Vector3(26 * Drift(t, 0.8f, 0.35f, 23), 44 * Drift(t, 0.8f, 0.35f, 24), 30 * Drift(t, 0.8f, 0.35f, 25));
                c.Head = new Vector3(34 * Drift(t, 1.1f, 0.45f, 26), 75 * Drift(t, 1.1f, 0.45f, 27), 58 * Drift(t, 1.1f, 0.45f, 28)); c.Jaw = 0.5f + 0.5f * Drift(t, 0.8f, 0.2f, 29);
                for (int i = 0; i < 2; i++) Leg(c, i, 12 + 20 * Drift(t, 0.6f, 0.3f, 30 + i), 26 + 20 * Drift(t, 0.6f, 0.3f, 32 + i), 12 + 8 * Drift(t, 0.6f, 0.3f, 34 + i));
                break;
            case Spin:
                c.Hips = new Vector3(-6, 0, 8 * Mathf.Sin(2.6f * t)); c.Chest = new Vector3(-18, 0, 13 * Mathf.Sin(2.6f * t)); c.Head = new Vector3(-48 + 6 * Mathf.Sin(2 * t), 0, 20 * Mathf.Sin(2.6f * t - 0.6f)); c.Jaw = 0.7f;
                Run(c, w, 26, 60, 8, 10, 10); break;
            case Back:
                c.Hips = new Vector3(-34, 0, 6 * s); c.Chest = new Vector3(-86, 10 * s, 0); c.Head = new Vector3(-142 + 8 * Mathf.Sin(2.4f * t), 26 * Mathf.Sin(1.7f * t), 0); c.Jaw = 0.5f;
                Run(c, w, 26, 40, 34, 58, 20); break;
            case Crab:
                c.Hips = new Vector3(10, 0, 6 * Mathf.Sin(5 * t)); c.Chest = new Vector3(26, 0, -9 * Mathf.Sin(5 * t)); c.Head = new Vector3(-10, 0, 44 * Mathf.Sin(2.5f * t)); c.Look = 0.6f; c.Jaw = 0.35f + 0.35f * Mathf.Sin(5 * t);
                for (int i = 0; i < 2; i++) { float p = 0.5f + 0.5f * Mathf.Sin(w * 1.4f + i * Mathf.PI); Leg(c, i, 34 + 22 * p, 104 + 22 * p, 56 - 14 * p); }
                break;
            case Clutch:
                c.Hips = new Vector3(12 + 10 * Mathf.Sin(2.4f * t), 0, 0); c.Chest = new Vector3(32 + 22 * Mathf.Sin(2.4f * t), 14 * Mathf.Sin(5 * t), 0); c.Head = new Vector3(28 + 18 * Mathf.Sin(2.4f * t - 0.4f), 34 * Mathf.Sin(5 * t - 0.5f), 9 * Mathf.Sin(3.7f * t)); c.Jaw = 0.5f + 0.5f * Mathf.Sin(2.4f * t);
                for (int i = 0; i < 2; i++) { float p = 0.5f + 0.5f * Mathf.Sin(w + i * Mathf.PI); p *= p; Leg(c, i, 6 + 70 * p, 12 + 80 * p, 8); }
                break;
            case Drunk:
                c.Hips = new Vector3(10 * Mathf.Sin(1.4f * t), 16 * Mathf.Sin(1.1f * t), 14 * Mathf.Sin(1.9f * t)); c.Chest = new Vector3(8 + 24 * Mathf.Sin(1.4f * t - 0.5f), 0, 34 * Mathf.Sin(1.9f * t - 0.4f));
                c.Head = new Vector3(30 * Mathf.Sin(1.4f * t - 1), 0, 62 * Mathf.Sin(1.9f * t - 1)); c.Jaw = 0.4f;
                Run(c, w, 32, 50, 10, 24, 6 + 10 * Mathf.Sin(1.9f * t)); break;
            case Gallop:
                c.Hips = new Vector3(74 + 8 * s, 0, 5 * s); c.Chest = new Vector3(88 + 12 * Mathf.Sin(w - 0.6f), 0, -6 * s); c.Head = new Vector3(4 + 14 * Mathf.Sin(w - 1), 0, 40 * Drift(t, 0.7f, 0.3f, 41)); c.Look = 0.75f; c.Jaw = 0.7f;
                for (int i = 0; i < 2; i++) { float p = w + 0.45f * i; Leg(c, i, 52 + 42 * Mathf.Sin(p), 92 + 34 * Mathf.Cos(p), 14); }
                break;
            case Puppet:
                c.Hips = new Vector3(0, 14 * Drift(t, 1.5f, 0.3f, 60), 10 * Drift(t, 1.5f, 0.3f, 61)); c.Chest = new Vector3(14 * Drift(t, 1.5f, 0.3f, 62), 0, 18 * Drift(t, 1.5f, 0.3f, 63));
                c.Head = new Vector3(14 + 18 * Drift(t - 0.2f, 1.5f, 0.1f, 64), 178, 32 * Drift(t - 0.2f, 1.5f, 0.1f, 65)); c.Jaw = 0.3f;      // its face is on its back
                for (int i = 0; i < 2; i++) { float p = Mathf.Sin(w + i * Mathf.PI), k = 0.5f + 0.5f * p; Leg(c, i, 52 * p, 4 + 62 * k * k, 10); }
                break;
            case Plain: case Stare:                              // stands still, straight, and looks. Its head sinks to one side, very slowly. Then it smiles
                c.Hips = new Vector3(0, 0, 0); c.Chest = new Vector3(6 + 2.5f * Mathf.Sin(1.3f * t), 0, 0); c.Head = new Vector3(6, 0, 46 * Sm((t - 0.8f) / 2.6f)); c.Look = 1; c.Jaw = 0.75f * Sm((t - 3.2f) / 1.4f);
                for (int i = 0; i < 2; i++) Leg(c, i, 1, 3, 4);
                break;
            case Stalk:                                            // long careful steps, bent low, its face always on you
                c.Hips = new Vector3(22, 7 * s, 4 * s); c.Chest = new Vector3(46 + 3 * Mathf.Sin(1.8f * t), -9 * s, -4 * s); c.Head = new Vector3(0, 0, 20 * Mathf.Sin(0.9f * t)); c.Look = 1; c.Jaw = 0.2f + 0.15f * Mathf.Sin(1.8f * t);
                Run(c, w, 34, 52, 30, 44, 9); break;
            case Loom: {
                float grow = Sm((t - 0.9f) / 1.5f), lean = Sm((t - 2.5f) / 1.3f), down = Sm(t / 0.8f) * (1 - grow);
                c.Hips = new Vector3(26 * down + 8 * lean, 0, 0); c.Chest = new Vector3(58 * down - 20 * grow * (1 - lean) + 40 * lean, 0, 5 * Mathf.Sin(1.7f * t) * lean); c.Head = new Vector3(50 * down - 14 * grow * (1 - lean) + 10 * lean, 0, 16 * Mathf.Sin(1.2f * t) * lean);
                c.Look = 0.2f + 0.8f * lean; c.Jaw = Sm((t - 2.3f) / 1);
                for (int i = 0; i < 2; i++) Leg(c, i, 6 + 34 * down + 6 * lean, 10 + 62 * down + 8 * lean, 8 + 10 * grow);
                break; }
            case Eat: {                                            // lifts it up, looks at it, puts its head to one side... and opens its mouth
                float d = side != 0 ? 1f : -1f, admire = Sm((t - 0.4f) / 0.8f) * (1 - Sm((t - 1.6f) / 0.7f)), bite = Sm((t - 1.6f) / 0.9f), gnaw = Sm((t - 2.6f) / 0.4f);
                c.Hips = new Vector3(4 + 6 * bite, -8 * d, 0); c.Chest = new Vector3(8 + 14 * bite, -10 * d * (1 - bite), 0); c.Head = new Vector3(10 + 8 * admire + 6 * bite - 8 * gnaw * Mathf.Sin(6 * t), 6 * d * (1 - bite), 34 * admire * Mathf.Sin(1.1f * t + 0.6f) - 7 * d * bite);
                c.Jaw = 0.12f + 0.88f * Sm((t - 1.1f) / 1.1f) - 0.4f * gnaw * (0.5f + 0.5f * Mathf.Sin(6 * t)); c.Reach = Sm(t / 0.9f) + bite;
                for (int i = 0; i < 2; i++) Leg(c, i, i == side ? -8 : 18, 14, 10);
                break; }
            case Chew: {                                           // chews, throws its head back, swallows, and then it looks for you again
                float back = Sm((t - 1.7f) / 0.7f) * (1 - Sm((t - 3) / 0.8f)), chew = 1 - Sm((t - 1.7f) / 0.5f);
                c.Hips = new Vector3(6 - 10 * back, 0, 0); c.Chest = new Vector3(22 - 34 * back, 5 * Mathf.Sin(3 * t) * chew, 0); c.Head = new Vector3(22 + 7 * Mathf.Sin(6 * t) * chew - 78 * back, 9 * Mathf.Sin(3 * t) * chew, 12 * Mathf.Sin(2.2f * t) * chew + 30 * Sm((t - 3.1f) / 0.8f));
                c.Jaw = (0.25f + 0.25f * Mathf.Sin(6 * t)) * chew + 0.25f * back + 0.7f * Sm((t - 3.1f) / 0.8f); c.Look = Sm((t - 3) / 0.8f);
                for (int i = 0; i < 2; i++) Leg(c, i, i != 0 ? 14 : -4, 14, 10);
                break; }
            case Dance: {                                          // four kinds of steps, three beats each
                float b = t / Beat, hit = Sm(b % 1f * 1.6f), sway = Mathf.Sin(b * Mathf.PI), half = Mathf.Sin(b * Mathf.PI * 0.5f), knock = 0.5f - 0.5f * Mathf.Cos(b * Mathf.PI * 2);
                int beat = (int)b, kind = beat / 3 % 4, left = beat & 1;
                for (int i = 0; i < 2; i++) {
                    float d = i != 0 ? 1f : -1f;
                    bool on = i == left;
                    Vector3 up, low;
                    if (kind == 0) {                                 // one finger to the sky, then to the ground
                        up = on ? Vector3.Lerp(Dir(d * 0.2f, -0.6f, 0.6f), Dir(d * 0.55f, 1, 0.2f), hit) : Dir(d * 0.9f, -0.55f, -0.1f); low = on ? up : Dir(-d * 0.75f, -0.35f, 0.5f);
                        Leg(c, i, on ? 6 : 24 * hit, on ? 8 : 40 * hit, 16);
                    } else if (kind == 1) {                          // squats and kicks
                        up = Dir(d * 0.9f, -0.2f, 0.6f); low = Dir(-d, 0.12f, 0.25f);
                        Leg(c, i, on ? 88 : 62, on ? 104 - 96 * hit : 128, on ? 4 : 26);
                    } else if (kind == 2) {                          // a wave goes through its arms
                        up = Dir(d, 0.55f * Mathf.Sin(b * Mathf.PI + i * Mathf.PI), 0.1f); low = Dir(d * 0.55f, Mathf.Sin(b * Mathf.PI + i * Mathf.PI - 1.1f), 0.1f);
                        Leg(c, i, 12 + 12 * sway * d, 34 + 20 * sway * d, 20);
                    } else {                                         // round and round over its head, and the knees knock
                        up = Dir(d * 0.3f, 1, 0.35f * Mathf.Sin(b * Mathf.PI + i)); low = Dir(Mathf.Cos(b * Mathf.PI) * 0.8f, 0.75f, Mathf.Sin(b * Mathf.PI) * 0.8f);
                        Leg(c, i, 26 + 14 * knock, 60 + 30 * knock, 24 * half);
                    }
                    c.Arm[i * 2] = up; c.Arm[i * 2 + 1] = low;
                }
                c.Hips = new Vector3(kind == 1 ? 14 : 4, 26 * half, 20 * sway); c.Chest = new Vector3(kind == 1 ? 18 : -6 + 10 * sway, -22 * half, -24 * sway);
                c.Head = new Vector3(8 - 26 * knock, 30 * half, 30 * sway); c.Jaw = 0.4f + 0.3f * knock;
                break; }
            }
            return c;
        }

        internal static Crazy Mix(Crazy a, Crazy b, float k)
        {
            var c = new Crazy { Hips = Vector3.Lerp(a.Hips, b.Hips, k), Chest = Vector3.Lerp(a.Chest, b.Chest, k), Head = Vector3.Lerp(a.Head, b.Head, k), Look = Mathf.Lerp(a.Look, b.Look, k), Jaw = Mathf.Lerp(a.Jaw, b.Jaw, k), Reach = Mathf.Lerp(a.Reach, b.Reach, k) };
            for (int i = 0; i < 4; i++) { c.Arm[i] = Vector3.Lerp(a.Arm[i], b.Arm[i], k); c.Leg_[i] = Vector3.Lerp(a.Leg_[i], b.Leg_[i], k); }
            return c;
        }

        /// <summary>No part of it ever jumps: it speeds up and slows down. The body is heavy, the legs have to keep up. This one goes after "to", v is how fast it goes.</summary>
        internal void Follow(Crazy v, Crazy to, float dt)
        {
            Hips = Soft(Hips, ref v.Hips, to.Hips, 0.2f, dt); Chest = Soft(Chest, ref v.Chest, to.Chest, 0.2f, dt); Head = Soft(Head, ref v.Head, to.Head, 0.2f, dt);
            for (int i = 0; i < 4; i++) { Arm[i] = Soft(Arm[i], ref v.Arm[i], to.Arm[i], 0.22f, dt); Leg_[i] = Soft(Leg_[i], ref v.Leg_[i], to.Leg_[i], 0.1f, dt); }
            Look = Soft(Look, ref v.Look, to.Look, 0.16f, dt); Jaw = Soft(Jaw, ref v.Jaw, to.Jaw, 0.16f, dt); Reach = Soft(Reach, ref v.Reach, to.Reach, 0.16f, dt);
        }

        internal void Set(Crazy c)
        {
            Hips = c.Hips; Chest = c.Chest; Head = c.Head; Look = c.Look; Jaw = c.Jaw; Reach = c.Reach;
            for (int i = 0; i < 4; i++) { Arm[i] = c.Arm[i]; Leg_[i] = c.Leg_[i]; }
        }

        internal static float Soft(float now, ref float speed, float to, float time, float dt)
        {
            float w = 2f / time, x = w * dt, e = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x), off = now - to, v = (speed + w * off) * dt;
            speed = (speed - w * v) * e;
            return to + (off + v) * e;
        }
        private static Vector3 Soft(Vector3 now, ref Vector3 speed, Vector3 to, float time, float dt) =>
            new Vector3(Soft(now.x, ref speed.x, to.x, time, dt), Soft(now.y, ref speed.y, to.y, time, dt), Soft(now.z, ref speed.z, to.z, time, dt));
    }

    /// <summary>The bones of one titan, and the look of a Super Abnormal.</summary>
    internal sealed class CrazyBody
    {
        private static readonly string[] Names = { "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand",
            "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot", "LeftToeBase", "RightToeBase", "LeftShoulder", "RightShoulder", "LeftGrabPos", "RightGrabPos", "Jaw" };
        private static readonly string[] Nails = { "Thumb4", "Index4", "Middle4", "Ring4", "Pinky4" };
        private static readonly int[] longer = { 7, 10, 8, 11, 5 };
        private static readonly float[] most = { 1.22f, 1.3f, 1.28f, 1.2f }, some = { 1.1f, 1.12f, 1.1f, 1.05f };      // forearm, hand, neck, size of the hand
        private readonly Transform root;
        private readonly Transform[] bone = new Transform[Names.Length];
        private readonly Quaternion[] was = new Quaternion[20], wrote = new Quaternion[20];
        private readonly Vector3[] arms_ = new Vector3[5];
        private static readonly int[] parts = { 6, 7, 9, 10, 12, 13, 15, 16 };
        private readonly Vector3[] points = new Vector3[8];
        private readonly float[] size;
        private Vector3 hipsWas, hipsWrote, mouthAt, teethAt;
        private Transform mouth, teeth;
        private Quaternion hipsRest, chestRest;                // how these bones are turned when it stands straight
        private float lift, liftSpeed;
        internal readonly bool Ready;
        internal bool Began;
        internal float Tall;                                   // how high its hips are
        internal Vector3 HeadAt => bone[5].position;

        /// <summary>Finds its bones, and gives a scary one its look: pale and dead, with black hair, the face and the nails.</summary>
        internal CrazyBody(Component titan, Renderer skin, bool scary)
        {
            root = titan.transform;
            size = scary ? most : some;
            var all = titan.GetComponentsInChildren<Transform>(true);
            foreach (var t in all)
            {
                int i = Array.IndexOf(Names, Bare(t.name));
                if (i >= 0 && bone[i] == null) bone[i] = t;
            }
            for (int i = 0; i < 18; i++) if (bone[i] == null) { Safe.WarnOnce("crazy", "titans have no " + Names[i] + ": Super Abnormals move like the others"); return; }
            var hips = Frame(bone[12].position, bone[15].position, bone[0].position, bone[1].position);
            int from = bone[20] != null && bone[21] != null ? 20 : 6;   // these two never move against the chest
            var chest = Frame(bone[from].position, bone[from == 20 ? 21 : 9].position, bone[3].position, bone[4].position);
            hipsRest = Quaternion.Inverse(hips) * bone[0].rotation;
            chestRest = Quaternion.Inverse(chest) * bone[3].rotation;
            Tall = Mathf.Max(0.5f, 1.143f * (Vector3.Distance(bone[12].position, bone[13].position) + Vector3.Distance(bone[13].position, bone[14].position)));      // from its legs, so it may be sitting now
            for (int i = 0; i < 5; i++) arms_[i] = bone[longer[i]].localPosition;
            Ready = true;
            if (!scary || bone[24] == null) return;            // the others look like any titan
            if (skin != null)
            {
                var mats = skin.materials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].HasProperty("_Color")) mats[i].color = i == 0 && mats.Length > 1 ? new Color(0.05f, 0.045f, 0.05f) : new Color(0.5f, 0.59f, 0.63f);
            }
            if (skin is SkinnedMeshRenderer s && s.sharedMesh != null) for (int i = 0; i < s.sharedMesh.blendShapeCount; i++) s.SetBlendShapeWeight(i, 0f);      // the face was made for this head
            var face = Beasts.Model("madface");
            if (face == null) return;
            Part(face, 'h', bone[5], Vector3.zero);
            mouth = Part(face, 'g', bone[5], mouthAt = At(face, 'g')); teeth = Part(face, 'f', bone[5], teethAt = At(face, 'f'));
            foreach (var t in all)
            {
                string n = Bare(t.name);
                foreach (var nail in Nails) if (n == "LeftHand" + nail || n == "RightHand" + nail) Part(face, 'N', t, Vector3.zero);
            }
        }

        private static string Bare(string name) { int colon = name.LastIndexOf(':'); return colon >= 0 ? name.Substring(colon + 1) : name; }
        private static Vector3 At(Pet face, char g) => face.Pivots.TryGetValue(g, out var p) ? p : Vector3.zero;
        /// <summary>The face can only be made when its colours are ready.</summary>
        internal static bool FaceReady { get { var p = Beasts.Model("madface"); return p == null || Pets.Paint(p) != null; } }
        private static Transform Part(Pet face, char g, Transform on, Vector3 at)
        {
            var o = new GameObject("DoggoLeveling_Face");
            o.transform.SetParent(on, false);
            o.transform.localPosition = at;
            o.AddComponent<MeshFilter>().sharedMesh = Pets.Shape(face, g);
            var look = o.AddComponent<MeshRenderer>();
            look.sharedMaterial = Pets.Paint(face);
            Detail.Dress(look);
            return o.transform;
        }

        /// <summary>Its arms and its neck are too long. The game may move them back, so this is done again and again.</summary>
        internal void Stretch()
        {
            if (!Ready || bone[0] == null) return;
            for (int i = 0; i < 5; i++) bone[longer[i]].localPosition = arms_[i] * size[i / 2];
            bone[8].localScale = bone[11].localScale = Vector3.one * size[3];
        }

        /// <summary>A mouth that is much too big.</summary>
        internal void Jaw(float open)
        {
            if (mouth == null || teeth == null) return;
            open = Mathf.Clamp01(open);
            mouth.localPosition = mouthAt + Vector3.down * (0.045f * open); mouth.localScale = new Vector3(1f, 0.35f + 1.05f * open, 1f);
            teeth.localPosition = teethAt + new Vector3(0f, -0.14f * open, -0.01f * open);
        }

        private static Quaternion Frame(Vector3 left, Vector3 right, Vector3 low, Vector3 high) { var up = high - low; return Quaternion.LookRotation(Vector3.Cross(right - left, up), up); }
        private void Set(int i, Quaternion to, float k) { if (bone[i] != null) bone[i].rotation = k >= 0.999f ? to : Quaternion.Slerp(bone[i].rotation, to, k); }
        private void Aim(int i, int child, Vector3 to, float k) { if (bone[child] != null) Set(i, Quaternion.FromToRotation(bone[child].position - bone[i].position, to) * bone[i].rotation, k); }
        private float Lowest { get { return Mathf.Min(Mathf.Min(bone[14].position.y, bone[17].position.y), Mathf.Min(bone[8].position.y, bone[11].position.y)); } }

        /// <summary>After the game has moved it. k: how much of it is mad, arms: how much of its arms, side: the hand that holds somebody.</summary>
        internal void Put(Crazy c, float k, float arms, int side, float dt)
        {
            if (!Ready || root == null || bone[0] == null) return;
            for (int i = 0; i < 20; i++)                       // when the game did not move a bone since last time: from where it was, not from where I put it
            {
                if (bone[i] == null) continue;
                if (Began && bone[i].localRotation == wrote[i]) bone[i].localRotation = was[i]; else was[i] = bone[i].localRotation;
            }
            if (Began && bone[0].localPosition == hipsWrote) bone[0].localPosition = hipsWas; else hipsWas = bone[0].localPosition;
            float u = Tall / 4.585f;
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
            var back = Quaternion.Inverse(q);
            for (int i = 0; i < 8; i++)                        // no arm or leg turns faster than this, however far apart two moves are: else it could flip over
            {
                int p = parts[i];
                Vector3 dir = back * (bone[p + 1].position - bone[p].position).normalized;
                float limit = (i < 4 ? 400f / Mathf.Max(arms, 0.2f) : 800f / Mathf.Max(k, 0.2f)) * dt;      // less so while the game moves it
                if (Began && Vector3.Angle(points[i], dir) > limit)
                {
                    dir = Vector3.RotateTowards(points[i], dir, limit * Mathf.Deg2Rad, 0f).normalized;
                    Aim(p, p + 1, q * dir, 1f);
                }
                points[i] = dir;
            }
            if (c.Reach > 0.01f && bone[22 + side] != null)    // the hand that holds somebody
            {
                int r = 6 + side * 3, g = 22 + side;
                float d = side != 0 ? 1f : -1f, near = Mathf.Clamp01(c.Reach);
                Vector3 h = bone[5].position, show = h + q * Quaternion.Euler(0f, c.Head.y, 0f) * new Vector3(d * 0.25f * u, -0.25f * u, 1.75f * u), to = Vector3.Lerp(show, h + q * Quaternion.Euler(c.Head) * new Vector3(0f, 0.1f * u, 0.52f * u), c.Reach - 1f);
                Vector3 s = bone[r].position, e = bone[r + 1].position, way = to - s, n = way.normalized, pole = q * new Vector3(d * 0.8f, -1f, -0.2f);
                float l1 = Vector3.Distance(s, e), l2 = Vector3.Distance(e, bone[g].position), far = Mathf.Clamp(way.magnitude, Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.01f), along = (l1 * l1 + far * far - l2 * l2) / (2f * far), off = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
                pole = (pole - n * Vector3.Dot(pole, n)).normalized;
                Aim(r, r + 1, Vector3.Lerp(e - s, n * along + pole * off, near), arms);
                e = bone[r + 1].position;
                var hand = bone[g].position - e;
                Set(r + 1, Quaternion.FromToRotation(hand, Vector3.Lerp(hand, to - e, near)) * bone[r + 1].rotation, arms);
            }
            Vector3 up = bone[0].position, feet = root.position;
            float tall = up.y - Lowest + 0.08f * Tall;         // something of it always stands on the ground
            if (!Began) { lift = tall; liftSpeed = 0f; }
            lift = Crazy.Soft(lift, ref liftSpeed, tall, 0.09f, dt);
            bone[0].position = new Vector3(Mathf.Lerp(up.x, feet.x, k), Mathf.Lerp(up.y, feet.y + lift, k), Mathf.Lerp(up.z, feet.z, k));
            for (int i = 0; i < 20; i++) if (bone[i] != null) wrote[i] = bone[i].localRotation;
            hipsWrote = bone[0].localPosition;
            Began = true;
        }
    }
}
