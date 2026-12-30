// What the places of 1.33 do: things to buy between the zombies, the crystal of the castle, football, volleyball, bowling, parkour, the lobby with
// its shooting range and trophies; and the circle of the battle royale and the disguises of prop hunt. The same messages as party.c of the Quest version.
using System;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;
using Random = UnityEngine.Random;
using Raw = OVRInput.RawButton;

namespace DoggoLeveling
{
    internal static class NewGames
    {
        // ---- my hands and head: where they are in the arena, and how fast ----

        private static readonly Vector3[] hand = new Vector3[2], handGo = new Vector3[2];
        private static readonly bool[] handOk = new bool[2], grips = new bool[2], hadGrip = new bool[2], pulls = new bool[2], hadPull = new bool[2];
        private static Vector3 body, bodyGo;
        private static bool bodyOk;

        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        private static bool Dead => StaticVariables.killed || StaticVariables.grabbed;
        private static Vector3 At(Vector3 local) => Gym.Place + local;

        private static void Hands(PlayerManager pm, float dt)
        {
            bool menu = Menus.Open;
            for (int i = 0; i < 2; i++)
            {
                hadGrip[i] = grips[i];
                hadPull[i] = pulls[i];
                grips[i] = !menu && OVRInput.Get(i == 0 ? Raw.LHandTrigger : Raw.RHandTrigger);
                pulls[i] = !menu && OVRInput.Get(i == 0 ? Raw.LIndexTrigger : Raw.RIndexTrigger);
                var anchor = i == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
                if (anchor == null || dt < 0.001f) { handOk[i] = false; continue; }
                Vector3 p = anchor.position - Gym.Place;
                if (handOk[i]) handGo[i] = Vector3.Lerp(handGo[i], (p - hand[i]) / dt, 0.4f);
                hand[i] = p;
                handOk[i] = true;
            }
            if (pm.centerEyeAnchor == null || dt < 0.001f) { bodyOk = false; return; }
            Vector3 head = pm.centerEyeAnchor.transform.position - Gym.Place;
            if (bodyOk) bodyGo = Vector3.Lerp(bodyGo, (head - body) / dt, 0.3f);
            body = head;
            bodyOk = true;
        }

        private static void Gone(ref GameObject g) { if (g != null) Object.Destroy(g); g = null; }

        // ---- things to buy between the zombies ----

        private const int Strong = 10, Health = 11;
        private sealed class Stall { internal string Name, Model; internal int Price, What, N; internal float X, Z, Size; internal GameObject Ware, Stand; }
        private static readonly Stall[] stalls =
        {
            new Stall { Name = "2 bombs", Model = "bomb", Price = 300, What = Arms.Bombs, N = 2, X = -3f, Z = -21.6f, Size = 1.6f },
            new Stall { Name = "5 throwing knives", Model = "knife", Price = 200, What = Arms.Knives, N = 5, X = 0f, Z = -21.6f, Size = 1.6f },
            new Stall { Name = "Potion: 2 health when you drink it", Model = "potion", Price = 400, What = Arms.Potion, N = 1, X = 3f, Z = -21.6f, Size = 2f },
            new Stall { Name = "Strength: 25% more damage", Model = "power", Price = 1200, What = Strong, X = -21f, Z = -3f, Size = 1.6f },
            new Stall { Name = "Full health", Model = "heartgem", Price = 600, What = Health, X = 21f, Z = -3f, Size = 1.6f },
            new Stall { Name = "Strength: 25% more damage", Model = "power", Price = 1500, What = Strong, X = 4f, Z = 21f, Size = 1.6f }
        };
        private static readonly Vector3[] gates = { new Vector3(-12f, 1.4f, -6f), new Vector3(12f, 1.4f, -6f), new Vector3(0f, 1.4f, 8f) };
        private static readonly int[] gatePrice = { 750, 750, 1000 };
        private static int nearOne = -1;
        private static float said;

        private static void ZombieShop()
        {
            int close = -1;
            float t = Time.time;
            for (int i = 0; i < stalls.Length; i++)
            {
                var s = stalls[i];
                Vector3 top = new Vector3(s.X, i < 3 ? 1.35f : 1.4f, s.Z);
                if (s.Ware == null)
                {
                    s.Ware = Rooms.Put(s.Model, At(top), 0f, s.Size);
                    if (i >= 3 && s.Stand == null) s.Stand = Rooms.Put("stand", At(new Vector3(s.X, 0f, s.Z)), 0f, 1f);
                }
                if (s.Ware != null) s.Ware.transform.SetPositionAndRotation(At(top + Vector3.up * (0.05f * Mathf.Sin(t * 2f + i))), Quaternion.Euler(0f, t * 40f % 360f, 0f));
                for (int h = 0; h < 2; h++)
                {
                    if (!handOk[h] || Vector3.Distance(hand[h], top) > 0.8f) continue;
                    close = i;
                    if (!pulls[h] || hadPull[h]) continue;
                    said = t + 3f;                       // the answer stays readable
                    if (s.What < Strong && !Arms.Room(s.What)) { Plugin.Show("You can't carry more of those"); continue; }
                    if (!Dungeon.Pay(s.Price)) { Plugin.Show($"You have {Dungeon.Cash:N0} points, it costs {s.Price:N0}"); continue; }
                    Sfx.Me("buy", 0.8f);
                    Arms.Buzz(h == 0, 0.7f, 0.15f);
                    if (s.What < Strong) Arms.Find(s.What, s.N); else if (s.What == Strong) Arms.Stronger(); else Dungeon.Heal(20);
                    Plugin.Show($"{s.Name}. {Dungeon.Cash:N0} points left");
                }
            }
            for (int i = 0; i < 3; i++)
            {
                if ((Gym.BuiltRoom >> i & 1) == 1) continue;
                for (int h = 0; h < 2; h++)
                {
                    if (!handOk[h] || Mathf.Abs(hand[h].x - gates[i].x) > 1.9f || Mathf.Abs(hand[h].z - gates[i].z) > 1.9f) continue;
                    close = 100 + i;
                    if (!pulls[h] || hadPull[h] || t < doorAt) continue;
                    said = t + 3f;
                    if (!Dungeon.Pay(gatePrice[i])) { Plugin.Show($"You have {Dungeon.Cash:N0} points, the door costs {gatePrice[i]:N0}"); continue; }
                    doorAt = t + 2f;                     // it takes a moment until it is open: don't pay twice
                    Sfx.Me("buy", 0.8f);
                    Dungeon.OpenDoor(i, Me);
                }
            }
            if (close >= 0 && (close != nearOne || t > said))
            {
                said = t + 4f;
                Plugin.Show(close >= 100 ? $"Open this door: {gatePrice[close - 100]:N0} points. You have {Dungeon.Cash:N0}. Trigger = open" : $"{stalls[close].Name}: {stalls[close].Price:N0} points. You have {Dungeon.Cash:N0}. Trigger = buy");
            }
            nearOne = close;
        }

