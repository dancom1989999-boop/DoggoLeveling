// Paintball. Everyone on a paintball map holds a paint gun: the marker that everyone has, or a pistol, shotgun, rifle or sniper bought with coins.
// Everyone in the paintball map holds a paint gun, and a hit always knocks the other player out: paint on their screen, no
// gun for 3 seconds, and back to a start place. In a game two teams play and every knockout is a point. Without a game everyone is
// against everyone. The one who shot sees the hit and tells the other player's game; that one also looks itself. The host counts.
using System;
using System.Collections.Generic;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;
using Raw = OVRInput.RawButton;

namespace DoggoLeveling
{
    internal static class Paintball
    {
        private const float Lasts = 2.5f, Protected = 2f, OutTime = 3f;
        private static int MostSplats => new[] { 40, 70, 110, 160, 240, 400 }[Detail.Level];

        /// <summary>One kind of paint gun. Box: x y z, half sizes, colour (null = the colour of your team).</summary>
        internal sealed class Weapon
        {
            internal string Name, About;
            internal int Price, Mag, Pellets;
            internal float Speed, Drop, Every, Reload, Spread, Muzzle;
            internal bool Hold;                          // keep the trigger down to go on shooting
            internal object[][] Boxes;
        }

        private static object[] B(float x, float y, float z, float hx, float hy, float hz, string colour) => new object[] { new Vector3(x, y, z), new Vector3(hx, hy, hz), colour };

        internal static readonly Weapon[] Weapons =
        {
            new Weapon { Name = "Marker", About = "The gun everyone has. 30 shots, steady fire.", Price = 0, Speed = 48f, Drop = 5f, Every = 0.25f, Reload = 1.4f, Spread = 0.008f, Mag = 30, Pellets = 1, Hold = true, Muzzle = 0.43f },
            new Weapon
            {
                Name = "Pistol", About = "Fast and exact, and quick to reload. 12 shots, one for each pull.", Price = 1000, Speed = 60f, Drop = 4f, Every = 0.14f, Reload = 0.8f, Spread = 0.004f, Mag = 12, Pellets = 1, Muzzle = 0.21f,
                Boxes = new[] { B(0f, 0.04f, 0.05f, 0.016f, 0.028f, 0.07f, "2B3142"), B(0f, 0.055f, 0.15f, 0.011f, 0.011f, 0.05f, "8A94A6"), B(0f, -0.03f, 0f, 0.014f, 0.045f, 0.02f, "1C2130"), B(0f, 0.075f, 0.02f, 0.012f, 0.008f, 0.04f, null) }
            },
            new Weapon
            {
                Name = "Shotgun", About = "Seven balls of paint at once. Best up close. 6 shots.", Price = 2500, Speed = 42f, Drop = 7f, Every = 0.9f, Reload = 2f, Spread = 0.06f, Mag = 6, Pellets = 7, Muzzle = 0.53f,
                Boxes = new[] { B(0f, 0.045f, 0.08f, 0.026f, 0.034f, 0.14f, "6B4A2E"), B(0.012f, 0.06f, 0.36f, 0.011f, 0.011f, 0.16f, "8A94A6"), B(-0.012f, 0.06f, 0.36f, 0.011f, 0.011f, 0.16f, "8A94A6"), B(0f, 0.02f, 0.26f, 0.022f, 0.018f, 0.06f, "2B3142"),
                    B(0f, -0.03f, 0f, 0.016f, 0.05f, 0.022f, "1C2130"), B(0f, 0.03f, -0.16f, 0.024f, 0.03f, 0.09f, "59391F"), B(0f, 0.1f, 0.08f, 0.03f, 0.012f, 0.05f, null) }
            },
            new Weapon
            {
                Name = "Rifle", About = "Automatic: hold the trigger. 40 shots, but they spread.", Price = 3500, Speed = 52f, Drop = 5f, Every = 0.09f, Reload = 1.8f, Spread = 0.022f, Mag = 40, Pellets = 1, Hold = true, Muzzle = 0.51f,
                Boxes = new[] { B(0f, 0.045f, 0.08f, 0.022f, 0.032f, 0.16f, "2B3142"), B(0f, 0.055f, 0.36f, 0.01f, 0.01f, 0.14f, "8A94A6"), B(0f, -0.04f, 0.12f, 0.014f, 0.055f, 0.024f, "1C2130"), B(0f, -0.03f, 0f, 0.016f, 0.05f, 0.022f, "1C2130"),
                    B(0f, 0.035f, -0.17f, 0.02f, 0.026f, 0.1f, "2B3142"), B(0f, 0.045f, 0.27f, 0.02f, 0.022f, 0.07f, "3A4254"), B(0f, 0.115f, 0.06f, 0.03f, 0.03f, 0.05f, null) }
            },
            new Weapon
            {
                Name = "Sniper", About = "One fast, straight shot that reaches across the map. 5 shots, and slow.", Price = 5000, Speed = 150f, Drop = 0.6f, Every = 1.6f, Reload = 2.4f, Spread = 0f, Mag = 5, Pellets = 1, Muzzle = 0.88f,
                Boxes = new[] { B(0f, 0.045f, 0.1f, 0.02f, 0.03f, 0.2f, "3A4254"), B(0f, 0.055f, 0.55f, 0.008f, 0.008f, 0.28f, "8A94A6"), B(0f, 0.1f, 0.1f, 0.013f, 0.013f, 0.09f, "1C2130"), B(0f, 0.078f, 0.04f, 0.006f, 0.012f, 0.008f, "1C2130"),
                    B(0f, 0.078f, 0.16f, 0.006f, 0.012f, 0.008f, "1C2130"), B(0f, -0.03f, 0f, 0.016f, 0.05f, 0.022f, "1C2130"), B(0f, 0.03f, -0.2f, 0.022f, 0.032f, 0.12f, "3A4254"), B(0f, 0.055f, 0.84f, 0.014f, 0.014f, 0.03f, "1C2130"),
                    B(0f, 0.075f, -0.08f, 0.022f, 0.01f, 0.04f, null) }
            }
        };
        private const string Red = "D63C3A", Blue = "306CD6";
        private static readonly string[] Others = { "F2C230", "3FB868", "F28A2E", "A85CE0", "35C4D8", "F06AA8" };

