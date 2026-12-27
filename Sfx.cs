// The sounds of this mod: the bosses, paintball, capture the flag and the shop. They are in art/sounds.pak and made with maths by
// tools/sounds.py of the Quest version, so they are nobody else's.
using System;
using System.Collections.Generic;
using System.IO;
using AoQShared;
using BepInEx.Configuration;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Sfx
    {
        private const int Rate = 22050;
        internal static ConfigEntry<float> Volume;
        private static Dictionary<string, byte[]> packed;
        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private static readonly AudioSource[] voices = new AudioSource[18];
        private static readonly float[] started = new float[18];
        private static GameObject root;

        internal static void Init() => Volume = Plugin.Cfg.Bind("Sounds", "Volume", 0.8f, new ConfigDescription("How loud the sounds of this mod are.", new AcceptableValueRange<float>(0f, 1f)));

        private static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var c) && c != null) return c;
            if (packed == null) packed = Unpack();
            if (!packed.TryGetValue(name, out var raw)) { Safe.WarnOnce("sound-" + name, "the sound " + name + " is missing from the mod"); return null; }
            var data = new float[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                float v = raw[i] / 127.5f - 1f;
                data[i] = Mathf.Sign(v) * (Mathf.Pow(256f, Mathf.Abs(v)) - 1f) / 255f;
            }
            c = AudioClip.Create("DoggoLeveling_" + name, data.Length, 1, Rate, false);
            c.hideFlags = HideFlags.HideAndDontSave;
            c.SetData(data, 0);
            return clips[name] = c;
        }

        /// <summary>How many, then for each its name (12 letters), its length and one byte for every moment.</summary>
        private static Dictionary<string, byte[]> Unpack()
        {
            var all = new Dictionary<string, byte[]>();
            using (var stream = typeof(Sfx).Assembly.GetManifestResourceStream("sounds.pak"))
            {
                if (stream == null) return all;
                using (var r = new BinaryReader(stream))
                    for (int left = r.ReadInt32(); left > 0; left--)
                    {
                        string name = System.Text.Encoding.ASCII.GetString(r.ReadBytes(12)).TrimEnd('\0');
                        all[name] = r.ReadBytes(r.ReadInt32());
                    }
            }
            return all;
        }

        /// <summary>A sound at a place. It is at its loudest up to "near" metres away. Returns its source, so it can be moved along.</summary>
        internal static AudioSource Play(string name, Vector3 at, float volume = 1f, float near = 3f, float pitch = 1f) => Start(name, at, volume, near, pitch, 1f);

        /// <summary>A sound that only you hear, right at your ears.</summary>
        internal static void Me(string name, float volume = 0.6f, float pitch = 1f) => Start(name, Vector3.zero, volume, 1f, pitch, 0f);

        private static AudioSource Start(string name, Vector3 at, float volume, float near, float pitch, float space)
        {
            if (Volume == null || Volume.Value <= 0f) return null;
            var clip = Clip(name);
            if (clip == null) return null;
            if (root == null)
            {
                root = new GameObject("DoggoLeveling_Sounds") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(root);
                for (int i = 0; i < voices.Length; i++)
                {
                    var g = new GameObject("voice");
                    g.transform.SetParent(root.transform, false);
                    var s = voices[i] = g.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.dopplerLevel = 0f;
                    s.rolloffMode = AudioRolloffMode.Logarithmic;
                }
            }
            int best = 0;                                // a free one, or else the one that has been playing longest
            for (int i = 0; i < voices.Length; i++)
            {
                if (!voices[i].isPlaying) { best = i; break; }
                if (started[i] < started[best]) best = i;
            }
            var v = voices[best];
            v.Stop();
            started[best] = Time.unscaledTime;
            v.transform.position = at;
            v.clip = clip;
            v.pitch = pitch;
            v.volume = Mathf.Clamp01(volume * Volume.Value);
            v.spatialBlend = space;
            v.minDistance = near;
            v.maxDistance = near * 60f;
            v.Play();
            return v;
        }

        /// <summary>For a sound that belongs to something that moves.</summary>
        internal static void Follow(AudioSource s, string name, Vector3 at)
        {
            if (s != null && s.isPlaying && s.clip != null && s.clip.name == "DoggoLeveling_" + name) s.transform.position = at;
        }

        internal static void Stop(AudioSource s, string name)
        {
            if (s != null && s.isPlaying && s.clip != null && s.clip.name == "DoggoLeveling_" + name) s.Stop();
        }
    }
}