        private static float doorAt;

        // ---- the ball of football, volleyball and bowling: the host works out where it flies ----

        internal const int Football = 1, Volley = 2, Bowling = 3;
        private const int Pins = 10, AllPins = 1023, Rounds = 5;
        private static readonly Vector3 BowlAt = new Vector3(-14.5f, 1.08f, 2.3f);
        private static readonly Dictionary<int, int> team = new Dictionary<int, int>();
        private static int sport, turn, throwNow, frame = 1, pins = AllPins, fell, lastSide, bowlHand, told = -1;
        private static int[] score = new int[0], order = new int[0];
        private static bool waits = true, held;
        private static Vector3 ball, speed, seenBall;
        private static float freeAt, nextSend, nextTouch, heard, thrownAt, spin;
        private static GameObject ballGo;
        private static readonly GameObject[] pinGo = new GameObject[Pins];
        private static readonly float[] pinSince = new float[Pins], pinWay = new float[Pins];
        private static readonly RaycastHit[] hits = new RaycastHit[24];

        private static float SizeOf(int s) => s == Football ? 0.35f : s == Volley ? 0.24f : 0.16f;
        private static float Size => SizeOf(sport);
        private static Vector3 PinAt(int i) { int r = i < 1 ? 0 : i < 3 ? 1 : i < 6 ? 2 : 3, j = i - r * (r + 1) / 2; return new Vector3(9.4f + r * 0.5f, 0.04f, (j - r * 0.5f) * 0.4f); }
        private static int Bowler => turn >= 0 && turn < order.Length ? order[turn] : 0;
        private static bool IsHere(int actor) => PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.GetPlayer(actor) != null;

        private static void TellBall()
        {
            nextSend = Time.time + (speed.magnitude > 0.1f ? 0.1f : 1f);
            Link.SendOwn("sball", sport, ball, speed, waits);
        }

        private static void TellBowl() => Link.SendOwn("sbowl", turn, throwNow, frame, pins, order, score);

        private static void PlaceBall(Vector3 at, float wait)
        {
            ball = seenBall = at;
            speed = Vector3.zero;
            waits = true;
            freeAt = Time.time + wait;
            TellBall();
        }

        private static void Serve(int side) { lastSide = side; PlaceBall(new Vector3(side == 1 ? -6f : 6f, 1.9f, 0f), 1.5f); }

        private static string BowlText()
        {
            var l = new List<string>();
            for (int i = 0; i < order.Length && i < 8; i++) l.Add($"{Games.Name(order[i])} {score[i]}");
            return string.Join("   ", l.ToArray());
        }

        /// <summary>Host: a game starts.</summary>
        internal static void SportBegin(int which, Dictionary<int, int> teams)
        {
            team.Clear();
            foreach (var kv in teams) team[kv.Key] = kv.Value;
            sport = which;
            pins = AllPins;
            turn = throwNow = 0;
            thrownAt = 0f;
            held = false;
            frame = 1;
            order = new int[0];
            if (which == Football) PlaceBall(new Vector3(0f, 0.35f, 0f), 5f);
            if (which == Volley) Serve(Random.Range(0, 2));
            if (which != Bowling) return;
            order = new List<int>(team.Keys).ToArray();
            score = new int[order.Length];
            PlaceBall(BowlAt, 1f);
            TellBowl();
        }

        internal static void SportJoin(int actor, int side) { if (sport != 0) team[actor] = side; }

        internal static void SportEnd()
        {
            if (sport == 0) return;
            sport = 0;
            Link.SendOwn("sball", 0, ball, speed, true);
        }

        /// <summary>Host: false = a whole team has left.</summary>
        internal static bool SportEnough()
        {
            if (sport == Bowling) return true;
            bool red = false, blue = false, hadRed = false, hadBlue = false;
            foreach (var kv in team) if (kv.Value == 0) { hadRed = true; red |= IsHere(kv.Key); } else { hadBlue = true; blue |= IsHere(kv.Key); }
            return (red || !hadRed) && (blue || !hadBlue);
        }

