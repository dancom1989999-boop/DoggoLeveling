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
        private static string folder;

        private static string FileOf(string name, bool linear)
        {
            if (folder == null) { folder = Path.Combine(BepInEx.Paths.CachePath, "DoggoLeveling"); Directory.CreateDirectory(folder); }
            using (var s = typeof(Forest).Assembly.GetManifestResourceStream(name + ".jpg"))      // another picture with the same name has another size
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
                    if (f != null && File.Exists(f)) reading[n] = Task.Run(() => Read(f));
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
        internal static void Forget() => reading.Clear();

        /// <summary>True: it is still being read, come back later.</summary>
        internal static bool Busy(string name) => reading.TryGetValue(name, out var t) && !t.IsCompleted;

        /// <summary>The picture, or null: it was never made ready (or the file is broken).</summary>
        internal static Texture2D Take(string name, bool linear)
        {
            if (!reading.TryGetValue(name, out var t) || t.IsFaulted || t.Result == null) return null;
            var r = t.Result;
            reading.Remove(name);
            try
            {
                var x = new Texture2D(r.W, r.H, (TextureFormat)r.Format, r.Mips > 1, linear);
                x.LoadRawTextureData(r.D);
                x.Apply(false, true);
                return x;
            }
            catch (Exception e) { Safe.WarnOnce("preload2", "a ready picture: " + e.Message); return null; }
        }

        /// <summary>Keeps this one for the next time. It must still be readable.</summary>
        internal static void Keep(string name, Texture2D t, bool linear)
        {
            try
            {
                var d = t.GetRawTextureData();
                int w = t.width, h = t.height, f = (int)t.format, m = t.mipmapCount;
                string file = FileOf(name, linear);
                if (file == null) return;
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
