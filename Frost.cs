// The big bosses of this mod: the Frost Titan, and the place, the effects and the menu calls that it shares with the Mountain Titan of Mountain.cs.
// What the Frost Titan looks like is in art/frost.txt, how it moves is in Moves.cs and art/moves.txt.
// The host moves it, picks its attacks and counts its health. Everyone with DoggoLeveling sees it, and every player's own
// machine says whether that player was hit. Seven plates have to break before the core in the nape can be cut.
// It comes out of the ground at a fixed place on each map: the game's own place for bosses, or one that the host picked.
using System;
using System.Collections.Generic;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Frost
    {
        private const string Plates = "ABCDEFG";
        private const int Nape = 7, PlateHealth = 1500, NapeHealth = 10000;
        private const int Stomp = 0, Snowball = 1, Breath = 2, Leap = 3, Rain = 4, Beam = 5, Swipe = 6, Burst = 7;
        /// <summary>How long each attack takes, before its speed is counted in.</summary>
        private static readonly float[] Length = { 1.9f, 2f, 4.4f, 2.3f, 3.4f, 4f, 1.7f, 2.1f };
        /// <summary>How much health the boss who is here has left, 1 = all.</summary>
        internal static float Left = 1f;

        private static readonly Dictionary<char, char> parent = new Dictionary<char, char>
        {
            { 'h', 'b' }, { 'u', 'b' }, { 'v', 'b' }, { 'f', 'u' }, { 'g', 'v' }, { '3', '1' }, { '4', '2' },
            { 'A', 'u' }, { 'B', 'v' }, { 'C', 'f' }, { 'D', 'g' }, { 'E', '3' }, { 'F', '4' }, { 'G', 'b' }, { 'N', 'b' }, { 'K', 'b' }
        };

        /// <summary>A round part of the body that hooks and spears can hit.</summary>
        private sealed class Blob
        {
            internal char Bone; internal Vector3 A, B; internal float Wide;
            internal Blob(char bone, float ax, float ay, float az, float bx, float by, float bz, float wide) { Bone = bone; A = new Vector3(ax, ay, az); B = new Vector3(bx, by, bz); Wide = wide; }
        }

        /// <summary>One boss: everything that is different about it.</summary>
        private sealed class Style
        {
            internal string Name, Short, File, Plate, Arrives, Core, Open, Furious, Got;
            internal bool Flesh;
            internal Pet Look, Spike, Ball, Falling;
            internal Moves.Legs Legs;
            internal Vector3 Eyes, Mouth, Hand, Foot;
            internal float Middle, Top, Pitch, FootWide, Pace, Wide = 1.7f;      // Wide = what falls down
            internal string Bits, Bar;                   // colours of what breaks off, and of its health
            internal Color Fog, Glow;
            internal Blob[] Body;
        }

        private static Style[] styles;
        private static int kind;                         // which one is here, or was here last
        private static Style S => styles[kind];
        internal static string[] Names => Array.ConvertAll(styles, x => x.Name);

        private static readonly Dictionary<char, Transform> bone = new Dictionary<char, Transform>();
        private static GameObject root, bar;
        private static Transform barFill;

        // What the host decides.
        private static bool on;                          // the Frost Titan is here
        private static Vector3 pos;
        private static float yaw, strength = 1f;
        private static bool walking;
        private static readonly int[] health = new int[8];
        private static readonly HashSet<int> helped = new HashSet<int>();
        private static float nextAttack, nextSend, nextFull, nextTarget, born;
        private static int target = -1;

        // What I see.
        private static Vector3 at;
        private static float facing, heard, dying, quiet;
        private static Moves.Walk walk = new Moves.Walk();
        private static int act = -1, cues;               // something it does besides attacking: coming out, roaring, flinching
        private static float actAt, turned;
        private static readonly bool[] had = new bool[8];
        private static bool wasRage;
        private static AudioSource voice;
        private static string voiceName;
        private static int attack = -1;
        private static float attackAt;
        private static Vector3 attackTo, attackFrom, beamTo;
        private static int attackOn = -1, lastKind = -1;        // which player it is after
        private static float rate = 1f;                         // how fast it does this attack
        private static bool regrown;
        private static float Since => (Time.time - attackAt) * rate;
        private static bool released;

        // Me.
        private static float safeUntil, slowUntil;
        private static float nextThrown;

        internal const int Commander = 12;               // Captain Rusk, after the two in here and the ten of Beasts.cs: see Rebels.cs
        internal const int RodTitan = 17, YmirTitan = 18, FounderTitan = 19;      // see RodTitan.cs, YmirTitan.cs, FounderTitan.cs
        internal const int ColossalTitan = 16;           // two titans in one place, see ColossalTitan.cs
        internal const int JawTitan = 15;                // two titans in one place, see JawTitan.cs
        internal const int AttackTitan = 14;             // from the game's old menu, see AttackTitan.cs
        internal const int BeastTitan = 13;              // the game's own, see BeastTitan.cs
        /// <summary>The one that is here now, in the order of the menu. -1 none.</summary>
        internal static int Which() => Founder.Here ? FounderTitan : Ymir.Here ? YmirTitan : Rod.Here ? RodTitan : Colossal.Here ? ColossalTitan : Jaw.Here ? JawTitan : Eren.Here ? AttackTitan : Ape.Here ? BeastTitan : Rebels.Here ? 12 : Beasts.Here ? 2 + Beasts.Now : Mountain.Here ? 1 : Ice ? 0 : -1;
        /// <summary>One bool for each boss, in the order of the menu.</summary>
        internal static void WhoIsHere(bool[] list)
        {
            int old = Rebels.Here ? 12 : Beasts.Here ? 2 + Beasts.Now : Mountain.Here ? 1 : Ice ? 0 : -1;
            for (int i = 0; i < list.Length; i++) list[i] = i >= BeastTitan ? Kit.Is(i - BeastTitan) : i == old;
        }
        /// <summary>A boss who does not come with a flare: he wants to be alone.</summary>
        internal static bool Alone => Ice || Mountain.Here || Beasts.Here || Rebels.Here || rush >= 0;
        /// <summary>This one can't come now: he is here already, or somebody who wants to be alone. Those who come with a flare can be here together.</summary>
        internal static bool Taken(int which) => which >= BeastTitan ? Alone || Kit.Is(which - BeastTitan) || Kit.Comes(which - BeastTitan) || which >= RodTitan && Kit.AGiant : Here || Kit.AnyComes;
        /// <summary>For the host: one boss, on its own and with all of its health.</summary>
        internal static bool Whole => rush < 0 && !pair;
        internal static bool Here => Ice || Mountain.Here || Beasts.Here || Rebels.Here || Ape.Here || Eren.Here || Jaw.Here || Colossal.Here || Rod.Here || Ymir.Here || Founder.Here;
        private static bool Ice => on && root != null;
        /// <summary>Its cold breath makes you slow.</summary>
        internal static float Slow => (Time.time < slowUntil ? 0.45f : 1f) * Beasts.Slow;
        private static bool Rage => health[Nape] < Most(Nape) / 2;
        private static int Most(int i) => Mathf.RoundToInt((i == Nape ? NapeHealth : PlateHealth) * strength);
        private static int PlatesLeft { get { int n = 0; for (int i = 0; i < Nape; i++) if (health[i] > 0) n++; return n; } }

        private static ConfigEntry<string> places;

        internal static void Init()
        {
            places = Plugin.Cfg.Bind("Bosses", "Places", "", "Where the bosses come out of the ground: map=x;y;z|map=x;y;z. Empty = the game's own place for bosses. Set it in the menu.");
            AoQMM.ModMenu.HideInAutoConfig(places);
            var ice = new Style
            {
                Name = "Frost Titan", Short = "frost", File = "frost.txt", Flesh = true, Pitch = 1f, Pace = 1f,
                Plate = "ice plate", Arrives = "The Frost Titan is coming! Break its ice plates", Core = "Ice hit! ", Open = "The core in its nape is open! Cut it!", Furious = "It is furious! Three ice plates grew back", Got = "The Frost Titan got you",
                Legs = new Moves.Legs { Hip = 10f, Knee = 5.5f, Ankle = 0.9f, Toe = 1.9f, Heel = 0.8f },
                Eyes = new Vector3(0f, 2.3f, 1.7f), Mouth = new Vector3(0f, 1.1f, 1.8f), Hand = new Vector3(0.6f, -5f, 1f), Foot = new Vector3(0f, -4.7f, 0.8f), Middle = 13f, Top = 26.5f, FootWide = 2.4f,
                Bits = "C6E8F8", Bar = "35F2FF", Fog = new Color(0.85f, 0.96f, 1f, 0.16f), Glow = new Color(0.45f, 0.97f, 1f, 0.8f),
                Body = new[]      // from one end to the other, and how thick: found by tools/boxes.py, so that they fit his skin and his ice
                {
                    new Blob('b', 0, 4.03f, 0.21f, 0, 7, -0.1f, 2.45f), new Blob('b', 0, 0.47f, 0.23f, 0, 1.6f, -0.29f, 1.75f), new Blob('h', 0, 2.63f, 0.32f, 0, 3.81f, -0.16f, 1.35f),
                    new Blob('u', 0.78f, -2.74f, -0.12f, 0.41f, 1.14f, -0.12f, 1.1f), new Blob('v', -0.78f, -2.74f, -0.12f, -0.41f, 1.14f, -0.12f, 1.1f), new Blob('f', 0.6f, -4.16f, 0.39f, 0.64f, -0.38f, 0.17f, 0.98f),
                    new Blob('g', -0.6f, -4.16f, 0.39f, -0.64f, -0.38f, 0.17f, 0.98f), new Blob('1', -0.04f, -2.96f, -0.02f, 0.5f, -0.39f, 0.07f, 1.18f), new Blob('2', 0.04f, -2.96f, -0.02f, -0.5f, -0.39f, 0.07f, 1.18f),
                    new Blob('3', 0.04f, -4.87f, 0.92f, 0.14f, -0.32f, 0.08f, 1.15f), new Blob('4', -0.04f, -4.87f, 0.92f, -0.14f, -0.32f, 0.08f, 1.15f)
                }
            };
            var hill = new Style                         // only what it throws and says: the rest is the game's own titan, see Mountain.cs
            {
                Name = "Mountain Titan", Short = "mountain", Pitch = 0.62f, Got = "The Mountain Titan got you", Top = 60f,
                Bits = "6B4A2E", Bar = "6FB04E", Fog = new Color(0.72f, 0.66f, 0.52f, 0.2f), Glow = new Color(1f, 0.74f, 0.2f, 0.75f), Wide = 2.7f
            };
            var looks = Pets.Read(Pics.Lines(ice.File));
            ice.Look = looks.Length > 0 ? looks[0] : null;
            if (ice.Look != null) ice.Look.Skin = "f_skin";
            ice.Spike = Simple("spike", new Vector3(0f, 2.1f, 0f), new Vector3(0.75f, 2.4f, 0.75f), 'c', 0xC6E8F8);
            More(ice.Spike, 'c', new Vector3(0.8f, 1.1f, 0.3f), new Vector3(0.45f, 1.4f, 0.45f), new Vector3(8f, 0f, -20f), 0xF4FBFF);
            More(ice.Spike, 'c', new Vector3(-0.7f, 1f, -0.4f), new Vector3(0.45f, 1.3f, 0.45f), new Vector3(-10f, 0f, 22f), 0x35F2FF);
            ice.Falling = Simple("icicle", Vector3.zero, new Vector3(0.8f, 3f, 0.8f), 'c', 0xC6E8F8);
            ice.Ball = Simple("snowball", Vector3.zero, Vector3.one * 1.7f, 's', 0xF4FBFF);
            hill.Spike = Simple("root", new Vector3(0f, 2.4f, 0f), new Vector3(0.6f, 2.8f, 0.6f), 'c', 0x6B4A2E);
            More(hill.Spike, 'c', new Vector3(0.9f, 1.5f, 0.3f), new Vector3(0.45f, 1.9f, 0.45f), new Vector3(8f, 0f, -26f), 0x7D5836);
            More(hill.Spike, 'c', new Vector3(-0.8f, 1.3f, -0.4f), new Vector3(0.42f, 1.7f, 0.42f), new Vector3(-10f, 0f, 28f), 0x59391F);
            More(hill.Spike, 'c', new Vector3(0.1f, 1.2f, -0.9f), new Vector3(0.4f, 1.5f, 0.4f), new Vector3(-30f, 0f, 0f), 0x7D5836);
            More(hill.Spike, 's', new Vector3(0.35f, 0.4f, 0.5f), new Vector3(0.5f, 0.35f, 0.5f), Vector3.zero, 0x4E8B3A);
            hill.Falling = Simple("boulder", Vector3.zero, Vector3.one * 1.9f, 'b', 0x7D7F86);
            More(hill.Falling, 'b', new Vector3(0.3f, 0.2f, 0.1f), Vector3.one * 1.7f, new Vector3(20f, 30f, 40f), 0x6A6C74);
            More(hill.Falling, 'b', new Vector3(-0.2f, -0.3f, 0.2f), Vector3.one * 1.75f, new Vector3(-30f, 10f, 50f), 0x90929A);
            More(hill.Falling, 's', new Vector3(0f, -1.7f, 0f), new Vector3(1.5f, 0.5f, 1.4f), Vector3.zero, 0x4E8B3A);        // moss: it falls upside down
            styles = new[] { ice, hill };
        }

        private static void More(Pet p, char shape, Vector3 at, Vector3 size, Vector3 turn, int colour) =>
            p.Parts.Add(new Pet.Part { Shape = shape, Group = 'b', At = at, Size = size, Turn = turn, Colour = colour });

        private static Pet Simple(string id, Vector3 where, Vector3 size, char shape, int colour)
        {
            var p = new Pet { Id = "frost_" + id, Name = id, Moves = "walk" };
            p.Parts.Add(new Pet.Part { Shape = shape, Group = 'b', At = where, Size = size, Colour = colour });
            return p;
        }

        internal static void Clear()                     // a new level: the objects are gone
        {
            on = false;
            root = bar = null;
            bone.Clear(); spikes.Clear(); shots.Clear(); puffs.Clear(); helped.Clear();
            drops.Clear(); waves.Clear();
            beam = marker = null;
            attack = act = -1;
            rush = -1;
            pair = false;
            dying = 0f;
            Mountain.Clear();
            Beasts.Clear();
            Rebels.Clear();
            Ape.Clear();
            Eren.Clear();
            Jaw.Clear();
            Colossal.Clear();
            Rod.Clear();
            Ymir.Clear();
            Founder.Clear();
            Kit.Clear();
        }

        // ---- the menu ----

        /// <summary>This boss is here now.</summary>
        internal static bool Now(int which) => Here && kind == which;

        internal static string Status()
        {
            if (!PhotonNetwork.InRoom) return "Host a server first. It can be a private one.";
            if (rush >= 0) { int s = (int)(Time.time - rushFrom); return $"Boss rush: {rush} of {order.Length} beaten, {s / 60}:{s % 60:00}. {(Beasts.Here ? Beasts.Status() : "")}"; }
            if (Rebels.Here) return Rebels.Status();
            if (Kit.Many > 0)
            {
                string all = Ape.Here ? Ape.Status() : "";
                foreach (string s in new[] { Eren.Here ? Eren.Status() : null, Jaw.Here ? Jaw.Status() : null, Colossal.Here ? Colossal.Status() : null, Rod.Here ? Rod.Status() : null, Ymir.Here ? Ymir.Status() : null, Founder.Here ? Founder.Status() : null }) if (s != null) all += (all.Length > 0 ? "\n" : "") + s;
                return all;
            }
            if (Beasts.Here && Ice) return $"{Beasts.Status()} And the Frost Titan: {PlatesLeft} plates left.";
            if (Beasts.Here) return Beasts.Status();
            if (Mountain.Here) return Mountain.Status();
            if (!Here) return "It is not here.";
            int n = PlatesLeft;
            return S.Name + ": " + (n > 0 ? $"{n} of 7 plates left. One hit from it and you are dead." : $"the core is open! {health[Nape] * 100 / Mathf.Max(1, Most(Nape))}% health left. One hit from it and you are dead.");
        }

        // ---- where it comes from ----

        /// <summary>The place on this map, on the floor. "own" = the host picked it.</summary>
        private static bool Place(out Vector3 at, out bool own)
        {
            at = Vector3.zero;
            own = false;
            var pm = PlayerManager.instance;
            if (pm == null) return false;
            foreach (var one in places.Value.Split('|'))
            {
                var a = one.Split('=');
                if (a.Length != 2 || a[0] != Plugin.Map) continue;
                var n = a[1].Split(';');
                if (n.Length != 3 || !Num(n[0], out at.x) || !Num(n[1], out at.y) || !Num(n[2], out at.z)) continue;
                own = true;
                return true;
            }
            var from = pm.bossSpawn != null ? pm.bossSpawn : pm.armouredSpawn;
            at = from != null ? from.position : Vector3.zero;
            at.y = Ground(at, at.y);
            return true;
        }

        private static bool Num(string s, out float v) => float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v);

        internal static string Where()
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null || !Place(out var at, out bool own)) return "Go into a level to see its place.";
            return $"{(own ? "Your own place" : "The game's place for bosses")} on this map, {Vector3.Distance(at, pm.player.transform.position):0} m from you.";
        }

        internal static void SetPlace(bool here)
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null || Gym.Inside) { Plugin.Say("Go to the normal map first", true); return; }
            var keep = new List<string>();
            foreach (var one in places.Value.Split('|')) if (one.Length > 0 && !one.StartsWith(Plugin.Map + "=", StringComparison.Ordinal)) keep.Add(one);
            if (here)
            {
                var me = pm.player.transform.position;
                me.y = Ground(me, me.y - 1f);
                keep.Add(Plugin.Map + "=" + string.Join(";", Array.ConvertAll(new[] { me.x, me.y, me.z }, v => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))));
            }
            places.Value = string.Join("|", keep.ToArray());
            Mark();
            Plugin.Say(here ? "Bosses come out of the ground here now" : "Back to the game's place for bosses");
        }

        private static GameObject marker;
        private static float markerEnds;

        /// <summary>A light in the sky over the place, for ten seconds.</summary>
        internal static void Mark()
        {
            if (!Place(out var at, out _)) return;
            if (marker == null)
            {
                marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(marker.GetComponent<Collider>());
                marker.name = "DoggoLeveling_BossPlace";
                marker.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default")) { color = new Color(1f, 0.8f, 0.25f, 0.4f), hideFlags = HideFlags.HideAndDontSave };
            }
            marker.transform.position = at + Vector3.up * 60f;
            marker.transform.localScale = new Vector3(5f, 60f, 5f);
            markerEnds = Time.time + 10f;
        }

        private static Vector3 pm0() { var pm = PlayerManager.instance; return pm != null && pm.player != null ? pm.player.transform.position : Vector3.zero; }
        /// <summary>Takes me close to the boss, or to its place.</summary>
        internal static void GoThere()
        {
            if (!Place(out var at, out _) || Gym.Inside) { Plugin.Say("Go to the normal map first", true); return; }
            if (Rebels.Here) { string no = Admin.Place(Forest.Free(Rebels.At + new Vector3(0f, 0f, 20f), 0.8f), true); if (no != null) Plugin.Say("Not now: you " + no.Replace("is ", "are "), true); return; }
            if (Here) at = Kit.Many > 0 ? Kit.Nearest(pm0()) : Beasts.Here ? Beasts.At : Mountain.Here ? Mountain.At : pos;
            Vector3 way = new Vector3(-at.x, 0f, -at.z);         // on the side of the middle of the map
            Vector3 to = at + (way.magnitude > 45f ? way.normalized : Vector3.forward) * (Mountain.Here ? 75f : Colossal.Here || Ymir.Here ? 95f : Rod.Here ? 120f : Founder.Here ? 190f : 42f);
            if (Beasts.Here && Forest.Giant(out var house, out float turn) && Vector3.Distance(at, house) < 60f) to = Forest.Free(house + Quaternion.Euler(0f, turn, 0f) * new Vector3(26f, 0f, 105f), 4f);      // in front of the giant's door
            to.y = Ground(to, at.y);
            string why = Admin.Place(to, true);
            if (why != null) Plugin.Say("Not now: you " + why.Replace("is ", "are "), true);
        }

        // ---- hard versions, two at once, and all of them against the clock ----

        private const string HardKey = "dgHardM";
        private static readonly int[] order = { 0, 2, 8, 3, 5, 6, 4, 9, 7 };       // the Mountain Titan needs one of the game's titans, so it is not in it
        private static int rush = -1;
        private static bool rushSeen, pair, second;
        private static float rushFrom, nextBoss;

        internal static bool Rushing => rush >= 0;
        /// <summary>Which bosses are the hard ones here: a bit for each. The host's choice, it stays for the next server too.</summary>
        internal static bool HardOf(int which) => which >= 0 && which < 31 && ((PhotonNetwork.InRoom && !Solo.On ? Link.Room(HardKey) is int n ? n : 0 : Progress.Get("set_hardb")) & 1 << which) != 0;
        /// <summary>The game's own Armoured Titan has a bit there too: hard = he wears his plates when the host's black flare calls him. He is no boss of ours: see Plates.cs of Doggo Games.</summary>
        internal const int Armoured = 24;
        internal static void SetHardArmoured(bool on)
        {
            if (PhotonNetwork.InRoom && !Games.Host) { Plugin.Say(Games.Not("do that"), true); return; }
            if (!Parts.Here(Parts.Games)) { Parts.Need(Parts.Games); return; }
            var pm = PlayerManager.instance;
            if (Shigan.Hard || PhotonNetwork.InRoom && pm != null && pm.armouredTitan != null) { Plugin.Say("Not while he is here. Send him away first", true); return; }
            int n = Progress.Get("set_hardb"); n = on ? n | 1 << Armoured : n & ~(1 << Armoured);
            Progress.Put("set_hardb", n); nextHard = 0f; HardTick();
            Plugin.Say(on ? "Armoured Titan: hard. The host's black flare calls him with his armour" : "Armoured Titan: normal");
        }
        internal static void SetHard(int which, bool on)
        {
            if (PhotonNetwork.InRoom && !Games.Host) { Plugin.Say(Games.Not("do that"), true); return; }
            var list = new bool[Records.Stats.Length]; WhoIsHere(list);
            if (which < 0 || which >= list.Length || list[which] || rush >= 0) { Plugin.Say("Not while he is here. Send him away first", true); return; }
            int n = Progress.Get("set_hardb"); n = on ? n | 1 << which : n & ~(1 << which);
            Progress.Put("set_hardb", n); nextHard = 0f; HardTick();
            Plugin.Say(OwnMenu.BossName(which) + (on ? ": hard. More health, new attacks or faster, and twice the reward" : ": normal"));
        }
        private static float nextHard; private static readonly bool[] hereNow = new bool[20];
        /// <summary>The host tells the server what he has chosen.</summary>
        internal static void HardTick()
        {
            if (Time.time < nextHard && nextHard < Time.time + 5f) return;
            nextHard = Time.time + 2f;
            if (!Games.Host || Solo.On || rush >= 0) return;
            int n = Progress.Get("set_hardb"), was = Link.Room(HardKey) is int is_ ? is_ : 0;
            WhoIsHere(hereNow);
            for (int i = 0; i < hereNow.Length; i++) if (hereNow[i]) n = n & ~(1 << i) | was & 1 << i;      // who is here stays as he is
            if (n == was) return;
            PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { HardKey, n } });
        }

        /// <summary>One from Beasts.cs, and the Frost Titan with it.</summary>
        internal static void SummonPair(int which)
        {
            if (!Games.Host) { Plugin.Say(Games.Not("summon it"), true); return; }
            if (!Parts.Here(Parts.Dungeon)) { Parts.Need(Parts.Dungeon); return; }
            if (Here) { Plugin.Say("There is a boss here already", true); return; }
            if (which - styles.Length >= Beasts.Ripper) { Plugin.Say("This one comes alone", true); return; }
            pair = true;
            Summon(which);
            if (!Beasts.Here) { pair = false; return; }
            second = true;
            Summon(0);
            second = false;
            if (!on) pair = false;
        }

        internal static void BossRush()
        {
            if (!Games.Host || !PhotonNetwork.InRoom) { Plugin.Say(Games.Not("do that"), true); return; }
            if (rush >= 0) { Dismiss(); return; }
            if (!Parts.Here(Parts.Dungeon)) { Parts.Need(Parts.Dungeon); return; }
            if (Here) { Plugin.Say("There is a boss here already", true); return; }
            rush = 0;
            rushFrom = Time.time;
            nextBoss = Time.time + 5f;
            rushSeen = false;
            Link.Announce("Boss rush! All nine of them, one after the other. The clock is running");
        }

        private static void StopRush(string why) { if (rush < 0) return; rush = -1; Link.Announce(why); }

        /// <summary>The host heard that one of them is beaten.</summary>
        internal static void Won()
        {
            if (rush >= 0) { rush++; rushSeen = false; nextBoss = Time.time + 9f; }
            if (!(on && Beasts.Here)) pair = false;
        }

        private static void RushOver(int seconds)
        {
            if (seconds < 30 || seconds > 36000) return;
            int best = Progress.Get("rush_best");
            bool record = best == 0 || seconds < best;
            if (record) Progress.Put("rush_best", seconds);
            Plugin.Show($"Boss rush in {seconds / 60}:{seconds % 60:00}! {(record ? "Your best time. " : "")}{Progress.Give(Worth.Rush)}");
        }

        private static void RushTick()
        {
            if (rush < 0) return;
            if (!Games.Host || !PhotonNetwork.InRoom) { rush = -1; return; }
            if (Here) { rushSeen = true; return; }
            if (rushSeen && Time.time > nextBoss + 20f) { StopRush("The boss is gone. The boss rush is over"); return; }
            if (Time.time < nextBoss || rushSeen) return;
            if (rush >= order.Length)
            {
                int s = (int)(Time.time - 9f - rushFrom);
                rush = -1;
                Link.Announce($"All bosses are beaten in {s / 60}:{s % 60:00}!");
                Link.SendOwn("rushwin", s);
                RushOver(s);
                return;
            }
            Plugin.Show($"Boss {rush + 1} of {order.Length}");
            Summon(order[rush]);
            if (!Here) nextBoss = Time.time + 3f;
        }

        internal static void Summon(int which)
        {
            Records.Fresh(which);
            if (!Parts.Here(Parts.OfBoss(which))) { Parts.Need(Parts.OfBoss(which)); return; }
            var pm = PlayerManager.instance;
            if (!PhotonNetwork.InRoom && Solo.Can) { Solo.Call(which); return; }
            if (!Games.Host) { Plugin.Say(Games.Not("summon it"), true); return; }
            if (which >= BeastTitan && Kit.Many > 0 && Taken(which) && !Alone) { Plugin.Say(which >= RodTitan ? "One of the three giants is here already" : "He is here already", true); return; }
            if (which >= BeastTitan ? Alone && !(second || pair) : on || Mountain.Here || Rebels.Here || Kit.Many > 0 || Beasts.Here && !second) { Plugin.Say("There is a boss here already", true); return; }
            if (which == Commander) { if (pair || second || rush >= 0) Plugin.Say("Captain Rusk comes alone", true); else Rebels.Summon(); return; }
            if (which >= BeastTitan)
            {
                if (pair || second || rush >= 0) { Plugin.Say("The " + OwnMenu.BossName(which) + " does not come with these", true); return; }
                if (pm == null || pm.player == null || Gym.Inside || !Place(out var there, out _)) { Plugin.Say("Not now. Go to the normal map and try again", true); return; }
                if (which == RodTitan && Breach.Map) there = Breach.Outside;      // in Shiganshina he comes from outside the wall
                Kit.Call(which - BeastTitan, there);
                return;
            }
            if (which >= styles.Length)                  // the four of Beasts.cs
            {
                if (pm == null || pm.player == null || Gym.Inside || !Place(out var spot, out _)) { Plugin.Say("Not now. Go to the normal map and try again", true); return; }
                if (which - styles.Length == Beasts.Ripper)        // it comes through the back wall of Shiganshina, and nowhere else
                {
                    if (!Rip.Map) { Plugin.Say("The Wall Ripper only comes to Shiganshina", true); return; }
                    if (pair || second || rush >= 0) { Plugin.Say("The Wall Ripper comes alone", true); return; }
                    spot = Beasts.RipperHome;
                    spot.y = Ground(spot, 0f);
                }
                if (which - styles.Length == Beasts.Jack)          // he sleeps in the giant house of the better Titan Forest
                {
                    if (!Forest.Giant(out spot, out _)) { Plugin.Say("He lives in the Better Titan Forest. Go to the Titan Forest map and switch it on: Titan Forest page", true); return; }
                    if (pair || second || rush >= 0) { Plugin.Say("The Giant Lumberjack comes alone", true); return; }
                }
                Beasts.Summon(which - styles.Length, spot, pm.player.transform.position);
                return;
            }
            if (which < 0 || which >= styles.Length || which == 0 && styles[0].Look == null || pm == null || pm.player == null || Gym.Inside || Time.time < quiet || !Place(out pos, out _)) { Plugin.Say("Not now. Go to the normal map and try again", true); return; }
            kind = which;
            if (second) { pos += new Vector3(38f, 0f, 24f); pos.y = Ground(pos, pos.y); }
            Vector3 way = pm.player.transform.position - pos;
            way.y = 0f;
            yaw = way.sqrMagnitude > 1f ? Quaternion.LookRotation(way).eulerAngles.y : 0f;
            if (which == 1) { Mountain.Summon(pos, yaw); return; }
            strength = Size(0);
            regrown = false;
            lastKind = -1;
            for (int i = 0; i < health.Length; i++) health[i] = Most(i);
            helped.Clear();
            on = true;
            born = Time.time;
            nextAttack = Time.time + Moves.Length(Moves.Rise) + 0.4f;
            target = -1;
            Arrive(pos, yaw, 0f);
            Tell(true);
            Link.Announce(S.Arrives);
        }

        /// <summary>The signs are over: now he is here.</summary>
        internal static void Arrives(int i, Vector3 there)
        {
            var pm = PlayerManager.instance;
            if (!Games.Host || Kit.Is(i) || pm == null || pm.player == null) return;
            if (i == 0) Ape.Summon(there); else if (i == 1) Eren.Summon(there); else if (i == 2) Jaw.Summon(there); else if (i == 3) Colossal.Summon(there); else if (i == 4) Rod.Summon(there); else if (i == 5) Ymir.Summon(there); else Founder.Summon(there);
        }

        /// <summary>It shows up here: out of the ground if it is new.</summary>
        private static void Arrive(Vector3 where, float turn, float age)
        {
            at = where;
            facing = yaw = turn;
            attack = -1;
            walk = new Moves.Walk();
            wasRage = false;
            for (int i = 0; i < had.Length; i++) had[i] = true;
            Do(Moves.Rise);
            actAt = Time.time - age;
            if (age > Moves.Length(Moves.Rise)) act = -1;
        }

        private static void Do(int move) { act = move; actAt = Time.time; actCues = 0; }
        private static int actCues;

        /// <summary>For so many players this server is made. Alone in single player: 1.</summary>
        internal static int Slots => !PhotonNetwork.InRoom ? 1 : PhotonNetwork.CurrentRoom.MaxPlayers == 0 ? 10 : Mathf.Clamp(PhotonNetwork.CurrentRoom.MaxPlayers, 1, 20);
        /// <summary>Its health: more for every place in the server, as the game's own bosses have it. A server for one: 0.6, for four 1.8, for ten 4.2 of what stands in its file.</summary>
        internal static float Size(int which) => (0.6f + 0.4f * (Slots - 1)) * (HardOf(which) ? 2f : 1f) * (rush >= 0 ? 0.4f : pair ? 0.7f : 1f);

        internal static bool Sees(PunPlayer p) => Link.Has(p);

        /// <summary>For the host: takes this much of everything that is left of its health.</summary>
        internal static void Weaken(int percent)
        {
            Records.Spoil();
            if (Rebels.Here) { Rebels.Weaken(percent); return; }
            if (Kit.Many > 0) { if (Ape.Here) Ape.Weaken(percent); if (Eren.Here) Eren.Weaken(percent); if (Jaw.Here) Jaw.Weaken(percent); if (Colossal.Here) Colossal.Weaken(percent); if (Rod.Here) Rod.Weaken(percent); if (Ymir.Here) Ymir.Weaken(percent); if (Founder.Here) Founder.Weaken(percent); return; }
            if (Beasts.Here) { Beasts.Weaken(percent); if (!on) return; }
            if (Mountain.Here) { Mountain.Weaken(percent); return; }
            if (!Games.Host || !on) { Plugin.Say("There is no boss here", true); return; }
            for (int i = 0; i < health.Length; i++) if (health[i] > 0) health[i] = Mathf.Max(1, health[i] * (100 - Mathf.Clamp(percent, 0, 99)) / 100);
            Tell(true);
            Plugin.Say($"The {S.Name} lost {percent}% of its health");
        }

        /// <summary>One of those who come with a flare. The others stay.</summary>
        internal static void DismissOne(int which)
        {
            if (Kit.Comes(which - BeastTitan)) { Kit.Cancel(which - BeastTitan); return; }
            if (which == BeastTitan) { if (Ape.Here) Ape.Dismiss(); } else if (which == AttackTitan) { if (Eren.Here) Eren.Dismiss(); } else if (which == JawTitan) { if (Jaw.Here) Jaw.Dismiss(); } else if (which == ColossalTitan) { if (Colossal.Here) Colossal.Dismiss(); } else if (which == RodTitan) { if (Rod.Here) Rod.Dismiss(); } else if (which == YmirTitan) { if (Ymir.Here) Ymir.Dismiss(); } else if (which == FounderTitan) { if (Founder.Here) Founder.Dismiss(); }
        }

        internal static void Dismiss()
        {
            StopRush("The boss rush is stopped");
            pair = false;
            if (Rebels.Here) { Rebels.Dismiss(); return; }
            if (Kit.Many > 0 || Kit.AnyComes) { for (int i = 0; i < Kit.Kinds; i++) DismissOne(BeastTitan + i); return; }
            if (Beasts.Here) { Beasts.Dismiss(); if (!on) return; }
            if (Mountain.Here) { Mountain.Dismiss(); return; }
            if (!Games.Host || !on) return;
            Link.SendOwn("frostgone");
            Remove();
        }

        private static void Remove()
        {
            on = false;
            attack = act = -1;
            dying = 0f;
            quiet = Time.time + 3f;                      // late messages must not bring it back
            Sfx.Stop(voice, voiceName);
            if (root != null) Object.Destroy(root);
            if (bar != null) Object.Destroy(bar);
            if (beam != null) Object.Destroy(beam);
            root = bar = beam = null;
            bone.Clear();
        }

        // ---- building it ----

        private static Vector3 Pivot(char g) => S.Look.Pivots.TryGetValue(g, out var v) ? v : Vector3.zero;

        // The body itself: one smooth shape for each joint, from art/frost.mesh. The left side is the right side mirrored.
        private static Dictionary<char, Mesh> flesh;
        private static Material fleshPaint;

        private static Dictionary<char, Mesh> Flesh()
        {
            var all = new Dictionary<char, Mesh>();
            using (var stream = typeof(Frost).Assembly.GetManifestResourceStream("frost.mesh"))
            {
                if (stream == null) { Safe.Log?.LogWarning("frost.mesh is missing from the mod"); return all; }
                using (var r = new System.IO.BinaryReader(stream))
                    for (int left = r.ReadInt32(); left > 0; left--)
                    {
                        char g = (char)r.ReadInt32();
                        int n = r.ReadInt32(), t = r.ReadInt32();
                        var v = new Vector3[n];
                        var normal = new Vector3[n];
                        var uv = new Vector2[n];
                        var tri = new int[t * 3];
                        for (int i = 0; i < n; i++) v[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * (16f / 32767f);
                        for (int i = 0; i < n; i++) normal[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f;
                        for (int i = 0; i < n; i++) uv[i] = new Vector2(r.ReadUInt16(), r.ReadUInt16()) / 65535f;
                        for (int i = 0; i < tri.Length; i++) tri[i] = r.ReadUInt16();
                        all[g] = Skin(v, normal, uv, tri);
                        int other = "uf13".IndexOf(g);
                        if (other < 0) continue;
                        for (int i = 0; i < n; i++) { v[i].x = -v[i].x; normal[i].x = -normal[i].x; }
                        for (int i = 0; i < tri.Length; i += 3) { int k = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = k; }
                        all["vg24"[other]] = Skin(v, normal, uv, tri);
                    }
            }
            return all;
        }

        private static Mesh Skin(Vector3[] v, Vector3[] normal, Vector2[] uv, int[] tri)
        {
            var m = new Mesh { name = "DoggoLeveling_Frost", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = v;
            m.normals = normal;
            m.uv = uv;
            m.triangles = tri;
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Other graphics: it is built again.</summary>
        internal static void Redo()
        {
            if (!on || root == null || dying > 0f) return;
            Object.Destroy(root);
            if (bar != null) Object.Destroy(bar);
            root = bar = null;
        }

        private static void Build()
        {
            var mat = Pets.Paint(S.Look);
            if (mat == null) return;                     // not ready yet, again next frame
            if (S.Flesh && flesh == null) flesh = Flesh();
            if (S.Flesh && fleshPaint == null) fleshPaint = Pets.Painted(mat, "f_flesh", "f_fleshglow");
            root = new GameObject("DoggoLeveling_Boss");
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, facing, 0f));
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            bone.Clear();
            foreach (char g in "b12huvfg34ABCDEFGNK")    // parents first
            {
                var o = new GameObject(g.ToString());
                bool has = parent.TryGetValue(g, out char up);
                o.transform.SetParent(has ? bone[up] : root.transform, false);
                o.transform.localPosition = Pivot(g) - (has ? Pivot(up) : Vector3.zero);
                o.AddComponent<MeshFilter>().sharedMesh = Pets.Shape(S.Look, g);
                o.AddComponent<MeshRenderer>().sharedMaterial = mat;
                bone[g] = o.transform;
                if (!S.Flesh || !flesh.TryGetValue(g, out var body)) continue;
                var s = new GameObject("flesh");
                s.transform.SetParent(o.transform, false);
                s.AddComponent<MeshFilter>().sharedMesh = body;
                s.AddComponent<MeshRenderer>().sharedMaterial = fleshPaint;
            }
            // Something for the hooks to hold on to.
            foreach (var one in S.Body) Capsule(bone[one.Bone], one.A, one.B, one.Wide);

            bar = Bar(S.Bar, out barFill);
        }

        /// <summary>A health bar that hangs in the air.</summary>
        internal static GameObject Bar(string colour, out Transform part)
        {
            var o = new GameObject("DoggoLeveling_BossHealth");
            Gym.Piece(o, Vector3.zero, new Vector3(5.2f, 0.42f, 0.05f), "141824");
            var fill = new GameObject("fill");
            fill.transform.SetParent(o.transform, false);
            fill.transform.localPosition = new Vector3(-5f, 0f, -0.08f);
            Gym.Piece(fill, new Vector3(5f, 0f, 0f), new Vector3(5f, 0.26f, 0.05f), colour);
            part = fill.transform;
            return o;
        }

        /// <summary>The layer that hooks hold on to.</summary>
        /// <summary>The spike of ice that the Frost Titan makes. The Ember Dragon's pillars are the same, only bigger.</summary>
        internal static GameObject IceSpike() => styles != null && styles[0].Spike != null ? Thing(styles[0].Spike) : null;

        internal static int HookLayer()
        {
            var pm = PlayerManager.instance;
            var gh = pm != null && pm.player != null ? pm.player.GetComponent<GrapplingHook>() : null;
            if (gh != null && (gh.hookable.value & 1) == 0) for (int i = 1; i < 32; i++) if ((gh.hookable.value & (1 << i)) != 0) return i;
            return 0;
        }

        /// <summary>Something for the hooks to hold on to, on another boss or one of its trees.</summary>
        internal static void Capsule(Transform on, Vector3 centre, float radius, float height)
        {
            var o = new GameObject("body") { layer = HookLayer() };
            o.transform.SetParent(on, false);
            o.transform.localPosition = centre;
            var c = o.AddComponent<CapsuleCollider>();
            c.radius = radius;
            c.height = height;
            Own(o, on);
        }

        /// <summary>The same between two points of a part, however it lies.</summary>
        internal static void Capsule(Transform on, Vector3 a, Vector3 b, float radius)
        {
            var o = new GameObject("body") { layer = HookLayer() };
            o.transform.SetParent(on, false);
            o.transform.localPosition = (a + b) * 0.5f;
            if ((b - a).sqrMagnitude > 0.000001f) o.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            var c = o.AddComponent<CapsuleCollider>();
            c.radius = radius;
            c.height = (b - a).magnitude + radius * 2f;
            Own(o, on);
        }
        /// <summary>A body of its own for this part. The game ties a hook to the body that it hits (RaycastHit.transform): with only one for the whole boss your hook did not go along with his arm.</summary>
        private static void Own(GameObject o, Transform on)
        {
            if (on.GetComponentInParent<Rigidbody>() == null) return;      // a tree: it stands still
            var b = o.AddComponent<Rigidbody>(); b.isKinematic = true; b.useGravity = false;
        }

        /// <summary>Part of the boss, so thunder spears explode on it.</summary>
        internal static bool Is(Collider c) => Beasts.Is(c) || Ape.Is(c) || Eren.Is(c) || Jaw.Is(c) || Colossal.Is(c) || Rod.Is(c) || Ymir.Is(c) || Founder.Is(c) || root != null && c != null && c.transform.IsChildOf(root.transform);          // the Mountain Titan is one of the game's own

        private static readonly RaycastHit[] hits = new RaycastHit[32];

        /// <summary>The floor at this place that is closest to this height.</summary>
        internal static float Ground(Vector3 where, float near)
        {
            int n = Physics.RaycastNonAlloc(new Vector3(where.x, near + 40f, where.z), Vector3.down, hits, Mathf.Max(120f, near + 80f), ~0, QueryTriggerInteraction.Ignore);       // from high up too: never in mid air
            float best = near, off = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.attachedRigidbody != null || c is CharacterController || c.GetComponentInParent<NetworkAssign>() != null) continue;
                float d = Mathf.Abs(hits[i].point.y - near);
                if (d < off) { off = d; best = hits[i].point.y; }
            }
            return best;
        }

        // ---- the host ----

        private static void Lead(float dt)
        {
            if (Time.time - born < Moves.Length(Moves.Rise)) { walking = false; if (Time.time > nextSend) Tell(false); return; }        // still coming out
            if (Time.time > nextTarget)
            {
                nextTarget = Time.time + 0.4f;
                target = -1;
                crowded = false;
                float size = Size(0);
                if (Mathf.Abs(size - strength) > 0.01f)          // someone came or left
                {
                    for (int i = 0; i < health.Length; i++) if (health[i] > 0) health[i] = Mathf.Max(1, Mathf.RoundToInt(health[i] * size / strength));
                    strength = size;
                }
                float near = 1500f;
                foreach (var kv in Games.Places())
                {
                    if (!Sees(PhotonNetwork.CurrentRoom.GetPlayer(kv.Key))) continue;         // only who can see it
                    if (Vector3.Distance(kv.Value, pos + Vector3.up * S.Middle) < 13f) crowded = true;
                    float d = Vector3.Distance(kv.Value, pos);
                    if (d < near && !Gym.Contains(kv.Value) && kv.Value.y < pos.y + 90f) { near = d; target = kv.Key; aim = kv.Value; }
                }
            }
            walking = false;
            if (target >= 0)
            {
                Vector3 way = aim - pos;
                way.y = 0f;
                float far = way.magnitude;
                bool busy = attack >= 0, slowly = attack == Snowball || attack == Rain || attack == Beam;
                if ((!busy || slowly) && far > 12f) { var next = Ways.Corner(2, pos, aim) - pos; next.y = 0f; if (next.sqrMagnitude > 1f) way = next; way = Quaternion.Euler(0f, Ways.Steer(2, pos, pos + way), 0f) * Vector3.forward; }      // the game's own way there, and around what stands in it
                if (far > 1f && attack != Leap) yaw = Mathf.MoveTowardsAngle(yaw, Quaternion.LookRotation(way).eulerAngles.y, Titans.BossTurn(HardOf(0)) * dt);
                if ((!busy || slowly) && far > 9f)
                {
                    walking = true;
                    pos = Ways.Step(2, pos, pos + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * ((Rage ? 21f : far > 90f ? 19f : 14f) * S.Pace * (slowly ? 0.5f : act == Moves.Roar || act == Moves.Hurt ? 0.2f : 1f) * dt));      // not through walls
                }
                if (!busy && Time.time > nextAttack)
                {
                    int next = Choose(far, aim.y - pos.y);
                    lastKind = next;
                    Vector3 to = aim;
                    if (next == Leap)
                    {
                        to = aim - (aim - pos).normalized * 3f;
                        to.y = Ground(to, pos.y);
                        to = Forest.Free(to, 8f);
                    }
                    Link.SendOwn("frostatk", next, to, target);
                    Begin(next, to, target);
                    if (next == Leap) pos = to;
                    nextAttack = Time.time + Length[next] / rate + (Rage ? 0.25f : 0.8f);
                }
            }
            if (Forest.Whole)                                  // around trees and houses
            {
                var free = Forest.Around(pos, aim, 8f, 14f * dt);
                if (walking && Time.time > nextBump && Vector3.Distance(free, pos) > 0.05f)
                {
                    nextBump = Time.time + 1.6f;
                    Air.Dust(free + (aim - free).normalized * 8f, 11f);
                    Sfx.Play("thud", pos, 0.9f, 50f, 0.8f);
                }
                pos = free;
            }
            if (Time.time > nextFloor) { nextFloor = Time.time + 0.2f; floor = Ground(pos, pos.y); }
            pos.y = Mathf.Lerp(pos.y, floor, 1f - Mathf.Exp(-4f * dt));
            if (Time.time > nextSend) Tell(false);
        }

        private static bool crowded;                     // someone is on it or close to it

        private static int Choose(float far, float high)
        {
            if (crowded && lastKind != Burst && UnityEngine.Random.value < 0.4f) return Burst;
            int[] can = far < 17f ? high > 7f ? new[] { Swipe, Burst, Beam, Rain, Snowball } : new[] { Swipe, Stomp, Breath, Burst, Leap, Rain }
                : far < 55f ? new[] { Stomp, Snowball, Beam, Rain, Leap, Breath } : new[] { Leap, Leap, Snowball, Beam, Rain };
            int pick;
            do pick = can[UnityEngine.Random.Range(0, can.Length)]; while (pick == lastKind);
            return pick;
        }

        private static Vector3 aim;
        private static float nextFloor, floor;

        private static void Tell(bool sure)
        {
            nextSend = Time.time + 0.2f;
            if (Time.time > nextFull) { nextFull = Time.time + 3f; sure = true; }
            heard = Time.time;
            var data = new object[] { "frost", pos, yaw, walking, (int[])health.Clone(), strength, kind, Time.time - born };
            if (sure) Link.SendOwn(data); else Link.SendFast(data);
        }

        private static void Damage(int spot, int amount, int by)
        {
            if (!on || spot < 0 || spot > Nape || health[spot] <= 0 || (spot == Nape && PlatesLeft > 0)) return;
            helped.Add(by);
            health[spot] = Mathf.Max(0, health[spot] - Mathf.Max(1, amount));
            if (spot == Nape && !regrown && health[Nape] < Most(Nape) / 2)
            {
                regrown = true;                          // once: some of its ice grows back
                health[Nape] = Mathf.Max(health[Nape], Most(Nape) * 2 / 5);
                foreach (int i in new[] { 0, 1, 6 }) health[i] = Most(i) * 3 / 4;
                nextAttack = Time.time + 1.7f;           // it roars first
                Tell(true);
                Link.Announce(S.Furious);
                return;
            }
            if (health[spot] > 0) { if (spot == Nape) Tell(false); return; }
            Tell(true);
            if (spot < Nape)
            {
                int left = PlatesLeft;
                Link.Announce(left > 0 ? $"A plate broke! {left} left" : S.Open);
                return;
            }
            Link.Announce($"The {S.Name} is beaten!");
            Link.SendOwn("frostdead");
            Progress.WonFrost(S.Short, S.Name);          // the reward is for every player in the server, also those who never got a cut in
            Link.SendOwn("frostwin");
            Die();
        }

        private static void Die()
        {
            on = false;
            attack = -1;
            quiet = Time.time + 7.5f;
            dying = Time.time;
            act = -1;
            cues = 0;
            Sfx.Stop(voice, voiceName);
        }

        // ---- every frame ----

        internal static void Tick()
        {
            Solo.Tick(); HardTick();
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f || styles == null) return;
            Effects(dt);
            if (marker != null && Time.time > markerEnds) { Object.Destroy(marker); marker = null; }
            Mountain.Tick(dt);
            RushTick();
            if (S.Look == null) return;
            if (!PhotonNetwork.InRoom) { if (on || root != null) Remove(); return; }
            if (dying > 0f) { Fall(dt); return; }
            if (!on) return;
            if (Games.Host) Lead(dt);
            else if (Time.time - heard > 12f) { Remove(); return; }
            if (root == null) { Build(); if (root == null) return; }

            Vector3 before = at;
            float faced = facing;
            if (attack == Leap) at = Flying(); else at = (at - pos).sqrMagnitude > 2500f ? pos : Vector3.Lerp(at, pos, 1f - Mathf.Exp(-8f * dt));
            facing = Mathf.LerpAngle(facing, yaw, 1f - Mathf.Exp(-9f * dt));
            float speed = attack == Leap ? 0f : Mathf.Clamp(Vector3.Dot(at - before, Quaternion.Euler(0f, facing, 0f) * Vector3.forward) / dt, 0f, 30f);
            turned = Mathf.DeltaAngle(faced, facing) / dt;
            for (int i = 0; i < Nape; i++) Show(Plates[i], health[i] > 0, i);
            Show('N', PlatesLeft > 0, Nape);
            for (int i = 0; i < had.Length; i++)         // something broke off: it flinches
            {
                bool now1 = health[i] > 0;
                if (had[i] && !now1 && i < Nape) { Sfx.Play("break", bone[Plates[i]].position, 1f, 16f, S.Pitch); if (act != Moves.Rise) { Do(Moves.Hurt); Speak("pain", 1f); } }
                had[i] = now1;
            }
            if (Rage && !wasRage && health[Nape] > 0) { Do(Moves.Roar); Speak("roar", 1f); }
            wasRage = Rage;

            var pm = PlayerManager.instance;
            if (pm == null || pm.centerEyeAnchor == null) return;
            Vector3 head = pm.centerEyeAnchor.transform.position;
            Pose(dt, speed, head);
            Sfx.Follow(voice, voiceName, Mouth());
            if (walk.Step > 0)                           // a foot comes down
            {
                Vector3 foot = bone[walk.Step == 1 ? '3' : '4'].TransformPoint(S.Foot);
                foot.y = at.y;
                Sfx.Play("step", foot, Mathf.Clamp01(0.45f + speed * 0.03f), 14f, S.Pitch * UnityEngine.Random.Range(0.9f, 1.08f));
                for (int i = 0; i < 3; i++) Puff(foot + UnityEngine.Random.insideUnitSphere * 1.6f, 2.2f, 0.6f);
            }
            int now = 0, most = 0;
            for (int i = 0; i < health.Length; i++) { now += health[i]; most += Most(i); }
            bool risen = act != Moves.Rise;
            if (bar.activeSelf != risen) bar.SetActive(risen);
            bar.transform.SetPositionAndRotation(at + Vector3.up * S.Top, Quaternion.LookRotation(at + Vector3.up * S.Top - head));
            if (!Beasts.Here) Left = now / (float)Mathf.Max(1, most);
            barFill.localScale = new Vector3(Mathf.Clamp(now / (float)Mathf.Max(1, most), 0.001f, 1f), 1f, 1f);
            Acting();
            Cut(pm);
            Attacking(head);
            // Its feet.
            if (walking && attack != Leap && head.y < at.y + 4.5f)
                foreach (char g in "34")
                {
                    Vector3 foot = bone[g].TransformPoint(S.Foot) - head;
                    foot.y = 0f;
                    if (foot.magnitude < S.FootWide) HurtMe();
                }
        }

        private static Vector3 Mouth() => bone.TryGetValue('h', out var h) && h != null ? h.TransformPoint(S.Mouth) : at + Vector3.up * S.Middle;

        /// <summary>A sound from its mouth. One at a time.</summary>
        private static void Speak(string what, float loud)
        {
            Sfx.Stop(voice, voiceName);
            voiceName = what;
            voice = Sfx.Play(what, Mouth(), loud, 24f, S.Pitch * UnityEngine.Random.Range(0.95f, 1.05f));
        }

        /// <summary>True once, as soon as its attack has come this far.</summary>
        private static bool Cue(int number, float when)
        {
            if (Since < when || (cues & 1 << number) != 0) return false;
            cues |= 1 << number;
            return true;
        }

        /// <summary>What you hear and see while it comes out of the ground or roars.</summary>
        private static void Acting()
        {
            if (act < 0) return;
            float since = Time.time - actAt;
            if (act == Moves.Rise)
            {
                if ((actCues & 1) == 0) { actCues |= 1; Sfx.Play("rumble", at, 1f, 30f, S.Pitch); }
                if (since < 1.7f && Time.time > nextFog)
                {
                    nextFog = Time.time + 0.05f;
                    Vector3 off = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * UnityEngine.Random.Range(1f, 6f);
                    Cloud(at + off, Vector3.up * 5f + off, 0.9f, 2f, 5f);
                    if (UnityEngine.Random.value < 0.4f) Shards(at + off, 2);
                }
                if (since > 1.6f && (actCues & 2) == 0) { actCues |= 2; Sfx.Play("break", at + Vector3.up * 5f, 1f, 22f, S.Pitch); Shards(at + Vector3.up * 6f, 16); }
                if (since > 2.3f && (actCues & 4) == 0) { actCues |= 4; Speak("roar", 1f); }
            }
            if (since > Moves.Length(act)) act = -1;
        }

        private static void Show(char g, bool want, int spot)
        {
            var o = bone[g].gameObject;
            if (o.activeSelf == want) return;
            o.SetActive(want);
            if (!want) Shards(o.transform.position, spot == Nape ? 14 : 9);
        }

        private static void Turn(char g, float x, float y, float z) => bone[g].localRotation = Quaternion.Euler(x, y, z);

        private static float nextLookAt;
        private static Vector3 lookAt;

        private static void Pose(float dt, float speed, Vector3 me)
        {
            if (Time.time > nextLookAt)                  // its head follows whoever is closest, or who it is after
            {
                nextLookAt = Time.time + 0.25f;
                lookAt = me;
                float near = (me - at).sqrMagnitude;
                foreach (var kv in Games.Places()) { float d = (kv.Value - at).sqrMagnitude; if (d < near && !Gym.Contains(kv.Value)) { near = d; lookAt = kv.Value; } }
            }
            Vector3 to = attack == Beam ? beamTo : attack >= 0 ? Where(attackOn, attackTo) : lookAt;
            Vector3 way = Quaternion.Inverse(Quaternion.Euler(0f, facing, 0f)) * (to - bone['h'].TransformPoint(S.Eyes));
            float lookY = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, lookX = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
            if (Mathf.Abs(lookY) > 115f) lookX = lookY = 0f;     // it can't look behind itself
            int move = attack >= 0 ? attack : act;
            float when = attack >= 0 ? Since : Time.time - actAt;
            float rough = act == Moves.Roar || act == Moves.Rise && when > 2.3f ? 1.2f : attack == Rain || attack == Burst && when < 1f || attack == Beam ? 0.8f : Rage ? 0.25f : 0f;
            Set(Moves.Work(walk, S.Legs, move, when, dt, Time.time, speed, turned, lookX, lookY, rough), Quaternion.Euler(0f, facing, 0f));
        }

        private static void Set(Moves.Pose p, Quaternion turn)
        {
            root.transform.SetPositionAndRotation(at + Vector3.down * p.Dip, turn);
            Turn('b', p.Body.x, p.Body.y, p.Body.z); Turn('h', p.Head.x, p.Head.y, p.Head.z);
            Turn('u', p.ArmR.x, p.ArmR.y, p.ArmR.z); Turn('v', p.ArmL.x, p.ArmL.y, p.ArmL.z); Turn('f', p.ElbowR, 0f, 0f); Turn('g', p.ElbowL, 0f, 0f);
            Turn('1', p.ThighR, 0f, 0f); Turn('2', p.ThighL, 0f, 0f); Turn('3', p.ShinR, 0f, 0f); Turn('4', p.ShinL, 0f, 0f);
        }

        /// <summary>Where it is in its jump.</summary>
        private static Vector3 Flying()
        {
            float k = Mathf.Clamp01((Since - 0.55f) / 1f);
            return Vector3.Lerp(attackFrom, attackTo, k) + Vector3.up * (4f * 17f * k * (1f - k));
        }

        /// <summary>Beaten: it reels, goes down on its knees and falls on its face.</summary>
        private static void Fall(float dt)
        {
            float since = Time.time - dying;
            if (root == null || since > 7f) { Remove(); return; }
            if (bar != null) { Object.Destroy(bar); bar = null; }
            if (beam != null) { Object.Destroy(beam); beam = null; }
            if ((cues & 1) == 0) { cues |= 1; Speak("death", 1f); Shards(Mouth(), 10); }
            if (since > 1.75f && (cues & 2) == 0) { cues |= 2; Sfx.Play("step", at, 1f, 24f, S.Pitch * 0.75f); for (int i = 0; i < 8; i++) Puff(at + UnityEngine.Random.insideUnitSphere * 4f, 4f, 0.9f); }
            if (since > 3.3f && (cues & 4) == 0)
            {
                cues |= 4;
                Sfx.Play("slam", at, 1f, 30f, S.Pitch * 0.85f);
                Sfx.Play("break", at, 0.9f, 20f, S.Pitch * 0.8f);
                Vector3 way = Quaternion.Euler(0f, facing, 0f) * Vector3.forward;
                for (int i = 0; i < 6; i++) { Shards(at + way * (i * S.Top / 6f) + Vector3.up * 1.5f, 6); Puff(at + way * (i * S.Top / 6f), 7f, 1.2f); }
            }
            Set(Moves.Work(walk, S.Legs, Moves.Die, since, dt, Time.time, 0f, 0f, 0f, 0f, since < 1f ? 1.5f : 0f), Quaternion.Euler(0f, facing, 0f));
            if (since > 4.4f)                            // it sinks away and falls apart
            {
                float k = Mathf.Clamp01((since - 4.4f) / 2.4f);
                root.transform.position += Vector3.down * (k * k * 6f);
                if (Time.time > nextFog) { nextFog = Time.time + 0.12f; Vector3 p = at + Quaternion.Euler(0f, facing, 0f) * Vector3.forward * UnityEngine.Random.Range(0f, S.Top); Puff(p + Vector3.up, 4f, 0.9f); if (UnityEngine.Random.value < 0.35f) Shards(p + Vector3.up, 2); }
            }
        }

        // ---- hurting it ----

        /// <summary>The weak spot nearest to here that can be hurt now, or -1.</summary>
        /// <summary>Where his own weak place is, and how far over his feet.</summary>
        internal static bool Nape_(out Vector3 at, out float high)
        {
            at = Vector3.zero; high = 0f;
            if (root == null || bone.Count == 0) return false;
            at = bone['K'].position; high = at.y - root.transform.position.y;
            return true;
        }
        private static int Spot(Vector3 p, float reach)
        {
            if (!Ice || bone.Count == 0 || act == Moves.Rise && Time.time - actAt < 1.7f) return -1;
            int best = -1;
            bool open = PlatesLeft == 0;
            for (int i = 0; i <= Nape; i++)
            {
                if (health[i] <= 0 || (i == Nape) != open) continue;
                float d = Vector3.Distance(p, bone[i == Nape ? 'K' : Plates[i]].position) - (i == Nape ? 1.7f : 2f);
                if (d < reach) { reach = d; best = i; }
            }
            return best;
        }

        private static void Hurt(int spot, int amount, bool blade = false)
        {
            Puff(bone[spot == Nape ? 'K' : Plates[spot]].position, 1.6f, 0.35f);
            if (!blade) Plugin.Show((spot == Nape ? "Core hit! " : S.Core) + amount);
            Sfx.Play("tink", bone[spot == Nape ? 'K' : Plates[spot]].position, 1f, 6f, S.Pitch * UnityEngine.Random.Range(0.9f, 1.15f));
            walk.ShakeSpeed += spot == Nape ? 130f : 70f;
            if (Games.Host) Damage(spot, amount, PhotonNetwork.LocalPlayer.ActorNumber); else Link.SendOwn("frosthit", spot, amount);
        }

        private static void Cut(PlayerManager pm)
        {
            for (int h = 0; h < 2; h++)
            {
                if (!Cuts.Edge(pm, h, out var edge)) continue;
                int spot = -1;
                foreach (var p in edge) if (spot < 0) spot = Spot(p, 0.45f);
                if (spot < 0 || !Cuts.In(Cuts.Who.Frost, h)) continue;
                int force = Cuts.Force(h);
                Cuts.Done(pm, h, force, spot == Nape ? Cuts.Weak : Cuts.Armour);
                Hurt(spot, force, true);
            }
        }

        /// <summary>Where a boomerang should bend to: the open weak spot closest to where I point.</summary>
        internal static bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found)
        {
            if (Rebels.Here) return Rebels.AimFor(start, dir, far, out found);
            if (Kit.Many > 0)                                    // of all of them the one that I point at best
            {
                found = Vector3.zero; float best = -1f;
                for (int i = 0; i < Kit.Kinds; i++)
                {
                    if (!Kit.Is(i) || !(i == 0 ? Ape.AimFor(start, dir, far, out var p) : i == 1 ? Eren.AimFor(start, dir, far, out p) : i == 2 ? Jaw.AimFor(start, dir, far, out p) : i == 3 ? Colossal.AimFor(start, dir, far, out p) : i == 4 ? Rod.AimFor(start, dir, far, out p) : i == 5 ? Ymir.AimFor(start, dir, far, out p) : Founder.AimFor(start, dir, far, out p))) continue;
                    float d = Vector3.Dot((p - start).normalized, dir);
                    if (d > best) { best = d; found = p; }
                }
                return best > -1f;
            }
            if (Beasts.Here && (Beasts.Aim(start, dir, far, out found) || !Ice)) return found != Vector3.zero;
            if (Mountain.Here) return Mountain.Aim(start, dir, far, out found);
            found = Vector3.zero;
            if (!Ice || bone.Count == 0) return false;
            bool open = PlatesLeft == 0, any = false;
            float least = 0.8f;
            for (int i = 0; i <= Nape; i++)
            {
                if (health[i] <= 0 || (i == Nape) != open) continue;
                Vector3 p = bone[i == Nape ? 'K' : Plates[i]].position, way = p - start;
                if (way.magnitude > far || Vector3.Dot(way.normalized, dir) < least) continue;
                least = Vector3.Dot(way.normalized, dir);
                found = p;
                any = true;
            }
            return any;
        }

        /// <summary>My boomerang or thunder spear came by here.</summary>
        private const float SpearReach = 4f;
        /// <summary>A thunder spear went off here: it hurts what can be hurt there just now, the nape from a bit further.</summary>
        internal static void Speared(Vector3 p, int amount)
        {
            Creeps.Thrown(p, 2.5f, amount);
            Kit.SpearNow = true; Kit.SpearHit = false;       // what it hurts shows the game's number, like a cut of that strength
            try
            {
                if (Rebels.Here || Kit.Many == 0) { Thrown(p, Rebels.Here ? 5f : 3.5f, amount); return; }
                Ape.Speared(p, amount); Eren.Speared(p, amount); Jaw.Speared(p, amount); Colossal.Speared(p, amount); Rod.Speared(p, amount); Ymir.Speared(p, amount); Founder.Speared(p, amount);
                if (!Kit.SpearHit) Thrown(p, SpearReach, amount);      // not at a nape: then at whatever of him can be hurt just now
            }
            finally { Kit.SpearNow = false; }
        }

        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (Rebels.Here) { Rebels.Thrown(p, reach, amount); return; }
            if (Kit.Many > 0) { if (Ape.Here) Ape.Thrown(p, reach, amount); if (Eren.Here) Eren.Thrown(p, reach, amount); if (Jaw.Here) Jaw.Thrown(p, reach, amount); if (Colossal.Here) Colossal.Thrown(p, reach, amount); if (Rod.Here) Rod.Thrown(p, reach, amount); if (Ymir.Here) Ymir.Thrown(p, reach, amount); if (Founder.Here) Founder.Thrown(p, reach, amount); return; }
            if (Beasts.Here) { Beasts.Thrown(p, reach, amount); if (!Ice) return; }
            if (Mountain.Here) { Mountain.Thrown(p, reach, amount); return; }
            if (!Ice || Time.time < nextThrown) return;
            int spot = Spot(p, reach);
            if (spot < 0) return;
            nextThrown = Time.time + 0.4f;
            Hurt(spot, amount);
        }

        // ---- its attacks ----

        private sealed class Spike { internal Vector3 At; internal float From; internal GameObject Go; internal bool Done; }
        private sealed class Shot { internal Vector3 From, To; internal float Start, Takes; internal GameObject Go; }
        private sealed class Bit { internal GameObject Go; internal Vector3 Way; internal float Born, Ends, Size, Grow; internal bool Falls; }
        private static readonly List<Spike> spikes = new List<Spike>();
        private static readonly List<Shot> shots = new List<Shot>();
        private static readonly List<Bit> puffs = new List<Bit>();
        private sealed class Drop { internal Vector3 At; internal float From; internal GameObject Go, Mark; }
        private sealed class Wave { internal Vector3 At; internal float From; }
        private static readonly List<Drop> drops = new List<Drop>();
        private static readonly List<Wave> waves = new List<Wave>();
        private const float WaveSpeed = 27f, WaveTime = 1.15f;
        private static float nextFog, nextDrop, nextBump;

        private static void Begin(int what, Vector3 to, int who)
        {
            attackFrom = at;
            attackOn = who;
            beamTo = to;
            rate = Rage ? 1.75f : 1.35f;
            attack = what;
            attackAt = Time.time;
            attackTo = to;
            released = false;
            cues = 0;
            act = -1;
        }

        private static void Attacking(Vector3 head)
        {
            if (attack < 0) return;
            float since = Since;
            if (attack == Stomp)
            {
                if (Cue(0, 0.25f)) Speak("growl", 0.9f);
                if (!released && since > 1.05f)
                {
                    released = true;
                    Sfx.Play("slam", at, 1f, 22f, S.Pitch);
                    Sfx.Play("spikes", attackTo, 0.9f, 14f, S.Pitch);
                    Vector3 way = attackTo - at;
                    way.y = 0f;
                    way = way.sqrMagnitude > 1f ? way.normalized : root.transform.forward;
                    for (int line = -2; line <= 2; line++)               // three lines at once, five when it is furious
                    {
                        if (!Rage && Mathf.Abs(line) == 2) continue;
                        Vector3 side = Quaternion.Euler(0f, line * 17f, 0f) * way;
                        for (int i = 0; i < 12; i++) spikes.Add(new Spike { At = at + side * (4f + 4.6f * i) + UnityEngine.Random.insideUnitSphere * 0.7f, From = Time.time + 0.055f * i });
                    }
                    for (int i = 0; i < 6; i++) Puff(at + way * 2f + UnityEngine.Random.insideUnitSphere * 3f, 3f, 0.8f);
                }
                if (since > 1.9f) attack = -1;
            }
            else if (attack == Snowball)
            {
                if (Cue(0, 0.92f)) Sfx.Play("throw", bone['f'].position, 1f, 18f, S.Pitch);
                if (!released && since > 1.12f)
                {
                    released = true;
                    Vector3 from = bone['f'].TransformPoint(S.Hand);
                    Vector3 to = Where(attackOn, attackTo) - Vector3.up, across = Vector3.Cross(Vector3.up, to - from).normalized;
                    float takes = Mathf.Clamp(Vector3.Distance(from, to) / 48f, 0.55f, 1.8f);
                    int more = Rage ? 2 : 1;                     // three, or five
                    for (int i = -more; i <= more; i++) shots.Add(new Shot { From = from, To = to + across * (i * 7f), Start = Time.time + 0.08f * Mathf.Abs(i), Takes = takes });
                }
                if (since > 2f) attack = -1;
            }
            else if (attack == Leap)
            {
                if (Cue(0, 0.05f)) Speak("growl", 1f);
                if (Cue(1, 0.5f)) { Sfx.Play("launch", at, 1f, 22f, S.Pitch); for (int i = 0; i < 6; i++) Puff(attackFrom + UnityEngine.Random.insideUnitSphere * 3f, 4f, 0.8f); }
                if (!released && since > 1.55f)
                {
                    released = true;
                    waves.Add(new Wave { At = attackTo, From = Time.time });
                    Sfx.Play("slam", attackTo, 1f, 30f, S.Pitch);
                    Ruins.Smash(attackTo + Vector3.up * 2f, 10f, 5);
                    for (int i = 0; i < 26; i++) Cloud(attackTo + Vector3.up, Quaternion.Euler(0f, i * 13.8f, 0f) * Vector3.forward * WaveSpeed, WaveTime, 2f, 5f);
                    if (Rage) for (int i = 0; i < 10; i++) spikes.Add(new Spike { At = attackTo + Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward * 9f, From = Time.time + 0.25f });
                }
                if (since > Length[Leap]) attack = -1;
            }
            else if (attack == Rain)
            {
                if (Cue(0, 0.45f)) Speak("roar", 1f);
                if (since > 0.6f && since < 3.1f && Time.time > nextDrop)
                {
                    nextDrop = Time.time + (Rage ? 0.09f : 0.14f);
                    // Around me, and now and then right where I am. The others see their own around them.
                    Vector2 off = UnityEngine.Random.value < 0.3f ? Vector2.zero : UnityEngine.Random.insideUnitCircle * 13f;
                    Vector3 p = new Vector3(head.x + off.x, 0f, head.z + off.y);
                    p.y = Ground(new Vector3(p.x, 0f, p.z), at.y);
                    drops.Add(new Drop { At = p, From = Time.time + 0.75f });
                }
                if (since > Length[Rain]) attack = -1;
            }
            else if (attack == Beam)
            {
                Vector3 eyes = bone['h'].TransformPoint(S.Eyes);
                if (Cue(0, 0.02f)) Speak("charge", 0.9f);
                if (Cue(1, 0.9f)) Speak("beam", 0.9f);
                beamTo = Vector3.MoveTowards(beamTo, Where(attackOn, beamTo) - Vector3.up * 0.4f, (Rage ? 19f : 14f) * Time.deltaTime);
                bool hot = since > 0.9f && since < 3.7f;
                Vector3 way = (beamTo - eyes).normalized, end = eyes + way * 140f;
                Ray(eyes, end, since < 0.9f ? 0.06f : hot ? 0.55f : 0f);
                if (hot)
                {
                    if (Time.time > nextFog) { nextFog = Time.time + 0.07f; Puff(beamTo, 2.5f, 0.4f); }
                    if (Line(eyes, end, head) < 1.25f) HurtMe();
                }
                if (since > 3.7f && voiceName == "beam") Sfx.Stop(voice, voiceName);
                if (since > Length[Beam]) { Ray(eyes, end, 0f); attack = -1; }
            }
            else if (attack == Swipe)
            {
                if (Cue(0, 0.1f)) Speak("growl", 0.8f);
                if (Cue(1, 0.45f)) Sfx.Play("throw", bone['f'].position, 1f, 20f, S.Pitch * 0.75f);
                if (since > 0.55f && since < 0.95f)
                {
                    Vector3 shoulder = bone['u'].position, hand = bone['f'].TransformPoint(S.Hand);
                    if (Time.time > nextFog) { nextFog = Time.time + 0.03f; Puff(hand, 3.5f, 0.35f); }
                    // Its arm, and the wind and ice it throws ahead of it.
                    if (Line(shoulder, hand + (hand - shoulder).normalized * 5f, head) < 3.2f) HurtMe();
                }
                if (since > Length[Swipe]) attack = -1;
            }
            else if (attack == Burst)
            {
                Vector3 middle = at + Vector3.up * S.Middle;
                if (Cue(0, 0.05f)) Speak("charge", 1f);
                if (Cue(1, 1f)) Sfx.Play("burst", middle, 1f, 28f, S.Pitch);
                if (since < 1f && Time.time > nextFog)           // you see it coming: the cold is sucked in
                {
                    nextFog = Time.time + 0.04f;
                    Vector3 off = UnityEngine.Random.onUnitSphere * 15f;
                    Cloud(middle + off, -off * 2f, 0.45f, 2f, 0.3f);
                }
                if (!released && since > 1.02f)
                {
                    released = true;
                    for (int i = 0; i < 34; i++) Cloud(middle, UnityEngine.Random.onUnitSphere * 32f, 0.5f, 3f, 6f);
                    if (Vector3.Distance(head, middle) < 16f) HurtMe();
                }
                if (since > Length[Burst]) attack = -1;
            }
            else
            {
                if (Cue(0, 0.1f)) Speak("growl", 0.8f);
                if (Cue(1, 1f)) Speak("breath", 1f);
                if (since > 1f && since < 4f)
                {
                    Vector3 mouth = Mouth(), way = attackTo - mouth;
                    // It can only blow forward, and a little to the sides.
                    way = Vector3.RotateTowards(root.transform.forward, way.normalized, 50f * Mathf.Deg2Rad, 0f);
                    if (Time.time > nextFog) { nextFog = Time.time + 0.05f; Fog(mouth, (way + UnityEngine.Random.insideUnitSphere * 0.28f) * 22f); }
                    Vector3 me = head - mouth;
                    if (me.magnitude < 36f && Vector3.Angle(way, me) < 24f)
                    {
                        if (Time.time > slowUntil) Plugin.Show("So cold! You are slow");
                        slowUntil = Time.time + 2.5f;
                    }
                }
                if (since > 4.4f) attack = -1;
            }
        }

        // ---- for the Mountain Titan ----

        /// <summary>From now on what flies around is stone, earth and roots.</summary>
        internal static void AsMountain() => kind = 1;
        internal static void Root(Vector3 where, float after) => spikes.Add(new Spike { At = where, From = Time.time + after });
        internal static void Boulder(Vector3 where, float after) => drops.Add(new Drop { At = where, From = Time.time + after });
        /// <summary>A ring that runs out over the ground: be in the air.</summary>
        internal static void Ring(Vector3 where)
        {
            waves.Add(new Wave { At = where, From = Time.time });
            Air.Dust(where, 15f);
            for (int i = 0; i < 26; i++) Cloud(where + Vector3.up, Quaternion.Euler(0f, i * 13.8f, 0f) * Vector3.forward * WaveSpeed, WaveTime, 2f, 5f);
        }

        internal static void HurtMe()
        {
            var pm = PlayerManager.instance;
            if (Time.time < safeUntil || StaticVariables.killed || StaticVariables.grabbed || pm == null || Gym.Inside || !Here) return;
            safeUntil = Time.time + 8f;
            Plugin.Show(S.Got);
            Records.ByBoss();
            if (pm.loadCurrentScene != null) pm.loadCurrentScene.ResetPlayer();
        }

        /// <summary>Where that player's head is now.</summary>
        private static Vector3 Where(int actor, Vector3 otherwise)
        {
            var pm = PlayerManager.instance;
            if (actor == PhotonNetwork.LocalPlayer.ActorNumber && pm != null && pm.centerEyeAnchor != null) return pm.centerEyeAnchor.transform.position;
            if (Time.time > nextFind || foundFor != actor) { foundFor = actor; nextFind = Time.time + 0.5f; found = null; foreach (var na in Lists.Of<NetworkAssign>(1f)) if (na.photonView != null && na.photonView.OwnerActorNr == actor) found = na; }
            return found != null && Link.Head(found, out var head) ? head : otherwise;
        }

        private static NetworkAssign found;
        private static float nextFind;
        private static int foundFor = -1;

        /// <summary>How far a point is from a line.</summary>
        internal static float Line(Vector3 from, Vector3 to, Vector3 p)
        {
            Vector3 way = to - from;
            float k = Mathf.Clamp01(Vector3.Dot(p - from, way) / Mathf.Max(0.01f, way.sqrMagnitude));
            Vector3 body = p + Vector3.down * 0.5f;              // the chest counts too
            return Mathf.Min(Vector3.Distance(from + way * k, p), Vector3.Distance(from + way * k, body));
        }

        private static GameObject beam;
        private static readonly Material[] glows = new Material[2];
        private static Material Glow() => Plain(glows, S.Glow);

        /// <summary>One see-through material for each boss.</summary>
        private static Material Plain(Material[] list, Color c)
        {
            if (list[kind] == null) list[kind] = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default")) { color = c, hideFlags = HideFlags.HideAndDontSave };
            return list[kind];
        }

        private static void Ray(Vector3 from, Vector3 to, float wide)
        {
            if (beam == null)
            {
                if (wide <= 0f) return;
                beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(beam.GetComponent<Collider>());
                beam.name = "DoggoLeveling_FrostBeam";
                beam.GetComponent<Renderer>().sharedMaterial = Glow();
            }
            if (beam.activeSelf != wide > 0f) beam.SetActive(wide > 0f);
            if (wide <= 0f) return;
            beam.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.FromToRotation(Vector3.up, to - from));
            beam.transform.localScale = new Vector3(wide * 2f, (to - from).magnitude * 0.5f, wide * 2f);
        }

        // ---- ice, snow and fog ----

        internal static GameObject Thing(Pet p)
        {
            var mat = Pets.Paint(p);
            if (mat == null) return null;
            var g = new GameObject("DoggoLeveling_" + p.Id);
            g.AddComponent<MeshFilter>().sharedMesh = Pets.Shape(p, 'b');
            var look = g.AddComponent<MeshRenderer>();
            look.sharedMaterial = mat;
            Detail.Dress(look);
            return g;
        }

        private static void Fog(Vector3 from, Vector3 way) => Cloud(from, way, 1.5f, 1f, 6f);
        internal static void Puff(Vector3 where, float size, float time) => Cloud(where, Vector3.zero, time, size * 0.5f, size);

        internal static void Cloud(Vector3 where, Vector3 way, float time, float size, float grow)
        {
            float big = Mathf.Max(size, grow);
            if (kind == 1) Air.Wave(where, way, time, big * 0.8f);      // the Mountain Titan: earth and stones
            else Air.Smoke(where, way, big * 1.2f, time * 1.4f, new Color32(0xD2, 0xE6, 0xF3, 0x98));      // cold white mist
        }

        internal static void Shards(Vector3 where, int count)
        {
            var mat = Gym.Paint(S.Bits);
            if (mat == null) return;
            for (int i = 0; i < count && puffs.Count < 230; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.GetComponent<Renderer>().sharedMaterial = mat;
                float size = UnityEngine.Random.Range(0.3f, 0.9f);
                g.transform.SetPositionAndRotation(where + UnityEngine.Random.insideUnitSphere, UnityEngine.Random.rotation);
                g.transform.localScale = Vector3.one * size;
                puffs.Add(new Bit { Go = g, Way = UnityEngine.Random.insideUnitSphere * 9f + Vector3.up * 5f, Born = Time.time, Ends = Time.time + 2f, Size = size, Grow = 0.02f, Falls = true });
            }
            Puff(where, 4f, 0.7f);
        }

        private static void Effects(float dt)
        {
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var b = puffs[i];
                if (b.Go == null || Time.time > b.Ends) { if (b.Go != null) Object.Destroy(b.Go); puffs.RemoveAt(i); continue; }
                if (b.Falls) { b.Way += Vector3.down * (14f * dt); b.Go.transform.Rotate(200f * dt, 130f * dt, 0f); }
                b.Go.transform.position += b.Way * dt;
                b.Go.transform.localScale = Vector3.one * Mathf.Lerp(b.Size, b.Grow, (Time.time - b.Born) / Mathf.Max(0.01f, b.Ends - b.Born));
            }
            if (spikes.Count == 0 && shots.Count == 0 && drops.Count == 0 && waves.Count == 0) return;
            var pm = PlayerManager.instance;
            bool here = pm != null && pm.centerEyeAnchor != null;
            Vector3 head = here ? pm.centerEyeAnchor.transform.position : Vector3.zero;
            for (int i = spikes.Count - 1; i >= 0; i--)
            {
                var s = spikes[i];
                float since = Time.time - s.From;
                if (since < 0f) continue;
                if (!s.Done)
                {
                    s.Done = true;
                    s.At.y = Ground(s.At, s.At.y);
                    s.Go = Thing(S.Spike);
                    if (s.Go != null) s.Go.transform.SetPositionAndRotation(s.At, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                    Puff(s.At, 3f, 0.5f);
                    Vector2 off = new Vector2(head.x - s.At.x, head.z - s.At.z);
                    if (here && off.magnitude < 2.4f && head.y > s.At.y - 1f && head.y < s.At.y + 5.5f) HurtMe();
                }
                if (since > 2.6f || s.Go == null) { if (s.Go != null) Object.Destroy(s.Go); spikes.RemoveAt(i); continue; }
                s.Go.transform.localScale = new Vector3(1f, Mathf.Max(0.02f, since < 0.15f ? since / 0.15f : Mathf.Clamp01((2.6f - since) / 0.5f)), 1f);
            }
            for (int i = drops.Count - 1; i >= 0; i--)       // icicles: first the mark on the floor, then they come down
            {
                var s = drops[i];
                float left = s.From - Time.time;
                if (s.Mark == null && s.Go == null)
                {
                    s.Mark = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.DestroyImmediate(s.Mark.GetComponent<Collider>());
                    s.Mark.GetComponent<Renderer>().sharedMaterial = Glow();
                    s.Mark.transform.position = s.At + Vector3.up * 0.06f;
                    s.Mark.transform.localScale = new Vector3(S.Wide * 2.1f, 0.02f, S.Wide * 2.1f);
                    s.Go = Thing(S.Falling);
                }
                Vector3 p = s.At + Vector3.up * Mathf.Max(0f, left) * 65f;
                if (s.Go != null) s.Go.transform.SetPositionAndRotation(p + Vector3.up * 2.4f, Quaternion.Euler(180f, 0f, 0f));
                // It can hit you on its way down as well.
                if (here && new Vector2(head.x - s.At.x, head.z - s.At.z).magnitude < S.Wide && Mathf.Abs(head.y - p.y) < S.Wide + 0.5f) { HurtMe(); left = 0f; }
                if (left > 0f) continue;
                Puff(p, 3f, 0.45f);
                if (kind == 1) { Sfx.Play("step", p, 0.7f, 9f, UnityEngine.Random.Range(0.9f, 1.25f)); Shards(p, 2); }
                else Sfx.Play("tink", p, 0.8f, 5f, UnityEngine.Random.Range(0.85f, 1.2f));
                if (s.Go != null) Object.Destroy(s.Go);
                if (s.Mark != null) Object.Destroy(s.Mark);
                drops.RemoveAt(i);
            }
            for (int i = waves.Count - 1; i >= 0; i--)       // the ring after its jump: be off the ground
            {
                float r = (Time.time - waves[i].From) * WaveSpeed;
                Vector3 off = head - waves[i].At;
                float up = off.y;
                off.y = 0f;
                if (here && Mathf.Abs(off.magnitude - r) < 1.6f && up < 3.4f && up > -3f) HurtMe();
                if (r > WaveSpeed * WaveTime) waves.RemoveAt(i);
            }
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                if (Time.time < s.Start) continue;
                if (s.Go == null) s.Go = Thing(S.Ball);
                float k = (Time.time - s.Start) / s.Takes;
                if (s.Go == null) { shots.RemoveAt(i); continue; }
                Vector3 p = Vector3.Lerp(s.From, s.To, k) + Vector3.up * (4f * 5f * k * (1f - k));
                s.Go.transform.position = p;
                bool touch = here && Vector3.Distance(p, head) < 3f;
                if (k < 1f && !touch) continue;
                if (here && Vector3.Distance(p, head) < 5f) HurtMe();
                Sfx.Play("burst", p, 0.8f, 12f, S.Pitch * UnityEngine.Random.Range(1.05f, 1.3f));
                for (int j = 0; j < 7; j++) Cloud(p + UnityEngine.Random.insideUnitSphere * 2f, UnityEngine.Random.insideUnitSphere * 5f, 0.9f, 1.5f, 5f);
                Object.Destroy(s.Go);
                shots.RemoveAt(i);
            }
        }

        // ---- messages ----

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            switch (what)
            {
                case "frost":
                    if (!from.IsMasterClient || Time.time < quiet || d.Length < 6 || !(d[1] is Vector3 p) || !(d[2] is float turn) || !(d[3] is bool walks) || !(d[4] is int[] left) || !(d[5] is float strong)
                        || left.Length != health.Length || !(p.sqrMagnitude < 4e8f)) return true;
                    bool first = !on;
                    kind = 0;
                    if (first) Arrive(p, turn, d.Length > 7 && d[7] is float age ? Mathf.Max(0f, age) : 99f);
                    on = true;
                    heard = Time.time;
                    pos = p;
                    yaw = turn;
                    walking = walks;
                    strength = Mathf.Clamp(strong, 0.5f, 20f);
                    for (int i = 0; i < left.Length; i++) health[i] = left[i];
                    if (first) { wasRage = Rage; for (int i = 0; i < had.Length; i++) had[i] = health[i] > 0; }
                    return true;
                case "frostatk":
                    if (from.IsMasterClient && on && root != null && d.Length > 2 && d[1] is int what1 && d[2] is Vector3 to) Begin(Mathf.Clamp(what1, 0, Length.Length - 1), to, d.Length > 3 && d[3] is int who ? who : -1);
                    return true;
                case "frosthit":
                    if (Games.Host && d.Length > 2 && d[1] is int spot && d[2] is int amount && Link.Few(from, "frosthit", 4, 0.4f)) Damage(spot, amount, from.ActorNumber);
                    return true;
                case "frostdead":
                    if (from.IsMasterClient && on) Die();
                    return true;
                case "frostgone":
                    if (from.IsMasterClient) Remove();
                    return true;
                case "wrec2":
                    WorldTimes.Message(from, d);
                    return true;
                case "bosstime":
                    if (from.IsMasterClient && d.Length > 1 && d[1] is int yes) Records.Heard(yes, d.Length > 2 && d[2] is int whose ? whose : -1);
                    return true;
                case "bossclock":
                    if (from.IsMasterClient && d.Length > 2 && d[1] is int which && d[2] is int rest) Records.HeardTime(which, rest, d.Length > 3 && d[3] is int since_ ? since_ : -1, d.Length > 4 && d[4] is int why_ ? why_ : -1);
                    return true;
                case "bossover":
                    if (from.IsMasterClient && d.Length > 1 && d[1] is int gone) Records.HeardOver(gone);
                    return true;
                case "bossdeath":
                    if (Games.Host && Link.Ready(from, "bossdeath", 4f)) Records.HeardDeath(from.NickName, d.Length > 1 && d[1] is int killer ? killer : -1);
                    return true;
                case "rushwin":
                    if (from.IsMasterClient && d.Length > 1 && d[1] is int seconds && Link.Ready(from, "rushwin", 30f)) RushOver(seconds);
                    return true;
                case "frostwin":
                    if (from.IsMasterClient && Link.Ready(from, "frostwin", 4f)) { Progress.WonFrost(styles[0].Short, styles[0].Name); }
                    return true;
            }
            return false;
        }
    }
}
