// Night over Shiganshina while the Wall Ripper is there: the night sky of Utgard Keep, dark fog, and the town's baked daylight turned down.
// The six pictures of that sky are read from the game's own files (found there by their names), so the mod brings none of them with it.
// If they are not found, the sky stays as it is and only the light changes. When the boss is gone, it is day again.
// PC only: the Quest version of the game has no way left to change the sky.
using System;
using System.Collections.Generic;
using System.IO;
using AoQShared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Night
    {
        private static readonly string[] Names = { "_FrontTex", "_BackTex", "_LeftTex", "_RightTex", "_UpTex", "_DownTex" };
        private static readonly string[] Pictures = { "Night Moon Burst_Cam_0_Front+Z", "Night Moon Burst_Cam_1_Back-Z", "Night Moon Burst_Cam_2_Left+X", "Night Moon Burst_Cam_3_Right-X", "Night Moon Burst_Cam_4_Up+Y", "Night Moon Burst_Cam_5_Down-Y" };
        private static readonly Color FogNight = new Color(0.045f, 0.055f, 0.09f), AmbientNight = new Color(0.16f, 0.19f, 0.3f), SunNight = new Color(0.55f, 0.6f, 0.74f);
        private static bool on;
        private static float kept, nextMap;
        private static Material oldSky, sky;
        private static Color oldFog, oldAmbient, oldSun;
        private static float oldDensity, oldSunPower;
        private static Light sun;
        private static LightmapData[] oldMaps, newMaps;
        private static int mapsDone;
        private static readonly List<Object> mine = new List<Object>();

        /// <summary>The boss is still here.</summary>
        internal static void Keep() { kept = Time.time; }
        internal static bool Up => on;

        internal static void Begin()
        {
            if (on || !Rip.Map) return;
            on = true;
            kept = Time.time;
            try
            {
                oldSky = RenderSettings.skybox; oldFog = RenderSettings.fogColor; oldDensity = RenderSettings.fogDensity; oldAmbient = RenderSettings.ambientLight;
                sun = RenderSettings.sun;
                if (sun == null) foreach (var l in Object.FindObjectsOfType<Light>()) if (l.type == LightType.Directional) { sun = l; break; }
                if (sun != null) { oldSun = sun.color; oldSunPower = sun.intensity; sun.color = SunNight; sun.intensity = oldSunPower * 0.45f; }
                RenderSettings.fogColor = FogNight;
                RenderSettings.fogDensity = oldDensity * 2f;
                RenderSettings.ambientLight = AmbientNight;
                try { Sky(); } catch (Exception e) { Why(e.Message); }
                oldMaps = LightmapSettings.lightmaps;
                newMaps = oldMaps != null ? (LightmapData[])oldMaps.Clone() : null;
                mapsDone = 0;
                nextMap = Time.time + 0.3f;
            }
            catch (Exception e) { Safe.WarnOnce("night", "night over Shiganshina: " + e); }
        }

        /// <summary>Where one picture of that sky is in the game's files: found by its name, so it also works with another build of the same version.</summary>
        private static bool FindPicture(byte[] d, string name, out long at, out int size, out int wide, out int high, out int format, out string res)
        {
            at = 0; size = wide = high = format = 0; res = null;
            int l = name.Length, pad = (l + 3) & ~3;
            for (int i = 0; i + 4 + pad + 260 < d.Length; i++)
            {
                if (d[i] != l || d[i + 1] != 0 || d[i + 2] != 0 || d[i + 3] != 0) continue;
                bool same = true;
                for (int k = 0; k < pad && same; k++) same = d[i + 4 + k] == (k < l ? (byte)name[k] : (byte)0);
                if (!same) continue;
                int p = i + 4 + pad;
                wide = BitConverter.ToInt32(d, p + 8); high = BitConverter.ToInt32(d, p + 12); size = BitConverter.ToInt32(d, p + 16); format = BitConverter.ToInt32(d, p + 20);
                for (int q = p + 36; q < p + 200; q++)         // further on: where it is in the other file, how long, and that file's name
                {
                    if (d[q] != (byte)'s' || d[q + 1] != (byte)'h' || d[q + 2] != (byte)'a' || d[q + 3] != (byte)'r') continue;
                    int pl = BitConverter.ToInt32(d, q - 4);
                    if (pl < 6 || pl > 60 || BitConverter.ToInt32(d, q - 8) != size) continue;
                    at = BitConverter.ToUInt32(d, q - 12);
                    res = System.Text.Encoding.ASCII.GetString(d, q, pl);
                    return res.EndsWith(".resS", StringComparison.Ordinal) && wide > 0 && high > 0 && size > 0;
                }
            }
            return false;
        }

        /// <summary>The sky of Utgard Keep, on a copy of this map's own sky material.</summary>
        private static void Sky()
        {
            if (oldSky == null || !oldSky.HasProperty("_FrontTex")) { Why("this map's sky is of another kind"); return; }
            var made = new Texture2D[6];
            int have = 0;
            var files = new List<string>(Directory.GetFiles(Application.dataPath, "sharedassets*.assets"));
            string first = Path.Combine(Application.dataPath, "sharedassets3.assets");      // where it is in the build I know
            files.Sort((x, y) => string.Equals(x, first, StringComparison.OrdinalIgnoreCase) ? -1 : string.Equals(y, first, StringComparison.OrdinalIgnoreCase) ? 1 : string.CompareOrdinal(x, y));
            foreach (string file in files)
            {
                long len = new FileInfo(file).Length;
                if (len < 1000 || len > 200L << 20) continue;
                byte[] d = File.ReadAllBytes(file);
                for (int i = 0; i < 6; i++)
                {
                    if (made[i] != null || !FindPicture(d, Pictures[i], out long at, out int size, out int wide, out int high, out int format, out string resName)) continue;
                    string res = Path.Combine(Application.dataPath, resName);
                    if ((format != 10 && format != 12) || size != wide * high / (format == 10 ? 2 : 1) || !File.Exists(res)) continue;      // DXT1 or DXT5, no smaller copies
                    var data = new byte[size];
                    using (var f = File.OpenRead(res))
                    {
                        if (f.Length < at + size) continue;
                        f.Position = at;
                        int got = 0;
                        while (got < size) { int n = f.Read(data, got, size - got); if (n <= 0) break; got += n; }
                        if (got < size) continue;
                    }
                    var t = new Texture2D(wide, high, format == 10 ? TextureFormat.DXT1 : TextureFormat.DXT5, false) { wrapMode = TextureWrapMode.Clamp, name = "DoggoLeveling_Night" };
                    mine.Add(t);
                    t.LoadRawTextureData(data);
                    t.Apply(false, true);
                    made[i] = t;
                    have++;
                }
                if (have == 6) break;
            }
            if (have < 6) { Why("the night sky of Utgard Keep was not found in the game's files"); return; }
            sky = new Material(oldSky) { name = "DoggoLeveling_NightSky" };
            mine.Add(sky);
            for (int i = 0; i < 6; i++) sky.SetTexture(Names[i], made[i]);
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1f);
            if (sky.HasProperty("_Tint")) sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            if (sky.HasProperty("_Rotation")) sky.SetFloat("_Rotation", 0f);
            RenderSettings.skybox = sky;
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>The sky stays as it is: say why, in the log and to the host, so it can be mended.</summary>
        private static void Why(string why)
        {
            Safe.WarnOnce("nightsky", "the night sky: " + why);
            Link.SendOwn("beastwhy", "night sky: " + why);
        }

        /// <summary>One piece of the town's baked light, darker and bluer. The game's own picture can't be read, so it is drawn into one that can.</summary>
        private static void Darken(int i)
        {
            var src = oldMaps[i] != null ? oldMaps[i].lightmapColor : null;
            if (src == null) return;
            int w = src.width > 1024 ? src.width / 2 : src.width, h = src.height > 1024 ? src.height / 2 : src.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var before = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { wrapMode = src.wrapMode, filterMode = src.filterMode, name = "DoggoLeveling_NightLight" };
            mine.Add(t);
            t.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels32();
            for (int k = 0; k < px.Length; k++) { var c = px[k]; c.r = (byte)(c.r * 22 / 100); c.g = (byte)(c.g * 27 / 100); c.b = (byte)(c.b * 42 / 100); px[k] = c; }
            t.SetPixels32(px);
            t.Apply(false, true);
            newMaps[i] = new LightmapData { lightmapColor = t, lightmapDir = oldMaps[i].lightmapDir, shadowMask = oldMaps[i].shadowMask };
            LightmapSettings.lightmaps = newMaps;
        }

        /// <summary>Every frame.</summary>
        internal static void Tick()
        {
            if (!on) return;
            if (Time.time - kept > 1.5f || !Rip.Map) { End(); return; }
            if (oldMaps == null || mapsDone >= oldMaps.Length || Time.time < nextMap) return;
            nextMap = Time.time + 0.12f;                 // one at a time, so nothing stutters
            try { Darken(mapsDone); } catch (Exception e) { Safe.WarnOnce("nightlight", "the town's light at night: " + e.Message); mapsDone = oldMaps.Length; }
            mapsDone++;
        }

        private static void End()
        {
            on = false;
            try
            {
                if (oldSky != null) RenderSettings.skybox = oldSky;
                RenderSettings.fogColor = oldFog; RenderSettings.fogDensity = oldDensity; RenderSettings.ambientLight = oldAmbient;
                if (sun != null) { sun.color = oldSun; sun.intensity = oldSunPower; }
                if (oldMaps != null) LightmapSettings.lightmaps = oldMaps;
                DynamicGI.UpdateEnvironment();
            }
            catch (Exception e) { Safe.WarnOnce("nightend", "day over Shiganshina again: " + e.Message); }
            Forget();
        }

        private static void Forget()
        {
            foreach (var o in mine) if (o != null) Object.Destroy(o);
            mine.Clear();
            oldSky = sky = null; sun = null; oldMaps = newMaps = null;
        }

        /// <summary>Another level: its sky and light are its own again.</summary>
        internal static void Clear() { on = false; Forget(); }
    }
}
