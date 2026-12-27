// Night over Shiganshina while the Wall Ripper is there: the night sky of Utgard Keep, dark fog, and the town's baked daylight turned down.
// The six pictures of that sky are read from the game's own files (sharedassets3.assets.resS of version 0.5.0), so the mod brings none of
// them with it. With another version of the game the sky stays as it is and only the light changes. When the boss is gone, it is day again.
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
        private const int Side = 2048, Bytes = Side * Side / 2;                  // each picture: DXT1, no smaller copies
        private static readonly string[] Names = { "_FrontTex", "_BackTex", "_LeftTex", "_RightTex", "_UpTex", "_DownTex" };
        private static readonly long[] At = { 11883928, 16427784, 21321152, 18524936, 6990560, 13981080 };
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
                try { Sky(); } catch (Exception e) { Safe.WarnOnce("nightsky", "the night sky: " + e.Message); }
                oldMaps = LightmapSettings.lightmaps;
                newMaps = oldMaps != null ? (LightmapData[])oldMaps.Clone() : null;
                mapsDone = 0;
                nextMap = Time.time + 0.3f;
            }
            catch (Exception e) { Safe.WarnOnce("night", "night over Shiganshina: " + e); }
        }

        /// <summary>The sky of Utgard Keep, on a copy of this map's own sky material.</summary>
        private static void Sky()
        {
            string assets = Path.Combine(Application.dataPath, "sharedassets3.assets"), res = assets + ".resS";
            if (oldSky == null || !oldSky.HasProperty("_FrontTex") || !File.Exists(assets) || !File.Exists(res) || new FileInfo(assets).Length != 4108520) return;
            var made = new Texture2D[6];
            using (var f = File.OpenRead(res))
            {
                if (f.Length < 21321152L + Bytes) return;
                var data = new byte[Bytes];
                for (int i = 0; i < 6; i++)
                {
                    f.Position = At[i];
                    int got = 0;
                    while (got < Bytes) { int n = f.Read(data, got, Bytes - got); if (n <= 0) return; got += n; }
                    var t = new Texture2D(Side, Side, TextureFormat.DXT1, false) { wrapMode = TextureWrapMode.Clamp, name = "DoggoLeveling_Night" };
                    mine.Add(t);
                    t.LoadRawTextureData(data);
                    t.Apply(false, true);
                    made[i] = t;
                }
            }
            sky = new Material(oldSky) { name = "DoggoLeveling_NightSky" };
            mine.Add(sky);
            for (int i = 0; i < 6; i++) sky.SetTexture(Names[i], made[i]);
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1f);
            if (sky.HasProperty("_Tint")) sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            if (sky.HasProperty("_Rotation")) sky.SetFloat("_Rotation", 0f);
            RenderSettings.skybox = sky;
            DynamicGI.UpdateEnvironment();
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
