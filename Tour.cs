// "Take pictures of this map": from many places, written into BepInEx/DoggoPictures, with a small report about the speed. So one can see what a map really looks like in the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AoQShared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Tour
    {
        private struct View { internal Vector3 At, To; }
        private static readonly List<View> views = new List<View>();
        private static int turn = -1;
        private static float next, time, worst;
        private static int frames;
        private static string folder, name;
        private static Camera eye;
        private static RenderTexture film;
        private static readonly StringBuilder report = new StringBuilder();

        internal static bool Running => turn >= 0;
        /// <summary>What is far from here is hidden or drawn plainer. During the tour that goes by the place of the picture.</summary>
        internal static Vector3 From(Vector3 me) => turn >= 1 && turn <= views.Count ? views[turn - 1].At : me;

        private static void V(float x, float y, float z, float a, float b, float c) => views.Add(new View { At = new Vector3(x, y, z), To = new Vector3(a, b, c) });

        internal static void Start()
        {
            if (Running) return;
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null) { Plugin.Say("Go to a map first", true); return; }
            views.Clear();
            string map = Plugin.Map;
            if (map.Contains("UtgardKeep"))
            {
                name = "utgard" + Forest.Utgard.Wanted();
                V(150, 45, -10, 70, 15, 120); V(-40, 60, 240, 70, 10, 120); V(63, 2, 5, 63, 14, 60); V(63, 3, 58, 60, 12, 150); V(63, 5, 101, 38, 25, 176); V(63, 5, 101, 110, 8, 60); V(63, 5, 101, 130, 12, 150); V(63, 5, 101, 20, 10, 60);
                V(38.2f, 66.8f, 170, 38.2f, 68, 184); V(38.2f, 66.8f, 184, 60, 60, 120); V(31, 3, 85, 31, 5, 120); V(101, 3, 62, 101, 4, 74); V(111, 3, 150, 111, 3, 130); V(60, 2, 170, 20, 4, 150); V(90, 3, 160, 38, 30, 177); V(38, 3, 165, 38, 4, 180);
                V(38, 17, 184, 38, 16, 165); V(38, 33, 184, 38, 31, 165); V(38, 49, 184, 38, 47, 165); V(70, 14, 190, 110, 12, 190); V(100, 30, 100, 60, 5, 150); V(140, 20, 190, 100, 5, 120); V(-60, 3, 60, 40, 15, 100); V(200, 3, 200, 60, 20, 150);
            }
            else if (map.Contains("Training"))
            {
                name = "training" + Forest.Camp.Wanted();
                V(75, 2, 0, -100, 10, 40); V(-122, 9, 30, -170, 3, 80); V(-160, 3, 96, -160, 5, 20); V(-120, 40, -70, -170, 0, 60); V(-150, 2, 130, -170, 5, 180); V(-172, 2, 150, -110, 6, 170); V(-190, 2, 40, -120, 4, 70); V(60, 55, 20, -160, 0, 80);
                V(-186, 3, 104, -186, 5, 20); V(-150, 40, -60, -200, 0, 80); V(190, 14, 60, 270, 10, 90); V(-40, 10, 240, 40, 3, 275); V(-262, 2, 55, -200, 4, 70); V(-240, 25, 170, -180, 3, 70); V(-90, 3, -36, -140, 4, -20); V(20, 60, 300, 0, 0, 200);
            }
            else
            {
                name = "map";
                var c = pm.player.transform.position;
                for (int i = 0; i < 8; i++) { var d = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward; views.Add(new View { At = c + Vector3.up * 0.7f, To = c + d * 20f + Vector3.up * 2f }); }
                for (int i = 0; i < 12; i++) { var d = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * (i % 2 == 0 ? 130f : 260f); views.Add(new View { At = d + Vector3.up * 24f, To = d * 1.35f + Vector3.up * 5f }); }
            }
            try { folder = Path.Combine(BepInEx.Paths.BepInExRootPath, "DoggoPictures"); Directory.CreateDirectory(folder); }
            catch (Exception e) { Plugin.Say("The pictures can't be saved: " + e.Message, true); return; }
            turn = 0; frames = 0; time = worst = 0f; next = Time.unscaledTime + 4f;
            report.Length = 0;
            report.AppendLine("DoggoLeveling " + ModInfo.Version + ", " + map + ", " + name + ", graphics level " + Detail.Level + ", " + SystemInfo.graphicsDeviceName + ", " + SystemInfo.processorType);
            Plugin.Say("Stand still for a moment: pictures of this map are being taken");
        }

        private static void Stop(string say)
        {
            turn = -1;
            if (eye != null) Object.Destroy(eye.gameObject);
            if (film != null) { film.Release(); Object.Destroy(film); }
            eye = null; film = null;
            if (say != null) Plugin.Say(say);
        }

        internal static void Tick()
        {
            if (!Running) return;
            float dt = Time.unscaledDeltaTime;
            if (turn == 0) { frames++; time += dt; worst = Mathf.Max(worst, dt); }
            if (Time.unscaledTime < next) return;
            try
            {
                if (turn == 0)                                     // the first seconds: how fast it is
                {
                    int looks = 0, seen = 0, layers = 0, walls = 0;
                    foreach (var r in Object.FindObjectsOfType<Renderer>()) { if (!r.enabled) continue; looks++; if (r.isVisible) { seen++; layers += r.sharedMaterials.Length; } }
                    foreach (var c in Object.FindObjectsOfType<Collider>()) if (c.enabled) walls++;
                    var me = PlayerManager.instance.player.transform.position;
                    report.AppendLine($"at {me.x:0} {me.y:0} {me.z:0}: {frames / Mathf.Max(time, 0.01f):0.0} pictures a second, the slowest took {worst * 1000f:0} ms; {looks} things, {seen} in sight with {layers} layers, {walls} walls, mist {RenderSettings.fogStartDistance:0}-{RenderSettings.fogEndDistance:0}");
                }
                else Shoot(views[turn - 1]);
                turn++;
                next = Time.unscaledTime + 0.8f;                   // time for what is hidden to come back
                if (turn <= views.Count) return;
                File.WriteAllText(Path.Combine(folder, name + ".txt"), report.ToString());
                Stop("Done. The pictures are in BepInEx, folder DoggoPictures");
            }
            catch (Exception e) { Safe.WarnOnce("tour", "pictures of the map: " + e); Stop("The pictures did not work: " + e.Message); }
        }

        private static void Shoot(View v)
        {
            const int w = 1280, h = 720;
            var main = Camera.main;
            if (eye == null)
            {
                eye = new GameObject("DoggoLeveling_Tour").AddComponent<Camera>();
                eye.enabled = false;
                if (main != null) { eye.clearFlags = main.clearFlags; eye.backgroundColor = main.backgroundColor; eye.cullingMask = main.cullingMask; eye.farClipPlane = main.farClipPlane; eye.renderingPath = main.renderingPath; }
                eye.nearClipPlane = 0.1f;
                eye.stereoTargetEye = StereoTargetEyeMask.None;
                film = new RenderTexture(w, h, 24) { antiAliasing = 2 };
                eye.targetTexture = film;
            }
            eye.fieldOfView = 62f;
            eye.aspect = w / (float)h;
            eye.transform.position = v.At;
            eye.transform.LookAt(v.To);
            eye.Render();
            var was = RenderTexture.active;
            RenderTexture.active = film;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(folder, $"{name}_{turn:00}.jpg"), t.EncodeToJPG(85));
            Object.Destroy(t);
        }
    }
}
