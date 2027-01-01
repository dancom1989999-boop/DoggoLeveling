// The map's own houses and trees, for the bosses: they smash them, tear them out, throw them and climb on them. Nothing is really gone:
// a broken one is hidden and comes back after a while. The host says which one breaks; every machine finds the same one by its place.
// The same rules and message as ruins.c of the Quest version.
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Ruins
    {
        internal const int Tree = 1, House = 2, Other = 4, Big = 8;       // big ones (towers, the castle) can be stood on, not broken
        private const int Down = 400;                                     // so many at once; then the oldest comes back. Rod Reiss may break the whole town
        private const int Told = 240;                                     // so many numbers in one message: three for each that is down

        internal sealed class Ruin { internal GameObject Go; internal Vector3 At, Half; internal int Kind; internal float Back; internal bool Kept; }

        private static readonly List<Ruin> all = new List<Ruin>();
        private static readonly KeyValuePair<string, int>[] names =
        {
            new KeyValuePair<string, int>("Bark", Tree), new KeyValuePair<string, int>("SmallTreesBark", Tree), new KeyValuePair<string, int>("MiddleGroundTrunks", Tree), new KeyValuePair<string, int>("TallTreeTrunk", Tree),
            new KeyValuePair<string, int>("House", House), new KeyValuePair<string, int>("TitanDummy", Other), new KeyValuePair<string, int>("WoodPlatform", Other),
            new KeyValuePair<string, int>("Tower", Big), new KeyValuePair<string, int>("Bridge", Big), new KeyValuePair<string, int>("Castle", Big), new KeyValuePair<string, int>("Barn", Big)
        };
        private static float looked, next;
        /// <summary>The kind of the last one that broke.</summary>
        internal static int Last { get; private set; } = House;

        internal static void Clear() { all.Clear(); looked = 0f; }        // a new level

        /// <summary>Once for each level: what stands here.</summary>
        private static void Look()
        {
            if (all.Count > 0 || Time.time < looked) return;
            looked = Time.time + 5f;
            foreach (var c in Object.FindObjectsOfType<MeshCollider>())
            {
                string name = c.gameObject.name;
                int kind = 0;
                foreach (var n in names) if (name.StartsWith(n.Key, StringComparison.Ordinal)) { kind = n.Value; break; }
                if (kind == 0) continue;
                var box = c.bounds;
                if (box.extents.y < 1f) continue;
                if (kind != Big && (box.extents.x > 30f || box.extents.z > 30f)) kind = Big;             // a whole row in one piece: not something to throw
                var go = c.gameObject;
                var up = c.transform.parent;
                if (kind == Tree && up != null && up.childCount <= 5) go = up.gameObject;                 // with its leaves: they hang on the same parent
                all.Add(new Ruin { Go = go, At = box.center, Half = box.extents, Kind = kind });
            }
        }

        private static float Edge(Ruin t, Vector3 p)
        {
            float x = Mathf.Max(Mathf.Abs(p.x - t.At.x) - t.Half.x, 0f), z = Mathf.Max(Mathf.Abs(p.z - t.At.z) - t.Half.z, 0f);
            return Mathf.Sqrt(x * x + z * z);
        }

        /// <summary>A tree is as wide as its trunk here, not its crown.</summary>
        private static float Off(Ruin t, Vector3 p) => t.Kind == Tree ? Mathf.Max(Mathf.Sqrt((p.x - t.At.x) * (p.x - t.At.x) + (p.z - t.At.z) * (p.z - t.At.z)) - 3f, 0f) : Edge(t, p);

        /// <summary>The closest one that still stands, or null.</summary>
        internal static Ruin Near(Vector3 p, float far, int kinds, float leastHigh)
        {
            Look();
            Ruin best = null;
            foreach (var t in all)
            {
                if (t.Back > 0f || t.Kept || (t.Kind & kinds) == 0 || t.Half.y * 2f < leastHigh) continue;
                float d = Off(t, p);
                if (d < far) { far = d; best = t; }
            }
            return best;
        }

        internal static Ruin Tallest(Vector3 p, float far)
        {
            Look();
            Ruin best = null;
            foreach (var t in all)
                if (t.Back <= 0f && t.Kind != Tree && t.Half.y >= 3.5f && Off(t, p) <= far && (best == null || t.At.y + t.Half.y > best.At.y + best.Half.y)) best = t;
            return best;
        }

        /// <summary>The big trees around here: where their feet are, and how high they are.</summary>
        internal static void Trees(Vector3 p, float far, float leastHigh, List<KeyValuePair<Vector3, float>> into)
        {
            Look();
            foreach (var t in all)
                if (into.Count < 40 && t.Back <= 0f && t.Kind == Tree && t.Half.y * 2f >= leastHigh && Off(t, p) <= far) into.Add(new KeyValuePair<Vector3, float>(new Vector3(t.At.x, t.At.y - t.Half.y, t.At.z), t.Half.y * 2f));
        }

        private static void Fall(Ruin t)
        {
            if (t.Back > 0f || t.Kept || t.Kind == Big || t.Go == null) return;
            int down = 0;
            Ruin old = null;
            foreach (var o in all) if (o.Back > 0f) { down++; if (old == null || o.Back < old.Back) old = o; }
            if (down >= (Rod.Here && Rip.Map ? 5000 : Down) && old != null) old.Back = Time.time;
            t.Go.SetActive(false);
            t.Back = Time.time + (Colossal.Here || Rod.Here && Rip.Map ? 100000f : 75f);    // what he breaks stays broken while he is here. So do the homes of Shiganshina that Rod Reiss is after
            Last = t.Kind;
            var low = new Vector3(t.At.x, t.At.y - t.Half.y + 2f, t.At.z);
            float size = Mathf.Clamp(Mathf.Max(t.Half.x, t.Half.z), 2f, 9f);
            Sfx.Play("break", low, 1f, 40f, 0.5f);
            Sfx.Play("rumble", low, 0.8f, 40f, 1.2f);
            for (int k = 0; k < 5; k++) Bits.AddBit("bdust", low + UnityEngine.Random.insideUnitSphere * size, new Vector3(0f, 1.5f, 0f), 1.6f, size * 0.7f, size, false);
            for (int k = 0; k < 8; k++)
                Bits.AddBit(t.Kind == Tree ? k % 2 == 1 ? "bleaf" : "trunk" : k % 3 != 0 ? "brock" : "lump", low + UnityEngine.Random.insideUnitSphere * (size * 0.6f) + Vector3.up * 2f, UnityEngine.Random.insideUnitSphere * 12f + Vector3.up * 8f, 1.8f, k % 3 != 0 ? 0.9f : 1.3f, 0.1f, true);
        }

        /// <summary>Which one stands exactly here.</summary>
        private static Ruin Same(Vector3 p)
        {
            Ruin best = null;
            float far = 3f;
            foreach (var t in all) { float d = Vector3.Distance(t.At, p); if (d < far) { far = d; best = t; } }
            return best;
        }

        /// <summary>The one that stands, or stood, exactly here: every machine finds the same one. null: none.</summary>
        internal static Ruin At(Vector3 p) { Look(); return Same(p); }

        /// <summary>This one is not there for a while, without dust or noise, because something else stands in its place. Everybody does it for himself.</summary>
        internal static void Keep(Vector3 p, bool away)
        {
            if (!away && all.Count == 0) return;
            Look();
            var t = Same(p);
            if (t == null || t.Go == null || away == t.Kept) return;
            t.Kept = away; t.Back = 0f; t.Go.SetActive(!away);
        }

        /// <summary>How many are down now.</summary>
        internal static int Downs { get { int n = 0; foreach (var t in all) if (t.Back > 0f) n++; return n; } }

        /// <summary>Host: these are broken, for everyone.</summary>
        internal static void Smash(Vector3 p, float r, int most)
        {
            if (!Games.Host) return;
            Look();
            var f = new List<float>();
            foreach (var t in all)
            {
                if (f.Count >= most * 3 || f.Count >= 24) break;
                if (t.Back > 0f || t.Kept || t.Kind == Big || Off(t, p) > r || p.y > t.At.y + t.Half.y + 6f || p.y < t.At.y - t.Half.y - 12f) continue;
                f.Add(t.At.x); f.Add(t.At.y); f.Add(t.At.z);
                Fall(t);
            }
            if (f.Count > 0) Link.SendOwn("beastruin", f.ToArray());
        }

        /// <summary>Host: exactly this one.</summary>
        internal static void Fell(Ruin t)
        {
            if (!Games.Host || t == null || t.Back > 0f || t.Kind == Big) return;
            Fall(t);
            Link.SendOwn("beastruin", new[] { t.At.x, t.At.y, t.At.z });
        }

        private static int players;
        private static float tellAll; private static int told;

        internal static void Tick()
        {
            if (all.Count == 0 || Time.time < next) return;
            next = Time.time + 1f;
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.player != null, boss = Frost.Here;
            // Who came later sees them all standing: tell them which are down.
            int n = Photon.Pun.PhotonNetwork.InRoom ? Photon.Pun.PhotonNetwork.CurrentRoom.PlayerCount : 0;
            if (n > players && Games.Host) { tellAll = Time.time + 6f; told = 0; }
            players = n;
            if (tellAll > 0f && Time.time > tellAll)
            {
                tellAll = 0f;
                var f = new List<float>();
                if (boss && Games.Host) for (; told < all.Count && f.Count < Told; told++) { var t = all[told]; if (t.Back > 0f) { f.Add(t.At.x); f.Add(t.At.y); f.Add(t.At.z); } }
                if (boss && Games.Host && told < all.Count) tellAll = Time.time + 0.5f;      // the rest in a moment: a whole town can be down
                if (f.Count > 0) Link.SendOwn("beastruin", f.ToArray());
            }
            Vector3 me = have ? pm.player.transform.position : Vector3.zero;
            foreach (var t in all)
            {
                if (t.Back <= 0f) continue;
                if (!boss && t.Back > Time.time + 30f) t.Back = Time.time + UnityEngine.Random.Range(15f, 30f);
                if (Time.time < t.Back || have && Edge(t, me) < 8f && me.y < t.At.y + t.Half.y + 4f || Beasts.Here && Edge(t, Beasts.At) < 14f) continue;       // not on top of someone
                if (t.Go != null) t.Go.SetActive(true);
                t.Back = 0f;
            }
        }

        internal static void Message(PunPlayer from, object[] d)
        {
            if (!from.IsMasterClient || Games.Host || d.Length < 2 || !(d[1] is float[] f) || !Frost.Here) return;
            Look();
            for (int i = 0; i + 2 < f.Length && i < Told; i += 3)
            {
                var t = Same(new Vector3(f[i], f[i + 1], f[i + 2]));
                if (t != null) Fall(t);
            }
        }
    }
}
