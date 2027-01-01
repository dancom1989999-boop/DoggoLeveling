// Fight for Shiganshina: a game for the host, only on that map. Everyone starts in a house on the main road and is led outside. The Colossal Titan breaks the outer gate, the game's own
// Armoured Titan runs in, and the players fight him while the Colossal Titan walks to the middle of the town and takes it apart.
// Only here the Armoured Titan runs through houses. He wears his plates: a thunder spear breaks those of a leg, then blades cut behind his knee until he goes down. Three spears
// break the plates of his nape while he is down, and then blades kill him. The plates and their rules are in Plates.cs: the hard Armoured Titan of the black flare wears them too.
// The same numbers and messages as shigan.c of the Quest version: change them only in both. The host counts.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using AoQShared;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Shigan
    {
        internal const string Name = "Fight for Shiganshina";
        private const int Off = 0, Home = 1, Comes = 2, Runs = 3, Fight = 4, Won = 5;
        // ---- the numbers, the same as in shigan.c ----
        private const float HomeLeast = 8f, HomeMost = 25f, HomeNear = 9f;         // in the house: at least, at most, and so far away is outside
        private const float KickAt = 7f, GateAt = 8.3f, ComesFor = 10f;            // the Colossal Titan is there: he kicks, the gate breaks, the Armoured Titan comes
        private const float RoarFor = 3.2f, Dash = 45f, StopsAt = 12f, Lands = 1.2f, Aside = 6.5f /* so wide he breaks houses */;
        private const float StepEvery = 30f, StepFar = 40f, CentreFor = 240f, Wins = 7f; private const int Town = 350;      // so many houses down: nothing is left
        private static readonly Vector3 HomeAt = new Vector3(-8.4f, 0f, 141.3f), OldHome = new Vector3(-8.4f, 11.6f, 141.3f), Door = new Vector3(-0.8f, 0f, 141.3f), View = new Vector3(5.5f, 0f, 170f),
            GiantAt = new Vector3(0f, 0f, 481f), ArmAt = new Vector3(3f, 0f, 500f), Centre = new Vector3(4f, 0f, 0f);

        // ---- how it stands. The host's numbers; everybody else has them from his messages ----
        private static int phase, run, placed;
        private static float phaseAt, centreAt, heard, nextSend, nextFull, nextDots, colLeft, town01, nextHits;
        private static bool soon, gate, kicked, fell;
        private static Vector3 goal;
        // him and his plates: Plates.cs
        private static NetworkArmouredTitanController arm => Plates.Titan;
        private static int legs => Plates.Legs;
        private static int napeN => Plates.NapeN;
        private static bool Down => Plates.Down;
        private const int NapeSpears = Plates.NapeSpears;
        private static bool dashing, runs; private static float landAt, roarAt, idleSince; private static Vector3 dashTo, landTo, landFrom;
        private static GameObject house; private static bool dead; private static float backAt;

        /// <summary>It is on, for me too.</summary>
        internal static bool On => phase != Off;
        /// <summary>Everybody with the mod has thunder spears as long as it is on.</summary>
        internal static bool Lends => phase != Off || Plates.Hard;
        /// <summary>The hard Armoured Titan of the black flare is here, and what to do now. See Plates.cs.</summary>
        internal static bool Hard => Plates.Hard;
        internal static string HardStatus() => Plates.Status();
        /// <summary>For Plates.cs: spears and cuts count now, and I move him myself now.</summary>
        internal static bool Fights => phase == Fight;
        internal static bool Holds => runs || dashing || landAt > 0f;
        /// <summary>Where the Colossal Titan goes now.</summary>
        internal static Vector3 Goal => goal;
        internal static bool AtCentre => centreAt > 0f;
        private static bool Host => Games.Host;
        private static bool Map => Plugin.Map.Contains("Shiganshina") && Breach.Map;
        private static float T => Time.time - phaseAt;
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---- the game's own Armoured Titan ----
        private static readonly Type A = typeof(NetworkArmouredTitanController);
        private static readonly FieldInfo fAgent = Safe.Field(A, "agent"), fCharging = Safe.Field(A, "charging"), fFalling = Safe.Field(A, "falling"), fDying = Safe.Field(A, "dying"), fSight = Safe.Field(A, "lineOfSight"), fSearch = Safe.Field(A, "searchingForTarget"),
            fTarget = Safe.Field(A, "targetTransform"), fNape = Safe.Field(A, "nape"), fNapeBlood = Safe.Field(A, "napeBlood");

        internal static void Init(Harmony h) => Plates.Init(h);

        // ---- the host starts and ends it ----

        /// <summary>Why it can't start here, or null.</summary>
        internal static string Why()
        {
            if (!Map) return "This game is only on the map Shiganshina of today";
            if (!Parts.Here(Parts.Bosses)) return Parts.Missing(Parts.Bosses);
            if (Resources.Load<GameObject>("networkArmouredTitan") == null) return "The Armoured Titan is not in this version of the game";
            return null;
        }
        internal static void Begin()
        {
            Plates.End();                                            // the hard one of the black flare is the game's own again
            Forget();
            Frost.Dismiss();
            run = UnityEngine.Random.Range(1, 1 << 20);
            Plates.Start(Plates.Game); town01 = 1f;
            Next(Home);
            Link.Announce("Fight for Shiganshina! Go outside and follow the lights");
        }
        /// <summary>Over, for everybody: why is said by Games.Stop.</summary>
        internal static void End()
        {
            if (phase == Off) return;
            if (Host) Link.SendOwn("shig", 2, 0);
            Over();
        }
        private static void Over()
        {
            bool in_ = placed == run && run != 0; var a = arm; bool won = phase == Won;
            phase = Off; Bare();                                     // from here on he is the game's own again
            if (Host) { if (Colossal.Here) Colossal.Dismiss(); if (a != null && !won) a.DismissArmoured(); }
            Breach.Close(0);
            Forget();
            if (in_) { Spears.Refill(); homeAt_ = Time.time + 0.5f; }
        }
        private static float homeAt_;
        /// <summary>After the game everybody goes back to the normal start, but that is on top of the gate: only when the wall is whole again. Who stands in the hole goes into the town first.</summary>
        private static void GoesHome()
        {
            if (homeAt_ <= 0f || Time.time < homeAt_) return;
            if (!PhotonNetwork.InRoom || phase != Off || Gym.Inside || StaticVariables.killed) { homeAt_ = 0f; return; }
            if (Breach.Made(0)) { homeAt_ = Time.time + 0.5f; Admin.Place(View, true); return; }
            homeAt_ = 0f;
            var s = GameObject.Find("PlayerSpawn"); if (s != null) Admin.Place(s.transform.position, true);
        }
        /// <summary>Another level, or nobody leads it any more.</summary>
        internal static void Forget()
        {
            if (house != null) Object.Destroy(house);
            house = null;
            Ruins.Keep(OldHome, false);
            Plot(false);
            Bare();
            phase = Off;
            centreAt = landAt = roarAt = idleSince = backAt = 0f; gate = kicked = fell = dashing = runs = dead = false;
            goal = GiantAt; colLeft = GiantAt.z; nextSend = nextFull = 0f;
        }
        private static void Next(int to) { phase = to; phaseAt = Time.time; soon = true; }
        /// <summary>The plates of the game are off. Those of the hard one of the black flare are not mine.</summary>
        private static void Bare() { if (Plates.Mode != Plates.Boss) Plates.Clear(); }

        // ---- what everybody is told ----

        private static void Tell(bool sure)
        {
            soon = false; nextSend = Time.time + 0.25f;
            var f = new[] { run, phase, T, legs | (Down ? 4 : 0) | (gate ? 8 : 0) | (centreAt > 0f ? 16 : 0), Plates.LegHit[0], Plates.LegHit[1], Plates.Cut[0], Plates.Cut[1], napeN, Plates.NapeLeft / Plates.NapeAll, Plates.View, colLeft, town01, Mathf.Max(0f, Plates.DownUntil - Time.time) };
            if (sure) Link.SendOwn("shig", 0, f); else Link.SendFast("shig", 0, f);
        }
        /// <summary>For Plates.cs: what has changed goes to everybody, at once or with the next numbers.</summary>
        internal static void Told(bool sure) { if (sure) Tell(true); else soon = true; }
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (what == "armh") return Plates.Message(from, what, d);
            if (what != "shig") return false;
            if (d.Length < 3 || !(d[1] is int op)) return true;
            if (op == 0 && from.IsMasterClient && !Host && d[2] is float[] f && f.Length >= 14)
            {
                foreach (float x in f) if (float.IsNaN(x) || float.IsInfinity(x) || Mathf.Abs(x) > 1e9f) return true;
                int p = (int)f[1];
                if (!Map || p <= Off || p > Won) return true;
                if ((int)f[0] != run || phase == Off) { Forget(); Plates.Start(Plates.Game); run = (int)f[0]; }
                int wasLegs = legs, wasNape = napeN;
                if (p != phase || Mathf.Abs(T - f[2]) > 1f) phaseAt = Time.time - Mathf.Max(0f, f[2]);
                phase = p; int bits = (int)f[3]; Plates.Legs = bits & 3; bool g = (bits & 8) != 0; if ((bits & 16) != 0) { if (centreAt <= 0f) centreAt = Time.time; }
                Plates.LegHit[0] = (int)f[4]; Plates.LegHit[1] = (int)f[5]; Plates.Cut[0] = f[6]; Plates.Cut[1] = f[7]; Plates.NapeN = Mathf.Clamp((int)f[8], 0, NapeSpears); Plates.NapeLeft = f[9]; Plates.View = (int)f[10]; colLeft = f[11]; town01 = f[12];
                Plates.DownUntil = f[13] > 0f ? Time.time + f[13] : 0f;
                if (g && !gate) { gate = true; Breach.Open(0, phase == Comes); }
                heard = Time.time;
                if (wasLegs != legs || wasNape != napeN) Plates.Breaks(true);
            }
            else if (op == 1 && Host && phase != Off && d.Length > 3 && d[2] is int part && d[3] is Vector3 at) Plates.SpearFrom(from, part, at);
            else if (op == 2 && from.IsMasterClient && !Host && phase != Off) Over();
            return true;
        }

        /// <summary>For the menu: what to do now, and where the Colossal Titan is.</summary>
        internal static string Status()
        {
            if (phase == Off) return "";
            string s = phase == Home ? "Go outside and follow the lights" : phase == Comes ? "Look at the outer gate!" : phase == Runs ? "The Armoured Titan is coming!" : phase == Won ? "The Armoured Titan is beaten!"
                : Plates.Line();
            if (phase >= Fight && phase != Won) s += centreAt > 0f ? $". The Colossal Titan destroys the town: {Mathf.CeilToInt(100f * town01)}% is left" : $". The Colossal Titan is {colLeft:0} m from the middle of the town";
            return s;
        }

        // ---- the host: what counts ----

        /// <summary>A thunder spear of mine went off here. True: he wears his plates, here or as the hard one of the black flare, and the usual rules for the Armoured Titan are off.</summary>
        internal static bool Blast(Vector3 at) => Plates.Blast(at);
        private static void Spear(int part) => Plates.Spear(part);
        /// <summary>The host: his nape is cut through. The game's own end of him is on its way.</summary>
        internal static void Beaten()
        {
            Next(Won); Tell(true);
            Link.Announce("The Armoured Titan is beaten! Shiganshina is saved");
            Games.ShiganWon();
            if (Colossal.Here) Colossal.Dismiss();
        }

        // ---- the host: how it goes on ----

        private static void Lead(float dt)
        {
            if (phase == Home)
            {
                bool all = true;
                foreach (var kv in Games.Places()) if (Frost.Sees(PhotonNetwork.CurrentRoom.GetPlayer(kv.Key)) && !Gym.Contains(kv.Value) && Flat(kv.Value, HomeAt) < HomeNear) all = false;
                if (T > HomeMost || all && T > HomeLeast) { Next(Comes); Colossal.Comes(GiantAt, 180f); }
            }
            else if (phase == Comes)
            {
                if (T > KickAt && !kicked) { kicked = true; Colossal.Kicks(); }
                if (T > GateAt && !gate) { gate = true; Breach.Open(0, true); Link.Announce("The gate is broken!"); Tell(true); }
                if (T > ComesFor)
                {
                    var go = PhotonNetwork.Instantiate("networkArmouredTitan", ArmAt, Quaternion.Euler(0f, 180f, 0f), 0);
                    var a = go != null ? go.GetComponentInChildren<NetworkArmouredTitanController>() : null;
                    if (a == null) { Games.Stop("The Armoured Titan could not come"); return; }
                    Plates.Wear(a); runs = true; roarAt = Time.time + 0.5f;
                    Next(Runs);
                    Link.Announce("The Armoured Titan! Spears at his legs, then cut behind his knee");
                }
            }
            else if (phase == Runs || phase == Fight)
            {
                if (arm == null) { Games.Stop("The Armoured Titan is gone"); return; }
                if (!Colossal.Here && T > 1f) { Games.Stop("The Colossal Titan is gone"); return; }
                Moves(dt);
                if (phase == Fight) Giant();
            }
            else if (phase == Won && T > Wins) { Games.Stop("Shiganshina is saved"); return; }
            if (phase == Off) return;
            if (Time.time > nextFull) { nextFull = Time.time + 2f; Tell(true); } else if (soon || Time.time > nextSend) Tell(soon);
        }
        /// <summary>Step by step to the middle of the town: one step each 30 seconds.</summary>
        private static void Giant()
        {
            int n = Mathf.FloorToInt(T / StepEvery) + 1;
            goal = new Vector3(Centre.x, 0f, Mathf.Max(Centre.z, GiantAt.z - n * StepFar));
            colLeft = Flat(Colossal.At, Centre);
            town01 = Mathf.Clamp01(1f - Ruins.Downs / (float)Town);
            if (centreAt <= 0f && colLeft < 12f) { centreAt = Time.time; soon = true; Link.Announce("The Colossal Titan is in the middle of the town! Be quick!"); }
            if (town01 <= 0f || centreAt > 0f && Time.time - centreAt > CentreFor) { Link.Announce("Shiganshina has fallen"); Games.Stop("Shiganshina has fallen. The titans win"); }
        }
        private static bool Nearest(Vector3 from, out Vector3 at)
        {
            at = View; float best = 1e9f; bool any = false;
            foreach (var kv in Games.Places()) if (!Gym.Contains(kv.Value) && Flat(kv.Value, from) < best) { best = Flat(kv.Value, from); at = kv.Value; any = true; }
            at.x = Mathf.Clamp(at.x, -330f, 330f); at.z = Mathf.Clamp(at.z, -400f, 400f);
            return any;
        }
        /// <summary>His way in, and his dashes: then I move him, straight on and through houses. His place goes to everyone with the game's own messages.</summary>
        private static void Moves(float dt)
        {
            var t = arm.transform.root; var agent = Safe.Get<NavMeshAgent>(arm, fAgent); float now = Time.time;
            if (agent == null) return;
            bool charging = Safe.Get(arm, fCharging, false);
            if (roarAt > 0f && now > roarAt) { roarAt = 0f; Nearest(t.position, out dashTo); arm.photonView.RPC("StartCharge_RPC", RpcTarget.All); landAt = 0f; return; }
            if (!dashing && charging && agent.speed > 30f)
            {
                dashing = true; landAt = 0f;
                if (!runs) { var to = Safe.Get<Transform>(arm, fTarget); dashTo = to != null && !float.IsInfinity(to.position.x) ? to.position : View; }
                agent.updatePosition = agent.updateRotation = false;
            }
            if (dashing && !charging) Land(t);                       // he was brought down on his way
            if (dashing)
            {
                var way = dashTo - t.position; way.y = 0f; float far = way.magnitude;
                if (far < StopsAt)
                {
                    Land(t);
                    Safe.Set(arm, fCharging, false); Safe.Set(arm, fSight, true); Safe.Set(arm, fSearch, false); runs = false;
                    arm.photonView.RPC("StopCharge_RPC", RpcTarget.All);
                    if (phase == Runs) Next(Fight);
                }
                else
                {
                    way /= far; var p = t.position + way * Mathf.Min(Dash * dt, far);
                    p.y = Mathf.MoveTowards(p.y, Mathf.Min(Frost.Ground(p, 0f), 2f), 12f * dt);      // the street, not the roofs
                    t.SetPositionAndRotation(p, Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(way), 240f * dt));
                    if (now > nextHits) { nextHits = now + 0.08f; Ruins.Smash(p + way * 6f + Vector3.up * 4f, Aside, 4); }
                }
            }
            else if (landAt > 0f)                                    // to the closest place where he can walk by himself
            {
                float k = Mathf.Clamp01(1f - (landAt - now) / Lands);
                t.position = Vector3.Lerp(landFrom, landTo, k);
                if (k >= 1f) { landAt = 0f; if (agent.enabled) agent.Warp(landTo); agent.updatePosition = agent.updateRotation = true; }
            }
            else if (phase == Fight && !Down && !Safe.Get(arm, fSight, false))      // he has lost everybody: he runs to the closest one
            {
                if (idleSince <= 0f) idleSince = now;
                if (now - idleSince > 2f) { idleSince = 0f; if (Nearest(t.position, out _)) { runs = true; roarAt = now; } }
            }
            else idleSince = 0f;
        }
        private static void Land(Transform t)
        {
            dashing = false; landFrom = t.position; landTo = landFrom; landAt = Time.time + Lands;
            if (NavMesh.SamplePosition(landFrom, out var on, 40f, NavMesh.AllAreas)) landTo = on.position;
        }

        // ---- what everybody sees ----

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        private static bool Build()
        {
            if (house != null) return true;
            Breach.Ready();                                          // the shape of the wall is read while they are still inside
            if (Gym.Paint("FFFFFF") == null) return false;
            Ruins.Keep(OldHome, true);                               // the game's own house there is hidden as long as ours stands
            house = new GameObject("DoggoLeveling_StartHouse");
            house.transform.position = new Vector3(HomeAt.x, Frost.Ground(HomeAt, 0f), HomeAt.z);
            foreach (var line in Pics.Lines("shigan.txt"))
            {
                var a = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (a.Length < 13 || a[0] != "b") continue;
                var half = new Vector3(F(a[4]), F(a[5]), F(a[6]));
                var g = new GameObject("part");
                g.transform.SetParent(house.transform, false);
                g.transform.localPosition = new Vector3(F(a[1]), F(a[2]), F(a[3])); g.transform.localRotation = Quaternion.Euler(F(a[7]), F(a[8]), F(a[9]));
                Gym.Piece(g, Vector3.zero, half, a[10]);
                if (a[11] == "1") g.AddComponent<BoxCollider>().size = half * 2f;
            }
            return true;
        }
        private static readonly List<GameObject> plot = new List<GameObject>();
        private static float nextPlot, nextOut;
        private const float OutAfter = 14f;                // who is still inside then is put in front of the door
        /// <summary>While our house stands nothing else may stand on its ground. The better map has a house of its own there, with finer copies that come as you get closer:
        /// all of them go, again and again, and come back with the end. (2.0.0 left it standing: you were shut in.)</summary>
        private static void Plot(bool away)
        {
            if (!away) { foreach (var g in plot) if (g != null) g.SetActive(true); plot.Clear(); nextPlot = 0f; return; }
            if (Time.time < nextPlot) return;
            nextPlot = Time.time + 0.5f;
            foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
            {
                if (r.gameObject.name != "DoggoLeveling_Town") continue;
                var c = r.bounds.center - HomeAt;
                if (Mathf.Abs(c.x) < 5f && Mathf.Abs(c.z) < 5f && r.bounds.extents.x < 25f) { plot.Add(r.gameObject); r.gameObject.SetActive(false); }
            }
        }
        /// <summary>Soft lights on the ground from the door to the place with the view. They run ahead, and nothing stands in the way.</summary>
        private static void Lights()
        {
            if (Time.time < nextDots) return;
            nextDots = Time.time + 0.12f;
            float far = Vector3.Distance(Door, View), run_ = Time.time * 7f % 4f;
            if (house != null && phase == Home) for (int i = 0; i < 4; i++) { var p = Vector3.Lerp(house.transform.position + new Vector3(1.5f, 0f, 0f), new Vector3(Door.x, house.transform.position.y, Door.z), (i + run_ / 4f) / 4f); p.y += 0.45f; Air.Add(Air.Glow, true, p, Vector3.zero, 0.3f, 0.4f, 0.3f, 0f, 0f, 0f, new Color32(0xFF, 0xD8, 0x80, 0xC0)); }      // from the middle of the room to the door
            for (float s = run_; s < far; s += 4f) { var p = Vector3.Lerp(Door, View, s / far); p.y = 0.35f; Air.Add(Air.Glow, true, p, Vector3.zero, 0.3f, 0.55f, 0.4f, 0f, 0f, 0f, new Color32(0xFF, 0xD8, 0x80, 0xC0)); }
            for (int i = 0; i < 6; i++) Air.Add(Air.Glow, true, View + Quaternion.Euler(0f, i * 60f + Time.time * 50f, 0f) * Vector3.forward * 1.8f + Vector3.up * 0.35f, Vector3.zero, 0.3f, 0.5f, 0.4f, 0f, 0f, 0f, new Color32(0xFF, 0xE8, 0xB0, 0xC0));
        }
        /// <summary>Where somebody starts who comes later, or who was killed: on the main road, a good way from him.</summary>
        private static Vector3 Back()
        {
            float z = arm != null ? arm.transform.position.z : 260f;
            z = z > 60f ? Mathf.Clamp(z - 75f, -60f, View.z) : Mathf.Clamp(z + 75f, -60f, View.z);
            var p = new Vector3(5.5f, 0f, z); p.y = Mathf.Min(Frost.Ground(p, 0f), 2f);
            return p;
        }
        private static readonly Vector3 Gate = new Vector3(0f, 0f, 454f);      // the game's start is on top of it, and there the Colossal Titan stands
        private const float FreshFor = 4f; private static float freshUntil;
        /// <summary>I have just come back: the Colossal Titan does not get me right away.</summary>
        internal static bool Fresh => phase != Off && (Time.time < freshUntil || dead);
        private static void Me()
        {
            bool killed = StaticVariables.killed;
            if (dead && !killed) backAt = Time.time + 0.4f;          // the game puts me on the wall, and there is a hole in it now
            dead = killed;
            var eye = PlayerManager.instance != null ? PlayerManager.instance.centerEyeAnchor : null;
            if (gate && backAt <= 0f && !killed && eye != null && Flat(eye.transform.position, Gate) < 6f && eye.transform.position.y > 40f) backAt = Time.time + 0.4f;
            if (backAt > 0f) freshUntil = Time.time + FreshFor;
            if (backAt > 0f && Time.time > backAt && !killed && (phase == Home || Admin.Place(Back(), true) == null)) backAt = 0f;      // again and again until it works
            if (house != null && eye != null && !killed && placed == run && (phase != Home || T > OutAfter) && Time.time > nextOut)      // nobody stays shut in
            {
                var l = eye.transform.position - house.transform.position;
                if (Mathf.Abs(l.x) < 6.1f && Mathf.Abs(l.z) < 5.1f && l.y < 6f) { nextOut = Time.time + 1.5f; Admin.Place(new Vector3(Door.x + 1.2f, Frost.Ground(Door, 0f) + 0.2f, Door.z), true); }
            }
            if (placed == run || killed || Gym.Inside || house == null && phase == Home) return;
            int k = PhotonNetwork.LocalPlayer.ActorNumber % 12;
            var at = phase == Home && T < HomeMost - 5f ? house.transform.position + new Vector3(1.9f + k % 3 * 1.2f, 0.16f, k / 3 % 4 * 0.8f - 1.6f) : Back();
            if (Admin.Place(at, true) != null) return;
            placed = run;
            Spears.Refill();
            Plugin.Show(phase == Home ? "Go outside and follow the lights. You have thunder spears at your hips" : Status());
        }

        internal static void Tick()
        {
            Plates.Tick();
            GoesHome();
            if (phase == Off) return;
            if (!PhotonNetwork.InRoom || !Map) { Breach.Clear(); Forget(); return; }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;
            if (Host) Lead(dt); else if (Time.time - heard > 12f) { Over(); return; }
            if (phase == Off) return;
            if (Build()) { Plot(true); if (phase <= Comes) Lights(); }
            Plates.Show(dt);
            Me();
        }
        // for the tests
        private static Vector3 RigAt() => arm != null ? arm.transform.position : Vector3.zero;
        private static Vector3 RigPart(int i) { var t = i == 2 ? Plates.NapeOf() : Plates.Bone(i == 0 ? "LeftLeg" : "RightLeg"); return t != null ? t.position : Vector3.zero; }
        private static void RigCut(int part, int amount) { if (arm == null) return; if (part < 2) arm.LegStrike(part, amount); else arm.NapeHit(amount); }
        private static void RigSkip(float seconds) => phaseAt -= seconds;
        private static int RigPlates() => (int)Safe.Method(typeof(Plates), "RigPlates").Invoke(null, null);
        private static int RigFalls() => (int)Safe.Method(typeof(Plates), "RigFalls").Invoke(null, null);
        private static void RigNape() { Plates.NapeN = Mathf.Min(NapeSpears, napeN + 1); Plates.Breaks(true); }
        private static void RigCentre(float seconds) { if (centreAt > 0f) centreAt = Mathf.Max(0.01f, centreAt - seconds); }
        /// <summary>The host has left, and I am not the one who leads it: it ends here.</summary>
        internal static void Left() { Plates.End(); if (phase != Off) Over(); }
    }
}