        internal static ConfigEntry<int> Points;
        internal static ConfigEntry<bool> LeftHanded, PlainGuns;

        private sealed class Pellet { internal GameObject Go; internal Vector3 At, Way; internal int Owner; internal float Ends, Drop; }
        private sealed class Gun { internal GameObject Go; internal string Colour; internal Transform Bar; internal int Kind; }

        private static readonly List<Pellet> flying = new List<Pellet>();
        private static readonly List<GameObject> spare = new List<GameObject>();
        private static readonly Queue<GameObject> splats = new Queue<GameObject>();
        private static readonly Dictionary<string, Material> splatPaint = new Dictionary<string, Material>();
        private static readonly Dictionary<int, Gun> guns = new Dictionary<int, Gun>();               // others, by player number
        private static readonly Dictionary<int, NetworkAssign> players = new Dictionary<int, NetworkAssign>();
        private static readonly List<Renderer> hidden = new List<Renderer>();
        private static readonly Dictionary<int, int> team = new Dictionary<int, int>();                // 0 red, 1 blue
        private static readonly Dictionary<int, float> safe = new Dictionary<int, float>(), outs = new Dictionary<int, float>(), shotAt = new Dictionary<int, float>(), toldHit = new Dictionary<int, float>();
        private static readonly Dictionary<int, int> knocked = new Dictionary<int, int>();             // who knocked out how many, without a game
        private static readonly List<GameObject> onScreen = new List<GameObject>();
        private static float outEnds, screenEnds;
        private static readonly RaycastHit[] hits = new RaycastHit[24];
        private static Gun mine;
        private static bool on;
        private static int ammo = 30, held = -1;
        private static bool plainOnly;                   // the host of this game wants everyone to use the marker
        // The other games with paint guns: 0 = teams, 1 = gun game, 2 = prop hunt.
        internal const int TeamStyle = 0, GunStyle = 1, PropStyle = 2;
        private static int style;
        private static readonly Dictionary<int, int> level = new Dictionary<int, int>();                // gun game: the hits of everyone
        private static readonly int[] ladder = { 1, 1, 0, 0, 3, 3, 2, 2, 4, 4 };                        // two hits with each gun
        private static int LadderGun(int actor) { level.TryGetValue(actor, out int l); return ladder[Mathf.Clamp(l, 0, ladder.Length - 1)]; }
        internal static bool Hunt => on && style == PropStyle;
        internal static bool IsProp(int actor) => Hunt && team.TryGetValue(actor, out int t) && t == 1;
        /// <summary>How many still hide.</summary>
        internal static int Hiding { get { int n = 0; foreach (var kv in team) if (kv.Value == 1 && PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.GetPlayer(kv.Key) != null) n++; return n; } }
        private static uint spreadSeed;
        private static float heard, starts, nextSend, nextShot, reloaded, mySafe, nextLook, buzzEnds;

        internal static void Init()
        {
            var c = Plugin.Cfg;
            Points = c.Bind("Games", "PaintballPoints", 25, new ConfigDescription("Paintball: hits a team needs to win.", new AcceptableValueRange<int>(3, 100)));
            LeftHanded = c.Bind("Paintball", "LeftHanded", false, "Hold the paint gun in your left hand.");
            PlainGuns = c.Bind("Games", "PaintballEveryoneUsesTheMarker", false, "Paintball games you host: everyone uses the Marker, whatever they bought.");
        }

        // ---- the guns you can buy ----