        internal static string BowlStatus() => sport == Bowling ? $"Round {Mathf.Min(frame, Rounds)} of {Rounds}. {BowlText()}" : "";

        private static void Point(int side, string what)
        {
            if (!Games.SportPoint(side, what)) return;   // that was the last one
            if (sport == Football) PlaceBall(new Vector3(0f, 0.35f, 0f), 3f); else Serve(side == 0 ? 1 : 0);
        }

        /// <summary>Host: it was hit, by me or by someone else.</summary>
        private static void Kicked(int by, Vector3 at, Vector3 v)
        {
            if (sport == 0 || Time.time < freeAt || !(v.sqrMagnitude < 1600f) || !((at - ball).sqrMagnitude < 16f)) return;
            if (sport == Bowling)
            {
                if (by != Bowler || thrownAt > 0f) return;
                thrownAt = Time.time;
                ball = at;
                v = new Vector3(Mathf.Clamp(v.x, 2f, 13f), Mathf.Clamp(v.y, -3f, 2f), Mathf.Clamp(v.z, -2.5f, 2.5f));
                fell = 0;
            }
            if (team.TryGetValue(by, out int side)) lastSide = side;
            speed = v;
            waits = false;
            TellBall();
        }

        private static void Kick(Vector3 v)
        {
            nextTouch = Time.time + 0.3f;
            speed = v;                                   // I see it right away
            waits = false;
            heard = Time.time;
            Sfx.Play(sport == Volley ? "pop" : "step", At(ball), 0.8f, 6f, sport == Volley ? 0.7f : 1.4f);
            Arms.Buzz(true, 0.5f, 0.08f);
            Arms.Buzz(false, 0.5f, 0.08f);
            if (Games.Host) Kicked(Me, ball, v); else Link.SendOwn("skick", ball, v);
        }

        private static void TouchBall()
        {
            if (!Gym.Inside || Dead) return;
            if (sport == Bowling)
            {
                if (Bowler != Me || !waits) { held = false; return; }
                for (int h = 0; h < 2; h++)
                    if (!held && handOk[h] && grips[h] && !hadGrip[h] && Vector3.Distance(hand[h], ball) < 1f) { held = true; bowlHand = h; Sfx.Me("tink", 0.4f); }
                if (!held) return;
                ball = seenBall = hand[bowlHand];
                if (grips[bowlHand]) return;
                held = false;
                if (ball.x > -6f || Mathf.Abs(ball.z) > 3f) { ball = seenBall = BowlAt; Plugin.Show("Roll it from behind the red line"); return; }
                ball.x = Mathf.Max(ball.x, -13f);
                ball.z = Mathf.Clamp(ball.z, -0.6f, 0.6f);
                Kick(handGo[bowlHand] * 1.7f);
                return;
            }
            if (Time.time < nextTouch) return;
            for (int h = 0; h < 2; h++)
            {
                if (!handOk[h] || Vector3.Distance(hand[h], ball) > Size + 0.2f) continue;
                Vector3 off = (ball - hand[h]).normalized, v;
                if (sport == Volley)                     // up and over the net, with a bit of help
                {
                    float to = ball.x > 0f ? -1f : 1f;
                    v = handGo[h] * 0.7f + off * 1.5f;
                    v.x = Mathf.Clamp(v.x + to * 3.2f, -11f, 11f);
                    v.z = Mathf.Clamp(v.z, -4f, 4f);
                    v.y = Mathf.Clamp(v.y + 3.6f, ball.y < 2.4f ? 5.2f : -4f, 8.5f);
                }
                else v = Vector3.ClampMagnitude(handGo[h] * 1.4f + off * 1.5f, 20f);
                Kick(v);
                return;
            }
            if (sport != Football || !bodyOk) return;
            Vector3 away = new Vector3(ball.x - body.x, 0f, ball.z - body.z);
            if (away.magnitude > Size + 0.38f || ball.y > body.y + 0.3f) return;
            Vector3 run = Vector3.ClampMagnitude(new Vector3(bodyGo.x, 0f, bodyGo.z), 9f);
            Kick(run * 1.45f + away.normalized * 2.4f + Vector3.up * (run.magnitude > 3f ? 2.6f : 1f));
        }

        private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        private static void PinFalls(int i, float way)
        {
            if ((pins >> i & 1) == 0) return;
            pins &= ~(1 << i);
            fell++;
            for (int k = 0; k < Pins; k++)               // and takes others with it
            {
                if ((pins >> k & 1) == 0) continue;
                Vector3 d = PinAt(k) - PinAt(i);
                if (d.magnitude < 0.75f && Mathf.Abs(Mathf.DeltaAngle(YawOf(d), way)) < 48f && Random.value < 0.72f) PinFalls(k, YawOf(d));
            }
        }

        private static void BowlNext()
        {
            bool all = pins == 0;
            string who = Games.Name(Bowler);
            score[turn] += fell + (all ? throwNow == 0 ? 10 : 5 : 0);
            Link.Announce(all ? throwNow == 0 ? $"STRIKE! {who} gets 20" : $"Spare! {who} cleared the rest" : $"{who} knocked over {fell}");
            thrownAt = 0f;
            if (all || throwNow == 1)
            {
                throwNow = 0;
                pins = AllPins;
                do { if (++turn >= order.Length) { turn = 0; frame++; } } while (frame <= Rounds && !IsHere(Bowler));
            }
            else throwNow = 1;
            if (frame > Rounds)
            {
                int best = 0;
                for (int i = 1; i < order.Length; i++) if (score[i] > score[best]) best = i;
                TellBowl();
                Games.SportWon(order[best], score[best]);
                return;
            }
            PlaceBall(BowlAt, 0.5f);
            TellBowl();
        }

