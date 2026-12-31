// The pictures of the menu, from inside the mod.
using System.Collections.Generic;
using System.IO;
using AoQMM;
using AoQShared;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Pics
    {
        private static readonly Dictionary<string, Texture2D> loaded = new Dictionary<string, Texture2D>();

        private static Dictionary<string, byte[]> packed;

        /// <summary>One of the pictures in art/menu.pak and art/wear.pak, or null.</summary>
        internal static Texture2D Get(string name)
        {
            if (loaded.TryGetValue(name, out var t)) return t;
            if (packed == null) { packed = Unpack("menu.pak"); foreach (var kv in Unpack("wear.pak")) packed[kv.Key] = kv.Value; }
            if (!packed.TryGetValue(name, out var bytes)) Safe.Log?.LogWarning("The picture " + name + " is missing from the mod");
            else
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "DoggoLeveling_" + name, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                if (!t.LoadImage(bytes)) t = null;
            }
            return loaded[name] = t;
        }

        /// <summary>How many, then for each its name, its length and the .png itself.</summary>
        private static Dictionary<string, byte[]> Unpack(string file)
        {
            var all = new Dictionary<string, byte[]>();
            using (var stream = typeof(Pics).Assembly.GetManifestResourceStream(file))
            {
                if (stream == null) return all;
                using (var r = new BinaryReader(stream))
                    for (int left = r.ReadInt32(); left > 0; left--)
                    {
                        string name = r.ReadString();
                        all[name] = r.ReadBytes(r.ReadInt32());
                    }
            }
            return all;
        }

        /// <summary>A text file from the art folder.</summary>
        internal static string[] Lines(string name)
        {
            using (var stream = Maps.Open(name))                // in the mod itself, or in one of its parts
            {
                if (stream == null) return new string[0];
                using (var r = new StreamReader(stream)) return r.ReadToEnd().Replace("\r", "").Split('\n');
            }
        }

        /// <summary>Puts a picture in front of the row that was just added.</summary>
        internal static PageBuilder Pic(this PageBuilder p, string name)
        {
            var t = Get(name);
            return t != null ? p.Icon(ImageRef.Texture(t)) : p;
        }
    }
}
