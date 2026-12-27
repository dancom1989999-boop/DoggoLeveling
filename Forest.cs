// The better Titan Forest: the map goes on far behind its old edge, with new trees, houses, refill stations and titans, and a big lodge instead of the cabin.
// What stands where is in art/forest.pak (made by tools/forest.py of the Quest version). The trees are the game's own, taken from the level you are in; the pictures are this mod's own.
// The host of a server switches it for everyone with the mod. The same as forest.c of the Quest version.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Forest
    {
        private const string Key = "dgForest";
        private const float CellSize = 160f;
        private enum Kind { House, Refill, Tree, Grove }
        private sealed class Shape { internal string Name; internal int Vn, Tn, Bn, Raw; internal float Step; internal byte[] Packed; internal float[] Box; internal Mesh Mesh; }      // each building is packed on its own, and there is only one of each
        private sealed class Thing { internal Kind Kind; internal int What, State, Boxes; internal Cell Cell; internal Vector3 At; internal float Yaw; internal GameObject Go; }      // State: 0 not there, 1 being built, 2 there
        private sealed class Cell { internal int X, Z, Trees, Here; internal GameObject Go; internal Mesh Mesh; internal bool Shown; }
        private struct Swap { internal Material Mat; internal Texture Old; }
        private struct Stretch { internal Transform T; internal Vector3 Was; }
        private sealed class Guide { internal Transform T; internal Vector3 At; internal int Goal; }

        private static readonly string[] Types = { "ThickTree1", "ThickTree2", "ThickTree3", "ThickTree4", "SkinnyTree1", "SkinnyTree2", "SkinnyTree3", "SkinnyTree4" };
        private const int Highs = 6, Guides = 16;
        private static Shape[] shapes;
        private static Shape refillShape, giantShape;
        private static readonly List<Thing> things = new List<Thing>();
        private static readonly List<Cell> cells = new List<Cell>();
        private static float[] circles, walk, trunk;           // x, z, how wide; x, z; for 8 kinds at 6 heights: height, x, z, how thick

        private static ConfigEntry<bool> wantIt;
        private static FieldInfo fRespawning;
        private static readonly Dictionary<Type, FieldInfo> agents = new Dictionary<Type, FieldInfo>();
        private static bool up, readTried;
        private static int tried;
        private static float nextTry, busyUntil, nextPush, nextAsk;
        private static int roomSays = -1;                      // 1 on, 0 off, -1 nothing yet
        private static string where = "", why = "";
        private static Texture2D barkTex, leafTex, houseTex;
        private static Material barkMat, leafMat, houseMat;
        private static readonly GameObject[] bark = new GameObject[8];
        private static readonly Mesh[] barkMesh = new Mesh[8], leafMesh = new Mesh[8];
        private static GameObject grove, refill, cabin;
        private static readonly List<GameObject> refillLooks = new List<GameObject>();
        private static readonly List<Swap> swaps = new List<Swap>();
        private static readonly List<Stretch> stretched = new List<Stretch>();
        private static readonly List<Guide> guides = new List<Guide>();
        private static Transform[] oldFollow;
        private static LoadCurrentScene held;
        internal static ConfigEntry<int> Limit;                // titans at once
        private static FieldInfo fMax, fDelay, fSeconds, fMax1, fNow1;
        private static MethodInfo mMore1;
        private static NetworkSceneController counter;         // what makes the titans in a server
        private static Scoring counter1;                       // and alone
        private static int maxWas, maxWas1, outsideShare;
        private static float delayWas, nextCount, nextBring, nextLook;
        private static readonly List<Vector3> heads = new List<Vector3>();

        internal static void Init()
        {
            wantIt = Plugin.Cfg.Bind("Maps", "BetterTitanForest", false, "Better Titan Forest: the map goes on behind its old edge. In a server the host decides.");
            Limit = Plugin.Cfg.Bind("Maps", "BetterTitanForestTitans", 24, new ConfigDescription("Better Titan Forest: how many titans there are at once. The game's own limit is 12.", new AcceptableValueRange<int>(12, 40)));
            fRespawning = Safe.Field(typeof(LoadCurrentScene), "respawning");
            fMax = Safe.Field(typeof(NetworkSceneController), "maxTitans");
            fDelay = Safe.Field(typeof(NetworkSceneController), "spawnDelay");
            fSeconds = Safe.Field(typeof(WaitForSeconds), "m_Seconds");
            fMax1 = Safe.Field(typeof(Scoring), "maxTitans");
            fNow1 = Safe.Field(typeof(Scoring), "currentTitans");
            mMore1 = Safe.Method(typeof(Scoring), "SpawnNewTitan");
        }

        private static bool Map => Plugin.Map.Contains("TitanForest");
        internal static bool Wanted() => PhotonNetwork.InRoom ? roomSays == 1 : wantIt != null && wantIt.Value;
        internal static string Status() => !Wanted() ? "Better Titan Forest is off." : up ? "Better Titan Forest is on." : why != "" ? why : "Better Titan Forest is on. You see it on the Titan Forest map.";

        internal static void Set(bool on)
        {
            if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient) { Plugin.Say("Only the host can switch the Better Titan Forest", true); return; }
            wantIt.Value = on;
            if (PhotonNetwork.InRoom) { Tell(on); roomSays = on ? 1 : 0; }
            nextTry = 0f; tried = 0;
            Plugin.Say(!on ? "Better Titan Forest: off" : Map ? "Better Titan Forest: on" : "Better Titan Forest: on. Go to the Titan Forest map to see it");
        }

        private static void Tell(bool on) => PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { Key, on ? 1 : 0 } });

        private static void AskRoom()
        {
            if (Time.unscaledTime < nextAsk) return;
            nextAsk = Time.unscaledTime + 0.5f;
            roomSays = PhotonNetwork.InRoom && Link.Room(Key) is int n ? n : -1;
            if (roomSays < 0 && PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient && wantIt.Value) { Tell(true); roomSays = 1; }      // a new server, and the host has it on
        }

        // ---- the file ----

        private static byte[] Bytes(string name)
        {
            using (var s = typeof(Forest).Assembly.GetManifestResourceStream(name))
            {
                if (s == null) return null;
                var b = new byte[s.Length];
                int at = 0;
                while (at < b.Length) { int n = s.Read(b, at, b.Length - at); if (n <= 0) break; at += n; }
                return b;
            }
        }

        private static float[] Floats(BinaryReader r, int n) { var f = new float[n]; for (int i = 0; i < n; i++) f[i] = r.ReadSingle(); return f; }

        private static void Read()
        {
            readTried = true;
            var bytes = Bytes("forest.pak");
            if (bytes == null) { why = "The forest is missing from the mod"; return; }
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                r.ReadInt32();
                shapes = new Shape[r.ReadInt32()];
                for (int i = 0; i < shapes.Length; i++)
                {
                    var s = shapes[i] = new Shape { Name = Encoding.ASCII.GetString(r.ReadBytes(12)).TrimEnd('\0') };
                    s.Vn = r.ReadInt32(); s.Tn = r.ReadInt32(); s.Bn = r.ReadInt32(); s.Step = r.ReadSingle(); s.Raw = r.ReadInt32();
                    int size = r.ReadInt32();
                    s.Packed = r.ReadBytes(size);
                    r.ReadBytes((4 - size % 4) % 4);
                    if (s.Name == "refill") refillShape = s;
                    if (s.Name == "giant") giantShape = s;
                }
                for (int left = r.ReadInt32(); left > 0; left--) { int what = r.ReadInt32(); var f = Floats(r, 4); things.Add(new Thing { Kind = Kind.House, What = what, At = new Vector3(f[0], f[1], f[2]), Yaw = f[3] }); }
                for (int left = r.ReadInt32(); left > 0; left--) { var f = Floats(r, 4); things.Add(new Thing { Kind = Kind.Refill, At = new Vector3(f[0], f[1], f[2]), Yaw = f[3] }); }
                for (int left = r.ReadInt32(); left > 0; left--)
                {
                    int what = r.ReadInt32();
                    var f = Floats(r, 3);
                    int x = Mathf.FloorToInt(f[0] / CellSize), z = Mathf.FloorToInt(f[1] / CellSize);
                    var c = cells.Find(o => o.X == x && o.Z == z);
                    if (c == null) cells.Add(c = new Cell { X = x, Z = z });
                    c.Trees++;
                    things.Add(new Thing { Kind = Kind.Tree, What = what, Cell = c, At = new Vector3(f[0], 0f, f[1]), Yaw = f[2] });
                }
                for (int left = r.ReadInt32(); left > 0; left--) { var f = Floats(r, 3); things.Add(new Thing { Kind = Kind.Grove, At = new Vector3(f[0], 0f, f[1]), Yaw = f[2] }); }
                circles = Floats(r, r.ReadInt32() * 3);
                walk = Floats(r, r.ReadInt32() * 2);
                trunk = Floats(r, 8 * Highs * 4);
            }
        }

        private static Texture2D Picture(string name)
        {
            var b = Bytes(name);
            if (b == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "DoggoLeveling_" + name, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave, anisoLevel = 4 };
            return t.LoadImage(b, true) ? t : null;
        }

        // ---- up and down ----

        private static Material MatOf(string path) { var go = GameObject.Find(path); var r = go != null ? go.GetComponent<Renderer>() : null; return r != null ? r.sharedMaterial : null; }

        private static void Better(string path, Texture old, Texture better)      // the game's own material gets the better picture
        {
            var m = MatOf(path);
            if (m == null || old == null || better == null || m.mainTexture != old) return;
            swaps.Add(new Swap { Mat = m, Old = old });
            m.mainTexture = better;
        }

        private static void Wider(string path, float by)
        {
            var go = GameObject.Find(path);
            if (go == null) return;
            var s = go.transform.localScale;
            stretched.Add(new Stretch { T = go.transform, Was = s });
            go.transform.localScale = new Vector3(s.x * by, s.y, s.z * by);
        }

        /// <summary>For a second nobody is sent back: the edge is just being moved.</summary>
        private static void HoldEdge()
        {
            var go = GameObject.Find("ReloadLevel");
            var s = go != null ? go.GetComponent<LoadCurrentScene>() : null;
            if (s != null && fRespawning != null && !Safe.Get(s, fRespawning, false)) { Safe.Set(s, fRespawning, true); held = s; }
            busyUntil = Time.time + 1.2f;
        }

        private static void FreeEdge() { if (held != null) Safe.Set(held, fRespawning, false); held = null; busyUntil = 0f; }

        private static void LookHeads()
        {
            heads.Clear();
            var pm = PlayerManager.instance;
            if (pm != null && pm.player != null) heads.Add(pm.player.transform.position);
            if (!PhotonNetwork.InRoom) return;
            foreach (var na in Object.FindObjectsOfType<NetworkAssign>())
                if (na.photonView != null && !na.photonView.IsMine && Link.Head(na, out var p) && Mathf.Abs(p.y) < 350f) heads.Add(p);
        }

        private static float Flat(Vector3 a, float x, float z) => new Vector2(a.x - x, a.z - z).magnitude;
        private static float Nearest(float x, float z) { float best = 1e9f; foreach (var h in heads) best = Mathf.Min(best, Flat(h, x, z)); return best; }
        private static bool Outside(Vector3 p) => new Vector2(p.x, p.z).magnitude > 430f;

        /// <summary>One of the places outside the old part.</summary>
        private static int OuterPlace()
        {
            int w = 0;
            for (int k = 0; k < 160; k++) { w = UnityEngine.Random.Range(0, walk.Length / 2); if (new Vector2(walk[w * 2], walk[w * 2 + 1]).magnitude > 430f) break; }
            return w;
        }

        /// <summary>One of the places between these distances of somebody, and not next to anybody. -1 = there is none.</summary>
        private static int PlaceNear(Vector3 who, float from, float to)
        {
            for (int k = 0; k < 160; k++)
            {
                int w = UnityEngine.Random.Range(0, walk.Length / 2);
                float x = walk[w * 2], z = walk[w * 2 + 1], d = Flat(who, x, z);
                if (d >= from && d <= to && Nearest(x, z) > 90f) return w;
            }
            return -1;
        }

        private static Vector3 Walk(int w) => new Vector3(walk[w * 2], 0f, walk[w * 2 + 1]);

        private static void TitansFar(PlayerManager pm)        // the host's titans begin at these places and walk towards them
        {
            var now = oldFollow ?? pm.pathFollower;
            if (now == null || now.Length == 0 || now.Length > 40) return;
            oldFollow = now;
            int twice = outsideShare == 2 ? 1 : outsideShare == 1 ? 2 : 3;      // the more players are outside, the more begin there
            var all = new Transform[now.Length * twice + Guides];
            for (int i = 0; i < now.Length * twice; i++) all[i] = now[i % now.Length];
            for (int i = 0; i < Guides; i++)
            {
                if (guides.Count <= i) guides.Add(new Guide());
                var g = guides[i];
                if (g.T == null) { g.At = Walk(OuterPlace()); g.Goal = OuterPlace(); g.T = new GameObject("DoggoLeveling_Path").transform; g.T.position = g.At; }
                all[now.Length * twice + i] = g.T;
            }
            pm.pathFollower = all;
        }

        private static int Build()                             // 1 done, 0 not yet, -1 it can't be done
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null || pm.loadCurrentScene == null) return 0;
            if (!readTried) Read();
            if (trunk == null || refillShape == null) { if (why == "") why = "The forest is missing from the mod"; return -1; }
            if (barkTex == null) barkTex = Picture("forest_bark.jpg");
            if (leafTex == null) { leafTex = Picture("forest_leaves.png"); if (leafTex != null) leafTex.mipMapBias = -0.7f; }
            if (houseTex == null) houseTex = Picture("forest_atlas.jpg");
            if (barkTex == null || leafTex == null || houseTex == null) { why = "The pictures of the forest are missing from the mod"; return -1; }
            int trees = 0;
            for (int i = 0; i < Types.Length; i++)
            {
                var b = GameObject.Find($"CentreGround/{Types[i]}/{Types[i]}/Bark");
                var c = b != null ? b.GetComponent<MeshCollider>() : null;
                var l = GameObject.Find($"CentreGround/{Types[i]}/{Types[i]}/Leaves");
                var f = l != null && i < 7 ? l.GetComponent<MeshFilter>() : null;      // the last kind has no leaves
                if (c != null && c.sharedMesh != null) { bark[i] = b; barkMesh[i] = c.sharedMesh; trees++; }
                var lr = l != null ? l.GetComponent<Renderer>() : null;
                if (f != null && f.sharedMesh != null && lr != null && !lr.isPartOfStaticBatch) { leafMesh[i] = f.sharedMesh; if (leafMat == null) leafMat = lr.sharedMaterial; }
            }
            barkMat = MatOf("MiddleGround/MiddleGroundTrees/MiddleGroundTrunks");
            if (trees < Types.Length || barkMat == null) { why = "The trees of this map were not found: another version of the game?"; return -1; }
            var oldBark = barkMat.mainTexture;
            var oldLeaf = leafMat != null ? leafMat.mainTexture : null;
            Better("CentreGround/ThickTree1/ThickTree1/Bark", oldBark, barkTex);
            Better("MiddleGround/MiddleGroundTrees/MiddleGroundTrunks", oldBark, barkTex);
            Better("CentreGround/ThickTree1/ThickTree1/Leaves", oldLeaf, leafTex);
            Better("CentreGround/SmallTrees/SmallTrees/SmallTreesLeaves", oldLeaf, leafTex);
            Better("OuterGround/OuterGroundTrees/OuterGroundLeaves", oldLeaf, leafTex);
            Better("MiddleGround/MiddleGroundTrees/MiddleGroundLeaves", oldLeaf, leafTex);
            houseMat = new Material(barkMat) { name = "DoggoLeveling_House", mainTexture = houseTex };
            // the edge, the floor that titans stamp on, the roof of leaves
            HoldEdge();
            Wider("ReloadLevel", 2.7f);
            Wider("FloorCollider", 3.2f);
            Wider("FootstepTrigger", 3.2f);
            Wider("OuterGround", 1.55f);
            Wider("TreeRoof/LeavesBottom", 1.35f);
            Wider("TreeRoof/LeavesTop", 1.35f);
            grove = GameObject.Find("CentreGround/SmallTrees/SmallTrees");
            refill = GameObject.Find("Refills/Box-Refill");
            var old = GameObject.Find("WoodCabin");
            foreach (var t in things) { t.State = t.Boxes = 0; t.Go = null; }
            up = true;
            var lodge = things.Count > 0 && things[0].Kind == Kind.House ? things[0] : null;      // at once, or you would fall through where the cabin was
            for (int i = 0; lodge != null && lodge.State < 2 && i < 200; i++) Make(lodge);
            if (lodge != null && lodge.State == 2 && old != null) { cabin = old; old.SetActive(false); }
            if (refill != null)                                // the old station still works; the new one shows where it is
            {
                var r = refill.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
                foreach (Transform k in refill.transform) if (k.gameObject.activeSelf) { refillLooks.Add(k.gameObject); k.gameObject.SetActive(false); }
            }
            if (!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) { LookHeads(); TitansFar(pm); }
            why = "";
            Plugin.Show("Better Titan Forest: the forest goes on behind the old edge");
            return 1;
        }

        internal static void Clear()                           // another level was loaded
        {
            if (up || swaps.Count > 0) Down(false);
            tried = 0; nextTry = Time.unscaledTime + 1f; why = "";
        }

        private static void Down(bool sameLevel)
        {
            foreach (var s in swaps) if (s.Mat != null && s.Old != null) s.Mat.mainTexture = s.Old;
            swaps.Clear();
            if (sameLevel)
            {
                foreach (var s in stretched) if (s.T != null) s.T.localScale = s.Was;      // whoever stands outside is sent back by the game itself
                if (cabin != null) cabin.SetActive(true);
                CountBack();
                foreach (var g in refillLooks) if (g != null) g.SetActive(true);
                var r = refill != null ? refill.GetComponent<Renderer>() : null;
                if (r != null) r.enabled = true;
                if (PlayerManager.instance != null && oldFollow != null) PlayerManager.instance.pathFollower = oldFollow;
            }
            stretched.Clear(); refillLooks.Clear();
            FreeEdge();
            foreach (var t in things) Lose(t);
            foreach (var c in cells) { if (c.Go != null) Object.Destroy(c.Go); if (c.Mesh != null) Object.Destroy(c.Mesh); c.Go = null; c.Mesh = null; c.Shown = false; }
            if (shapes != null) foreach (var s in shapes) { if (s != null && s.Mesh != null) Object.Destroy(s.Mesh); if (s != null) s.Mesh = null; }
            guides.Clear();                                    // titans that still walk towards them keep them: they stay where they are until the level ends
            for (int i = 0; i < 8; i++) { bark[i] = null; barkMesh[i] = leafMesh[i] = null; }
            if (houseMat != null) Object.Destroy(houseMat);
            houseMat = barkMat = leafMat = null;
            grove = refill = cabin = null;
            oldFollow = null;
            counter = null; counter1 = null; delayWas = 0f; outsideShare = 0; nextCount = 0f;
            up = false;
        }

        // ---- one thing after the other, the nearest first ----

        private static void Lose(Thing t)
        {
            if (t.Go != null) Object.Destroy(t.Go);
            t.Go = null; t.State = t.Boxes = 0;
            if (t.Kind != Kind.House || shapes == null) return;
            var s = shapes[t.What];                            // nobody else uses it
            if (s.Mesh != null) Object.Destroy(s.Mesh);
            s.Mesh = null; s.Box = null;
        }

        private static GameObject Look(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static float Signed(byte b) => (b > 127 ? b - 256 : b) / 127f;

        private static Mesh MeshOf(Shape s)
        {
            if (s.Mesh != null) return s.Mesh;
            var raw = Inflater.All(s.Packed, s.Raw);
            var v = new Vector3[s.Vn];
            var normals = new Vector3[s.Vn];
            var uv = new Vector2[s.Vn];
            var t = new int[s.Tn];
            int p = 0;
            for (int c = 0; c < 6; c++)                        // x of all corners, then y..: each is the step from the one before, first the low bytes, then the high ones
            {
                int many = c < 5 ? s.Vn : s.Tn, at = 0;
                for (int i = 0; i < many; i++)
                {
                    at = (at + (raw[p + i] | raw[p + many + i] << 8)) & 65535;
                    if (c < 3) v[i][c] = (at > 32767 ? at - 65536 : at) * s.Step;
                    else if (c < 5) uv[i][c - 3] = at / 65535f;
                    else t[i] = at;
                }
                p += many * 2;
            }
            for (int i = 0; i < s.Vn; i++) normals[i] = new Vector3(Signed(raw[p + i]), Signed(raw[p + s.Vn + i]), Signed(raw[p + s.Vn * 2 + i]));
            p += s.Vn * 3;
            s.Box = new float[s.Bn * 10];
            Buffer.BlockCopy(raw, p, s.Box, 0, s.Bn * 40);
            var m = new Mesh { name = "DoggoLeveling_" + s.Name, vertices = v, normals = normals, uv = uv, triangles = t };
            m.RecalculateBounds();
            return s.Mesh = m;
        }

        private static void Make(Thing t)
        {
            var turn = Quaternion.Euler(0f, t.Yaw, 0f);
            if (t.Kind == Kind.Tree)
            {
                t.State = 2;
                if (bark[t.What] == null) return;
                t.Go = Object.Instantiate(bark[t.What], t.At, turn);      // its copy brings what you bump into and hook on to
                t.Go.name = "DoggoLeveling_Tree";
                var r = t.Go.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
                Look("trunk", t.Go.transform, barkMesh[t.What], barkMat);
                if (leafMesh[t.What] != null) Look("leaves", t.Go.transform, leafMesh[t.What], leafMat);
                return;
            }
            if (t.Kind == Kind.Grove)
            {
                t.State = 2;
                if (grove != null) t.Go = Object.Instantiate(grove, t.At, turn);
                return;
            }
            if (t.Kind == Kind.Refill)
            {
                t.State = 2;
                t.Go = Look("DoggoLeveling_Refill", null, MeshOf(refillShape), houseMat);
                t.Go.transform.position = t.At;
                if (refill != null)
                {
                    var o = Object.Instantiate(refill, t.At + Vector3.up * 0.8f, refill.transform.rotation);
                    var r = o.GetComponent<Renderer>();
                    if (r != null) r.enabled = false;
                    foreach (Transform k in o.transform) k.gameObject.SetActive(false);
                    o.transform.localScale = Vector3.one * 16f;
                    o.transform.SetParent(t.Go.transform, true);
                }
                t.Go.transform.rotation = turn;
                return;
            }
            var s = shapes[t.What];
            if (t.State == 0)
            {
                t.Go = Look("DoggoLeveling_House", null, MeshOf(s), houseMat);
                t.Go.transform.SetPositionAndRotation(t.At, turn);
                t.State = 1;
                return;
            }
            for (int k = 0; k < 20 && t.Boxes * 10 < s.Box.Length && t.Go != null; k++, t.Boxes++)
            {
                int b = t.Boxes * 10;
                var c = new GameObject("wall");
                c.transform.SetParent(t.Go.transform, false);
                c.transform.localPosition = new Vector3(s.Box[b], s.Box[b + 1], s.Box[b + 2]);
                c.transform.localRotation = new Quaternion(s.Box[b + 6], s.Box[b + 7], s.Box[b + 8], s.Box[b + 9]);
                c.AddComponent<BoxCollider>().size = new Vector3(s.Box[b + 3] * 2f, s.Box[b + 4] * 2f, s.Box[b + 5] * 2f);
            }
            if (t.Boxes * 10 >= s.Box.Length || t.Go == null) t.State = 2;
        }

        /// <summary>The trunks of one square of the forest, as plain as from far away, in one shape.</summary>
        private static void FarTrunks(Cell c)
        {
            const int sides = 8;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            var mid = new Vector3((c.X + 0.5f) * CellSize, 0f, (c.Z + 0.5f) * CellSize);
            foreach (var e in things)
            {
                if (e.Cell != c) continue;
                var q = Quaternion.Euler(0f, e.Yaw, 0f);
                for (int h = 0; h < Highs; h++)
                    for (int k = 0; k <= sides; k++)
                    {
                        int p = (e.What * Highs + h) * 4, o = v.Count;
                        float w = k * 2f * Mathf.PI / sides;
                        var side = q * new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w));
                        v.Add(e.At + q * new Vector3(trunk[p + 1], trunk[p], trunk[p + 2]) + side * trunk[p + 3] - mid);
                        n.Add(side);
                        uv.Add(new Vector2(k * 2f / sides, trunk[p] / 14f));
                        if (h < Highs - 1 && k < sides) { int u = o + sides + 1; t.Add(o); t.Add(u); t.Add(u + 1); t.Add(o); t.Add(u + 1); t.Add(o + 1); }
                    }
            }
            c.Mesh = new Mesh { name = "DoggoLeveling_Far" };
            c.Mesh.SetVertices(v); c.Mesh.SetNormals(n); c.Mesh.SetUVs(0, uv); c.Mesh.SetTriangles(t, 0);
            c.Mesh.RecalculateBounds();
            c.Go = Look("DoggoLeveling_Far", null, c.Mesh, barkMat);
            c.Go.transform.position = mid;
            c.Shown = true;
        }

        private static readonly float[] Reaches = { 640f, 300f, 400f, 340f };
        private static readonly float[] ByLevel = { 0.55f, 0.7f, 0.85f, 1f, 1.25f, 1.6f };

        private static void Stream(Vector3 me)
        {
            float f = ByLevel[Mathf.Clamp(Detail.Level, 0, 5)];
            foreach (var c in cells) c.Here = 0;
            for (int round = 0; round < 3; round++)
            {
                Thing best = null;
                float near = 1f;
                int lost = 0;
                for (int i = 0; i < things.Count; i++)
                {
                    var t = things[i];
                    float dx = t.At.x - me.x, dz = t.At.z - me.z, r = Reaches[(int)t.Kind] * f * (t.Kind == Kind.House && shapes[t.What] == giantShape ? 1.6f : 1f), d = Mathf.Sqrt(dx * dx + dz * dz) / r;
                    if (t.State == 2) { if (round == 0 && i > 0 && d > 1f + 60f / r && lost < 3) { Lose(t); lost++; } else if (round == 0 && t.Cell != null && t.Go != null) t.Cell.Here++; }
                    else if (d < near) { near = d; best = t; }
                }
                if (best == null) break;
                Make(best);
            }
            bool made = false;
            foreach (var c in cells)
            {
                float dx = (c.X + 0.5f) * CellSize - me.x, dz = (c.Z + 0.5f) * CellSize - me.z;
                bool want = dx * dx + dz * dz < 900f * 900f && c.Here < c.Trees;
                if (want && c.Go == null && !made) { FarTrunks(c); made = true; }
                if (c.Go != null && want != c.Shown) { c.Shown = want; c.Go.SetActive(want); }
            }
        }

        // ---- titans ----

        /// <summary>The new trunks and houses are not on the map that titans find their way with: they are led around them here.</summary>
        private static Vector3 Around(Vector3 p, Vector3 goal, float wide, float step)
        {
            for (int i = 0; i < circles.Length; i += 3)
            {
                float dx = p.x - circles[i], dz = p.z - circles[i + 1], r = circles[i + 2] + wide, d2 = dx * dx + dz * dz;
                if (d2 >= r * r) continue;
                float a = d2 > 0.0001f ? Mathf.Atan2(dz, dx) : 0f, side = (goal.x - circles[i]) * dz - (goal.z - circles[i + 1]) * dx;      // on which side the way is shorter
                a += (side > 0f ? -1f : 1f) * step / r;
                p.x = circles[i] + Mathf.Cos(a) * r;
                p.z = circles[i + 1] + Mathf.Sin(a) * r;
            }
            return p;
        }

        private static void GuideTick(float dt)
        {
            var outs = heads.FindAll(Outside);
            for (int i = 0; i < guides.Count; i++)
            {
                var g = guides[i];
                if (g.T == null) continue;
                if (outs.Count > 0 && Flat(outs[i % outs.Count], g.At.x, g.At.z) > 380f)      // stay near those who are out here
                {
                    int w = PlaceNear(outs[i % outs.Count], 110f, 300f), next = PlaceNear(outs[i % outs.Count], 60f, 320f);
                    if (w >= 0) { g.At = Walk(w); g.Goal = next >= 0 ? next : w; }
                }
                var to = Walk(g.Goal);
                var d = to - g.At;
                if (d.magnitude < 8f)
                {
                    int w = outs.Count > 0 ? PlaceNear(outs[i % outs.Count], 30f, 300f) : OuterPlace();
                    if (w >= 0) g.Goal = w;
                    continue;
                }
                g.At = Around(g.At + d.normalized * (2.6f * dt), to, 4f, 2.6f * dt);
                g.T.position = g.At;
            }
        }

        // ---- more titans at once, and where the players are ----

        private static void CountBack()
        {
            if (counter != null)
            {
                Safe.Set(counter, fMax, maxWas);
                var w = Safe.Get<WaitForSeconds>(counter, fDelay);
                if (w != null && delayWas > 0f) Safe.Set(w, fSeconds, delayWas);
            }
            if (counter1 != null) Safe.Set(counter1, fMax1, maxWas1);
            counter = null; counter1 = null; delayWas = 0f;
        }

        private static void CountTick()
        {
            if (counter == null && fMax != null)
            {
                counter = Object.FindObjectOfType<NetworkSceneController>();
                if (counter != null) { maxWas = Safe.Get(counter, fMax, 12); delayWas = 0f; }
            }
            if (counter != null)
            {
                Safe.Set(counter, fMax, Mathf.Max(maxWas, Limit.Value));
                var w = fDelay != null && fSeconds != null ? Safe.Get<WaitForSeconds>(counter, fDelay) : null;
                if (w != null && delayWas <= 0f) { delayWas = Safe.Get(w, fSeconds, 5f); if (delayWas > 2f) Safe.Set(w, fSeconds, 2f); }
            }
            if (counter1 == null && fMax1 != null)
            {
                counter1 = Object.FindObjectOfType<Scoring>();
                if (counter1 != null) maxWas1 = Safe.Get(counter1, fMax1, 12);
            }
            if (counter1 == null) return;
            int max = Mathf.Max(maxWas1, Limit.Value);
            Safe.Set(counter1, fMax1, max);
            // alone the game only makes a new one after a kill: keep it going
            if (!PhotonNetwork.InRoom && mMore1 != null && fNow1 != null && Safe.Get(counter1, fNow1, max) < max && Plugin.Alive().Count > 0) mMore1.Invoke(counter1, null);
        }

        /// <summary>The limit is full of titans that are nowhere near anybody. Those are brought to whoever has the fewest around them, out of sight.</summary>
        private static void BringTitans()
        {
            if (Games.Running || heads.Count == 0) return;
            var all = Plugin.Alive();
            all.RemoveAll(t => t is TitanAI_Multi m && Mountain.Is(m));
            var count = new int[heads.Count];
            foreach (var t in all) for (int k = 0; k < count.Length; k++) if (Flat(heads[k], t.transform.position.x, t.transform.position.z) < 320f) count[k]++;
            int who = 0;
            for (int k = 1; k < count.Length; k++) if (count[k] < count[who]) who = k;
            var far = Farthest(all, 400f);
            if (far == null && count[who] < 2) far = Farthest(all, 230f);      // somebody has none, and all of them are around the others: one from the edge of those
            if (far == null || count[who] >= Mathf.Clamp(Limit.Value * 7 / 10 / heads.Count, 3, 12)) return;
            var agent = AgentOf(far);
            int w = PlaceNear(heads[who], 110f, 280f);
            if (w < 0 || agent == null || !agent.enabled) return;
            agent.enabled = false;                             // the way the game itself puts a new one in its place
            far.transform.position = Walk(w);
            agent.enabled = true;
            Guide near = null;                                 // and it walks on to something near there
            foreach (var g in guides) if (g.T != null && Flat(heads[who], g.At.x, g.At.z) < 380f && (near == null || UnityEngine.Random.Range(0, 3) == 0)) near = g;
            if (near == null) return;
            foreach (var name in new[] { "path", "target" }) { var f = Safe.Field(far.GetType(), name); if (f != null) Safe.Set(far, f, near.T); }
        }

        private static Component Farthest(List<Component> all, float most)
        {
            Component far = null;
            foreach (var t in all) { float d = Nearest(t.transform.position.x, t.transform.position.z); if (d > most) { most = d; far = t; } }
            return far;
        }

        private static NavMeshAgent AgentOf(Component t)
        {
            var type = t.GetType();
            if (!agents.TryGetValue(type, out var f)) agents[type] = f = Safe.Field(type, "agent");
            return f != null ? Safe.Get<NavMeshAgent>(t, f) : null;
        }

        private static void LeadTitans()
        {
            foreach (var t in Plugin.Alive())
            {
                var agent = AgentOf(t);
                if (agent == null || !agent.enabled || !agent.isOnNavMesh) continue;
                var at = agent.nextPosition;
                var to = Around(at, agent.destination, 1.5f, 0.3f);
                if (to != at) agent.nextPosition = to;
            }
        }

        internal static void Tick()
        {
            if (wantIt == null) return;
            AskRoom();
            string map = Plugin.Map;
            if (map != where) { where = map; Clear(); }
            if (up && bark[0] == null) Clear();                // the same map once more
            bool want = Map && Wanted();
            if (up && !want) { Down(true); tried = 0; Plugin.Show("The Better Titan Forest is off"); return; }
            if (!up)
            {
                if (!want || Time.unscaledTime < nextTry || tried > 5) return;
                nextTry = Time.unscaledTime + 1.5f;
                int r = -1;
                try { r = Build(); }
                catch (Exception e) { why = "The forest could not be built: " + e.Message; Safe.WarnOnce("forestbuild", "better Titan Forest: " + e); }
                if (r <= 0) { if (r < 0) tried++; Down(true); if (tried > 5) Plugin.Say(why, true); }
                return;
            }
            if (busyUntil > 0f && Time.time > busyUntil) FreeEdge();
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null) return;
            Stream(pm.player.transform.position);
            if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient) return;
            if (Time.time >= nextLook) { nextLook = Time.time + 0.4f; LookHeads(); }
            int outs = 0;
            foreach (var h in heads) if (Outside(h)) outs++;
            int share = outs == 0 ? 0 : outs == heads.Count ? 2 : 1;
            if (oldFollow == null || share != outsideShare) { outsideShare = share; TitansFar(pm); }      // also when the host has left and now it is me
            if (Time.time >= nextCount) { nextCount = Time.time + 4f; CountTick(); }
            if (Time.time >= nextBring) { nextBring = Time.time + 1.2f; BringTitans(); }
            GuideTick(Time.deltaTime);
            if (Time.time >= nextPush) { nextPush = Time.time + 0.08f; LeadTitans(); }
        }
    }
}