        private static bool Wall(Vector3 from, Vector3 to, out RaycastHit first)
        {
            first = default(RaycastHit);
            Vector3 way = to - from;
            int n = Physics.RaycastNonAlloc(from, way.normalized, hits, way.magnitude, ~0, QueryTriggerInteraction.Ignore);
            float near = float.MaxValue;
            for (int i = 0; i < n; i++) if (hits[i].distance < near && Gym.Part(hits[i].collider)) { near = hits[i].distance; first = hits[i]; }
            return near < float.MaxValue;
        }

        private static void Fly(float dt)
        {
            if (waits) return;
            float r = Size, floor = r + (sport == Bowling ? 0.04f : 0f), bounce = sport == Bowling ? 0.1f : sport == Volley ? 0.55f : 0.62f;
            speed.y -= (sport == Volley ? 5.5f : 9.81f) * dt;
            float fast = speed.magnitude;
            Vector3 to = ball + speed * dt;
            if (fast > 0.1f && Wall(At(ball), At(to + speed.normalized * r), out var hit) && hit.normal.y < 0.7f)
            {
                ball = hit.point + hit.normal * (r + 0.01f) - Gym.Place;
                float into = Vector3.Dot(speed, hit.normal);
                if (into < 0f) speed -= hit.normal * (into * (1f + bounce));
            }
            else ball = to;
            bool down = ball.y <= floor;
            if (down)
            {
                ball.y = floor;
                if (speed.y < 0f) speed.y = speed.y < -1.5f ? -speed.y * bounce : 0f;
                float slow = Mathf.Exp(-(sport == Bowling ? 0.05f : 0.55f) * dt);
                speed.x *= slow;
                speed.z *= slow;
            }
            if (!Games.Host) return;
            if (sport == Football)
            {
                if (Mathf.Abs(ball.x) > 25f + r && Mathf.Abs(ball.x) < 27.2f && Mathf.Abs(ball.z) < 3.6f && ball.y < 2.5f) { Point(ball.x > 0f ? 1 : 0, "Goal for"); return; }      // red stands at +x: a ball in there is a goal for blue
                if (down && fast < 0.05f) waits = true;
            }
            else if (sport == Volley)
            {
                if (!down) return;
                int side = ball.x > 0f ? 0 : 1;
                bool inside = Mathf.Abs(ball.x) < 9.25f && Mathf.Abs(ball.z) < 4.75f;
                Point(1 - (inside ? side : lastSide), inside ? "Point for" : "Out! Point for");
            }
            else
            {
                if (ball.x > -12f && Mathf.Abs(ball.z) > 0.76f && ball.x < 12f) { ball.z = ball.z > 0f ? 1f : -1f; speed.z = 0f; ball.y = r - 0.02f; }        // the gutter
                for (int i = 0; i < Pins; i++)
                {
                    if ((pins >> i & 1) == 0) continue;
                    Vector3 p = PinAt(i);
                    float dx = p.x - ball.x, dz = p.z - ball.z;
                    if (Mathf.Sqrt(dx * dx + dz * dz) >= r + 0.1f) continue;
                    PinFalls(i, YawOf(new Vector3(dx + 0.1f, 0f, dz)));
                    speed.z -= dz * 1.5f;
                    speed.x *= 0.93f;
                    TellBowl();
                }
                float since = Time.time - thrownAt;
                if (thrownAt > 0f && since > 1.5f && (ball.x > 13f - r || since > 9f || down && fast < 0.3f)) { waits = true; BowlNext(); }
            }
        }

        private static void SportGone() { Gone(ref ballGo); for (int i = 0; i < Pins; i++) Gone(ref pinGo[i]); }

        private static void SportTick(float dt)
        {
            bool mine = Gym.Here && Gym.Kind == "hall";
            if (!Games.Host && sport != 0 && Time.time - heard > 8f && !(sport == Bowling && waits)) sport = 0;      // the host is gone
            if (!mine || sport == 0) { SportGone(); if (!mine) sport = 0; return; }
            TouchBall();
            for (int k = 0; k < 2 && sport != 0; k++) Fly(dt / 2f);
            if (sport == 0) return;
            if (Games.Host && Time.time > nextSend && !held) TellBall();
            seenBall = Vector3.Distance(seenBall, ball) > 4f ? ball : Vector3.Lerp(seenBall, ball, 1f - Mathf.Exp(-22f * dt));
            if (ballGo == null) ballGo = Rooms.Put(sport == Football ? "soccer" : sport == Volley ? "volley" : "bowl", At(seenBall), 0f, 1f);
            spin = (spin + speed.magnitude * dt * 160f) % 360f;
            if (ballGo != null) ballGo.transform.SetPositionAndRotation(At(seenBall), Quaternion.Euler(0f, YawOf(speed), 0f) * Quaternion.Euler(spin, 0f, 0f));
            if (sport != Bowling) return;
            for (int i = 0; i < Pins; i++)
            {
                if (pinGo[i] == null) { pinGo[i] = Rooms.Put("pin", At(PinAt(i)), 0f, 1.25f); pinSince[i] = 0f; }
                if (pinGo[i] == null) continue;
                var tr = pinGo[i].transform;
                if ((pins >> i & 1) == 1) { pinSince[i] = 0f; tr.SetPositionAndRotation(At(PinAt(i)), Quaternion.identity); continue; }
                if (pinSince[i] <= 0f) { pinSince[i] = Time.time; pinWay[i] = Random.Range(40f, 140f); if (Random.value < 0.34f) Sfx.Play("tink", At(PinAt(i)), 0.7f, 8f, Random.Range(0.6f, 0.9f)); }
                float t = Time.time - pinSince[i];
                Vector3 p = PinAt(i) + Quaternion.Euler(0f, pinWay[i], 0f) * Vector3.forward * (Mathf.Min(t, 0.5f) * 1.6f);
                tr.SetPositionAndRotation(t > 1.4f ? At(Vector3.down * 30f) : At(p + Vector3.up * 0.1f), Quaternion.Euler(0f, pinWay[i], 0f) * Quaternion.Euler(90f * Mathf.SmoothStep(0f, 1f, t / 0.3f), 0f, 0f));
            }
            int now = frame * 2 + throwNow;
            if (Bowler != Me) told = -1;
            else if (waits && told != now) { told = now; Plugin.Show($"Your turn! Take the ball with a grip button. Round {frame} of {Rounds}. {BowlText()}"); }
        }