        internal static bool Owns(int w) => w == 0 || Progress.Get("own_gun" + w) == 1;
        /// <summary>The gun in my hand: the one I chose, if I own it and the host allows it.</summary>
        internal static int Mine { get { if (on && style == GunStyle) return LadderGun(Me); int w = Progress.Get("paint_gun"); return w > 0 && w < Weapons.Length && Owns(w) && !(on && plainOnly) ? w : 0; } }
        internal static int Chosen => Progress.Get("paint_gun");

        /// <summary>Buys it if needed, then takes it.</summary>
        internal static void Use(int w)
        {
            if (w < 0 || w >= Weapons.Length) return;
            if (!Owns(w))
            {
                if (!Progress.Spend(Weapons[w].Price)) return;
                Progress.Unlock("own_gun" + w);
                Sfx.Me("buy", 0.6f);
            }
            Progress.Put("paint_gun", w);
            Plugin.Say($"Your paint gun is the {Weapons[w].Name} now");
        }

        /// <summary>The same on every machine, so everyone sees the same balls of paint.</summary>
        private static Vector3 Spread(Vector3 way, float much)
        {
            var v = new float[3];
            for (int i = 0; i < 3; i++) { spreadSeed = unchecked(spreadSeed * 1103515245u + 12345u); v[i] = ((spreadSeed >> 16) & 0x7fff) / 16384f - 1f; }
            return (way + new Vector3(v[0], v[1], v[2]) * much).normalized;
        }

        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        private static bool Here => Gym.Here && (Gym.Paints || Gym.Kind == "lobby" || Gym.Kind == "flags" && on);
        /// <summary>In a game the other team. Without one: everyone.</summary>
        private static bool Enemy(int actor) => actor != Me && Gym.Kind != "lobby" && (on && style == GunStyle ? team.ContainsKey(actor) : !on || team.TryGetValue(actor, out int t) && team.TryGetValue(Me, out int m) && t != m);

        internal static string Best()
        {
            if (knocked.Count == 0) return "Nobody has been knocked out yet.";
            var l = new List<KeyValuePair<int, int>>(knocked);
            l.Sort((x, y) => y.Value.CompareTo(x.Value));
            var s = new List<string>();
            for (int i = 0; i < l.Count && i < 5; i++) s.Add($"{Games.Name(l[i].Key)} {l[i].Value}");
            return "Knockouts: " + string.Join(", ", s.ToArray());
        }
        private static string Colour(int actor) => on && style != GunStyle && team.TryGetValue(actor, out int t) ? t == 0 ? Red : Blue : Others[Mathf.Abs(actor) % Others.Length];

        internal static void Clear()                     // a new level: the objects are gone
        {
            flying.Clear(); spare.Clear(); splats.Clear(); guns.Clear(); players.Clear(); hidden.Clear();
            onScreen.Clear(); outs.Clear(); shotAt.Clear(); toldHit.Clear(); knocked.Clear();
            mine = null;
            nextHide = 0f;
            outEnds = screenEnds = 0f;
            Forget();
        }

        private static void Forget() { on = false; style = 0; team.Clear(); level.Clear(); safe.Clear(); }

        // ---- the host ----

        internal static void Begin(Dictionary<int, int> teams, int how = TeamStyle, float wait = 6f)
        {
            Forget();
            foreach (var kv in teams) team[kv.Key] = kv.Value;
            on = true;
            style = how;
            starts = Time.time + wait;
            Tell();
        }

        /// <summary>Host: somebody comes into the game that is on.</summary>
        internal static void Join(int actor, int side) { if (!on) return; team[actor] = side; Tell(); }

        internal static void End()
        {
            if (!on) return;
            Forget();
            Tell();
        }

        /// <summary>Twice a second. False = a whole team is gone.</summary>
        internal static bool HostTick()
        {
            if (Time.time > nextSend) Tell();
            bool red = false, blue = false;
            foreach (var kv in team) if (PhotonNetwork.CurrentRoom.GetPlayer(kv.Key) != null) { if (kv.Value == 0) red = true; else blue = true; }
            if (style != GunStyle) return red && blue;
            int here = 0;
            foreach (int a in team.Keys) if (PhotonNetwork.CurrentRoom.GetPlayer(a) != null) here++;
            return here > 1;
        }

        private static void Tell()
        {
            nextSend = Time.time + 2f;
            heard = Time.time;
            var who = new List<int>(team.Keys);
            plainOnly = PlainGuns.Value;
            Link.SendOwn("paint", on, who.ToArray(), who.ConvertAll(a => team[a]).ToArray(), Mathf.Max(0f, starts - Time.time), plainOnly, style, who.ConvertAll(a => level.TryGetValue(a, out int l) ? l : 0).ToArray());
        }

