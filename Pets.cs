// Pets that follow you. Bought with coins, a few come from awards. They only look nice: no help in a fight.
// What they look like is in art/pets.txt. Players with DoggoLeveling see each other's pets.
using System;
using System.Collections.Generic;
using System.Globalization;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal sealed class Pet
    {
        internal struct Part { internal char Shape, Group; internal Vector3 At, Size, Turn; internal int Colour; internal bool Coarse; }

        internal string Id, Name, Moves;                 // moves: walk, hop or fly
        internal string Skin;                            // a picture with a strip for each colour, instead of plain colours
        internal bool Glows;                             // its bright, warm colours shine by themselves, like lava
        internal int Price, Need;                        // need = this many awards instead of coins
        internal string Boss;                            // a small boss (BossPets.cs): his name in the save. You get it for beating him on hard, never for coins
        internal Dictionary<char, Vector3> Pivots = new Dictionary<char, Vector3>();
        internal List<Part> Parts = new List<Part>();
    }

    internal static class Pets
    {
        private const string Key = "dgPet", AtKey = "dgPetAt", SizeKey = "dgPetSize";
        private const float Away = 1.7f;                 // so far from you, all the way around

        internal static Pet[] All = new Pet[0];          // your choice is saved as the place in this list + 1, so only add at the end
        internal static ConfigEntry<bool> Show;
        internal static ConfigEntry<float> Size;
        internal static ConfigEntry<int> Angle;

        internal static void Init()
        {
            var c = Plugin.Cfg;
            Show = c.Bind("Pets", "ShowMyPet", true, "Show the pet that follows you.");
            Size = c.Bind("Pets", "Size", 1f, new ConfigDescription("How big your pet is, for everyone.", new AcceptableValueRange<float>(0.5f, 2f)));
            Angle = c.Bind("Pets", "Around", -1, new ConfigDescription("Where your pet is around you, in degrees: 0 in front, 90 right, 180 behind, 270 left.", new AcceptableValueRange<int>(-1, 359)));
            var left = c.Bind("Pets", "OnTheLeft", false, "Old: is now \"Around\".");
            if (Angle.Value < 0) Angle.Value = left.Value ? 330 : 30;       // the first time: the side it was on
            if (left.Value) left.Value = false;
            AoQMM.ModMenu.HideInAutoConfig(left);
            var l = new List<Pet>(Read(Pics.Lines("pets.txt")));
            BossPets.AddTo(l);
            All = l.ToArray();
        }

        internal static int Around => Angle.Value < 0 ? 30 : Angle.Value;
        private static readonly string[] sides = { "In front", "Front right", "Right", "Back right", "Behind you", "Back left", "Left", "Front left" };
        /// <summary>An angle around you in words.</summary>
        internal static string Side(int angle) => sides[((angle % 360 + 360) % 360 * 2 + 45) / 90 % 8];

        // ---- the list ----

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        internal static Pet[] Read(string[] lines)
        {
            var l = new List<Pet>();
            Pet pet = null;
            foreach (var raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var a = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (a[0] == "pet")
                {
                    var f = line.Substring(4).Split('|');
                    l.Add(pet = new Pet { Id = f[0], Name = f[1], Moves = f[2], Price = int.Parse(f[3]), Need = int.Parse(f[4]) });
                }
                else if (a[0] == "p") pet.Pivots[a[1][0]] = new Vector3(F(a[2]), F(a[3]), F(a[4]));
                else if (a[0] == "like")                 // the shape of another one, in other colours
                {
                    var from = l.Find(x => x.Id == a[1]);
                    var swap = new Dictionary<int, int>();
                    for (int i = 2; i < a.Length; i++) { var two = a[i].Split('>'); swap[Convert.ToInt32(two[0], 16)] = Convert.ToInt32(two[1], 16); }
                    pet.Pivots = from.Pivots;
                    foreach (var one in from.Parts)
                    {
                        var part = one;
                        if (swap.TryGetValue(part.Colour, out int other)) part.Colour = other;
                        pet.Parts.Add(part);
                    }
                }
                else
                {
                    var part = new Pet.Part
                    {
                        Shape = a[0][0], Group = a[1][0], At = new Vector3(F(a[2]), F(a[3]), F(a[4])), Size = new Vector3(F(a[5]), F(a[6]), F(a[7])),
                        Turn = new Vector3(F(a[8]), F(a[9]), F(a[10])), Colour = Convert.ToInt32(a[11], 16)
                    };
                    pet.Parts.Add(part);
                    if (a[0].Length < 2) continue;       // with a * the other side gets one too
                    part.At.x = -part.At.x;
                    part.Turn.y = -part.Turn.y;
                    part.Turn.z = -part.Turn.z;
                    part.Group = part.Group == 'r' ? 'l' : part.Group == '1' ? '2' : part.Group == '2' ? '1' : part.Group;
                    pet.Parts.Add(part);
                }
            }
            return l.ToArray();
        }

        // ---- shop ----

        internal static bool Have(Pet p) => Progress.Get("own_pet_" + p.Id) == 1 || p.Boss != null && BossPets.Wins(p) >= BossPets.Need || (p.Need > 0 && Progress.AwardsGot >= p.Need);
        internal static int Bought { get { int c = 0; foreach (var p in All) if (p.Boss == null && Progress.Get("own_pet_" + p.Id) == 1) c++; return c; } }
        internal static int ForSale { get { int c = 0; foreach (var p in All) if (p.Need == 0 && p.Boss == null) c++; return c; } }

        internal static Pet Mine
        {
            get
            {
                int i = Progress.Get("wear_pet") - 1;
                return i >= 0 && i < All.Length && Have(All[i]) ? All[i] : null;
            }
        }

        internal static void Buy(Pet p)
        {
            if (p.Need > 0 || p.Boss != null || Have(p) || !Progress.Spend(p.Price)) return;
            Progress.Unlock("own_pet_" + p.Id);
            Call(p);
        }

        internal static void Call(Pet p)
        {
            if (!Have(p)) return;
            Progress.Put("wear_pet", Array.IndexOf(All, p) + 1);
            Show.Value = true;
            next = 0f;
            Plugin.Say(p.Name + " follows you now");
        }

        internal static void SendHome()
        {
            Progress.Put("wear_pet", 0);
            next = 0f;
            Plugin.Say("Your pet went home");
        }

        // ---- following ----

        private sealed class Follower
        {
            internal Pet Pet;
            internal GameObject Go;
            internal BossPets.Body Body;                 // only the small bosses
            internal NetworkAssign Owner;                // whose pet it is
            internal bool Mine;
            internal readonly Dictionary<char, Transform> Moving = new Dictionary<char, Transform>();
            internal Vector3 Pos, LastHead;
            internal float Side, Facing, Speed, Pace, Phase, Ground, NextLook, Cheer = -9f;
            internal bool Placed, OnGround, Turning;
            internal int Around = 30;                    // where it stays, and how big it is: its owner's choice
            internal float Size = 1f;
            internal Vector3 Told;                       // where its owner sees it
            internal float ToldFacing, Heard = -99f;
        }

        private static readonly Dictionary<int, Follower> all = new Dictionary<int, Follower>();      // by player number, 0 = mine
        private static readonly List<int> gone = new List<int>();
        private static float next;

        internal static void Clear() { foreach (var f in all.Values) f.Body?.Drop(); all.Clear(); next = 0f; }        // the objects go with the level

        /// <summary>Other graphics: all shapes and colours are made again.</summary>
        internal static void Redo()
        {
            foreach (var f in all.Values) { if (f.Go != null) Object.Destroy(f.Go); f.Body?.Drop(); }
            all.Clear();
            meshes.Clear();
            paint.Clear();
            next = 0f;
        }

        /// <summary>My pet is happy about a kill.</summary>
        internal static void Cheer()
        {
            if (!all.TryGetValue(0, out var f)) return;
            f.Cheer = Time.time;
            if (f.Placed && PhotonNetwork.InRoom && Show.Value) Link.SendOwn("petpos", f.Pos, f.Facing, true);
        }

        // ---- the same place for everyone ----

        private static float nextTell, nextWord;
        private static Vector3 toldPos;
        private static float toldFacing;
        private static int calm;

        /// <summary>My pet is here. About 6 times a second while it moves, surely when it stops, and now and then for who came later.</summary>
        private static void Tell(Follower f)
        {
            float now = Time.unscaledTime;
            if (now < nextTell || !PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom.PlayerCount < 2) return;
            nextTell = now + 0.16f;
            bool moved = (f.Pos - toldPos).sqrMagnitude > 0.0025f || Mathf.Abs(Mathf.DeltaAngle(f.Facing, toldFacing)) > 6f;
            if (moved) calm = 0;
            else if (++calm != 2 && now < nextWord) return;
            toldPos = f.Pos;
            toldFacing = f.Facing;
            nextWord = now + 2f;
            if (calm == 2) Link.SendOwn("petpos", f.Pos, f.Facing); else Link.SendFast("petpos", f.Pos, f.Facing);
        }

        /// <summary>True if the message was this one.</summary>
        internal static bool Message(Photon.Realtime.Player from, string what, object[] d)
        {
            if (what != "petpos") return false;
            if (d.Length < 3 || !(d[1] is Vector3 at) || !(d[2] is float turn) || !(at.sqrMagnitude < 1e10f) || !(Mathf.Abs(turn) < 1e6f) || !all.TryGetValue(from.ActorNumber, out var f)) return true;
            bool joy = d.Length > 3 && d[3] is bool b && b;
            if (!joy && !Link.Ready(from, "petpos", 0.05f)) return true;
            if (joy && Link.Ready(from, "petjoy", 0.3f)) f.Cheer = Time.time;
            f.Told = at;
            f.ToldFacing = turn % 360f;
            f.Heard = Time.time;
            return true;
        }

        private static Color dimmed = Color.white;

        internal static void Tick()
        {
            if (Show == null || All.Length == 0) return;
            if (Time.unscaledTime > next) { next = Time.unscaledTime + 1f; Look(); }
            var soft = Sky.Soft;
            if (soft != dimmed)                                // by day in Utgard a white pet would be only white
            {
                dimmed = soft;
                foreach (var m in BossPets.With(paint.Values)) if (m != null) foreach (var c in new[] { "_Color", "_BaseColor" }) if (m.HasProperty(c)) m.SetColor(c, soft);
            }
            var pm = PlayerManager.instance;
            foreach (var f in all.Values)
            {
                if (f.Go == null) continue;
                if (Paintball.Hunt) { if (f.Go.activeSelf) f.Go.SetActive(false); continue; }        // prop hunt: a pet would show where someone hides
                if (!f.Go.activeSelf) f.Go.SetActive(true);
                if (!f.Mine) { if (f.Owner != null && Link.Head(f.Owner, out var head)) Move(f, head, Link.HeadPose(f.Owner, out _, out var turned) ? Yaw(turned * Vector3.forward, f.Side) : f.Owner.transform.eulerAngles.y, f.Owner.transform); }
                else if (pm != null && pm.centerEyeAnchor != null)
                {
                    f.Around = Around;
                    f.Size = Size.Value;
                    Move(f, pm.centerEyeAnchor.transform.position, pm.centerEyeAnchor.transform.eulerAngles.y, pm.player != null ? pm.player.transform : null);
                    if (f.Placed) Tell(f);
                }
            }
        }

        private static float Yaw(Vector3 way, float before) { way.y = 0f; return way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way).eulerAngles.y : before; }

        /// <summary>Once a second: who has which pet.</summary>
        private static void Look()
        {
            var mine = Mine;
            var want = new Dictionary<int, Pet>();
            var owners = new Dictionary<int, NetworkAssign>();
            if (mine != null && Show.Value) want[0] = mine;
            if (PhotonNetwork.InRoom)
            {
                Link.Publish(Key, mine != null && Show.Value ? mine.Id : "");
                Link.Publish(AtKey, Around);
                Link.Publish(SizeKey, Mathf.RoundToInt(Size.Value * 100f));
                if (Link.Is(Link.See))
                    foreach (var na in Lists.Of<NetworkAssign>(1f))
                    {
                        var pv = na.photonView;
                        if (pv == null || pv.IsMine || pv.Owner == null || pv.Owner.CustomProperties == null || owners.ContainsKey(pv.OwnerActorNr)) continue;
                        if (!pv.Owner.CustomProperties.TryGetValue(Key, out object o) || !(o is string id) || id.Length == 0) continue;
                        var pet = Array.Find(All, p => p.Id == id);
                        if (pet == null) continue;
                        want[pv.OwnerActorNr] = pet;
                        owners[pv.OwnerActorNr] = na;
                    }
            }
            gone.Clear();
            foreach (var kv in all)
                if (kv.Value.Go == null || !want.TryGetValue(kv.Key, out var pet) || pet != kv.Value.Pet || (kv.Key != 0 && owners[kv.Key] != kv.Value.Owner)) gone.Add(kv.Key);
            foreach (int k in gone)
            {
                if (all[k].Go != null) Object.Destroy(all[k].Go);
                all[k].Body?.Drop();
                all.Remove(k);
            }
            foreach (var kv in want)
            {
                if (all.ContainsKey(kv.Key)) continue;
                var f = Make(kv.Value);
                if (f == null) return;                   // no material yet, again in a second
                f.Mine = kv.Key == 0;
                owners.TryGetValue(kv.Key, out f.Owner);
                all[kv.Key] = f;
            }
            foreach (var kv in all)
            {
                if (kv.Key == 0 || !owners.TryGetValue(kv.Key, out var na) || na == null || na.photonView == null || na.photonView.Owner == null) continue;
                var props = na.photonView.Owner.CustomProperties;
                kv.Value.Around = props.TryGetValue(AtKey, out object a) && a is int turn ? Mathf.Clamp(turn, 0, 359) : 30;
                kv.Value.Size = props.TryGetValue(SizeKey, out object b) && b is int big ? Mathf.Clamp(big, 50, 200) * 0.01f : 1f;
            }
        }

        private static readonly RaycastHit[] hits = new RaycastHit[16];

        private static void Move(Follower f, Vector3 head, float yaw, Transform owner)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            bool mine = f.Mine, flies = f.Pet.Moves == "fly";
            Vector3 way = head - f.LastHead;
            f.LastHead = head;
            if (!f.Placed || way.magnitude > 15f) { f.Side = yaw; f.Speed = 0f; way = Vector3.zero; }

            // It stays where it is while you look around, and only comes along when you really turn.
            float off = Mathf.Abs(Mathf.DeltaAngle(f.Side, yaw));
            if (off > 50f) f.Turning = true; else if (off < 6f) f.Turning = false;
            if (f.Turning) f.Side = Mathf.LerpAngle(f.Side, yaw, 1f - Mathf.Exp(-3f * dt));
            f.Speed = Mathf.Lerp(f.Speed, way.magnitude / dt, 1f - Mathf.Exp(-6f * dt));
            // Another player's: where they see it themselves. When they fly, their picture here is late, so it stays at the same side of them instead.
            float fast = Mathf.Clamp01((f.Speed - 3f) / 5f), told = !mine && Time.time - f.Heard < 5f ? 1f - fast : 0f;
            if (told > 0.9f) { var side = f.Told - head; side.y = 0f; if (side.magnitude > 0.8f && side.magnitude < 3f) f.Side = Mathf.LerpAngle(f.Side, Yaw(side, f.Side) - f.Around, 1f - Mathf.Exp(-3f * dt)); }

            Vector3 goal = head + Quaternion.Euler(0f, f.Side + f.Around, 0f) * new Vector3(0f, 0f, Away);
            if (Time.time > f.NextLook)
            {
                f.NextLook = Time.time + 0.1f;
                f.OnGround = false;
                int n = Physics.RaycastNonAlloc(goal, Vector3.down, hits, 3.2f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = hits[i].collider;            // not on players or titans
                    if (c == null || c.attachedRigidbody != null || c is CharacterController || (owner != null && c.transform.IsChildOf(owner))) continue;
                    if (f.OnGround && hits[i].point.y <= f.Ground) continue;
                    f.OnGround = true;
                    f.Ground = hits[i].point.y;
                }
            }
            bool walks = f.OnGround && f.Speed < 14f && !flies;
            goal.y = walks ? f.Ground : f.OnGround && flies ? Mathf.Max(f.Ground + 0.4f, head.y - 0.65f) : head.y - 0.8f;
            if (told > 0f) goal = Vector3.Lerp(goal, f.Told, told);

            Vector3 before = f.Pos;
            if (!f.Placed || (goal - f.Pos).magnitude > 25f) { f.Pos = before = goal; f.Facing = yaw; f.Placed = true; }
            f.Pos += way * (0.92f * fast);               // at hook speed it has to keep up
            f.Pos = Vector3.Lerp(f.Pos, goal, 1f - Mathf.Exp((told > 0.5f ? -9f : -4f) * dt));
            if (walks) f.Pos.y = Mathf.Lerp(f.Pos.y, goal.y, 1f - Mathf.Exp(-12f * dt));

            Vector3 step = f.Pos - before;
            step.y = 0f;
            f.Pace = Mathf.Lerp(f.Pace, step.magnitude / dt, 1f - Mathf.Exp(-8f * dt));
            Vector3 look = f.Pace > 0.5f ? step : head - f.Pos;                 // where it goes, or at its owner
            look.y = 0f;
            if (told > 0.5f) f.Facing = Mathf.LerpAngle(f.Facing, f.ToldFacing, 1f - Mathf.Exp(-9f * dt));
            else if (look.sqrMagnitude > 1e-6f) f.Facing = Mathf.LerpAngle(f.Facing, Quaternion.LookRotation(look).eulerAngles.y, 1f - Mathf.Exp(-6f * dt));

            // ---- how it moves ----
            float busy = Mathf.Clamp01(f.Pace / 1.2f), t = Time.time;
            f.Phase += dt * (6f + Mathf.Min(f.Pace, 5f) * 2.4f);
            float up = 0f, lean = 0f, swing = 0f, size = f.Size;
            if (!walks) { up = Mathf.Sin(t * 2.2f) * 0.05f; lean = Mathf.Min(f.Speed, 20f) * 0.9f; swing = Mathf.Sin(t * 6f) * 14f; }
            else if (f.Pet.Moves == "hop") { up = Mathf.Abs(Mathf.Sin(f.Phase)) * 0.13f * busy; lean = Mathf.Cos(f.Phase) * 10f * busy; }
            else { up = Mathf.Abs(Mathf.Sin(f.Phase)) * 0.02f * busy; swing = Mathf.Sin(f.Phase) * 32f * busy; }
            float spin = 0f, joy = (t - f.Cheer) / 0.7f;
            if (joy >= 0f && joy < 1f) { up += Mathf.Sin(joy * Mathf.PI) * 0.35f; spin = 360f * Mathf.SmoothStep(0f, 1f, joy); }
            float flap = Mathf.Sin(t * (f.Pet.Id == "bee" ? 55f : 11f)) * 32f;
            f.Go.transform.SetPositionAndRotation(f.Pos + Vector3.up * up * size, Quaternion.Euler(lean, f.Facing + spin, 0f));
            f.Go.transform.localScale = Vector3.one * size;
            if (f.Body != null) { f.Body.Move(flies ? 1f : walks ? busy : 0.6f, flies ? 1.3f + Mathf.Min(f.Speed, 10f) * 0.12f : walks ? Mathf.Min(f.Pace / (0.55f * size), 2.4f) : 1f, dt, head, f.Pos); return; }
            Turn(f, 'l', 0f, 0f, flies ? -flap : -Mathf.Abs(swing) * 0.5f);
            Turn(f, 'r', 0f, 0f, flies ? flap : Mathf.Abs(swing) * 0.5f);
            Turn(f, 't', 0f, Mathf.Sin(t * (busy > 0.3f ? 6f : 11f)) * 22f, 0f);
            Turn(f, '1', swing, 0f, 0f);
            Turn(f, '2', -swing, 0f, 0f);
        }

        private static void Turn(Follower f, char part, float x, float y, float z)
        {
            if (f.Moving.TryGetValue(part, out var tr) && tr != null) tr.localRotation = Quaternion.Euler(x, y, z);
        }

        // ---- building one ----

        private static readonly Dictionary<string, Material> paint = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        private static Follower Make(Pet pet)
        {
            var mat = pet.Boss != null ? BossPets.Paint(pet) : Paint(pet);
            if (mat == null) return null;
            if (pet.Boss != null)
            {
                var body = BossPets.Make(pet);
                if (body == null) return null;
                var one = new Follower { Pet = pet, Body = body, Go = new GameObject("DoggoLeveling_Pet_" + pet.Id) };
                one.Go.AddComponent<MeshFilter>().sharedMesh = body.Mesh;
                one.Go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                return one;
            }
            var f = new Follower { Pet = pet, Go = new GameObject("DoggoLeveling_Pet_" + pet.Id) };
            foreach (char group in "blrt12")
            {
                if (!pet.Parts.Exists(p => p.Group == group)) continue;
                var g = new GameObject(group.ToString());
                g.transform.SetParent(f.Go.transform, false);
                g.transform.localPosition = Pivot(pet, group);
                g.AddComponent<MeshFilter>().sharedMesh = Shape(pet, group);
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                if (group != 'b') f.Moving[group] = g.transform;
            }
            return f;
        }

        private static Vector3 Pivot(Pet pet, char group) => pet.Pivots.TryGetValue(group, out var v) ? v : Vector3.zero;

        private static List<int> Colours(Pet pet)
        {
            var l = new List<int>();
            foreach (var p in Detail.Parts(pet)) if (!l.Contains(p.Colour)) l.Add(p.Colour);
            return l;
        }

        /// <summary>One small picture with a stripe for each colour, a bit darker at the bottom, on the game's plain handle material.</summary>
        internal static Material Paint(Pet pet)
        {
            if (paint.TryGetValue(pet.Id, out var mat) && mat != null) return mat;
            var rig = Object.FindObjectOfType<Cosmetics>();
            if (rig == null || rig.handleMat == null || rig.handleMat.Length < 2 || rig.handleMat[1] == null) return null;
            if (pet.Skin != null) return paint[pet.Id] = Painted(rig.handleMat[1], pet.Skin, pet.Skin + "_glow");
            var colours = Colours(pet);
            Texture2D t;
            if (Detail.Fancy) t = Detail.Strips(colours, pet.Glows, pet.Id);
            else
            {
                int w = colours.Count * 8;
                t = new Texture2D(w, 16, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < 16; y++) { var c = Skins.Rgb(colours[x / 8]) * Mathf.Lerp(pet.Glows ? 0.9f : 0.72f, 1f, y / 15f); c.a = !pet.Glows ? 1f : c.r > 0.6f && c.b < 0.72f ? 0.9f : c.b > 0.75f ? 0.6f : 0.04f; t.SetPixel(x, y, c); }
                t.Apply(false);
            }
            mat = new Material(rig.handleMat[1]) { name = "DoggoLeveling_Pet_" + pet.Id, hideFlags = HideFlags.HideAndDontSave };
            foreach (var p in new[] { "_MainTex", "_BaseMap" })
                if (mat.HasProperty(p)) { mat.SetTexture(p, t); mat.SetTextureOffset(p, Vector2.zero); mat.SetTextureScale(p, Vector2.one); }
            foreach (var p in new[] { "_Color", "_BaseColor" }) if (mat.HasProperty(p)) mat.SetColor(p, Color.white);
            if (pet.Glows && mat.HasProperty("_Illum")) { mat.SetTexture("_Illum", t); mat.SetTextureOffset("_Illum", Vector2.zero); mat.SetTextureScale("_Illum", Vector2.one); }
            return paint[pet.Id] = mat;
        }

        /// <summary>The game's plain handle material with our picture. The second one says how much each part glows by itself; the rest gets the light of the map.</summary>
        internal static Material Painted(Material from, string picture, string glow)
        {
            var mat = new Material(from) { name = "DoggoLeveling_" + picture, hideFlags = HideFlags.HideAndDontSave };
            foreach (var p in new[] { "_MainTex", "_BaseMap" })
                if (mat.HasProperty(p)) { mat.SetTexture(p, Pics.Get(picture)); mat.SetTextureOffset(p, Vector2.zero); mat.SetTextureScale(p, Vector2.one); }
            foreach (var p in new[] { "_Color", "_BaseColor" }) if (mat.HasProperty(p)) mat.SetColor(p, Color.white);
            if (mat.HasProperty("_Illum")) { mat.SetTexture("_Illum", Pics.Get(glow)); mat.SetTextureOffset("_Illum", Vector2.zero); mat.SetTextureScale("_Illum", Vector2.one); }
            return mat;
        }

        internal static Mesh Shape(Pet pet, char group)
        {
            string k = pet.Id + group;
            if (meshes.TryGetValue(k, out var mesh) && mesh != null) return mesh;
            var colours = Colours(pet);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            foreach (var part in Detail.Parts(pet))
            {
                if (part.Group != group) continue;
                Detail.Now(pet, part);
                int first = v.Count, firstTri = tri.Count;
                Vector3 pivot = Pivot(pet, group);
                var turn = Quaternion.Euler(part.Turn);
                float u = (colours.IndexOf(part.Colour) + 0.5f) / colours.Count;
                bool strips = pet.Skin != null, down = (turn * Vector3.up).y < 0f;       // the light end of a strip is always up
                void Add(Vector3 at, Vector3 normal, Vector2 on)
                {
                    v.Add(turn * Vector3.Scale(at, part.Size) + part.At - pivot);
                    var outward = turn * new Vector3(normal.x / part.Size.x, normal.y / part.Size.y, normal.z / part.Size.z).normalized;
                    n.Add(outward);
                    uv.Add(strips ? new Vector2((colours.IndexOf(part.Colour) + 0.03f + 0.94f * on.x) / colours.Count, 0.02f + 0.96f * (down ? 1f - on.y : on.y)) : new Vector2(Detail.Fancy ? (colours.IndexOf(part.Colour) + 0.1f + 0.8f * on.x) / colours.Count : u, 0.5f + 0.4f * outward.y));
                }
                if (part.Shape == 'b') { if (Detail.Fancy && !strips && !part.Coarse) Detail.SoftBox(Add, tri, first, part.Size); else Box(Add, tri, first); }
                else if (part.Shape == 'y') Tube(Add, tri, first, strips);
                else Round(Add, tri, first, part.Shape == 'c', strips, part.Coarse);
                for (int i = firstTri; i < tri.Count; i += 3)        // every side has to face out, also on the mirrored ones
                {
                    int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                    if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a] + n[b] + n[c]) >= 0f) continue;
                    tri[i + 1] = c;
                    tri[i + 2] = b;
                }
            }
            Full(v, tri);
            mesh = new Mesh { name = "DoggoLeveling_" + k, hideFlags = HideFlags.HideAndDontSave };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return meshes[k] = mesh;
        }

        /// <summary>Triangles without any surface go away: the tips of cones, the ends of balls. Nobody sees them, but the graphics card would work on them.</summary>
        internal static void Full(List<Vector3> v, List<int> t)
        {
            int n = 0;
            for (int i = 0; i + 2 < t.Count; i += 3)
            {
                Vector3 a = v[t[i + 1]] - v[t[i]], b = v[t[i + 2]] - v[t[i]], c = b - a;
                float l = Mathf.Max(a.sqrMagnitude, Mathf.Max(b.sqrMagnitude, c.sqrMagnitude));
                if (Vector3.Cross(a, b).sqrMagnitude <= l * l * 1e-10f) continue;
                t[n] = t[i]; t[n + 1] = t[i + 1]; t[n + 2] = t[i + 2];
                n += 3;
            }
            t.RemoveRange(n, t.Count - n);
        }

        private static void Box(Action<Vector3, Vector3, Vector2> add, List<int> tri, int at)
        {
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 normal = Vector3.zero, a = Vector3.zero, b = Vector3.zero;
                    normal[axis] = side;
                    a[(axis + 1) % 3] = 1f;
                    b[(axis + 2) % 3] = 1f;
                    foreach (var c in new[] { normal - a - b, normal - a + b, normal + a + b, normal + a - b })
                        add(c, normal, new Vector2((axis == 0 ? c.z : c.x) * 0.5f + 0.5f, (axis == 1 ? c.z : c.y) * 0.5f + 0.5f));
                    tri.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
                    at += 4;
                }
        }

        /// <summary>A ball, or a cone standing on its flat side.</summary>
        /// <summary>A tube with flat ends, along its y.</summary>
        private static void Tube(Action<Vector3, Vector3, Vector2> add, List<int> tri, int at, bool fine)
        {
            int around = Mathf.Max(6, Detail.Around(false, fine));
            for (int i = 0; i < 6; i++)
                for (int j = 0; j <= around; j++)
                {
                    float a = Mathf.PI * 2f * j / around, x = Mathf.Cos(a), z = Mathf.Sin(a), r = i == 0 || i == 5 ? 0f : 1f, side = i == 2 || i == 3 ? 1f : 0f;
                    add(new Vector3(r * x, i < 3 ? -1f : 1f, r * z), new Vector3(side * x, i < 2 ? -1f : i > 3 ? 1f : 0f, side * z), new Vector2(j / (float)around, i < 3 ? 0f : 1f));
                }
            for (int i = 0; i < 6; i += 2)
                for (int j = 0; j < around; j++)
                {
                    int a = at + i * (around + 1) + j, b = a + around + 1;
                    if (i > 0) tri.AddRange(new[] { a, b, a + 1 });
                    if (i < 4) tri.AddRange(new[] { a + 1, b, b + 1 });
                }
        }

        private static void Round(Action<Vector3, Vector3, Vector2> add, List<int> tri, int at, bool cone, bool fine, bool coarse = false)
        {
            int around = coarse ? 5 : Detail.Around(cone, fine), rings = cone ? 4 : coarse ? 4 : Detail.Rings(fine);
            for (int i = 0; i < rings; i++)
            {
                float r, y, nr, ny;
                if (cone)
                {
                    r = i == 1 || i == 2 ? 1f : 0f;
                    y = i == 3 ? 1f : -1f;
                    nr = i < 2 ? 0f : 0.9f;
                    ny = i < 2 ? -1f : 0.45f;
                }
                else { float a = Mathf.PI * i / (rings - 1); nr = r = Mathf.Sin(a); ny = y = -Mathf.Cos(a); }
                for (int j = 0; j <= around; j++)
                {
                    float a = Mathf.PI * 2f * j / around, x = Mathf.Cos(a), z = Mathf.Sin(a);
                    add(new Vector3(r * x, y, r * z), new Vector3(nr * x, ny, nr * z), new Vector2(j / (float)around, cone ? i == 3 ? 1f : 0f : i / (rings - 1f)));
                }
            }
            for (int i = 0; i < rings - 1; i++)
                for (int j = 0; j < around; j++)
                {
                    int a = at + i * (around + 1) + j, b = a + around + 1;
                    tri.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                }
        }
    }
}