        // ---- parkour ----

        internal static readonly string[] Courses = { "Easy", "Medium", "Hard" };
        private static int course, reached;
        private static float leftAt, nextPaid;
        private static Vector3 safe;

        private static bool Checkpoint(int c, int n, out Vector3 at)
        {
            foreach (var m in Gym.Marks) if (m.Kind == c && m.N == n) { at = m.At; return true; }
            at = Vector3.zero;
            return false;
        }

        internal static string BestTime(int c) { int b = Progress.Get("best_par" + c); return b > 0 ? $"{b / 100}.{b % 100:00} s" : "none yet"; }

        private static void CourseDone(int c, float t)
        {
            string key = "best_par" + c;
            int time = Mathf.RoundToInt(t * 100f), old = Progress.Get(key);
            bool best = old == 0 || time < old;
            Sfx.Me("flagwin", 0.8f);
            Plugin.Show($"{Courses[c - 1]} course done in {t:0.00} s!" + (best ? " Your best time" : ""));
            if (best) Progress.Put(key, time);
            if (Time.time > nextPaid) { nextPaid = Time.time + 120f; Plugin.Show(Progress.Give(Worth.Course * c)); }
            if (PhotonNetwork.InRoom) Link.SendOwn("parkdone", c, t);
            if (Games.Host) Games.ParkWon(Me, t);
        }

        /// <summary>Host: everyone to the start of this course.</summary>
        internal static void ParkBegin(int c) { Link.SendOwn("parkgo", c); Gym.GoTo(Gym.Spot(c - 1, Me % 10)); }
        /// <summary>Only me.</summary>
        internal static void GoCourse(int c)
        {
            if (!Gym.Here || Gym.Kind != "parkour") { Plugin.Say("Open the parkour first", true); return; }
            course = 0;
            Gym.GoTo(Gym.Spot(c - 1, Me % 10));
        }

        private static void ParkTick()
        {
            if (!Gym.Here || Gym.Kind != "parkour" || !Gym.Inside || !bodyOk) { course = 0; return; }
            for (int c = 1; c < 4; c++)                  // on the first place of a course: it starts when you leave it
                if (Checkpoint(c, 0, out var start) && Mathf.Abs(body.x - start.x) < 2.7f && Mathf.Abs(body.z - start.z) < 3.2f) { course = c; reached = 0; leftAt = Time.time; safe = start; return; }
            if (course == 0) { if (body.y < 2.1f && !Dead) Admin.Place(At(Gym.Spot(0, Me % 5)), true); return; }
            float t = Time.time - leftAt;
            if (Checkpoint(course, reached + 1, out var next) && Mathf.Abs(body.x - next.x) < 1.9f && Mathf.Abs(body.z - next.z) < 1.9f && body.y > next.y + 0.5f && body.y < next.y + 2.6f && t > 1f)
            {
                reached++;
                safe = next;
                if (Checkpoint(course, reached + 1, out _)) { Sfx.Me("beep", 0.5f); Plugin.Show($"Checkpoint {reached}. {t:0.0} s"); }
                else { int c = course; course = 0; CourseDone(c, t); }
                return;
            }
            if (body.y < 2.05f && !Dead) { Sfx.Me("splat", 0.5f); Admin.Place(At(safe + Vector3.up * 0.05f), true); }
        }

        // ---- the lobby ----

        private static readonly GameObject[] targets = new GameObject[12];
        private static readonly float[] hiddenUntil = new float[12];
        private static readonly List<GameObject> things = new List<GameObject>();
        private static TMPro.TextMeshPro board;
        private static float roundEnds, nextPay, nextBoard;
        private static int points;
        private static bool shooting;
        internal static int BestRange => Progress.Get("range_best");

        /// <summary>I stand at the counter.</summary>
        internal static bool AtCounter => Gym.Here && Gym.Kind == "lobby" && Gym.Inside && bodyOk && Counter(body);
        internal static bool Counter(Vector3 p) => p.z > 1.5f && p.z < 5f && p.x > -12.5f && p.x < 18.5f;

        private static Vector3 TargetAt(int i, Vector3 at) => at + Vector3.right * (i % 3 == 0 ? 0f : 1.6f * Mathf.Sin(Time.time % 1000f * (0.5f + 0.13f * (i % 4)) + i));

