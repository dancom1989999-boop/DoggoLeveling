// A gym with a basketball court, high above the map where no titan comes. The host puts it there, everyone with
// DoggoLeveling sees the same one and can go there and back. What it looks like is in art/gym.txt.
// Balls: hold a grip button near one to take it, let go to throw. Whoever had a ball last works out where it flies and
// tells the others. The host keeps the score.
using System;
using System.Collections.Generic;
using System.Globalization;
using AoQShared;
using BepInEx.Configuration;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;
using Raw = OVRInput.RawButton;

namespace DoggoLeveling
{
    internal static class Gym
    {
        internal const string PlaceKey = "dgGym", KindKey = "dgArena";
        private const float High = 150f, HoopX = 16.625f, HoopY = 3.05f, HoopWide = 0.27f, ThreeFrom = 8.8f, BallSize = 0.13f, Reach = 2.2f;
        private const int Balls = 5;

        internal static ConfigEntry<int> Points;
        internal static ConfigEntry<float> Power;
        internal static ConfigEntry<bool> Aim;

        private sealed class Ball
        {
            internal GameObject Go;
            internal Rigidbody Body;
            internal int Owner, Stamp;                   // who works it out; the stamp goes up each time someone takes it
            internal bool Held, HeldByMe;
            internal int Hand;                           // 0 left, 1 right
            internal Vector3 At, Speed, Before, ThrownAt;       // in the gym's own space
            internal float Heard, NextSend, NextScore;
            internal bool Live;                          // thrown, and it has not touched anything yet
            internal Vector3 Seen;
        }