        private static void Point(int hit, int by)
        {
            if (!on || Time.time < starts || !team.TryGetValue(hit, out int a) || !team.TryGetValue(by, out int b) || hit == by || a == b && style != GunStyle || style == PropStyle && a != 1) return;
            if (safe.TryGetValue(hit, out float until) && Time.time < until) return;
            safe[hit] = Time.time + Protected + OutTime;
            if (style == GunStyle)
            {
                level.TryGetValue(by, out int l);
                level[by] = l + 1;
                Games.GunPoint(by, hit, l + 1, ladder.Length);
                if (on) Tell();
                return;
            }
            if (style == PropStyle)                      // found: from now on they seek too
            {
                team[hit] = 0;
                Tell();
                Games.PropFound(hit, by);
                return;
            }
            if (Gym.Kind == "flags") { Ctf.Knock(hit, by, false); return; }
            Games.PaintPoint(b, $"{Games.Name(by)} painted {Games.Name(hit)}!");
        }

        // ---- every frame ----

        internal static void Tick()
        {
            if (Points == null) return;
            if (on && !Games.Host && Time.time - heard > 8f) Forget();       // the host is gone
            bool inside = Here && Gym.Inside;
            var pm = PlayerManager.instance;
            Screen();
            bool armed = inside && Time.time > outEnds && !IsProp(Me) && (Gym.Kind != "lobby" || NewGames.AtCounter);
            Holding(armed && pm != null, pm);
            if (!Here)
            {
                if (flying.Count > 0) { foreach (var p in flying) if (p.Go != null) Object.Destroy(p.Go); flying.Clear(); }
                if (guns.Count > 0) { foreach (var g in guns.Values) if (g.Go != null) Object.Destroy(g.Go); guns.Clear(); }
                return;
            }
            if (Time.time > nextLook) { nextLook = Time.time + 0.5f; Look(); }
            OtherGuns();
            if (inside) { if (armed) Fire(); Keep(pm.player); }
            for (int i = flying.Count - 1; i >= 0; i--)
                if (!Fly(flying[i])) { Away(flying[i].Go); flying.RemoveAt(i); }
        }