        /// <summary>A ball of paint in the lobby. True = it hit a target.</summary>
        internal static bool Pellet(Vector3 from, Vector3 to, bool mine)
        {
            if (Gym.Kind != "lobby") return false;
            int steps = (int)(Vector3.Distance(from, to) / 0.2f) + 1;
            foreach (var m in Gym.Marks)
            {
                if (m.Kind != 0 || m.N < 0 || m.N >= targets.Length || Time.time < hiddenUntil[m.N]) continue;
                Vector3 t = At(TargetAt(m.N, m.At));
                for (int k = 0; k <= steps; k++)
                {
                    Vector3 p = Vector3.Lerp(from, to, k / (float)steps);
                    float off = new Vector2(p.x - t.x, p.y - t.y).magnitude;
                    if (Mathf.Abs(p.z - t.z) > 0.22f || off > 0.66f) continue;
                    Sfx.Play("tink", t, 0.9f, 12f, 1.3f);
                    if (!mine) return true;
                    hiddenUntil[m.N] = Time.time + 1.2f;
                    for (int j = 0; j < 5; j++) Beasts.AddBit("bspark", t, Random.insideUnitSphere * 4f + Vector3.up * 2f, 0.6f, 0.3f, 0.02f, true);
                    if (Time.time > roundEnds) { points = 0; roundEnds = Time.time + 30f; Plugin.Show("Go! 30 seconds"); }
                    points += off < 0.15f ? 2 : 1;       // the middle counts double
                    return true;
                }
            }
            return false;
        }

        private static TMPro.TextMeshPro Sign(Vector3 at, float yaw, float size, string text)
        {
            var s = Extra.NewSign();
            if (s == null) return null;
            s.gameObject.name = "DoggoLeveling_Lobby";
            s.transform.SetParent(Gym.Root, false);
            s.transform.localPosition = at;
            s.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            s.fontSize = size;
            s.text = text;
            return s;
        }

        private static void BuildLobby()
        {
            foreach (var m in Gym.Marks)
            {
                if (m.Kind == 0 && m.N >= 0 && m.N < targets.Length) targets[m.N] = Rooms.Put("target", At(m.At), 0f, 1f);
                if (m.Kind == 1 && m.N >= 0 && m.N < 2 + Beasts.Count)
                {
                    string stat = m.N == 0 ? "frost" : m.N == 1 ? "mountain" : Beasts.Stat(m.N - 2);
                    if (Progress.Get(stat) > 0) things.Add(Rooms.Put(Progress.Get("hard_" + stat) > 0 ? "trophyhard" : "trophy", At(m.At), 90f, 1f));
                }
                if (m.Kind != 2) continue;
                if (m.N == 0) Sign(m.At, -90f, 7f, "Your trophies: one for each big boss you beat, a golden one on hard");
                else board = Sign(m.At, 0f, 9f, "");
            }
        }

        private static void LobbyTick()
        {
            foreach (var m in Gym.Marks)
                if (m.Kind == 0 && m.N >= 0 && m.N < targets.Length && targets[m.N] != null) targets[m.N].transform.position = At(TargetAt(m.N, m.At)) + (Time.time < hiddenUntil[m.N] ? Vector3.down * 40f : Vector3.zero);
            bool now = Time.time < roundEnds;
            if (board != null && (Time.time > nextBoard || now != shooting))
            {
                nextBoard = Time.time + 0.5f;
                board.text = now ? $"<color=#FFC83D>{points}</color>   {roundEnds - Time.time:0} s" : $"Shoot a target to start: 30 seconds\n<color=#FFC83D>Your best: {BestRange}</color>";
            }
            if (shooting && !now)
            {
                bool best = points > BestRange;
                if (best) Progress.Put("range_best", points);
                Plugin.Show($"Time! {points} points" + (best ? ". Your best" : ""));
                if (Time.time > nextPay && points > 4) { nextPay = Time.time + 120f; Plugin.Show(Progress.Give(Mathf.Min(points * 5, Worth.Range))); }
            }
            shooting = now;
        }

        // ---- the circle of the battle royale ----

        private const int Posts = 32;
        private static readonly GameObject[] posts = new GameObject[Posts];
        private static Vector3 ringAt;
        private static float ringWide, ringFrom, ringSince, ringEnds, ringHeard, ringSend, ringHurt;
        private static bool ringOut, drawn;
        internal static bool Royale { get; private set; }

        internal static void RoyaleBegin(Vector3 middle, float wide, float seconds)
        {
            Royale = true;
            ringAt = middle;
            ringFrom = ringWide = wide;
            ringSince = Time.time + 15f;
            ringEnds = ringSince + seconds;
            ringSend = 0f;
        }

        internal static void RoyaleEnd()
        {
            if (!Royale) return;
            Royale = false;
            Link.SendOwn("ring", ringAt, 0f, false);
        }