        /// <summary>"gym", "paint", "flags", "colosseum", "fort" or "dungeon". The file with what it looks like has the same name.</summary>
        internal static string Kind { get; private set; } = "gym";
        internal static readonly string[] Kinds = { "gym", "paint", "flags", "colosseum", "fort", "dungeon", "zombies", "castle", "hall", "parkour", "lobby", "village" };
        private static readonly string[] KindNames = { "gym", "paintball map", "flag arena", "colosseum", "paintball fort", "dungeon", "graveyard", "castle", "sports hall", "parkour", "lobby", "prop hunt village" };
        private static string offlineKind = "gym";
        /// <summary>One of the two paintball maps.</summary>
        internal static bool Paints => Kind == "paint" || Kind == "fort" || Kind == "village";
        private static bool Flagged => Kind == "flags";
        private static bool Round => Kind == "colosseum";
        private static bool Rooms => Kind == "dungeon";
        /// <summary>Where Dungeon.cs runs the monsters.</summary>
        internal static bool Fights => Kind == "dungeon" || Kind == "zombies" || Kind == "castle";
        private static bool HasRooms => Fights || Kind == "hall";
        /// <summary>Which version of it stands here: the room of the dungeon, open doors, the sport.</summary>
        internal static int BuiltRoom => builtRoom;
        /// <summary>Which version it is about to be.</summary>
        internal static int NextRoom => WantedRoom();
        /// <summary>A place that a game needs to know: a checkpoint, a target, a stand.</summary>
        internal struct Mark { internal int Kind, N; internal Vector3 At; }
        internal static readonly List<Mark> Marks = new List<Mark>();
        private static int offRoom = 1;
        /// <summary>Host: another version of it.</summary>
        internal static void PutRoom(int n) { offRoom = n; if (PhotonNetwork.InRoom) PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { Dungeon.RoomKey, n } }); }
        private static float HalfX => Fights ? 24f : Kind == "hall" ? 32f : Kind == "parkour" ? 44f : Kind == "lobby" ? 28f : Kind == "village" ? 75f : Paints ? 40f : Flagged ? 38f : Round ? 30f : Rooms ? 24f : 32f;
        private static float HalfZ => Fights ? 24f : Kind == "hall" ? 21f : Kind == "parkour" ? 26f : Kind == "lobby" ? 22f : Kind == "village" ? 55f : Paints ? 26f : Flagged || Rooms ? 24f : Round ? 30f : 21f;
        private static float Tall => Fights ? 11f : Kind == "hall" ? 12f : Kind == "parkour" ? 14f : Kind == "lobby" ? 9f : Kind == "village" ? 18f : Rooms ? 11f : Paints || Flagged ? 14f : 16f;
        internal static string NameOf(string kind) { int i = Array.IndexOf(Kinds, kind); return KindNames[i < 0 ? 0 : i]; }
        /// <summary>The dungeon: the round things in this room that monsters walk around. x, y = where, z = how wide.</summary>
        internal static readonly List<Vector3> Obstacles = new List<Vector3>();
        private static int builtRoom = 1;
        private static int WantedRoom() => PhotonNetwork.InRoom && Link.Room(Dungeon.RoomKey) is int n && n >= 0 ? n : PhotonNetwork.InRoom ? 1 : offRoom;
        /// <summary>Me, to this place in it, as soon as I can.</summary>
        internal static void GoTo(Vector3 local) { spot = local; goBy = Time.time + 8f; }
        internal static Vector3 Place => place;
        internal static Transform Root => root != null ? root.transform : null;
        /// <summary>Part of the building, not a ball or a player.</summary>
        internal static bool Part(Collider c) => c != null && root != null && c.attachedRigidbody == null && c.transform.IsChildOf(root.transform);

        private static readonly List<Ball> balls = new List<Ball>();
        private static readonly Dictionary<string, List<GameObject>> named = new Dictionary<string, List<GameObject>>();
        private static readonly Dictionary<string, Material> paint = new Dictionary<string, Material>();
        private static readonly bool[] was = new bool[2];
        private static readonly Vector3[] handAt = new Vector3[2], handSpeed = new Vector3[2];
        private static GameObject root;
        private static Vector3 place;
        private static Vector3? offline, back;           // where it is without a server; where I was before I went in
        private static GrapplingHook hooks;
        private static bool hooksOff;
        /// <summary>Tells when a flying ball touches the floor, a wall or a hoop.</summary>
        private sealed class Touch : MonoBehaviour
        {
            internal Ball Ball;
            private void OnCollisionEnter(Collision c) { if (Ball != null && c.rigidbody == null && root != null && c.transform.IsChildOf(root.transform)) Ball.Live = false; }
        }

        private static Vector3? spot;                    // where in the gym I go next
        private static readonly GameObject[] flags = new GameObject[2];
        private static readonly Vector3[] flagAt = new Vector3[2];
        private static float flagsEnd;
        private static float goBy, nextScoreSend;
        private static int red, blue;

        internal static void Init()
        {
            var c = Plugin.Cfg;
            Points = c.Bind("Gym", "PointsToWin", 21, new ConfigDescription("Basketball: points to win.", new AcceptableValueRange<int>(2, 99)));
            Power = c.Bind("Gym", "ThrowPower", 1.8f, new ConfigDescription("How much faster the ball flies than your hand.", new AcceptableValueRange<float>(1f, 3.5f)));
            Aim = c.Bind("Gym", "AimHelp", true, "Good throws at a hoop are nudged a little towards it.");
        }

        // ---- the menu ----

        internal static bool Here => root != null;
        private static bool Boss => !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;

        internal static string Status() => !Here ? "Nothing is open yet." : $"The {NameOf(Kind)} is open." + (Fights || Kind == "parkour" || Kind == "lobby" ? "" : $" Red {red} - Blue {blue}") + (Inside ? "" : ". Go in to play!");

        /// <summary>The host has opened a place, whether it stands already or not.</summary>
        internal static bool Asked => Wanted() != null;

        internal static void Open(string kind = "gym")
        {
            var pm = PlayerManager.instance;
            if (!Boss) { Plugin.Say(Games.Not("open the gym"), true); return; }
            if (pm == null || pm.player == null) { Plugin.Say("Go into a level first", true); return; }
            if (Wanted() == null || WantedKind() != kind)
            {
                if (kind == "dungeon") PutRoom(1); else if (kind == "zombies" || kind == "castle") PutRoom(0); else if (kind == "hall") PutRoom(offRoom >= 1 && offRoom <= 3 ? offRoom : 1);      // the sport that was asked for a moment ago: the room itself does not know it yet
                Vector3 p = Inside ? place : pm.player.transform.position + Vector3.up * High;
                if (!Inside && DeepCaves.Here) p.y = 300f;       // above the highest cave, and below where the game takes you back
                if (PhotonNetwork.InRoom) PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { PlaceKey, p }, { KindKey, kind } }); else { offline = p; offlineKind = kind; }
                red = blue = 0;
                if (PhotonNetwork.InRoom) Link.Announce(kind == "paint" || kind == "fort" ? $"The {NameOf(kind)} is open! Menu: Play, Go in" : kind == "flags" ? "The flag arena is open! Menu: Play, Go in"
                    : kind == "colosseum" ? "The colosseum is open! Menu: Play, Go in" : kind == "dungeon" ? "The dungeon is open! Menu: Play, Go in" : Array.IndexOf(Kinds, kind) > 5 ? $"The {NameOf(kind)} is open! Menu: Play, Go in" : "The gym is open! Menu: Play, Go in");
            }
            goBy = Time.time + 8f;                       // as soon as it is built
        }

        internal static void Close()
        {
            if (!Boss) { Plugin.Say(Games.Not("close the gym"), true); return; }
            if (PhotonNetwork.InRoom) PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { PlaceKey, null }, { KindKey, null } });
            offline = null;
        }

        internal static void BringAll()
        {
            if (!Boss || !Here) return;
            goBy = Time.time + 8f;
            Link.SendOwn("gymgo");
        }

        // ---- for the games ----

        internal static bool Contains(Vector3 at)
        {
            Vector3 p = at - place;
            return root != null && Mathf.Abs(p.x) < HalfX + 0.5f && Mathf.Abs(p.z) < HalfZ + 0.5f && p.y > -1f && p.y < Tall + 0.5f;
        }

        /// <summary>Red (0) is at the end with the red hoop, blue (1) at the other.</summary>
        internal static Vector3 Base(int side) => place + (Flagged ? new Vector3(side == 0 ? 31f : -31f, 1.12f, 0f) : new Vector3(side == 0 ? 26f : -26f, 1.3f, 0f));

        internal static void Score(int r, int b)
        {
            red = r;
            blue = b;
            ShowScore();
            Link.SendOwn("gymscore", red, blue, "");
        }

        /// <summary>Host: everyone to their own half, also who is not in the gym yet.</summary>
        internal static void Spots(Dictionary<int, int> team)
        {
            var n = new int[2];
            foreach (var kv in team)
            {
                int side = kv.Value == 0 ? 0 : 1, k = n[side]++;
                var at = Spot(side, k);
                if (kv.Key == Me) { spot = at; goBy = Time.time + 8f; }
                else Link.SendOwnTo(kv.Key, "gymspot", at);
            }
        }

        /// <summary>Host: one player who comes later.</summary>
        internal static void SpotFor(int actor, int side, int k)
        {
            var at = Spot(side == 0 ? 0 : 1, k);
            if (actor == Me) { spot = at; goBy = Time.time + 8f; } else Link.SendOwnTo(actor, "gymspot", at);
        }

        internal static Vector3 Spot(int side, int k)
        {
            float s = side == 0 ? 1f : -1f, z = k % 5 - 2, back = k / 5 % 2;
            if (Kind == "hall") return builtRoom == 3 ? new Vector3(-15f - back * 1.5f, 0f, z * 1.3f) : builtRoom == 2 ? new Vector3(s * (4f + back * 2.5f), 0f, z * 1.6f) : new Vector3(s * (10f + back * 4f), 0f, z * 3.4f);
            if (Kind == "parkour") return new Vector3(-41f + back * 1.6f, 1.25f, z * 1.1f + (side == 2 ? -16f : side == 0 ? 16f : 0f));
            if (Kind == "lobby") return new Vector3(14f + back * 2f, 0f, z * 1.8f - 6f);
            if (Kind == "village") return new Vector3(s * (70f + back * 2.2f), 0f, z * 4.5f);
            return OldSpot(side, k);
        }

        private static Vector3 OldSpot(int side, int k) => Fights ? new Vector3((k % 5 - 2) * 1.6f, 0f, -19f - k / 5 % 2 * 1.5f) : Round ? new Vector3((side == 0 ? 1f : -1f) * (23f + k / 5 % 2 * 2f), 0f, (k % 5 - 2) * 2.2f) : Flagged ? new Vector3((side == 0 ? 1f : -1f) * (33.8f - k / 5 % 2 * 1.4f), 1.03f, (k % 5 - 2) * 2.1f) : Paints ? new Vector3((side == 0 ? 1f : -1f) * (36f + k / 5 % 2 * 2f), 0f, (k % 5 - 2) * 4.5f)
            : new Vector3((side == 0 ? 1f : -1f) * (13f + k / 5 * 2f), 0f, (k % 5 - 2) * 3f);

        internal static void Seat()
        {
            DropAll();
            if (Inside) Admin.Place(place + new Vector3(Me % 9 * 3f - 12f, 2.2f, -16.7f), true);
        }

        /// <summary>Host: where the two flags are, and whether someone carries them.</summary>
        internal static void Flags(Vector3 r, Vector3 b, bool redCarried, bool blueCarried)
        {
            Vector3 one = r - place + (redCarried ? Vector3.up * 1.1f : Vector3.zero), two = b - place + (blueCarried ? Vector3.up * 1.1f : Vector3.zero);
            ShowFlags(one, two);
            Link.SendOwn("gymflags", one, two);
        }

        internal static void NoFlags() { flagsEnd = 0f; Link.SendOwn("gymflags"); }

        private static void ShowFlags(Vector3 r, Vector3 b)
        {
            if (root == null) return;
            flagsEnd = Time.time + 3f;
            flagAt[0] = r;
            flagAt[1] = b;
            for (int i = 0; i < 2; i++)
            {
                if (flags[i] != null) continue;
                var g = flags[i] = new GameObject("flag");
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = flagAt[i];
                Piece(g, Vector3.zero, new Vector3(0.035f, 1.3f, 0.035f), "E8EAF0");
                Piece(g, new Vector3(0.5f, 0.95f, 0f), new Vector3(0.48f, 0.32f, 0.015f), i == 0 ? "D63C3A" : "306CD6");
            }
        }

        internal static void Piece(GameObject on, Vector3 at, Vector3 half, string colour)
        {
            var g = new GameObject("piece");
            g.transform.SetParent(on.transform, false);
            g.transform.localPosition = at;
            g.AddComponent<MeshFilter>().sharedMesh = Box(half, Detail.Fancy && colour[0] != '@');
            g.AddComponent<MeshRenderer>().sharedMaterial = Paint(colour);
        }

        private static void MoveFlags(float dt)
        {
            for (int i = 0; i < 2; i++)
            {
                if (flags[i] == null) continue;
                bool show = Time.time < flagsEnd;
                if (flags[i].activeSelf != show) flags[i].SetActive(show);
                if (!show) continue;
                var now = flags[i].transform.localPosition;
                flags[i].transform.localPosition = (now - flagAt[i]).sqrMagnitude > 100f ? flagAt[i] : Vector3.Lerp(now, flagAt[i], 1f - Mathf.Exp(-5f * dt));
                flags[i].transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 1.5f) * 25f, 0f);
            }
        }

        internal static void ResetScore() { if (Boss) { red = blue = 0; TellScore("The score is 0 - 0"); } }

        internal static void ResetBalls()
        {
            if (!Boss) return;
            for (int i = 0; i < balls.Count; i++) { Drop(balls[i]); balls[i].Live = false; balls[i].Stamp++; balls[i].Owner = Me; Put(balls[i], Start(i), Vector3.zero); Send(i, true); }
        }

        internal static void Enter()
        {
            if (!Here) { Plugin.Say("Nothing is open yet", true); return; }
            if (Kind == "dungeon" && !Parts.Here(Parts.Dungeon)) { spot = null; Parts.Need(Parts.Dungeon); return; }          // its rooms are in that part: there would be no floor
            if (Inside && spot == null) return;
            bool inside = Inside;
            var pm = PlayerManager.instance;
            var was = pm != null && pm.player != null ? pm.player.transform.position : (Vector3?)null;
            DropAll();
            string why = Admin.Place(place + (spot ?? (Kind != "gym" ? Spot(Me % 2, Me / 2) : new Vector3(Me % 7 * 1.5f - 4.5f, 0f, -4.5f))), true);
            spot = null;
            if (why != null) { Plugin.Say("Not now: you are dead or grabbed", true); return; }
            if (inside) return;
            back = was;
            Plugin.Show(Paints ? "Trigger = shoot, grip = reload. A hit knocks them out" : Flagged ? "Bring the other flag to your base" : Round ? "The colosseum. Stand on the hill in the middle"
                : Fights ? "Cut the monsters with your blades, or with what you bought for the dungeon" : Kind == "parkour" ? "Jump from place to place. Gold = checkpoint. Don't fall into the slime" : Kind == "lobby" ? "The lobby. Stand at the counter to shoot at the targets"
                : Kind == "hall" ? builtRoom == 3 ? "Bowling: hold a grip button near the ball, let go to roll it" : builtRoom == 2 ? "Volleyball: hit the ball with your hands" : "Football: run into the ball, or hit it with your hands" : "Hold a grip button near a ball, let go to throw");
        }

        internal static void Leave()
        {
            if (!Inside) return;
            DropAll();
            Vector3 to = back ?? place - Vector3.up * High;
            if (back == null && Physics.Raycast(place - Vector3.up * 3f, Vector3.down, out var hit, 500f, ~0, QueryTriggerInteraction.Ignore)) to = hit.point + Vector3.up * 1.5f;
            if (Admin.Place(to, false) == null) { back = null; Hooks(true); }
        }

        internal static bool Inside
        {
            get
            {
                var pm = PlayerManager.instance;
                if (root == null || pm == null || pm.player == null) return false;
                Vector3 p = pm.player.transform.position - place;
                return Mathf.Abs(p.x) < HalfX + 0.5f && Mathf.Abs(p.z) < HalfZ + 0.5f && p.y > -1f && p.y < Tall + 0.5f;
            }
        }

        // ---- twice a second ----

        private static Vector3? Wanted() => PhotonNetwork.InRoom ? Link.Room(PlaceKey) is Vector3 v ? v : (Vector3?)null : offline;
        private static string WantedKind()
        {
            string k = PhotonNetwork.InRoom ? Link.Room(KindKey) as string : offlineKind;
            return Array.IndexOf(Kinds, k) >= 0 ? k : "gym";
        }

        internal static void Clear()                     // a new level: the objects are gone
        {
            root = null;
            balls.Clear(); named.Clear();
            offline = back = null;
            offlineKind = "gym";
            offRoom = 1;
            hooks = null;
            hooksOff = false;
            spot = null;
            goBy = 0f;
        }

        internal static void SlowTick()
        {
            if (Points == null) return;
            var want = Wanted();
            if (root != null && want != null && (want.Value - place).sqrMagnitude <= 1f && WantedKind() == Kind && HasRooms && WantedRoom() != builtRoom)
            {
                Object.Destroy(root);                    // the next room: the same place, so nobody has to leave
                root = null;
                balls.Clear(); named.Clear();
                Dungeon.Clear();
                NewGames.Gone();
            }
            else if (root != null && (want == null || (want.Value - place).sqrMagnitude > 1f || WantedKind() != Kind))
            {
                Leave();
                Hooks(true);
                Object.Destroy(root);
                root = null;
                balls.Clear(); named.Clear();
                Dungeon.Clear();
                NewGames.Gone();
            }
            if (want != null && root == null && PlayerManager.instance != null) Build(want.Value);
            if (root == null) return;
            if (Time.time < goBy && !StaticVariables.killed && !StaticVariables.grabbed) { goBy = 0f; Enter(); }
            ShowScore();
            if (!PhotonNetwork.InRoom) return;
            for (int i = 0; i < balls.Count; i++)        // whoever had it has left
                if (PhotonNetwork.IsMasterClient && balls[i].Owner != Me && PhotonNetwork.CurrentRoom.GetPlayer(balls[i].Owner) == null)
                {
                    balls[i].Stamp++;
                    balls[i].Owner = Me;
                    balls[i].Held = false;
                }
            if (PhotonNetwork.IsMasterClient && Time.time > nextScoreSend) { nextScoreSend = Time.time + 5f; Link.SendOwn("gymscore", red, blue, ""); }
        }

        // ---- building it ----

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        internal static Material Paint(string what)
        {
            if (paint.TryGetValue(what, out var mat) && mat != null) return mat;
            var rig = Object.FindObjectOfType<Cosmetics>();
            if (rig == null || rig.handleMat == null || rig.handleMat.Length < 2 || rig.handleMat[1] == null) return null;
            Texture2D t;
            if (what[0] == '@') t = Pics.Get(what.Substring(1));
            else if (Detail.Fancy) t = Detail.Wall(Convert.ToInt32(what, 16));
            else
            {
                t = new Texture2D(4, 4, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                var px = new Color[16];
                for (int i = 0; i < 16; i++) px[i] = Skins.Rgb(Convert.ToInt32(what, 16));
                t.SetPixels(px);
                t.Apply(false);
            }
            mat = new Material(rig.handleMat[1]) { name = "DoggoLeveling_Gym_" + what, hideFlags = HideFlags.HideAndDontSave };
            foreach (var p in new[] { "_MainTex", "_BaseMap" })
                if (mat.HasProperty(p)) { mat.SetTexture(p, t); mat.SetTextureOffset(p, Vector2.zero); mat.SetTextureScale(p, Vector2.one); }
            foreach (var p in new[] { "_Color", "_BaseColor" }) if (mat.HasProperty(p)) mat.SetColor(p, Color.white);
            return paint[what] = mat;
        }

        private static void Build(Vector3 at)
        {
            if (Paint("FFFFFF") == null) return;         // not ready yet, again in half a second
            place = at;
            Kind = WantedKind();
            root = new GameObject("DoggoLeveling_Gym");
            root.transform.position = at;
            Obstacles.Clear();
            Marks.Clear();
            builtRoom = WantedRoom();
            int section = 0, mine = Kind == "hall" ? builtRoom : !Rooms ? 0 : builtRoom >= DoggoLeveling.Rooms.Shop ? 99 : (builtRoom + 5) % 6 + 1;         // the dungeon: only what stands in this room
            foreach (var line in Pics.Lines(Kind + ".txt"))
            {
                var a = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (a.Length == 2 && a[0] == "r") { int.TryParse(a[1], out section); continue; }
                if (section != 0 && (Kind == "zombies" ? (builtRoom >> (section - 1) & 1) == 1 : section != mine)) continue;       // zombies: a door that is open is not there
                if (a.Length == 6 && a[0] == "m") { Marks.Add(new Mark { Kind = (int)F(a[1]), N = (int)F(a[2]), At = new Vector3(F(a[3]), F(a[4]), F(a[5])) }); continue; }
                if (a.Length == 4 && a[0] == "o") { Obstacles.Add(new Vector3(F(a[1]), F(a[2]), F(a[3]))); continue; }
                if (a.Length < 13 || a[0] != "b") continue;
                if (Rooms) a[10] = DoggoLeveling.Rooms.Tint(a[10], builtRoom);
                var half = new Vector3(F(a[4]), F(a[5]), F(a[6]));
                if (Detail.Level < 2 && a[11] != "1" && a[12] == "-" && Mathf.Max(half.x, Mathf.Max(half.y, half.z)) < (Detail.Level == 0 ? 0.6f : 0.3f)) continue;       // small things that are only to look at
                var g = new GameObject(a[12] == "-" ? "part" : a[12]);
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = new Vector3(F(a[1]), F(a[2]), F(a[3]));
                g.transform.localRotation = Quaternion.Euler(F(a[7]), F(a[8]), F(a[9]));
                if (a[10] != "none")                     // that is a wall you can't see, so nobody falls off
                {
                    g.AddComponent<MeshFilter>().sharedMesh = Box(half, Detail.Fancy && a[10][0] != '@');
                    var r = g.AddComponent<MeshRenderer>();
                    r.sharedMaterial = Paint(a[10]);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                if (a[11] == "1") g.AddComponent<BoxCollider>().size = half * 2f;
                if (a[12] == "-") continue;
                if (!named.TryGetValue(a[12], out var same)) named[a[12]] = same = new List<GameObject>();
                same.Add(g);
            }
            var bounce = new PhysicMaterial("ball") { bounciness = 0.78f, dynamicFriction = 0.4f, staticFriction = 0.4f, bounceCombine = PhysicMaterialCombine.Maximum };
            for (int i = 0; i < Balls && Kind == "gym"; i++)
            {
                var b = new Ball { Go = GameObject.CreatePrimitive(PrimitiveType.Sphere), Owner = PhotonNetwork.InRoom ? PhotonNetwork.MasterClient.ActorNumber : Me };
                b.Go.name = "ball";
                b.Go.transform.SetParent(root.transform, false);
                b.Go.transform.localScale = Vector3.one * BallSize * 2f;
                b.Go.GetComponent<Renderer>().sharedMaterial = Paint("@g_ball");
                b.Go.GetComponent<Collider>().sharedMaterial = bounce;
                b.Body = b.Go.AddComponent<Rigidbody>();
                b.Body.useGravity = false;               // ours is always the same, whatever other mods do
                b.Body.mass = 0.6f;
                b.Body.drag = 0.05f;
                b.Body.maxAngularVelocity = 30f;
                b.Body.isKinematic = true;
                Put(b, Start(i), Vector3.zero);
                b.Go.AddComponent<Touch>().Ball = b;
                balls.Add(b);
            }
            if (Kind == "dungeon") DoggoLeveling.Rooms.Build(builtRoom); else DoggoLeveling.Rooms.Clear();
            NewGames.Build();
            Detail.Fill(root, Kind, builtRoom, HalfX, HalfZ, Obstacles);
            ShowScore();
        }

        /// <summary>Other graphics: the same arena is built again, right away, so nobody falls out of it.</summary>
        internal static void Redo()
        {
            paint.Clear();
            boxes.Clear();
            if (root == null) return;
            Object.Destroy(root);
            root = null;
            balls.Clear(); named.Clear();
            NewGames.Gone();
            Build(place);
        }

        private static Vector3 Start(int i) => Dodge.On ? new Vector3(0f, 1.2f, (i - (Balls - 1) / 2) * 3.5f) : new Vector3((i - (Balls - 1) / 2) * 3f, 1.2f, 0f);

        private static readonly Dictionary<Vector4, Mesh> boxes = new Dictionary<Vector4, Mesh>();

        /// <summary>A box with every picture the right way up, seen from outside and with red always at the +x end.
        /// metres = the picture is 2 x 2 metres everywhere, and big sides are cut into pieces, so that torches can light up a part of them.</summary>
        private static Mesh Box(Vector3 half, bool metres = false)
        {
            var key = new Vector4(half.x, half.y, half.z, metres ? 1f : 0f);
            if (boxes.TryGetValue(key, out var m) && m != null) return m;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 normal = Vector3.zero, a = Vector3.zero, b = Vector3.zero;
                    normal[axis] = side;
                    a[(axis + 1) % 3] = 1f;
                    b[(axis + 2) % 3] = 1f;
                    int at = v.Count;
                    if (metres)
                    {
                        float cell = Detail.Level == 5 ? 2f : 4f;
                        int na = Mathf.Clamp(Mathf.CeilToInt(half[(axis + 1) % 3] * 2f / cell), 1, 16), nb = Mathf.Clamp(Mathf.CeilToInt(half[(axis + 2) % 3] * 2f / cell), 1, 16);
                        for (int i = 0; i <= na; i++)
                            for (int j = 0; j <= nb; j++)
                            {
                                Vector3 q = Vector3.Scale(normal + a * (i * 2f / na - 1f) + b * (j * 2f / nb - 1f), half);
                                v.Add(q);
                                n.Add(normal);
                                uv.Add(new Vector2(axis == 0 ? q.z : q.x, axis == 1 ? q.z : q.y) * 0.5f);
                            }
                        bool flip = Vector3.Dot(Vector3.Cross(b, a + b), normal) < 0f;       // which way round faces out
                        for (int i = 0; i < na; i++)
                            for (int j = 0; j < nb; j++)
                            {
                                int o = at + i * (nb + 1) + j, up = o + 1, on = o + nb + 1;
                                tri.AddRange(flip ? new[] { o, on + 1, up, o, on, on + 1 } : new[] { o, up, on + 1, o, on + 1, on });
                            }
                        continue;
                    }
                    foreach (var corner in new[] { normal - a - b, normal - a + b, normal + a + b, normal + a - b })
                    {
                        v.Add(Vector3.Scale(corner, half));
                        n.Add(normal);
                        uv.Add(new Vector2((axis == 0 ? corner.z : corner.x) * 0.5f + 0.5f, (axis == 1 ? corner.z : corner.y) * 0.5f + 0.5f));
                    }
                    bool turned = Vector3.Dot(Vector3.Cross(v[at + 1] - v[at], v[at + 2] - v[at]), normal) < 0f;
                    tri.AddRange(turned ? new[] { at, at + 2, at + 1, at, at + 3, at + 2 } : new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
                }
            m = new Mesh { name = "DoggoLeveling_Box", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return boxes[key] = m;
        }

        // ---- every frame ----

        internal static void Tick()
        {
            if (root == null) return;
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null) return;
            bool inside = Inside;
            Hooks(!inside);                              // the grip buttons also fire the gas, and hooks have no place in here
            float dt = Time.deltaTime;
            if (inside && hooksOff) Fall(pm.player, dt);
            if (inside) Dodge.Keep(pm.player, place);
            MoveFlags(dt);
            for (int h = 0; h < 2; h++)
            {
                var hand = h == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
                if (hand == null) continue;
                if (dt > 0f) handSpeed[h] = Vector3.Lerp(handSpeed[h], Vector3.ClampMagnitude((hand.position - handAt[h]) / dt, 12f), 0.4f);
                handAt[h] = hand.position;
                bool down = inside && !StaticVariables.killed && !Menus.Open && OVRInput.Get(h == 0 ? Raw.LHandTrigger : Raw.RHandTrigger);
                if (down && !was[h]) Take(h, pm.player);
                if (!down && was[h]) Throw(h);
                was[h] = down;
            }
            for (int i = 0; i < balls.Count; i++) Move(i, pm, dt);
            if (inside && Dodge.On && pm.centerEyeAnchor != null) Hits(pm.centerEyeAnchor.transform.position);
        }

        private static void Hooks(bool on)
        {
            var pm = PlayerManager.instance;
            if (hooks == null && pm != null && pm.player != null) hooks = pm.player.GetComponent<GrapplingHook>();
            if (hooks == null) return;
            if (!on && hooks.enabled)
            {
                hooks.enabled = false;
                hooksOff = true;
                if (StaticVariables.attached) hooks.transform.SetParent(null);
                StaticVariables.attached = StaticVariables.leftReel = StaticVariables.rightReel = false;
            }
            else if (on && hooksOff) { StaticVariables.fallSpeed = 0f; hooks.enabled = true; hooksOff = false; }
        }

        private static CharacterController body;
        private static OVRPlayerController walker;

        /// <summary>The game's hook script is also what makes you fall, and without falling you never stand on the floor and can't walk.
        /// So while it is off, this does it. The game moves you 60 times this number each second.</summary>
        private static void Fall(GameObject player, float dt)
        {
            if (body == null || body.gameObject != player) { body = player.GetComponent<CharacterController>(); walker = player.GetComponent<OVRPlayerController>(); }
            if (body == null) return;
            if (walker != null && walker.jumping) StaticVariables.fallSpeed = 0f;
            else if (body.isGrounded) StaticVariables.fallSpeed = -0.03f;
            else StaticVariables.fallSpeed = Mathf.Max(-0.35f, Mathf.Min(StaticVariables.fallSpeed, 0f) - 9.81f / 60f * dt);
        }

        /// <summary>Dodgeball: does a ball of the other team touch me on this bit of its way?</summary>
        private static void Hits(Vector3 head)
        {
            foreach (var b in balls)
            {
                Vector3 now = b.Go.transform.position, from = b.Seen;
                b.Seen = now;
                if (!b.Live || b.Held || b.Owner == Me || !Dodge.Enemy(b.Owner) || b.Speed.sqrMagnitude < 6f || Time.time - b.Heard > 0.6f || (now - from).sqrMagnitude > 9f) continue;
                for (int k = 1; k <= 4; k++)
                {
                    Vector3 p = Vector3.Lerp(from, now, k / 4f), me = head;
                    me.y = Mathf.Clamp(p.y, head.y - 1.45f, head.y + 0.1f);          // from the knees to the top of the head
                    if ((p - me).sqrMagnitude > 0.4f * 0.4f) continue;
                    b.Live = false;
                    Dodge.Hit(b.Owner);
                    break;
                }
            }
        }

        private static void Take(int h, GameObject player)
        {
            if (Dodge.On && !Dodge.Alive) return;        // out, or only watching
            int best = -1;
            float near = Reach;
            for (int i = 0; i < balls.Count; i++)
            {
                var b = balls[i];
                float d = Vector3.Distance(b.Go.transform.position, handAt[h]);
                if (b.HeldByMe || d >= near || (b.Held && d > 0.45f) || (b.Live && d > 0.7f && Dodge.Enemy(b.Owner))) continue;       // from someone's hands only when you touch it
                near = d;
                best = i;
            }
            if (best < 0) return;
            var ball = balls[best];
            if (ball.Live && !ball.Held && Dodge.Enemy(ball.Owner)) Dodge.Caught(ball.Owner);
            ball.Live = false;
            ball.Stamp++;
            ball.Owner = Me;
            ball.Held = ball.HeldByMe = true;
            ball.Hand = h;
            ball.Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            ball.Body.isKinematic = true;
            var mine = player.GetComponent<CharacterController>();
            if (mine != null) Physics.IgnoreCollision(ball.Go.GetComponent<Collider>(), mine);
            Send(best, true);
        }

        private static void Throw(int h)
        {
            for (int i = 0; i < balls.Count; i++)
            {
                var b = balls[i];
                if (!b.HeldByMe || b.Hand != h) continue;
                Vector3 at = b.Go.transform.position - place;
                Drop(b);
                b.ThrownAt = at;
                b.Live = true;
                Put(b, at, Helped(at, Vector3.ClampMagnitude(handSpeed[h] * Power.Value, 22f)));
                b.Body.angularVelocity = UnityEngine.Random.onUnitSphere * 6f;
                Send(i, true);
            }
        }

        /// <summary>If the throw nearly goes in, moves it most of the way to one that does.</summary>
        private static Vector3 Helped(Vector3 at, Vector3 speed)
        {
            Vector3 flat = new Vector3(speed.x, 0f, speed.z);
            if (!Aim.Value || Dodge.On || speed.y < 0.5f || flat.magnitude < 1f) return speed;
            Vector3 hoop = new Vector3(speed.x > 0f ? HoopX : -HoopX, HoopY, 0f), way = hoop - at;
            float up = way.y;
            way.y = 0f;
            float far = way.magnitude;
            if (far < 1f || far > 21f || Vector3.Angle(flat, way) > 14f) return speed;
            float angle = Mathf.Clamp(Mathf.Atan2(speed.y, flat.magnitude), 48f * Mathf.Deg2Rad, 66f * Mathf.Deg2Rad);
            float under = 2f * Mathf.Cos(angle) * Mathf.Cos(angle) * (far * Mathf.Tan(angle) - up);
            if (under <= 0.01f) return speed;
            float need = Mathf.Sqrt(9.81f * far * far / under);
            if (speed.magnitude < need * 0.7f || speed.magnitude > need * 1.45f) return speed;
            Vector3 good = (way.normalized * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * need;
            return Vector3.Lerp(speed, good, 0.8f);
        }

        private static void Drop(Ball b) { b.Held = b.HeldByMe = false; }
        private static void DropAll() { for (int h = 0; h < 2; h++) { Throw(h); was[h] = false; } }

        private static void Put(Ball b, Vector3 at, Vector3 speed)
        {
            b.At = b.Before = at;
            b.Speed = speed;
            b.Heard = Time.time;
            b.Go.transform.position = place + at;
            if (b.Owner != Me || b.Held) return;
            b.Body.isKinematic = false;
            b.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            b.Body.position = place + at;
            b.Body.velocity = speed;
        }

        private static void Move(int i, PlayerManager pm, float dt)
        {
            var b = balls[i];
            if (b.Go == null || dt <= 0f) return;
            if (b.Owner != Me)
            {
                if (!b.Body.isKinematic) { b.Body.collisionDetectionMode = CollisionDetectionMode.Discrete; b.Body.isKinematic = true; }
                float age = Mathf.Min(Time.time - b.Heard, 0.3f);
                Vector3 guess = b.At + b.Speed * age + (b.Held || b.Speed.sqrMagnitude < 0.05f ? Vector3.zero : Vector3.down * (4.9f * age * age));
                guess.y = Mathf.Max(guess.y, BallSize);
                Vector3 now = b.Go.transform.position - place;
                b.Go.transform.position = place + ((now - guess).sqrMagnitude > 16f ? guess : Vector3.Lerp(now, guess, 1f - Mathf.Exp(-16f * dt)));
                b.Go.transform.Rotate(new Vector3(b.Speed.z, 0f, -b.Speed.x) * (60f * dt), Space.World);
                return;
            }
            if (b.HeldByMe)
            {
                var hand = b.Hand == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
                if (hand != null) b.Go.transform.SetPositionAndRotation(hand.position + hand.forward * 0.12f, hand.rotation);
                b.At = b.Before = b.Go.transform.position - place;
                b.Speed = handSpeed[b.Hand];
            }
            else
            {
                if (b.Body.isKinematic) Put(b, b.Go.transform.position - place, b.Speed);          // it just became mine
                b.Body.velocity += Vector3.down * (9.81f * dt);
                Vector3 at = b.Go.transform.position - place;
                if (Mathf.Abs(at.x) > HalfX || Mathf.Abs(at.z) > HalfZ || at.y < -0.5f || at.y > Tall + 0.2f) { Put(b, Start(i), Vector3.zero); Send(i, true); return; }
                if (b.Before.y >= HoopY && at.y < HoopY && Time.time > b.NextScore) Through(b, Vector3.Lerp(b.Before, at, (b.Before.y - HoopY) / Mathf.Max(0.001f, b.Before.y - at.y)));
                b.Before = b.At = at;
                b.Speed = b.Body.velocity;
            }
            if (Time.time > b.NextSend) Send(i, false);
        }

        /// <summary>8 times a second while it moves, every 3 seconds while it lies still.</summary>
        private static void Send(int i, bool sure)
        {
            var b = balls[i];
            b.NextSend = Time.time + (b.Held || b.Speed.sqrMagnitude > 0.1f ? 0.125f : 3f);
            if (!PhotonNetwork.InRoom) return;
            var data = new object[] { "ball", i, b.Stamp, b.At, b.Speed, b.Held, b.Live };
            if (sure) Link.SendOwn(data); else Link.SendFast(data);
        }

        // ---- the score ----

        private static void Through(Ball b, Vector3 at)
        {
            int side = at.x > 0f ? 1 : -1;
            var hoop = new Vector2(side * HoopX, 0f);
            if (Vector2.Distance(new Vector2(at.x, at.z), hoop) > HoopWide) return;
            b.NextScore = Time.time + 1.5f;
            int points = Vector2.Distance(new Vector2(b.ThrownAt.x, b.ThrownAt.z), hoop) > ThreeFrom ? 3 : 2;
            if (Boss) Count(side, points, PhotonNetwork.InRoom ? Plugin.Clean(PhotonNetwork.LocalPlayer.NickName) : "You");
            else Link.SendOwnTo(PhotonNetwork.MasterClient.ActorNumber, "ballin", side, points);
        }

        private static void Count(int side, int points, string who)
        {
            if (Games.UsesGym) return;                   // the board is for that game now
            if (side > 0) red += points; else blue += points;
            bool won = Mathf.Max(red, blue) >= Points.Value;
            string text = won ? $"{(side > 0 ? "Red" : "Blue")} wins {red} - {blue}!" : $"{who} scored {points}!  Red {red} - Blue {blue}";
            if (won) red = blue = 0;
            TellScore(text);
        }

        private static void TellScore(string text)
        {
            ShowScore();
            if (Inside) Plugin.Show(text);
            Link.SendOwn("gymscore", red, blue, text);
        }

        private static readonly string[] Lit = { "abcdef", "bc", "abdeg", "abcdg", "bcfg", "acdfg", "acdefg", "abc", "abcdefg", "abcdfg" };

        private static void ShowScore()
        {
            int r = Mathf.Clamp(red, 0, 99), b = Mathf.Clamp(blue, 0, 99);
            var digits = new[] { r / 10, r % 10, b / 10, b % 10 };
            for (int i = 0; i < 4; i++)
                foreach (char part in "abcdefg")
                    if (named.TryGetValue(i.ToString() + part, out var all))
                    {
                        bool on = Lit[digits[i]].IndexOf(part) >= 0;
                        foreach (var g in all) if (g != null && g.activeSelf != on) g.SetActive(on);
                    }
        }

        // ---- messages ----

        private static bool Fine(Vector3 v, float most) => v.sqrMagnitude < most * most;       // false for broken numbers too

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            switch (what)
            {
                case "ball":
                    if (root == null || d.Length < 6 || !(d[1] is int i) || i < 0 || i >= balls.Count || !(d[2] is int stamp) || !(d[3] is Vector3 at)
                        || !(d[4] is Vector3 speed) || !(d[5] is bool held) || !Fine(at, 60f) || !Fine(speed, 60f)) return true;
                    var b = balls[i];
                    // The last one to take it has it. If two do at the same moment, the lower number wins on every PC.
                    if (stamp < b.Stamp || (stamp == b.Stamp && from.ActorNumber > b.Owner)) return true;
                    if (b.HeldByMe) Drop(b);
                    b.Owner = from.ActorNumber;
                    b.Stamp = stamp;
                    b.Held = held;
                    b.Live = d.Length > 6 && d[6] is bool live && live;
                    b.At = at;
                    b.Speed = speed;
                    b.Heard = Time.time;
                    return true;
                case "ballin":
                    if (Boss && d.Length > 2 && d[1] is int side && d[2] is int points && Link.Ready(from, "ballin", 1f))
                        Count(side, Mathf.Clamp(points, 2, 3), Plugin.Clean(from.NickName));
                    return true;
                case "gymscore":
                    if (!from.IsMasterClient || d.Length < 4 || !(d[1] is int r) || !(d[2] is int l)) return true;
                    red = r;
                    blue = l;
                    ShowScore();
                    if (Inside && d[3] is string text && text.Length > 0) Plugin.Show(Plugin.Clean(text));
                    return true;
                case "gymspot":
                    if (from.IsMasterClient && Link.Is(Link.Bring) && d.Length > 1 && d[1] is Vector3 to && Fine(to, 100f)) { spot = to; goBy = Time.time + 8f; }
                    return true;
                case "gymflags":
                    if (!from.IsMasterClient) return true;
                    if (d.Length > 2 && d[1] is Vector3 one && d[2] is Vector3 two && Fine(one, 60f) && Fine(two, 60f)) ShowFlags(one, two); else flagsEnd = 0f;
                    return true;
                case "gymgo":
                    if (from.IsMasterClient && Link.Is(Link.Bring) && Link.Ready(from, "gymgo", 5f)) goBy = Time.time + 8f;
                    return true;
            }
            return false;
        }
    }
}
