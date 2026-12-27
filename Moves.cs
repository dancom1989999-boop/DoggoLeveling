// How the big bosses move. Their steps are worked out from how fast they really go, and each foot stays where it was put down.
// Their attacks, their entrance and their end are in art/moves.txt. The Quest version (moves.c) does exactly the same.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Moves
    {
        internal const int Stomp = 0, Throw = 1, Breath = 2, Leap = 3, Rain = 4, Beam = 5, Swipe = 6, Burst = 7, Rise = 8, Roar = 9, Hurt = 10, Die = 11;
        private static readonly string[] order = { "stomp", "throw", "breath", "leap", "rain", "beam", "swipe", "burst", "rise", "roar", "hurt", "die" };
        private const int Dip = 0, Sink = 1, Lean = 2, Twist = 3, Roll = 4, Head = 5, Turn = 6, AR = 7, SR = 8, ER = 9, AL = 10, SL = 11, EL = 12, RZ = 13, RY = 14, LZ = 15, LY = 16, Channels = 17;
        private static readonly string[] names = { "dip", "sink", "lean", "twist", "roll", "head", "turn", "ar", "sr", "er", "al", "sl", "el", "rz", "ry", "lz", "ly" };
        private static readonly int[] metres = { Dip, Sink, RZ, RY, LZ, LY };

        /// <summary>Heights above the ground, and how far the foot reaches forward and back, in metres.</summary>
        internal sealed class Legs { internal float Hip, Knee, Ankle, Toe, Heel; }

        /// <summary>What it remembers from one frame to the next.</summary>
        internal sealed class Walk
        {
            internal float Phase, Speed, Turning, Shake, ShakeSpeed, LookX, LookY;
            internal readonly float[] Now = new float[Channels];
            internal bool Started;
            internal int Step;                           // 1 = the right foot came down in this frame, 2 = the left one
        }

        /// <summary>The turn of every joint, in degrees, and how far the hips are down, in metres.</summary>
        internal struct Pose { internal float Dip, ElbowR, ElbowL, ThighR, ThighL, ShinR, ShinL; internal Vector3 Body, Head, ArmR, ArmL; }

        private sealed class Key { internal float T; internal char Ease; internal readonly float[] V = new float[Channels]; internal readonly bool[] Set = new bool[Channels]; }
        private sealed class Move { internal float Time; internal bool Up; internal readonly List<Key> Keys = new List<Key>(); }
        private static readonly Move[] moves = new Move[order.Length];
        private static readonly Key nothing = new Key();

        internal static float Length(int move) => moves[move].Time;

        internal static void Init()
        {
            Move now = null;
            foreach (var line in Pics.Lines("moves.txt"))
            {
                var a = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (a.Length > 3 && a[0] == "move")
                {
                    int i = Array.IndexOf(order, a[1]);
                    now = i < 0 ? null : moves[i] = new Move { Time = F(a[2]), Up = a[3] == "up" };
                }
                else if (now != null && a.Length > 2 && a[0] == "k")
                {
                    var k = new Key { T = F(a[1]), Ease = a[2][0] };
                    for (int i = 3; i + 1 < a.Length; i += 2)
                        if (a[i] == "arm") { Put(k, AR, a[i + 1]); Put(k, AL, a[i + 1]); }
                        else if (a[i] == "out") { Put(k, SR, a[i + 1]); Put(k, SL, a[i + 1]); }
                        else if (a[i] == "elb") { Put(k, ER, a[i + 1]); Put(k, EL, a[i + 1]); }
                        else Put(k, Array.IndexOf(names, a[i]), a[i + 1]);
                    now.Keys.Add(k);
                }
            }
            foreach (var m in moves) if (m == null) throw new Exception("moves.txt is not complete");
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        private static void Put(Key k, int channel, string value) { if (channel < 0) return; k.V[channel] = F(value); k.Set[channel] = true; }

        /// <summary>Changes "v" (standing or walking) into what the move wants at this moment.</summary>
        private static void Apply(Move m, float at, float[] v)
        {
            bool first = m.Keys.Count > 0 && m.Keys[0].T <= 0f;
            Key a = first ? m.Keys[0] : nothing, b = null;
            for (int i = first ? 1 : 0; i < m.Keys.Count; i++) { b = m.Keys[i]; if (at < b.T) break; a = b; b = null; }
            float k = 1f;
            if (b == null) b = a;
            else
            {
                k = Mathf.Clamp01((at - a.T) / (b.T - a.T));
                k = b.Ease == 'i' ? k * k : b.Ease == 'o' ? 1f - (1f - k) * (1f - k) : k * k * (3f - 2f * k);
            }
            for (int i = 0; i < Channels; i++)
            {
                if (m.Up && i >= RZ) continue;
                float from = a.Set[i] ? a.V[i] : v[i], to = b.Set[i] ? b.V[i] : v[i];
                v[i] = from + (to - from) * k;
            }
        }

        /// <summary>Bends a leg so that the foot is at this place: forward z, up y. A foot that tilts stands on its toes or its heel, not in the ground.</summary>
        private static void Leg(Legs l, float dip, float z, float y, out float thigh, out float shin)
        {
            float a = l.Hip - l.Knee, b = l.Knee - l.Ankle, up = 0f;
            thigh = shin = 0f;
            for (int i = 0; i < 4; i++)
            {
                float dy = l.Hip - dip - l.Ankle - y - up;
                float d = Mathf.Clamp(Mathf.Sqrt(z * z + dy * dy), Mathf.Abs(a - b) + 0.3f, a + b - 0.03f);
                float bend = Mathf.PI - Mathf.Acos(Mathf.Clamp((a * a + b * b - d * d) / (2f * a * b), -1f, 1f)), off = Mathf.Acos(Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f));
                thigh = (Mathf.Atan2(-z, dy) - off) * Mathf.Rad2Deg;
                shin = bend * Mathf.Rad2Deg;
                float tilt = Mathf.Clamp((thigh + shin) * Mathf.Deg2Rad, -1.5f, 1.5f), want = tilt > 0f ? l.Toe * Mathf.Sin(tilt) : -l.Heel * Mathf.Sin(tilt);
                up += (want - up) * 0.7f;
            }
        }

        private static readonly float[] v = new float[Channels];

        /// <summary>speed forward in m/s, turning in degrees a second, look = where its head should turn in degrees, rough = 0 to 1, how much it trembles.</summary>
        internal static Pose Work(Walk w, Legs l, int move, float at, float dt, float t, float speed, float turning, float lookX, float lookY, float rough)
        {
            float size = l.Hip / 10f;
            Array.Clear(v, 0, Channels);
            w.Speed += (speed - w.Speed) * (1f - Mathf.Exp(-7f * dt));
            w.Turning += (Mathf.Abs(turning) - w.Turning) * (1f - Mathf.Exp(-6f * dt));
            float go = Mathf.Clamp01(w.Speed / (7f * size)), run = Mathf.Clamp01((w.Speed / size - 12f) / 9f), spot = Mathf.Clamp01((w.Turning - 20f) / 50f) * (1f - go);
            float stride = (4f + 0.32f * w.Speed / size) * size * go, duty = 0.6f - 0.13f * run, before = w.Phase;
            w.Phase = Mathf.Repeat(w.Phase + dt * (go > 0.02f ? w.Speed * duty / Mathf.Max(stride, 1f) : 0f) + dt * 0.9f * spot, 1f);
            w.Step = 0;
            for (int i = 0; i < 2; i++)
            {
                float p = Mathf.Repeat(w.Phase + i * 0.5f, 1f), b = Mathf.Repeat(before + i * 0.5f, 1f);
                if (p < duty && b >= duty && (go > 0.15f || spot > 0.3f)) w.Step = i + 1;
                float s = p < duty ? 0f : (p - duty) / (1f - duty), sm = s * s * (3f - 2f * s);
                v[i == 0 ? RZ : LZ] = p < duty ? stride * (0.5f - p / duty) : stride * (sm - 0.5f);
                v[i == 0 ? RY : LY] = p < duty ? 0f : Mathf.Sin(s * Mathf.PI) * ((1f + 0.9f * run) * go + 1.1f * spot) * size;
            }
            const float round = 2f * Mathf.PI;
            float swing = Mathf.Sin(w.Phase * round), bob = Mathf.Cos(w.Phase * 2f * round + 0.6f), breathe = Mathf.Sin(t * 1.25f), idle = 1f - go;
            v[Dip] = (0.45f + 0.07f * breathe) * size + (1f + 0.5f * run) * size * go + 0.28f * size * go * bob;
            v[Lean] = 3f + 1.4f * breathe * idle + (7f + 9f * run) * go - 1.6f * bob * go;
            v[Twist] = -swing * (8f + 5f * run) * go + 2.5f * Mathf.Sin(t * 0.43f) * idle;
            v[Roll] = Mathf.Cos(w.Phase * round) * 2.6f * (go + spot * 0.6f) + 1.2f * Mathf.Sin(t * 0.6f) * idle;
            v[AR] = swing * (20f + 16f * run) * go + 3f * breathe * idle;
            v[AL] = -v[AR] + 6f * breathe * idle;
            v[SR] = v[SL] = 9f + 1.5f * breathe + 5f * run * go;
            v[ER] = -16f - 2f * breathe - (14f + 38f * run) * go - 10f * swing * go;
            v[EL] = -16f - 2f * breathe - (14f + 38f * run) * go + 10f * swing * go;
            if (move >= 0)
            {
                foreach (int i in metres) v[i] /= size;          // moves.txt is written for hips at 10 m
                Apply(moves[move], at, v);
                foreach (int i in metres) v[i] *= size;
            }
            // Every joint follows a little behind, so nothing ever jumps. The feet hardly, or they would slide.
            for (int i = 0; i < Channels; i++)
            {
                float quick = i >= RZ ? 60f : i == Sink ? 100f : i == Head || i == Turn ? 13f : i == ER || i == EL ? 20f : 26f;
                w.Now[i] = w.Started ? w.Now[i] + (v[i] - w.Now[i]) * (1f - Mathf.Exp(-quick * dt)) : v[i];
            }
            w.Started = true;
            w.ShakeSpeed += (-160f * w.Shake - 11f * w.ShakeSpeed) * dt;         // hits shake it: a spring that comes to rest
            w.Shake += w.ShakeSpeed * dt;
            w.LookX += (Mathf.Clamp(lookX, -28f, 32f) - w.LookX) * (1f - Mathf.Exp(-5f * dt));
            w.LookY += (Mathf.Clamp(lookY, -58f, 58f) - w.LookY) * (1f - Mathf.Exp(-5f * dt));
            var n = w.Now;
            float r1 = rough * Mathf.Sin(t * 47f), r2 = rough * Mathf.Sin(t * 39f + 2f);
            var o = new Pose
            {
                Dip = n[Dip] + n[Sink], ElbowR = n[ER], ElbowL = n[EL],
                Body = new Vector3(n[Lean] - w.Shake + r1, n[Twist] + w.Shake * 0.5f, n[Roll] + r2),
                Head = new Vector3(n[Head] - n[Lean] * 0.55f + w.LookX + w.Shake * 0.8f + r2 * 1.5f, n[Turn] - n[Twist] * 0.7f + w.LookY, -n[Roll] * 0.6f),
                ArmR = new Vector3(n[AR] + r1 * 2f, 0f, n[SR] + w.Shake * 0.4f),
                ArmL = new Vector3(n[AL] + r2 * 2f, 0f, -n[SL] - w.Shake * 0.4f)
            };
            float dip = Mathf.Clamp(n[Dip], -0.3f, l.Hip - 1f);
            Leg(l, dip, n[RZ], n[RY], out o.ThighR, out o.ShinR);
            Leg(l, dip, n[LZ], n[LY], out o.ThighL, out o.ShinL);
            return o;
        }
    }
}
