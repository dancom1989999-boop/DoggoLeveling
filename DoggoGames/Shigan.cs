// Fight for Shiganshina: a game for the host, only on that map. Everyone starts in a house on the main road and is led outside. The Colossal Titan breaks the outer gate, the game's own
// Armoured Titan runs in, and the players fight him while the Colossal Titan walks to the middle of the town and takes it apart.
// Only here the Armoured Titan runs through houses, and only here he has plates: a thunder spear breaks those of a leg, then blades cut behind his knee until he goes down. Three spears
// break the plates of his nape while he is down, and then blades kill him. He is the game's own, over the game's own messages, so players without the mod see him too.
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
        private const float Muscle = 900f, MuscleMore = 300f, Nape = 1800f, NapeMore = 900f, NapeStands = 0.4f;      // alone, and for every place more in the server
        private const int NapeSpears = 3;
        private const float DownFor = 12.5f, LegReach = 3.5f, NapeReach = 4.5f, Hears = 30f;
        private const float StepEvery = 30f, StepFar = 40f, CentreFor = 240f, Wins = 7f; private const int Town = 350;      // so many houses down: nothing is left
        private static readonly Vector3 HomeAt = new Vector3(-8.4f, 0f, 141.3f), OldHome = new Vector3(-8.4f, 11.6f, 141.3f), Door = new Vector3(-0.8f, 0f, 141.3f), View = new Vector3(5.5f, 0f, 170f),
            GiantAt = new Vector3(0f, 0f, 481f), ArmAt = new Vector3(3f, 0f, 500f), Centre = new Vector3(4f, 0f, 0f);

        // ---- how it stands. The host's numbers; everybody else has them from his messages ----
        private static int phase, legs /* 1 2: the plates of this leg are off */, napeN, view, run, placed;
        private static float phaseAt, napeLeft, downUntil, centreAt, heard, nextSend, nextFull, nextRepeat, nextClang, nextDots, colLeft, town01, nextHits;
        private static readonly int[] legHit = new int[2]; private static readonly float[] muscle = new float[2];
        private static bool soon, gate, kicked, fell;
        private static Vector3 goal;
        private static NetworkArmouredTitanController arm; private static float nextFind;
        private static bool dashing, runs; private static float landAt, roarAt, idleSince; private static Vector3 dashTo, landTo, landFrom;
        private static GameObject house; private static bool dead; private static float backAt;
        private sealed class Plate { internal GameObject Go; internal int Part; internal bool Red; internal Vector3 Way, Spin; internal float Until; }      // part: 0 1 the legs, 2 3 4 the nape. Red: the muscle under it, that stays
        private static readonly List<Plate> plates = new List<Plate>(); private static NetworkArmouredTitanController dressed;

        /// <summary>It is on, for me too.</summary>
        internal static bool On => phase != Off;
        /// <summary>Everybody with the mod has thunder spears as long as it is on.</summary>
        internal static bool Lends => phase != Off;
        /// <summary>Where the Colossal Titan goes now.</summary>
        internal static Vector3 Goal => goal;
        internal static bool AtCentre => centreAt > 0f;
        private static bool Host => Games.Host;
        private static bool Map => Plugin.Map.Contains("Shiganshina") && Breach.Map;
        private static int Extra => Frost.Slots - 1;
        private static float MuscleAll => Muscle + MuscleMore * Extra;
        private static float NapeAll => Nape + NapeMore * Extra;
        private static int LegSpears => 1 + Extra / 4;
        private static float T => Time.time - phaseAt;
        private static bool Down => Time.time < downUntil;
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---- the game's own Armoured Titan ----
        private static readonly Type A = typeof(NetworkArmouredTitanController);
        private static readonly FieldInfo fAgent = Safe.Field(A, "agent"), fCharging = Safe.Field(A, "charging"), fFalling = Safe.Field(A, "falling"), fDying = Safe.Field(A, "dying"), fSight = Safe.Field(A, "lineOfSight"), fSearch = Safe.Field(A, "searchingForTarget"),
            fTarget = Safe.Field(A, "targetTransform"), fNape = Safe.Field(A, "nape"), fNapeBlood = Safe.Field(A, "napeBlood");

        internal static void Init(Harmony h)
        {
            var me = typeof(Shigan);
            foreach (var n in new[] { "Update", "HitTree", "DismissArmoured", "LegStrike", "LegStrike_RPC", "NapeHit", "NapeHit_RPC", "KnockDown_RPC" })
                Safe.Patch(h, Safe.Method(A, n), prefix: Safe.Hook(me, "On" + n.Replace("_", "")));
        }
        private static bool Is(Component c) => phase != Off && c != null && view != 0 && arm != null && ReferenceEquals(c, arm);
        /// <summary>His own head waits while I move him or while he is down.</summary>
        private static bool OnUpdate(NetworkArmouredTitanController __instance) => !Is(__instance) || !Host || !(runs || dashing || landAt > 0f || Down);
        private static bool OnHitTree(NetworkArmouredTitanController __instance) => !Is(__instance);
        private static bool OnDismissArmoured(NetworkArmouredTitanController __instance) => !Is(__instance);
        private static bool OnLegStrike(NetworkArmouredTitanController __instance, int __0)
        {
            if (!Is(__instance) || __0 < 0 || __0 > 1) return true;
            if ((legs >> __0 & 1) == 1) return true;                 // the game's own way from here: the number, the sound and the message to the host
            Clang(Bone(__0 == 0 ? "LeftLeg" : "RightLeg"), "His legs are armoured. Use a thunder spear");
            return false;
        }
        private static bool OnLegStrikeRPC(NetworkArmouredTitanController __instance, int __0, int __1)
        {
            if (!Is(__instance)) return true;
            if (Host && phase == Fight && !Down && __0 >= 0 && __0 <= 1 && __1 > 0 && (legs >> __0 & 1) == 1) Cuts_(__0, __1);
            return false;
        }
        private static bool OnNapeHit(NetworkArmouredTitanController __instance)
        {
            if (!Is(__instance) || napeN >= NapeSpears) return true;
            Clang(NapeOf(), Down ? "Armour. Thunder spears break it" : "His nape is armoured. Bring him down first");
            return false;
        }
        private static bool OnNapeHitRPC(NetworkArmouredTitanController __instance, int __0)
        {
            if (!Is(__instance)) return true;
            if (napeN < NapeSpears) return false;
            var b = Safe.Get<ParticleSystem>(__instance, fNapeBlood); if (b != null) b.Play();
            if (Host && phase == Fight && __0 > 0) NapeCut(__0);
            return false;
        }
        /// <summary>He goes down, for everyone: his nape can be reached.</summary>
        private static void OnKnockDownRPC(NetworkArmouredTitanController __instance)
        {
            if (!Is(__instance)) return;
            downUntil = Time.time + DownFor;
            var n = Safe.Get<GameObject>(__instance, fNape); if (n != null) n.SetActive(true);
        }
        private static Transform Bone(string name)
        {
            if (arm == null) return null;
            foreach (var t in arm.GetComponentsInChildren<Transform>(true)) if (t.name == "mixamorig:" + name) return t;
            return null;
        }
        private static Transform NapeOf() { var n = arm != null ? Safe.Get<GameObject>(arm, fNape) : null; return n != null ? n.transform : null; }
        private static void Clang(Transform at, string words)
        {
            if (at == null || Time.time < nextClang) return;
            nextClang = Time.time + 0.25f;
            var pm = PlayerManager.instance; var p = at.position;
            if (pm != null && pm.centerEyeAnchor != null) p = Vector3.MoveTowards(p, pm.centerEyeAnchor.transform.position, 1.6f);
            Sfx.Play("tink", p, 1f, 12f, UnityEngine.Random.Range(0.7f, 1f));
            for (int i = 0; i < 8; i++) Air.Add(Air.Star, true, p, UnityEngine.Random.onUnitSphere * 6f, 0.5f, 0.12f, 0.02f, 5f, 0.5f, 9f, new Color32(0xFF, 0xD0, 0x70, 0xFF));
            Bits.Buzz(true, 0.7f, 0.08f); Bits.Buzz(false, 0.7f, 0.08f);
            if (Time.time > nextRepeat) { nextRepeat = Time.time + 3f; Plugin.Show(words); }
        }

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
            Forget();
            Frost.Dismiss();
            run = UnityEngine.Random.Range(1, 1 << 20);
            napeLeft = NapeAll; town01 = 1f;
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
            phase = Off;                                             // from here on he is the game's own again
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
            foreach (var p in plates) if (p.Go != null) Object.Destroy(p.Go);
            foreach (var p in falling) if (p.Go != null) Object.Destroy(p.Go);
            falling.Clear(); plates.Clear(); dressed = null; arm = null;
            phase = Off; legs = napeN = view = 0; legHit[0] = legHit[1] = 0; muscle[0] = muscle[1] = 0f;
            downUntil = centreAt = landAt = roarAt = idleSince = backAt = 0f; gate = kicked = fell = dashing = runs = dead = false;
            goal = GiantAt; colLeft = GiantAt.z; nextSend = nextFull = 0f;
        }
        private static void Next(int to) { phase = to; phaseAt = Time.time; soon = true; }

        // ---- what everybody is told ----

        private static void Tell(bool sure)
        {
            soon = false; nextSend = Time.time + 0.25f;
            var f = new[] { run, phase, T, legs | (Down ? 4 : 0) | (gate ? 8 : 0) | (centreAt > 0f ? 16 : 0), legHit[0], legHit[1], muscle[0], muscle[1], napeN, napeLeft / NapeAll, view, colLeft, town01, Mathf.Max(0f, downUntil - Time.time) };
            if (sure) Link.SendOwn("shig", 0, f); else Link.SendFast("shig", 0, f);
        }
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (what != "shig") return false;
            if (d.Length < 3 || !(d[1] is int op)) return true;
            if (op == 0 && from.IsMasterClient && !Host && d[2] is float[] f && f.Length >= 14)
            {
                foreach (float x in f) if (float.IsNaN(x) || float.IsInfinity(x) || Mathf.Abs(x) > 1e9f) return true;
                int p = (int)f[1];
                if (!Map || p <= Off || p > Won) return true;
                if ((int)f[0] != run || phase == Off) { Forget(); run = (int)f[0]; }
                int wasLegs = legs, wasNape = napeN;
                if (p != phase || Mathf.Abs(T - f[2]) > 1f) phaseAt = Time.time - Mathf.Max(0f, f[2]);
                phase = p; int bits = (int)f[3]; legs = bits & 3; bool g = (bits & 8) != 0; if ((bits & 16) != 0) { if (centreAt <= 0f) centreAt = Time.time; }
                legHit[0] = (int)f[4]; legHit[1] = (int)f[5]; muscle[0] = f[6]; muscle[1] = f[7]; napeN = Mathf.Clamp((int)f[8], 0, NapeSpears); napeLeft = f[9]; view = (int)f[10]; colLeft = f[11]; town01 = f[12];
                downUntil = f[13] > 0f ? Time.time + f[13] : 0f;
                if (g && !gate) { gate = true; Breach.Open(0, phase == Comes); }
                heard = Time.time;
                if (wasLegs != legs || wasNape != napeN) Breaks(true);
            }
            else if (op == 1 && Host && d.Length > 3 && d[2] is int part && part >= 0 && part <= 2 && d[3] is Vector3 at && at.sqrMagnitude < 1e8f && arm != null && Vector3.Distance(at, arm.transform.position) < Hears && Link.Few(from, "shighit", 4, 0.6f)) Spear(part);
            else if (op == 2 && from.IsMasterClient && !Host && phase != Off) Over();
            return true;
        }

        /// <summary>For the menu: what to do now, and where the Colossal Titan is.</summary>
        internal static string Status()
        {
            if (phase == Off) return "";
            string s = phase == Home ? "Go outside and follow the lights" : phase == Comes ? "Look at the outer gate!" : phase == Runs ? "The Armoured Titan is coming!" : phase == Won ? "The Armoured Titan is beaten!"
                : Down ? napeN < NapeSpears ? $"He is down! {NapeSpears} spears at his nape: {napeN}/{NapeSpears}" : "Cut his nape!"
                : legs == 0 ? "Break the armour of his legs with thunder spears"
                : $"Cut behind his {(legs == 3 ? "knees" : legs == 1 ? "left knee" : "right knee")}: {Mathf.FloorToInt(100f * Mathf.Max(muscle[0], muscle[1]) / MuscleAll)}%" + (napeN > 0 ? $". Nape {napeN}/{NapeSpears}" : "");
            if (phase >= Fight && phase != Won) s += centreAt > 0f ? $". The Colossal Titan destroys the town: {Mathf.CeilToInt(100f * town01)}% is left" : $". The Colossal Titan is {colLeft:0} m from the middle of the town";
            return s;
        }

        // ---- the host: what counts ----

        /// <summary>A thunder spear of mine went off here. True: this game is on, and the usual rules for the Armoured Titan are off.</summary>
        internal static bool Blast(Vector3 at)
        {
            if (phase == Off) return false;
            if (arm == null || phase != Fight) return true;
            int part = -1; float best = NapeReach;
            var n = NapeOf(); if (n != null) best = Mathf.Min(best, Vector3.Distance(n.position, at)); if (best < NapeReach) part = 2;
            for (int k = 0; k < 2; k++)
            {
                var b = Bone(k == 0 ? "LeftLeg" : "RightLeg"); var e = Bone(k == 0 ? "LeftFoot" : "RightFoot");
                if (b == null || e == null) continue;
                var l = e.position - b.position; float d = Vector3.Distance(at, b.position + l * Mathf.Clamp01(Vector3.Dot(at - b.position, l) / Mathf.Max(0.01f, l.sqrMagnitude)));
                if (d < LegReach && d < best) { best = d; part = k; }
            }
            if (part < 0) return true;
            if (part == 2 && !Down) Plugin.Show("His nape only breaks while he is down. Cut behind his knees");
            else if (part < 2 && (legs >> part & 1) == 1) Plugin.Show("The armour of this leg is off. Cut behind his knee with your blades");
            else if (Host) Spear(part); else Link.SendOwn("shig", 1, part, at);
            return true;
        }
        private static void Spear(int part)
        {
            if (phase != Fight) return;
            if (part < 2)
            {
                if ((legs >> part & 1) == 1) return;
                if (++legHit[part] >= LegSpears) { legs |= 1 << part; Breaks(true); Link.Announce($"The armour of his {(part == 0 ? "left" : "right")} leg is off! Cut behind his knee"); }
                else Link.Announce($"His leg armour cracks: {legHit[part]}/{LegSpears}");
            }
            else
            {
                if (!Down || napeN >= NapeSpears) return;
                napeN++; Breaks(true);
                Link.Announce(napeN < NapeSpears ? $"His nape armour: {napeN}/{NapeSpears}" : "His nape is open! Cut it!");
            }
            Tell(true);
        }
        private static void Cuts_(int leg, float amount)
        {
            muscle[leg] += amount; soon = true;
            if (muscle[leg] < MuscleAll) return;
            muscle[0] = muscle[1] = 0f;
            downUntil = Time.time + DownFor; Safe.Set(arm, fFalling, true);
            arm.photonView.RPC("KnockDown_RPC", RpcTarget.All, leg);
            Link.Announce(napeN < NapeSpears ? "He is down! Thunder spears at his nape" : "He is down! Cut his nape!");
            Tell(true);
        }
        private static void NapeCut(float amount)
        {
            napeLeft -= amount * (Down ? 1f : NapeStands); soon = true;
            if (napeLeft > 0f) return;
            napeLeft = 0f;
            arm.photonView.RPC("ArmouredKilled_RPC", RpcTarget.All);      // the game's own end of him, with its own reward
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
                    arm = go != null ? go.GetComponentInChildren<NetworkArmouredTitanController>() : null;
                    if (arm == null) { Games.Stop("The Armoured Titan could not come"); return; }
                    view = arm.photonView.ViewID; runs = true; roarAt = Time.time + 0.5f;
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

        private static void Find()
        {
            if (view == 0 || arm != null || Time.time < nextFind) return;
            nextFind = Time.time + 0.5f;
            var v = PhotonView.Find(view);
            arm = v != null ? v.GetComponentInChildren<NetworkArmouredTitanController>() : null;
        }
        // His armour: cut out of his own body by quest/tools/shigan_plates.py, in segments, and the red muscle under it. Each piece is a part of one of his bones.
        private sealed class Shape { internal int Bone, Part; internal bool Red; internal Vector3 Mid; internal Mesh Mesh; }
        private static readonly string[] boneNames = { "LeftLeg", "RightLeg", "Spine2" };
        private static List<Shape> shapes; private static Material skin; private static Pet skinPet;
        private static readonly List<Plate> falling = new List<Plate>();
        private static bool Shapes()
        {
            if (shapes == null)
            {
                shapes = new List<Shape>();
                using (var st = typeof(Shigan).Assembly.GetManifestResourceStream("armour.bin"))
                {
                    if (st == null) { Safe.Log.LogWarning("The armour of the Armoured Titan is missing from the mod"); return false; }
                    using (var r = new System.IO.BinaryReader(st))
                    {
                        if (r.ReadInt32() != 0x31414744) return false;       // "DGA1"
                        int cn = r.ReadInt32(), n = r.ReadInt32();
                        skinPet = new Pet { Id = "tarmour", Name = "armour", Moves = "walk" };
                        for (int i = 0; i < cn; i++) skinPet.Parts.Add(new Pet.Part { Shape = 'b', Group = 'b', Size = Vector3.one, Colour = r.ReadInt32() });
                        for (int k = 0; k < n; k++)
                        {
                            var o = new Shape { Bone = r.ReadInt32(), Red = r.ReadInt32() == 1, Part = r.ReadInt32(), Mid = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) };
                            int vn = r.ReadInt32(), tn = r.ReadInt32();
                            Vector3[] v = new Vector3[vn], no = new Vector3[vn]; var uv = new Vector2[vn]; var t = new int[tn];
                            for (int i = 0; i < vn; i++) v[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 8192f;
                            for (int i = 0; i < vn; i++) no[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f;
                            for (int i = 0; i < vn; i++) uv[i] = new Vector2((r.ReadByte() + 0.5f) / cn, 0.7f);
                            for (int i = 0; i < tn; i++) t[i] = r.ReadUInt16();
                            o.Mesh = new Mesh { name = "DoggoLeveling_Armour" + k, hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = uv, triangles = t };
                            o.Mesh.RecalculateBounds();
                            shapes.Add(o);
                        }
                    }
                }
            }
            if (skin == null && skinPet != null) skin = Pets.Paint(skinPet);
            return shapes.Count > 0 && skin != null;
        }
        private static void Dress()
        {
            if (arm == null || ReferenceEquals(dressed, arm) || !Shapes()) return;
            dressed = arm;
            foreach (var p in plates) if (p.Go != null) Object.Destroy(p.Go);
            plates.Clear();
            var bones = Array.ConvertAll(boneNames, Bone);
            foreach (var o in shapes)
            {
                if (bones[o.Bone] == null || !o.Red && (o.Part < 2 ? (legs >> o.Part & 1) == 1 : o.Part - 2 < napeN)) continue;      // it is off already
                var g = new GameObject("DoggoLeveling_Plate");
                g.transform.SetParent(bones[o.Bone], false); g.transform.localPosition = o.Mid;
                g.AddComponent<MeshFilter>().sharedMesh = o.Mesh;
                var look = g.AddComponent<MeshRenderer>(); look.sharedMaterial = skin; Detail.Dress(look);
                plates.Add(new Plate { Go = g, Part = o.Part, Red = o.Red });
            }
        }
        /// <summary>Armour that is broken comes off in its segments and falls.</summary>
        private static void Breaks(bool seen)
        {
            int n = 0;
            for (int i = plates.Count - 1; i >= 0; i--)
            {
                var p = plates[i];
                if (p.Red || (p.Part < 2 ? (legs >> p.Part & 1) == 0 : p.Part - 2 >= napeN)) continue;
                plates.RemoveAt(i);
                if (p.Go == null) continue;
                if (!seen) { Object.Destroy(p.Go); continue; }
                var at = p.Go.transform.position; var from = p.Go.transform.parent != null ? p.Go.transform.parent.position : at;
                p.Go.transform.SetParent(null, true);
                var away = at - from; away.y = 0f;
                p.Way = away.normalized * UnityEngine.Random.Range(3f, 7f) + Vector3.up * UnityEngine.Random.Range(1f, 5f); p.Spin = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(90f, 320f); p.Until = Time.time + UnityEngine.Random.Range(2.6f, 3.6f);
                falling.Add(p);
                if (n++ > 0) continue;
                Air.Add(Air.Glow, true, at, Vector3.zero, 0.25f, 3f, 5f, 0f, 0f, 0f, new Color32(0xFF, 0xE0, 0xA0, 0xC0));
                for (int k = 0; k < 4; k++) Bits.AddBit("brock", at, UnityEngine.Random.insideUnitSphere * 8f + Vector3.up * 5f, 1.6f, UnityEngine.Random.Range(0.2f, 0.5f), 0.05f, true);
                Sfx.Play("crash", at, 1f, 40f, 1.3f); Sfx.Play("tink", at, 1f, 30f, 0.55f);
            }
        }
        /// <summary>They fall, jump once more and lie there for a moment.</summary>
        private static void Falls(float dt)
        {
            for (int i = falling.Count - 1; i >= 0; i--)
            {
                var p = falling[i];
                if (p.Go == null || Time.time > p.Until) { if (p.Go != null) Object.Destroy(p.Go); falling.RemoveAt(i); continue; }
                var t = p.Go.transform; p.Way += Vector3.down * (16f * dt); var q = t.position + p.Way * dt;
                if (q.y < 0.4f && p.Way.y < 0f) { q.y = 0.4f; p.Way = new Vector3(p.Way.x * 0.4f, -p.Way.y * 0.25f, p.Way.z * 0.4f); p.Spin *= 0.35f; }
                t.position = q; t.Rotate(p.Spin * dt, Space.World);
            }
        }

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
        /// <summary>Soft lights on the ground from the door to the place with the view. They run ahead, and nothing stands in the way.</summary>
        private static void Lights()
        {
            if (Time.time < nextDots) return;
            nextDots = Time.time + 0.12f;
            float far = Vector3.Distance(Door, View), run_ = Time.time * 7f % 4f;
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
            GoesHome();
            if (phase == Off) return;
            if (!PhotonNetwork.InRoom || !Map) { Breach.Clear(); Forget(); return; }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;
            Find();
            if (Host) Lead(dt); else if (Time.time - heard > 12f) { Over(); return; }
            if (phase == Off) return;
            if (Build() && phase <= Comes) Lights();
            Dress(); Falls(dt);
            Me();
        }
        // for the tests
        private static Vector3 RigAt() => arm != null ? arm.transform.position : Vector3.zero;
        private static Vector3 RigPart(int i) { var t = i == 2 ? NapeOf() : Bone(i == 0 ? "LeftLeg" : "RightLeg"); return t != null ? t.position : Vector3.zero; }
        private static void RigCut(int part, int amount) { if (arm == null) return; if (part < 2) arm.LegStrike(part, amount); else arm.NapeHit(amount); }
        private static void RigSkip(float seconds) => phaseAt -= seconds;
        private static int RigPlates() { int n = 0; foreach (var p in plates) if (!p.Red) n++; return n; }
        private static int RigFalls() => falling.Count;
        private static void RigNape() { napeN = Mathf.Min(NapeSpears, napeN + 1); Breaks(true); }
        private static void RigCentre(float seconds) { if (centreAt > 0f) centreAt = Mathf.Max(0.01f, centreAt - seconds); }
        /// <summary>The host has left, and I am not the one who leads it: it ends here.</summary>
        internal static void Left() { if (phase != Off) Over(); }
    }
}
