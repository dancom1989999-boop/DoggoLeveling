// The pictures of the maps, ready before you need them. A picture has to be unpacked and packed again for the graphics card, and that takes a moment for each. So it is done once,
// and the result is kept in BepInEx, folder cache, DoggoLeveling. From then on a map only reads them, on another processor core, and they are there at once.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AoQShared;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Preload
    {
        private sealed class Raw { internal int W, H, Format, Mips; internal byte[] D; }
        private static readonly Dictionary<string, Task<Raw>> reading = new Dictionary<string, Task<Raw>>();
        private static readonly Dictionary<string, float> asked = new Dictionary<string, float>();
        private static string folder;

        private static string FileOf(string name, bool linear)
        {
            if (folder == null) { folder = Path.Combine(BepInEx.Paths.CachePath, "DoggoLeveling"); Directory.CreateDirectory(folder); }
            using (var s = Maps.Open(name.IndexOf('.') > 0 ? name : name + ".jpg"))      // another picture with the same name has another size
                return s == null ? null : Path.Combine(folder, name + "_" + s.Length + (linear ? "_n" : "") + ".dxt");
        }

        /// <summary>Begins to read these pictures, if they were made ready before.</summary>
        internal static void Ask(IEnumerable<string> names)
        {
            foreach (var n in names)
            {
                if (reading.ContainsKey(n)) continue;
                try
                {
                    string f = FileOf(n, n.EndsWith("_n", StringComparison.Ordinal));
                    if (f != null && File.Exists(f)) { reading[n] = Task.Run(() => Read(f)); asked[n] = Time.unscaledTime; }
                }
                catch (Exception e) { Safe.WarnOnce("preload", "ready pictures: " + e.Message); return; }
            }
        }
        private static Raw Read(string f)
        {
            var b = File.ReadAllBytes(f);
            if (b.Length < 24 || BitConverter.ToInt32(b, 0) != 0x31474F44) return null;
            var r = new Raw { W = BitConverter.ToInt32(b, 4), H = BitConverter.ToInt32(b, 8), Format = BitConverter.ToInt32(b, 12), Mips = BitConverter.ToInt32(b, 16), D = new byte[b.Length - 20] };
            Buffer.BlockCopy(b, 20, r.D, 0, r.D.Length);
            return r;
        }
        /// <summary>Was it made ready before?</summary>
        internal static bool Has(string name) { try { string f = FileOf(name, false); return f != null && File.Exists(f); } catch (Exception) { return false; } }

        /// <summary>What nobody fetched in a while goes: it is only bytes that lie in the memory.</summary>
        private static void Old()
        {
            foreach (var n in new List<string>(reading.Keys))
                if (reading[n].IsCompleted && (!asked.TryGetValue(n, out float at) || Time.unscaledTime - at > 120f)) { reading.Remove(n); asked.Remove(n); }
        }

        // ---- while you play: what comes next ----

        private static string level = "";
        private static float next;
        private static readonly Queue<string> soon = new Queue<string>();

        /// <summary>The pictures of the map you are on. In the menu: those of the maps that you have switched on. Then, a little at a time, the pictures of the better bosses.</summary>
        internal static void Tick()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            if (level != Plugin.Map)
            {
                level = Plugin.Map;
                soon.Clear();
                Old();
                bool wood = level.Contains("Forest"), camp = level.Contains("Training"), keep = level.Contains("Utgard"), none = !(wood || camp || keep || level.Contains("Shiganshina") || level.Contains("Crystal"));
                foreach (var n in Forest.Pictures(wood, camp, keep, none)) if (!soon.Contains(n)) soon.Enqueue(n);
                if (none && TownMap.Which > 0) soon.Enqueue(TownMap.Which == 2 ? "old_sheet" : "shig_sheet");
            }
            int open = 0;
            foreach (var t in reading.Values) if (!t.IsCompleted) open++;
            if (soon.Count > 0) { if (open < 2) Ask(new[] { soon.Dequeue() }); return; }
            next = Time.unscaledTime + 2f;
            Old();
            if (open == 0) BossLooks.Warm();
        }

        internal static bool Asked(string name) => reading.ContainsKey(name);
        /// <summary>True: it is still being read, come back later.</summary>
        internal static bool Busy(string name) => reading.TryGetValue(name, out var t) && !t.IsCompleted;

        /// <summary>The picture, or null: it was never made ready (or the file is broken).</summary>
        internal static Texture2D Take(string name, bool linear)
        {
            if (!reading.ContainsKey(name)) { if (name.IndexOf('.') < 0) return null; Ask(new[] { name }); }      // it waits then: still faster than unpacking it
            if (!reading.TryGetValue(name, out var t)) return null;
            Raw r = null;
            try { r = t.Result; } catch (Exception) { }
            reading.Remove(name);
            asked.Remove(name);
            if (r == null) return null;
            Texture2D x = null;
            try
            {
                x = new Texture2D(r.W, r.H, (TextureFormat)r.Format, r.Mips > 1, linear);
                x.LoadRawTextureData(r.D);
                x.Apply(false, true);
                x.name = "DoggoLeveling_" + name;
                return x;
            }
            catch (Exception e) { if (x != null) UnityEngine.Object.Destroy(x); Safe.WarnOnce("preload2", "a ready picture: " + e.Message); return null; }
        }

        private static readonly HashSet<string> keeping = new HashSet<string>();

        /// <summary>Keeps this one for the next time. It must still be readable.</summary>
        internal static void Keep(string name, Texture2D t, bool linear)
        {
            try
            {
                var d = t.GetRawTextureData();
                int w = t.width, h = t.height, f = (int)t.format, m = t.mipmapCount;
                string file = FileOf(name, linear);
                if (file == null || !keeping.Add(file)) return;      // the same one twice would write into each other's file
                Task.Run(() =>
                {
                    try
                    {
                        foreach (var old in Directory.GetFiles(folder, name + "_*.dxt")) if (old != file && char.IsDigit(Path.GetFileName(old)[name.Length + 1])) File.Delete(old);
                        using (var s = new BinaryWriter(File.Create(file + ".part"))) { s.Write(0x31474F44); s.Write(w); s.Write(h); s.Write(f); s.Write(m); s.Write(d); }
                        if (File.Exists(file)) File.Delete(file);
                        File.Move(file + ".part", file);
                    }
                    catch (Exception e) { Safe.WarnOnce("preload3", "keeping a picture: " + e.Message); }
                });
            }
            catch (Exception e) { Safe.WarnOnce("preload3", "keeping a picture: " + e.Message); }
        }
    }
}