        private static void RingTick(PlayerManager pm)
        {
            if (!PhotonNetwork.InRoom) Royale = false;
            if (Royale && Games.Host)
            {
                float k = Mathf.Clamp01((Time.time - ringSince) / (ringEnds - ringSince)) * 6f, step = Mathf.Floor(k);
                ringWide = Mathf.Lerp(ringFrom, 7f, step / 6f + Mathf.SmoothStep(0f, 1f, (k - step) * 2f) / 6f);        // it closes in six steps, with a rest after each
                if (Time.time > ringSend) { ringSend = Time.time + 0.4f; Link.SendOwn("ring", ringAt, ringWide, true); }
            }
            else if (Royale && Time.time - ringHeard > 6f) Royale = false;
            if (!Royale)
            {
                if (drawn) { drawn = false; for (int i = 0; i < Posts; i++) Gone(ref posts[i]); }
                ringOut = false;
                return;
            }
            drawn = true;
            for (int i = 0; i < Posts; i++)
            {
                float a = i * 360f / Posts + Time.time * 1.7f % 360f;
                if (posts[i] == null) posts[i] = Beasts.Thing("zonewall");
                if (posts[i] == null) continue;
                var turn = Quaternion.Euler(0f, a, 0f);
                posts[i].transform.SetPositionAndRotation(ringAt + turn * Vector3.forward * ringWide + Vector3.down * 10f, turn);
                posts[i].transform.localScale = new Vector3(Mathf.Max(ringWide * 0.06f, 0.4f), 1.6f, 1f);
            }
            if (pm.centerEyeAnchor == null) return;
            Vector3 off = pm.centerEyeAnchor.transform.position - ringAt;
            off.y = 0f;
            if (Gym.Inside || Dead || off.magnitude <= ringWide) { ringOut = false; ringHurt = Time.time + 5f; return; }
            if (!ringOut) { ringOut = true; Plugin.Show("You are outside the circle! Get back in, or you lose health"); Arms.Buzz(true, 1f, 0.4f); Arms.Buzz(false, 1f, 0.4f); }
            if (Time.time > ringHurt) { ringHurt = Time.time + 3f; Link.RingHurt(); }
        }

        // ---- prop hunt: what others look like ----

        private static readonly string[] shapes = { null, "propcrate", "propbarrel", "propbush", "propstone" };
        private static int myProp = 1, myShown;
        private static GameObject myShape;
        private static float nextDress;
        private sealed class Dress { internal int Shape; internal GameObject Go; internal readonly List<Renderer> Off = new List<Renderer>(); }
        private static readonly Dictionary<int, Dress> dresses = new Dictionary<int, Dress>();
        private static readonly List<int> bare = new List<int>();

        /// <summary>What this player looks like, 0 = like a player.</summary>
        internal static int PropOf(int actor)
        {
            if (!Paintball.IsProp(actor)) return 0;
            if (actor == Me) return myProp;
            var who = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor) : null;
            return who != null && who.CustomProperties != null && who.CustomProperties.TryGetValue("dgProp", out object o) && o is int p && p >= 1 && p < shapes.Length ? p : 1;
        }

        private static void NextProp() { myProp = myProp % (shapes.Length - 1) + 1; Link.Publish("dgProp", myProp); }

        private static void Undress(int actor)
        {
            var d = dresses[actor];
            foreach (var r in d.Off) if (r != null) r.enabled = true;
            Gone(ref d.Go);
            dresses.Remove(actor);
        }

        private static void Hide(Dress d, Component on)
        {
            foreach (var r in on.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; d.Off.Add(r); }
        }