        private static void Holding(bool want, PlayerManager pm)
        {
            if (buzzEnds > 0f && Time.time > buzzEnds) { buzzEnds = 0f; OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch); OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch); }
            if (!want)
            {
                if (mine != null && mine.Go != null) Object.Destroy(mine.Go);
                mine = null;
                nextHide = 0f;
                Unhide();
                return;
            }
            var hand = LeftHanded.Value ? pm.leftHandAnchor : pm.rightHandAnchor;
            if (hand == null) return;
            string colour = Colour(Me);
            int w = Mine;
            if (mine == null || mine.Go == null || mine.Colour != colour || mine.Kind != w)
            {
                if (mine != null && mine.Go != null) Object.Destroy(mine.Go);
                mine = Build(colour, w);
            }
            if (held != w) { held = w; ammo = Weapons[w].Mag; reloaded = 0f; }
            mine.Go.transform.SetPositionAndRotation(hand.position, hand.rotation);
            float full = Time.time < reloaded ? 1f - (reloaded - Time.time) / Weapons[w].Reload : ammo / (float)Weapons[w].Mag;
            mine.Bar.localScale = new Vector3(1f, 1f, Mathf.Clamp(full, 0.02f, 1f));
            if (hidLeft != LeftHanded.Value) { hidLeft = LeftHanded.Value; Unhide(); nextHide = 0f; }
            if (Time.time < nextHide) return;
            nextHide = Time.time + 0.3f;
            // The blade that is in this hand would stick out of the gun.
            foreach (var r in hand.GetComponentsInChildren<Renderer>())
                if (r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)) { r.enabled = false; hidden.Add(r); }
        }

        private static bool hidLeft;
        private static float nextHide;

        private static void Unhide()
        {
            if (hidden.Count == 0) return;
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
        }

        private static Gun Build(string colour, int kind)
        {
            var g = new Gun { Go = new GameObject("DoggoLeveling_PaintGun"), Colour = colour, Kind = kind };
            if (kind > 0)
            {
                foreach (var box in Weapons[kind].Boxes) Gym.Piece(g.Go, (Vector3)box[0], (Vector3)box[1], (string)box[2] ?? colour);
                var left = new GameObject("ammo");       // how much paint is left, on the back of the gun
                left.transform.SetParent(g.Go.transform, false);
                left.transform.localPosition = new Vector3(0f, 0.082f, -0.055f);
                Gym.Piece(left, new Vector3(0f, 0f, 0.05f), new Vector3(0.006f, 0.004f, 0.05f), "7CF08B");
                g.Bar = left.transform;
                return g;
            }
            Gym.Piece(g.Go, new Vector3(0f, 0.045f, 0.06f), new Vector3(0.022f, 0.032f, 0.12f), "2B3142");
            Gym.Piece(g.Go, new Vector3(0f, 0.055f, 0.29f), new Vector3(0.012f, 0.012f, 0.13f), "8A94A6");
            Gym.Piece(g.Go, new Vector3(0f, 0.055f, 0.41f), new Vector3(0.016f, 0.016f, 0.02f), colour);
            Gym.Piece(g.Go, new Vector3(0f, -0.03f, 0.02f), new Vector3(0.016f, 0.05f, 0.022f), "1C2130");
            Gym.Piece(g.Go, new Vector3(0f, -0.02f, 0.14f), new Vector3(0.014f, 0.04f, 0.016f), "1C2130");
            Gym.Piece(g.Go, new Vector3(0f, 0.03f, -0.13f), new Vector3(0.028f, 0.028f, 0.085f), "C6CDD8");
            Gym.Piece(g.Go, new Vector3(0f, 0.125f, 0.09f), new Vector3(0.036f, 0.036f, 0.06f), colour);
            Gym.Piece(g.Go, new Vector3(0f, 0.085f, 0.09f), new Vector3(0.014f, 0.012f, 0.016f), "1C2130");
            var bar = new GameObject("ammo");            // how much paint is left, on the back of the gun
            bar.transform.SetParent(g.Go.transform, false);
            bar.transform.localPosition = new Vector3(0f, 0.082f, -0.055f);
            Gym.Piece(bar, new Vector3(0f, 0f, 0.05f), new Vector3(0.006f, 0.004f, 0.05f), "7CF08B");
            g.Bar = bar.transform;
            return g;
        }

        private static void Fire()
        {
            if (mine == null || AoQMM.ModMenu.IsOpen || StaticVariables.killed) return;
            bool left = LeftHanded.Value;
            var gun = Weapons[mine.Kind];
            if (Time.time < reloaded) return;
            if (reloaded > 0f) { reloaded = 0f; ammo = gun.Mag; }
            if (ammo > gun.Mag) ammo = gun.Mag;
            if (ammo <= 0 || (ammo < gun.Mag && OVRInput.GetDown(left ? Raw.LHandTrigger : Raw.RHandTrigger))) { reloaded = Time.time + gun.Reload; Sfx.Me("reload", 0.5f); return; }
            var trigger = left ? Raw.LIndexTrigger : Raw.RIndexTrigger;
            if (!(gun.Hold ? OVRInput.Get(trigger) : OVRInput.GetDown(trigger)) || Time.time < nextShot || (on && Time.time < starts)) return;
            nextShot = Time.time + gun.Every;
            ammo--;
            var t = mine.Go.transform;
            Vector3 at = t.TransformPoint(new Vector3(0f, 0.055f, gun.Muzzle)), way = t.forward;
            // Not through a wall that the gun sticks out of.
            if (Wall(t.position, at, out var hit)) { Splat(hit.point, hit.normal, Colour(Me)); return; }
            int seed = UnityEngine.Random.Range(0, 65536);
            Shoot(Me, at, way, mine.Kind, seed);
            Link.SendOwn("shot", at - Gym.Place, way, mine.Kind, seed);
            bool strong = mine.Kind == 2 || mine.Kind == 4;
            OVRInput.SetControllerVibration(0.6f, strong ? 1f : 0.5f, left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch);
            buzzEnds = Time.time + (strong ? 0.12f : 0.06f);
        }

        private static void Shoot(int owner, Vector3 at, Vector3 way, int kind, int seed)
        {
            var gun = Weapons[kind];
            spreadSeed = unchecked((uint)seed);
            for (int i = 0; i < gun.Pellets; i++) Ball(owner, at, Spread(way, gun.Spread) * gun.Speed, gun.Drop);
            Sfx.Play("pop", at, kind == 2 || kind == 4 ? 1f : 0.8f, kind == 4 ? 5f : 2f, kind == 2 ? 0.6f : kind == 4 ? 0.45f : kind == 3 ? 1.25f : UnityEngine.Random.Range(0.92f, 1.08f));
        }

        private static void Ball(int owner, Vector3 at, Vector3 speed, float drop)
        {
            if (flying.Count > 160) return;
            GameObject g = null;
            while (spare.Count > 0 && g == null) { g = spare[spare.Count - 1]; spare.RemoveAt(spare.Count - 1); }
            if (g == null)
            {
                g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.name = "DoggoLeveling_Paint";
                g.transform.localScale = Vector3.one * 0.075f;
            }
            g.GetComponent<Renderer>().sharedMaterial = Gym.Paint(Colour(owner));
            g.transform.position = at;
            g.SetActive(true);
            flying.Add(new Pellet { Go = g, At = at, Way = speed, Owner = owner, Ends = Time.time + Lasts, Drop = drop });
        }

        private static void Away(GameObject g) { if (g == null) return; g.SetActive(false); spare.Add(g); }

        /// <summary>One step of a ball of paint. False = it is gone.</summary>
        private static bool Fly(Pellet p)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (p.Go == null || Time.time > p.Ends) return false;
            p.Way += Vector3.down * (p.Drop * dt);
            Vector3 to = p.At + p.Way * dt;
            bool wall = Wall(p.At, to, out var hit);
            Vector3 end = wall ? hit.point : to;
            if (NewGames.Pellet(p.At, end, p.Owner == Me)) return false;
            var pm = PlayerManager.instance;
            if (p.Owner != Me && Gym.Inside && pm != null && pm.centerEyeAnchor != null && Touches(p.At, end, pm.centerEyeAnchor.transform.position))
            {
                if (Enemy(p.Owner)) Painted(p.Owner);
                Splash(end, Colour(p.Owner), 4);
                return false;
            }
            foreach (var kv in players)
            {
                if (kv.Key == p.Owner || kv.Value == null || !Link.Head(kv.Value, out var head) || !Touches(p.At, end, head)) continue;
                Splash(end, Colour(p.Owner), 4);
                if (p.Owner == Me && Enemy(kv.Key) && (!on || Time.time >= starts)) Got(kv.Key);
                return false;
            }
            if (wall) { Splat(hit.point, hit.normal, Colour(p.Owner)); return false; }
            p.At = to;
            p.Go.transform.position = to;
            return true;
        }

        /// <summary>I hit someone. What I see counts, so I tell their game.</summary>
        private static void Got(int actor)
        {
            if (outs.TryGetValue(actor, out float until) && Time.time < until + Protected) return;
            if (toldHit.TryGetValue(actor, out float t) && Time.time < t) return;
            toldHit[actor] = Time.time + 0.4f;
            Sfx.Me("splat", 0.7f);
            Link.SendOwnTo(actor, "painthit");
        }

        /// <summary>Drops of paint flying off.</summary>
        private static void Splash(Vector3 at, string colour, int count)
        {
            Sfx.Play("splat", at, 0.7f, 2f, UnityEngine.Random.Range(0.9f, 1.15f));
            for (int i = 0; i < count; i++)
            {
                Vector3 way = (UnityEngine.Random.insideUnitSphere + Vector3.up * 0.4f).normalized;
                if (Wall(at, at + way * 2.5f + Vector3.down * 1.2f, out var hit)) Splat(hit.point, hit.normal, colour);
            }
        }

        private static bool Touches(Vector3 from, Vector3 to, Vector3 head)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt((to - from).magnitude / 0.15f), 1, 40);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / (float)steps), body = head;
                body.y = Mathf.Clamp(p.y, head.y - 1.5f, head.y + 0.1f);
                if ((p - body).sqrMagnitude < 0.36f * 0.36f) return true;
            }
            return false;
        }

        /// <summary>Only walls and floors of the map, not players or balls.</summary>
        internal static bool Wall(Vector3 from, Vector3 to, out RaycastHit first)
        {
            first = default(RaycastHit);
            Vector3 way = to - from;
            int n = Physics.RaycastNonAlloc(from, way.normalized, hits, way.magnitude, ~0, QueryTriggerInteraction.Ignore);
            float near = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (hits[i].distance < near && Gym.Part(hits[i].collider)) { near = hits[i].distance; first = hits[i]; }
            return near < float.MaxValue;
        }

        private static void Splat(Vector3 at, Vector3 normal, string colour)
        {
            if (!splatPaint.TryGetValue(colour, out var mat) || mat == null)
            {
                mat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default")) { mainTexture = Pics.Get("p_splat"), color = Skins.Rgb(Convert.ToInt32(colour, 16)), hideFlags = HideFlags.HideAndDontSave };
                splatPaint[colour] = mat;
            }
            GameObject g = null;
            if (splats.Count >= MostSplats) g = splats.Dequeue();            // the oldest one moves
            if (g == null)
            {
                g = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.name = "splat";
                g.transform.SetParent(Gym.Root, true);
            }
            g.GetComponent<Renderer>().sharedMaterial = mat;
            // A quad is seen from behind its own forward.
            g.transform.SetPositionAndRotation(at + normal * UnityEngine.Random.Range(0.012f, 0.03f), Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f)));
            g.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.35f, 0.65f);
            splats.Enqueue(g);
        }

        private static void Painted(int by)
        {
            if (Time.time < mySafe || !Gym.Inside || !Here || (on && (Time.time < starts || !team.ContainsKey(Me)))) return;
            if (on) { if (Games.Host) Point(Me, by); else Link.SendOwn("painted", by); }
            Down(by, true);
        }

        /// <summary>I am knocked out: paint on my screen, no gun for a moment, and back to a start place.</summary>
        internal static void Down(int by, bool paint)
        {
            if (Time.time < mySafe) return;
            mySafe = Time.time + OutTime + Protected;
            outEnds = Time.time + OutTime;
            ammo = Weapons[Mine].Mag;
            reloaded = 0f;
            var pm = PlayerManager.instance;
            Vector3 was = pm != null && pm.centerEyeAnchor != null ? pm.centerEyeAnchor.transform.position - Gym.Place : Vector3.zero;
            Sfx.Me("ko", 0.8f);
            OVRInput.SetControllerVibration(0.4f, 1f, OVRInput.Controller.RTouch);
            OVRInput.SetControllerVibration(0.4f, 1f, OVRInput.Controller.LTouch);
            buzzEnds = Time.time + 0.35f;
            if (paint) Dirty(Colour(by));
            int side = Ctf.On ? Ctf.Side(Me) : on && style != GunStyle && team.TryGetValue(Me, out int t) ? t : UnityEngine.Random.Range(0, 2);
            Admin.Place(Gym.Place + Gym.Spot(side < 0 ? 0 : side, UnityEngine.Random.Range(0, 5)), true);
            Plugin.Show($"{Games.Name(by)} knocked you out!");
            outs[Me] = Time.time + OutTime;
            if (!paint) return;                          // a touch in capture the flag: the host tells everyone
            Link.SendOwn("paintko", by, was);
            Knocked(Me, by, was);
        }

        /// <summary>Everyone sees who was knocked out.</summary>
        private static void Knocked(int who, int by, Vector3 at)
        {
            outs[who] = Time.time + OutTime;
            if (who != Me) Splash(Gym.Place + at, Colour(by), 9);
            if (by == Me && who != Me) Progress.PaintKnockout();
            if (on) return;                              // in a game the host says so
            knocked.TryGetValue(by, out int n);
            knocked[by] = n + 1;
            if (who != Me && Gym.Inside) Plugin.Show(by == Me ? $"You knocked out {Games.Name(who)}!" : $"{Games.Name(by)} knocked out {Games.Name(who)}");
        }

        private static void Dirty(string colour)
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.centerEyeAnchor == null || Pics.Get("p_splat") == null) return;
            Wash();
            for (int i = 0; i < 5; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.name = "DoggoLeveling_PaintOnScreen";
                g.transform.SetParent(pm.centerEyeAnchor.transform, false);
                Vector2 off = i == 0 ? Vector2.zero : UnityEngine.Random.insideUnitCircle * 0.34f;
                g.transform.localPosition = new Vector3(off.x, off.y, 0.62f + 0.01f * i);
                g.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
                g.transform.localScale = Vector3.one * (i == 0 ? 0.62f : UnityEngine.Random.Range(0.2f, 0.42f));
                var c = Skins.Rgb(Convert.ToInt32(colour, 16));
                g.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default")) { mainTexture = Pics.Get("p_splat"), color = c, hideFlags = HideFlags.HideAndDontSave };
                onScreen.Add(g);
            }
            screenEnds = Time.time + 2f;
        }

        private static void Wash() { foreach (var g in onScreen) if (g != null) { Object.Destroy(g.GetComponent<Renderer>().sharedMaterial); Object.Destroy(g); } onScreen.Clear(); }

        /// <summary>The paint on my screen runs down and fades.</summary>
        private static void Screen()
        {
            if (onScreen.Count == 0) return;
            float rest = screenEnds - Time.time;
            if (rest <= 0f) { Wash(); return; }
            foreach (var g in onScreen)
            {
                if (g == null) continue;
                var m = g.GetComponent<Renderer>().sharedMaterial;
                var c = m.color;
                c.a = Mathf.Clamp01(rest / 1.2f);
                m.color = c;
                g.transform.localPosition += Vector3.down * (0.035f * Time.deltaTime);
            }
        }

        /// <summary>Not into the base of the other team.</summary>
        private static void Keep(GameObject player)
        {
            if (!on || style != TeamStyle || !Gym.Paints || !team.TryGetValue(Me, out int side)) return;
            var body = player.GetComponent<CharacterController>();
            if (body == null || !body.enabled) return;
            float x = player.transform.position.x - Gym.Place.x, push = side == 0 && x < -31.5f ? -31.5f - x : side == 1 && x > 31.5f ? 31.5f - x : 0f;
            if (push != 0f) body.Move(new Vector3(Mathf.Clamp(push, -0.5f, 0.5f), 0f, 0f));
        }

        // ---- other players' guns ----

        private static readonly System.Reflection.FieldInfo fLeft = Safe.Field(typeof(NetworkCosmetics), "leftHandle"), fRight = Safe.Field(typeof(NetworkCosmetics), "rightHandle");
        private static readonly Dictionary<int, NetworkCosmetics> looks = new Dictionary<int, NetworkCosmetics>();

        private static void Look()
        {
            players.Clear(); looks.Clear();
            if (!PhotonNetwork.InRoom) return;
            foreach (var na in Object.FindObjectsOfType<NetworkAssign>())
                if (na.photonView != null && !na.photonView.IsMine && Link.Head(na, out var head) && Gym.Contains(head)) players[na.photonView.OwnerActorNr] = na;
            foreach (var nc in Object.FindObjectsOfType<NetworkCosmetics>())
                if (nc.photonView != null && !nc.photonView.IsMine && players.ContainsKey(nc.photonView.OwnerActorNr)) looks[nc.photonView.OwnerActorNr] = nc;
            foreach (int a in new List<int>(guns.Keys))
                if (!looks.ContainsKey(a) || guns[a].Go == null || guns[a].Colour != Colour(a) || guns[a].Kind != GunOf(a)) { if (guns[a].Go != null) Object.Destroy(guns[a].Go); guns.Remove(a); }
        }

        /// <summary>Which gun that player holds.</summary>
        private static int GunOf(int actor)
        {
            if (on && style == GunStyle) return LadderGun(actor);
            if (on && plainOnly || !PhotonNetwork.InRoom) return 0;
            var who = PhotonNetwork.CurrentRoom.GetPlayer(actor);
            return who != null && who.CustomProperties != null && who.CustomProperties.ContainsKey("dgGun") && who.CustomProperties["dgGun"] is int w && w > 0 && w < Weapons.Length ? w : 0;
        }

        private static void OtherGuns()
        {
            foreach (var kv in looks)
            {
                if (kv.Value == null) continue;
                bool left = PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.GetPlayer(kv.Key)?.CustomProperties?["dgLeft"] is bool l && l;
                var handle = Safe.Get<MeshRenderer>(kv.Value, left ? fLeft : fRight);
                if (handle == null) continue;
                if (!guns.TryGetValue(kv.Key, out var g)) guns[kv.Key] = g = Build(Colour(kv.Key), GunOf(kv.Key));
                if (g.Go == null) continue;
                bool show = (!outs.TryGetValue(kv.Key, out float until) || Time.time > until) && !IsProp(kv.Key);
                if (show && Gym.Kind == "lobby") show = players.TryGetValue(kv.Key, out var there) && there != null && Link.Head(there, out var where) && NewGames.Counter(where - Gym.Place);
                if (g.Go.activeSelf != show) g.Go.SetActive(show);
                g.Go.transform.SetPositionAndRotation(handle.transform.position, Quaternion.LookRotation(-handle.transform.forward, handle.transform.up));     // the blade points along -z
            }
        }

        // ---- messages ----

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            switch (what)
            {
                case "shot":
                    if (Here && d.Length > 2 && d[1] is Vector3 at && d[2] is Vector3 way && at.sqrMagnitude < 10000f && way.sqrMagnitude > 0.5f && Link.Ready(from, "shot", 0.07f))
                    {
                        shotAt[from.ActorNumber] = Time.time;
                        int kind = d.Length > 3 && d[3] is int k && k > 0 && k < Weapons.Length ? k : 0;
                        Shoot(from.ActorNumber, Gym.Place + at, way.normalized, kind, d.Length > 4 && d[4] is int seed ? seed : 1);
                    }
                    return true;
                case "painthit":                         // they saw their paint hit me
                    if (Here && Gym.Inside && Enemy(from.ActorNumber) && shotAt.TryGetValue(from.ActorNumber, out float shot) && Time.time - shot < Lasts + 1.5f) Painted(from.ActorNumber);
                    return true;
                case "paintko":
                    if (Gym.Here && d.Length > 2 && d[1] is int winner && d[2] is Vector3 where && where.sqrMagnitude < 10000f && Link.Ready(from, "paintko", 1f)) Knocked(from.ActorNumber, winner, where);
                    return true;
                case "painted":
                    if (Games.Host && d.Length > 1 && d[1] is int by) Point(from.ActorNumber, by);
                    return true;
                case "paint":
                    if (!from.IsMasterClient || d.Length < 5 || !(d[1] is bool now) || !(d[2] is int[] who) || !(d[3] is int[] teams) || !(d[4] is float wait) || who.Length != teams.Length || who.Length > 64) return true;
                    bool fresh = !on && now;
                    on = now;
                    heard = Time.time;
                    starts = Time.time + Mathf.Clamp(wait, 0f, 60f);
                    team.Clear();
                    plainOnly = d.Length > 5 && d[5] is bool plain && plain;
                    for (int i = 0; i < who.Length; i++) team[who[i]] = teams[i] == 0 ? 0 : 1;
                    style = now && d.Length > 6 && d[6] is int how ? how : TeamStyle;
                    level.Clear();
                    if (d.Length > 7 && d[7] is int[] steps && steps.Length == who.Length) for (int i = 0; i < who.Length; i++) level[who[i]] = steps[i];
                    if (fresh && style == PropStyle && team.ContainsKey(Me)) Plugin.Show(IsProp(Me) ? "Hide! You look like a thing now. Left trigger = another thing" : "You seek! Wait at your side until they have hidden");
                    if (fresh && team.TryGetValue(Me, out int side)) { ammo = Weapons[Mine].Mag; if (Gym.Paints && style == TeamStyle) Plugin.Show("Paintball! You are on " + (side == 0 ? "Red" : "Blue")); }
                    return true;
            }
            return false;
        }

        internal static void SlowTick() { if (LeftHanded != null && PhotonNetwork.InRoom) { Link.Publish("dgLeft", LeftHanded.Value); Link.Publish("dgGun", Mine); } }
    }
}
