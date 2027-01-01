// The armour of the game's own Armoured Titan: plates on his legs and his nape, cut out of his own body. A thunder spear breaks those of a leg, then blades cut behind his knee until
// he goes down. Three spears break the plates of his nape while he is down, and then blades kill him. He stays the game's own, over the game's own messages, so players without the
// mod see him too, just without the plates.
// Two wear it: the Armoured Titan of Fight for Shiganshina (Shigan.cs leads that), and the hard Armoured Titan: the host has switched him to hard in the menu, Bosses, and calls him
// with the game's black flare. That one is led here, at the end of this file: he comes and goes as the game wants, and he does not run through houses.
// The same numbers and messages as plates.inc of the Quest version: change them only in both. The host counts.
using System;
using System.Collections.Generic;
using System.Reflection;
using AoQShared;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Plates
    {
        // ---- the numbers, the same as in plates.inc ----
        internal const float Muscle = 900f, MuscleMore = 300f, Nape = 1800f, NapeMore = 900f, NapeStands = 0.4f;      // alone, and for every place more in the server
        internal const int NapeSpears = 3;
        internal const float DownFor = 12.5f, LegReach = 3.5f, NapeReach = 4.5f, Hears = 30f;
        private const float Wins = 7f, Silent = 12f, Looks = 0.25f;       // the hard one: so long he lies there, so long without a word from the host and it is over, so often the host looks for him
        internal const int None = 0, Game = 1, Boss = 2;                 // who leads him: nobody, Fight for Shiganshina, or he is the hard one of the black flare
        private const int Fight = 4, Won = 5;                            // the hard one: the same numbers as the phases of the game
        private const int Numbers = 12;

        // ---- how it stands. The host's numbers; everybody else has them from his messages ----
        internal static int Mode, Legs /* 1 2: the plates of this leg are off */, NapeN, View;
        internal static readonly int[] LegHit = new int[2]; internal static readonly float[] Cut = new float[2];
        internal static float NapeLeft, DownUntil;
        internal static NetworkArmouredTitanController Titan;
        private static float nextFind, nextRepeat, nextClang;
        private sealed class Plate { internal GameObject Go; internal int Part; internal bool Red; internal Vector3 Way, Spin; internal float Until; }      // part: 0 1 the legs, 2 3 4 the nape. Red: the muscle under it, that stays
        private static readonly List<Plate> plates = new List<Plate>(), falling = new List<Plate>(); private static NetworkArmouredTitanController dressed;

        private static bool Host => Games.Host;
        private static int Extra => Frost.Slots - 1;
        internal static float MuscleAll => Muscle + MuscleMore * Extra;
        internal static float NapeAll => Nape + NapeMore * Extra;
        internal static int LegSpears => 1 + Extra / 4;
        internal static bool Down => Time.time < DownUntil;
        /// <summary>Spears and cuts count now.</summary>
        private static bool Fights => Mode == Game ? Shigan.Fights : Mode == Boss && state == Fight;
        /// <summary>The hard Armoured Titan of the black flare is here.</summary>
        internal static bool Hard => Mode == Boss;

        // ---- the game's own Armoured Titan ----
        private static readonly Type A = typeof(NetworkArmouredTitanController);
        private static readonly FieldInfo fFalling = Safe.Field(A, "falling"), fDying = Safe.Field(A, "dying"), fNape = Safe.Field(A, "nape"), fNapeBlood = Safe.Field(A, "napeBlood");

        internal static void Init(Harmony h)
        {
            var me = typeof(Plates);
            foreach (var n in new[] { "Update", "HitTree", "DismissArmoured", "LegStrike", "LegStrike_RPC", "NapeHit", "NapeHit_RPC", "KnockDown_RPC" })
                Safe.Patch(h, Safe.Method(A, n), prefix: Safe.Hook(me, "On" + n.Replace("_", "")));
        }
        private static bool Is(Component c) => Mode != None && c != null && View != 0 && Titan != null && ReferenceEquals(c, Titan);
        /// <summary>His own head waits while the game moves him or while he is down.</summary>
        private static bool OnUpdate(NetworkArmouredTitanController __instance) => !Is(__instance) || !Host || !(Mode == Game && Shigan.Holds || Down);
        private static bool OnHitTree(NetworkArmouredTitanController __instance) => !Is(__instance);
        /// <summary>In the game he stays until it is over. The hard one of the flare goes when the game sends him away.</summary>
        private static bool OnDismissArmoured(NetworkArmouredTitanController __instance) => !Is(__instance) || Mode != Game;
        private static bool OnLegStrike(NetworkArmouredTitanController __instance, int __0)
        {
            if (!Is(__instance) || __0 < 0 || __0 > 1) return true;
            if ((Legs >> __0 & 1) == 1) return true;                 // the game's own way from here: the number, the sound and the message to the host
            Clang(Bone(__0 == 0 ? "LeftLeg" : "RightLeg"), "His legs are armoured. Use a thunder spear");
            return false;
        }
        private static bool OnLegStrikeRPC(NetworkArmouredTitanController __instance, int __0, int __1)
        {
            if (!Is(__instance)) return true;
            if (Host && Fights && !Down && __0 >= 0 && __0 <= 1 && __1 > 0 && (Legs >> __0 & 1) == 1) Cuts_(__0, __1);
            return false;
        }
        private static bool OnNapeHit(NetworkArmouredTitanController __instance)
        {
            if (!Is(__instance) || NapeN >= NapeSpears) return true;
            Clang(NapeOf(), Down ? "Armour. Thunder spears break it" : "His nape is armoured. Bring him down first");
            return false;
        }
        private static bool OnNapeHitRPC(NetworkArmouredTitanController __instance, int __0)
        {
            if (!Is(__instance)) return true;
            if (NapeN < NapeSpears) return false;
            var b = Safe.Get<ParticleSystem>(__instance, fNapeBlood); if (b != null) b.Play();
            if (Host && Fights && __0 > 0) NapeCut(__0);
            return false;
        }
        /// <summary>He goes down, for everyone: his nape can be reached.</summary>
        private static void OnKnockDownRPC(NetworkArmouredTitanController __instance)
        {
            if (!Is(__instance)) return;
            DownUntil = Time.time + DownFor;
            var n = Safe.Get<GameObject>(__instance, fNape); if (n != null) n.SetActive(true);
        }
        internal static Transform Bone(string name)
        {
            if (Titan == null) return null;
            foreach (var t in Titan.GetComponentsInChildren<Transform>(true)) if (t.name == "mixamorig:" + name) return t;
            return null;
        }
        internal static Transform NapeOf() { var n = Titan != null ? Safe.Get<GameObject>(Titan, fNape) : null; return n != null ? n.transform : null; }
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

        // ---- who wears it ----

        /// <summary>From now on somebody leads him: all plates are on.</summary>
        internal static void Start(int mode) { Clear(); Mode = mode; NapeLeft = NapeAll; }
        /// <summary>This is him.</summary>
        internal static void Wear(NetworkArmouredTitanController a) { Titan = a; View = a != null && a.photonView != null ? a.photonView.ViewID : 0; }
        /// <summary>Nobody leads him any more: the plates are gone, and he is the game's own again.</summary>
        internal static void Clear()
        {
            foreach (var p in plates) if (p.Go != null) Object.Destroy(p.Go);
            foreach (var p in falling) if (p.Go != null) Object.Destroy(p.Go);
            falling.Clear(); plates.Clear(); dressed = null; Titan = null;
            Mode = None; Legs = NapeN = View = 0; LegHit[0] = LegHit[1] = 0; Cut[0] = Cut[1] = 0f;
            DownUntil = 0f; state = 0; mine = false; nextSend = nextFull = 0f;
        }
        /// <summary>What has changed goes to everybody: at once, or with the next numbers.</summary>
        private static void Told(bool sure) { if (Mode == Game) Shigan.Told(sure); else if (sure) Tell(true); else soon = true; }

        /// <summary>For the menu: what to do now.</summary>
        internal static string Line() =>
            Down ? NapeN < NapeSpears ? $"He is down! {NapeSpears} spears at his nape: {NapeN}/{NapeSpears}" : "Cut his nape!"
            : Legs == 0 ? "Break the armour of his legs with thunder spears"
            : $"Cut behind his {(Legs == 3 ? "knees" : Legs == 1 ? "left knee" : "right knee")}: {Mathf.FloorToInt(100f * Mathf.Max(Cut[0], Cut[1]) / MuscleAll)}%" + (NapeN > 0 ? $". Nape {NapeN}/{NapeSpears}" : "");

        // ---- the host: what counts ----

        /// <summary>A thunder spear of mine went off here. True: he wears his plates, and the usual rules for the Armoured Titan are off.</summary>
        internal static bool Blast(Vector3 at)
        {
            if (Mode == None) return false;
            if (Titan == null || !Fights) return true;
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
            else if (part < 2 && (Legs >> part & 1) == 1) Plugin.Show("The armour of this leg is off. Cut behind his knee with your blades");
            else if (Host) Spear(part); else Link.SendOwn(Mode == Game ? "shig" : "armh", 1, part, at);
            return true;
        }
        internal static void Spear(int part)
        {
            if (!Fights) return;
            if (part < 2)
            {
                if ((Legs >> part & 1) == 1) return;
                if (++LegHit[part] >= LegSpears) { Legs |= 1 << part; Breaks(true); Link.Announce($"The armour of his {(part == 0 ? "left" : "right")} leg is off! Cut behind his knee"); }
                else Link.Announce($"His leg armour cracks: {LegHit[part]}/{LegSpears}");
            }
            else
            {
                if (!Down || NapeN >= NapeSpears) return;
                NapeN++; Breaks(true);
                Link.Announce(NapeN < NapeSpears ? $"His nape armour: {NapeN}/{NapeSpears}" : "His nape is open! Cut it!");
            }
            Told(true);
        }
        /// <summary>A spear from somebody else, as he says: only near him, and not too many.</summary>
        internal static void SpearFrom(PunPlayer from, int part, Vector3 at)
        {
            if (part >= 0 && part <= 2 && at.sqrMagnitude < 1e8f && Titan != null && Vector3.Distance(at, Titan.transform.position) < Hears && Link.Few(from, "shighit", 4, 0.6f)) Spear(part);
        }
        private static void Cuts_(int leg, float amount)
        {
            Cut[leg] += amount; Told(false);
            if (Cut[leg] < MuscleAll) return;
            Cut[0] = Cut[1] = 0f;
            DownUntil = Time.time + DownFor; Safe.Set(Titan, fFalling, true);
            Titan.photonView.RPC("KnockDown_RPC", RpcTarget.All, leg);
            Link.Announce(NapeN < NapeSpears ? "He is down! Thunder spears at his nape" : "He is down! Cut his nape!");
            Told(true);
        }
        private static void NapeCut(float amount)
        {
            NapeLeft -= amount * (Down ? 1f : NapeStands); Told(false);
            if (NapeLeft > 0f) return;
            NapeLeft = 0f;
            Titan.photonView.RPC("ArmouredKilled_RPC", RpcTarget.All);      // the game's own end of him, with its own reward
            if (Mode == Game) Shigan.Beaten(); else Beaten();
        }

        // ---- what everybody sees ----

        private static void Find()
        {
            if (View == 0 || Titan != null || Time.time < nextFind) return;
            nextFind = Time.time + 0.5f;
            var v = PhotonView.Find(View);
            Titan = v != null ? v.GetComponentInChildren<NetworkArmouredTitanController>() : null;
            if (Titan != null) found = true;
        }
        // His armour: cut out of his own body by quest/tools/shigan_plates.py, in segments, and the red muscle under it. Each piece is a part of one of his bones.
        private sealed class Shape { internal int Bone, Part; internal bool Red; internal Vector3 Mid; internal Mesh Mesh; }
        private static readonly string[] boneNames = { "LeftLeg", "RightLeg", "Spine2" };
        private static List<Shape> shapes; private static Material skin; private static Pet skinPet;
        private static bool Shapes()
        {
            if (shapes == null)
            {
                shapes = new List<Shape>();
                using (var st = typeof(Plates).Assembly.GetManifestResourceStream("armour.bin"))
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
            if (Titan == null || ReferenceEquals(dressed, Titan) || !Shapes()) return;
            dressed = Titan;
            foreach (var p in plates) if (p.Go != null) Object.Destroy(p.Go);
            plates.Clear();
            var bones = Array.ConvertAll(boneNames, Bone);
            foreach (var o in shapes)
            {
                if (bones[o.Bone] == null || !o.Red && (o.Part < 2 ? (Legs >> o.Part & 1) == 1 : o.Part - 2 < NapeN)) continue;      // it is off already
                var g = new GameObject("DoggoLeveling_Plate");
                g.transform.SetParent(bones[o.Bone], false); g.transform.localPosition = o.Mid;
                g.AddComponent<MeshFilter>().sharedMesh = o.Mesh;
                var look = g.AddComponent<MeshRenderer>(); look.sharedMaterial = skin; Detail.Dress(look);
                plates.Add(new Plate { Go = g, Part = o.Part, Red = o.Red });
            }
        }
        /// <summary>Armour that is broken comes off in its segments and falls.</summary>
        internal static void Breaks(bool seen)
        {
            int n = 0;
            for (int i = plates.Count - 1; i >= 0; i--)
            {
                var p = plates[i];
                if (p.Red || (p.Part < 2 ? (Legs >> p.Part & 1) == 0 : p.Part - 2 >= NapeN)) continue;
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
        /// <summary>Every frame while somebody leads him: he is looked for, dressed, and what is broken falls.</summary>
        internal static void Show(float dt) { Find(); Dress(); Falls(dt); }

        // ---- the hard Armoured Titan: the host's black flare calls him, and the switch in the menu is on ----

        private static int state, run, ended; private static float stateAt, heard, nextSend, nextFull, nextLook;
        private static bool soon, mine /* I lead him */, found;
        private static GameObject known;                                 // the one the game has called: it is decided once, when he comes
        private static float T => Time.time - stateAt;

        /// <summary>Why he can't be the hard one here, or null.</summary>
        internal static string Why() => !PhotonNetwork.InRoom || Solo.On ? "Only in a server: host one first, it can be a private one" : null;
        /// <summary>For the menu: he is here, and what to do now.</summary>
        internal static string Status() => Mode != Boss ? "" : state == Won ? "The Armoured Titan is beaten!" : Line();

        /// <summary>The host: has the game called him? Then he wears his plates, if the switch is on.</summary>
        private static void Look()
        {
            if (Time.time < nextLook) return;
            nextLook = Time.time + Looks;
            var pm = PlayerManager.instance; var go = pm != null && PhotonNetwork.InRoom ? pm.armouredTitan : null;
            if (go == null) { known = null; return; }
            if (ReferenceEquals(go, known)) return;
            known = go;
            if (!Host || Solo.On || Mode != None || Shigan.On || !Frost.HardOf(Frost.Armoured)) return;
            var a = go.GetComponentInChildren<NetworkArmouredTitanController>();
            if (a == null || a.photonView == null || Safe.Get(a, fDying, false)) return;
            Start(Boss); Wear(a);
            run = UnityEngine.Random.Range(1, 1 << 20); state = Fight; stateAt = Time.time; mine = found = true;
            Spears.Refill();
            Link.Announce("The Armoured Titan wears his armour! Spears at his legs, then cut behind his knee");
            Tell(true);
        }
        private static void Beaten()
        {
            state = Won; stateAt = Time.time;
            Progress.Put("hard_armoured", Progress.Get("hard_armoured") + 1);
            Link.Announce("The Armoured Titan is beaten!");
            Tell(true);
        }
        /// <summary>He is gone, or another game begins: over for everybody.</summary>
        internal static void End()
        {
            if (Mode != Boss) return;
            if (Host && mine) Link.SendOwn("armh", 2, 0);
            Over(true);
        }
        /// <summary>Over for me. forGood: the host has said so, or he is gone: nothing that is still on its way brings it back.</summary>
        private static void Over(bool forGood)
        {
            if (forGood) ended = run;
            Clear();
            Spears.Refill();                                         // those who have their own keep them, and full
        }
        private static void Tell(bool sure)
        {
            soon = false; nextSend = Time.time + 0.25f;
            var f = new[] { run, state, T, Legs | (Down ? 4 : 0), LegHit[0], LegHit[1], Cut[0], Cut[1], NapeN, NapeLeft / NapeAll, View, Mathf.Max(0f, DownUntil - Time.time) };
            if (sure) Link.SendOwn("armh", 0, f); else Link.SendFast("armh", 0, f);
        }
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (what != "armh") return false;
            if (d.Length < 3 || !(d[1] is int op)) return true;
            if (op == 0 && from.IsMasterClient && !Host && d[2] is float[] f && f.Length >= Numbers)
            {
                foreach (float x in f) if (float.IsNaN(x) || float.IsInfinity(x) || Mathf.Abs(x) > 1e9f) return true;
                int s = (int)f[1], r = (int)f[0];
                if (Mode == Game || Shigan.On || s != Fight && s != Won || r == ended || r == 0) return true;
                bool fresh = Mode != Boss || r != run;
                if (fresh) { Start(Boss); run = r; found = false; Spears.Refill(); }
                int wasLegs = Legs, wasNape = NapeN, was = fresh ? 0 : state;
                if (s != state || Mathf.Abs(T - f[2]) > 1f) stateAt = Time.time - Mathf.Max(0f, f[2]);
                state = s; int bits = (int)f[3]; Legs = bits & 3;
                LegHit[0] = (int)f[4]; LegHit[1] = (int)f[5]; Cut[0] = f[6]; Cut[1] = f[7]; NapeN = Mathf.Clamp((int)f[8], 0, NapeSpears); NapeLeft = f[9]; View = (int)f[10];
                DownUntil = f[11] > 0f ? Time.time + f[11] : 0f;
                heard = Time.time;
                if (wasLegs != Legs || wasNape != NapeN) Breaks(!fresh);
                if (fresh && s == Fight) Plugin.Show("The Armoured Titan wears his armour. You have thunder spears at your hips");
                if (s == Won && was == Fight) Progress.Put("hard_armoured", Progress.Get("hard_armoured") + 1);      // I was in the fight
            }
            else if (op == 1 && Host && Mode == Boss && d.Length > 3 && d[2] is int part && d[3] is Vector3 at) SpearFrom(from, part, at);
            else if (op == 2 && from.IsMasterClient && !Host && Mode == Boss) Over(true);
            return true;
        }
        /// <summary>Every frame, for the hard one: the host leads him, the others listen.</summary>
        internal static void Tick()
        {
            if (!PhotonNetwork.InRoom) { known = null; if (Mode == Boss) Clear(); return; }
            Look();
            if (Mode != Boss) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;
            Show(dt);
            if (Host)
            {
                if (!mine || found && Titan == null || state == Won && T > Wins) { End(); return; }      // I am the new host, he has escaped or he is dead
                if (Time.time > nextFull) { nextFull = Time.time + 2f; Tell(true); } else if (soon || Time.time > nextSend) Tell(soon);
            }
            else if (found && Titan == null) Over(true);
            else if (Time.time - heard > Silent) Over(false);
        }
        // for the tests
        private static int RigState() => Mode == Boss ? state : 0;
        private static int RigPlates() { int n = 0; foreach (var p in plates) if (!p.Red) n++; return n; }
        private static int RigFalls() => falling.Count;
        private static int RigAll() => plates.Count + falling.Count;
        private static Vector3 RigAt() => Titan != null ? Titan.transform.position : Vector3.zero;
        private static Vector3 RigPart(int i) { var t = i == 2 ? NapeOf() : Bone(i == 0 ? "LeftLeg" : "RightLeg"); return t != null ? t.position : Vector3.zero; }
        private static void RigCut(int part, int amount) { if (Titan == null) return; if (part < 2) Titan.LegStrike(part, amount); else Titan.NapeHit(amount); }
        private static void RigEscape() { if (Titan != null) Titan.DismissArmoured(); }
    }
}