        private static void PropsTick(PlayerManager pm)
        {
            bool again = Time.time > nextDress;
            if (again) nextDress = Time.time + 0.5f;
            bare.Clear();
            foreach (var kv in dresses) if (PropOf(kv.Key) != kv.Value.Shape || !IsHere(kv.Key)) bare.Add(kv.Key);
            foreach (int a in bare) Undress(a);
            if (Paintball.Hunt)
            {
                foreach (var na in Games.People())
                {
                    if (na == null || na.photonView == null || na.photonView.IsMine) continue;
                    int actor = na.photonView.OwnerActorNr, shape = PropOf(actor);
                    if (shape == 0 || !Link.Head(na, out var head)) continue;
                    bool first = !dresses.TryGetValue(actor, out var d);
                    if (first) dresses[actor] = d = new Dress { Shape = shape };
                    if (d.Go == null) d.Go = Beasts.Thing(shapes[shape]);
                    if (first || again) Hide(d, na);
                    if (d.Go == null) continue;
                    Vector3 feet = head + Vector3.down * 1.6f;
                    if (Wall(head + Vector3.up * 0.1f, head + Vector3.down * 4f, out var hit)) feet.y = hit.point.y;
                    d.Go.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, actor * 47 % 90, 0f));
                }
                if (again && dresses.Count > 0)
                    foreach (var nc in Lists.Of<NetworkCosmetics>(2f))
                        if (nc.photonView != null && dresses.TryGetValue(nc.photonView.OwnerActorNr, out var d)) Hide(d, nc);
            }
            int me = PropOf(Me);
            if (me != myShown) { Gone(ref myShape); myShown = me; }
            if (me == 0) return;
            if (myShape == null) myShape = Beasts.Thing(shapes[me]);       // small, in front of me, so I know what I am
            if (myShape != null && pm.centerEyeAnchor != null)
            {
                var eye = pm.centerEyeAnchor.transform;
                myShape.transform.SetPositionAndRotation(eye.position + Quaternion.Euler(0f, eye.eulerAngles.y, 0f) * new Vector3(0.28f, -0.42f, 0.7f), Quaternion.Euler(0f, Time.time * 40f % 360f, 0f));
                myShape.transform.localScale = Vector3.one * 0.12f;
            }
            if (pulls[0] && !hadPull[0]) { NextProp(); Sfx.Me("tink", 0.4f); }
        }

        // ---- all of it ----

        private static GameObject gem;

        /// <summary>The arena goes: what stands in it goes with it.</summary>
        internal static void Gone()
        {
            foreach (var s in stalls) { Gone(ref s.Ware); Gone(ref s.Stand); }
            for (int i = 0; i < targets.Length; i++) { Gone(ref targets[i]); hiddenUntil[i] = 0f; }
            foreach (var g in things) if (g != null) Object.Destroy(g);
            things.Clear();
            board = null;                                // it is a part of the arena
            Gone(ref gem);
            SportGone();
            course = 0;
            roundEnds = 0f;
            shooting = false;
            bodyOk = handOk[0] = handOk[1] = false;
        }

        /// <summary>A new level: the objects are gone.</summary>
        internal static void Forget()
        {
            Gone();
            dresses.Clear();
            myShape = null;
            myShown = 0;
            for (int i = 0; i < Posts; i++) posts[i] = null;
            sport = 0;
            drawn = false;
            Royale = false;
            nextPaid = nextPay = nextBoard = doorAt = said = 0f;
        }

        /// <summary>The arena was just built.</summary>
        internal static void Build()
        {
            if (Gym.Kind == "castle") gem = Rooms.Put("heartstone", At(new Vector3(0f, 0.62f, -11f)), 0f, 1f);
            if (Gym.Kind == "lobby") BuildLobby();
            if (Gym.Kind == "village")                    // things that look just like a player who hides
                for (int i = 0; i < Gym.Marks.Count; i++)
                {
                    var m = Gym.Marks[i];
                    var g = m.Kind == 9 && m.N > 0 && m.N < shapes.Length ? Rooms.Put(shapes[m.N], At(m.At), i * 47 % 90, 1f) : null;
                    if (g != null) things.Add(g);
                }
        }

        internal static void Tick()
        {
            var pm = PlayerManager.instance;
            if (pm == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            RingTick(pm);
            if (Gym.Here) Hands(pm, dt);
            if (Gym.Here && Gym.Kind == "zombies" && Gym.Inside) ZombieShop();
            if (gem != null) gem.transform.SetPositionAndRotation(At(new Vector3(0f, 0.62f + 0.06f * Mathf.Sin(Time.time * 1.7f), -11f)), Quaternion.Euler(0f, Time.time * 25f % 360f, 0f));
            if (Gym.Here && Gym.Kind == "lobby") LobbyTick();
            ParkTick();
            SportTick(dt);
            PropsTick(pm);
        }

        // ---- messages ----

        private static bool Fine(Vector3 v, float most) => v.sqrMagnitude < most * most;       // false for broken numbers too

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            switch (what)
            {
                case "sball":
                    if (!from.IsMasterClient || d.Length < 5 || !(d[1] is int s) || !(d[2] is Vector3 p) || !(d[3] is Vector3 v) || !(d[4] is bool w) || s < 0 || s > 3 || !Fine(p, 100f) || !Fine(v, 100f)) return true;
                    heard = Time.time;
                    if (s != sport)
                    {
                        sport = s;
                        Gone(ref ballGo);
                        seenBall = p;
                        held = false;
                        if (s != Bowling) pins = AllPins;
                    }
                    if (held || Time.time < nextTouch - 0.1f) return true;         // I just hit it: the host hears that a moment later
                    ball = p;
                    speed = v;
                    waits = w;
                    return true;
                case "sbowl":
                    if (!from.IsMasterClient || d.Length < 7 || !(d[1] is int tu) || !(d[2] is int th) || !(d[3] is int fr) || !(d[4] is int pi) || !(d[5] is int[] who) || !(d[6] is int[] sc) || who.Length != sc.Length || who.Length > 24) return true;
                    turn = tu >= 0 && tu < who.Length ? tu : 0;
                    throwNow = th;
                    frame = fr;
                    pins = pi & AllPins;
                    order = who;
                    score = sc;
                    return true;
                case "skick":
                    if (Games.Host && d.Length > 2 && d[1] is Vector3 at && d[2] is Vector3 go && Link.Ready(from, "skick", 0.15f)) Kicked(from.ActorNumber, at, go);
                    return true;
                case "parkgo":
                    if (from.IsMasterClient && d.Length > 1 && d[1] is int c && c >= 1 && c <= 3 && Link.Ready(from, "parkgo", 3f)) { course = 0; Gym.GoTo(Gym.Spot(c - 1, Me % 10)); }
                    return true;
                case "parkdone":
                    if (d.Length < 3 || !(d[1] is int which) || !(d[2] is float time) || which < 1 || which > 3 || !(time > 1f && time < 3600f) || !Link.Ready(from, "parkdone", 5f)) return true;
                    if (Gym.Inside) Plugin.Show($"{Games.Name(from.ActorNumber)} finished the {Courses[which - 1]} course in {time:0.00} s");
                    if (Games.Host) Games.ParkWon(from.ActorNumber, time);
                    return true;
                case "ring":
                    if (!from.IsMasterClient || d.Length < 4 || !(d[1] is Vector3 middle) || !(d[2] is float wide) || !(d[3] is bool up) || !Fine(middle, 20000f)) return true;
                    Royale = up;
                    ringAt = middle;
                    ringWide = Mathf.Clamp(wide, 1f, 2000f);
                    ringHeard = Time.time;
                    return true;
                case "royalout":
                    if (Games.Host && Link.Ready(from, "royalout", 2f)) Games.RoyaleOut(from.ActorNumber);
                    return true;
            }
            return false;
        }
    }
}
