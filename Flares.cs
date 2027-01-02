// The flare gun in a server, and what everyone holds. Every player sees the same flare:
//   - Two more colours. The game's gun has red, green, black, purple and white in a server. Brown calls the Beast Titan, like the game's own brown flare of single
//     player in 0.5.0h, gold the Attack Titan, blue the Jaw Titan, and pink the Colossal Titan, orange Rod Reiss, Ymir or Eren. For players without the mod both are white ones: that is what the game knows.
//   - The colour of the smoke comes with the flare itself, so it is right for everyone at once, and also for who joins while it still burns.
//   - The copy of somebody else's flare does not fall on its own any more. The game lets it fall while it also pulls it to its real place, metres beside it.
//   - Which gun or blade somebody holds and the ring of his gun are only told once by the game, so who joined later saw them wrong until the end. Here they are put right.
// The same as flares.c of the Quest version.
using System;
using System.Collections.Generic;
using System.Reflection;
using AoQShared;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Flares
    {
        private const int Green = 1, White = 4, Brown = 5, Gold = 6, Blue = 7, Pink = 8, Last = 9, Out = 8;           // after pink: orange, for Rod Reiss, Ymir or Eren: Kit.Giant
        private const int Ours = 5;
        /// <summary>The first word in the data of a brown (1), golden (2), blue (3) or pink (4) flare.</summary>
        private const string Mark = "dgFlare";
        /// <summary>What I hold: the colour of my flare gun, + 8 when it is out, + 16 for a broken and 32 for no left blade, + 64 and 128 for the right one.</summary>
        internal const string HandsKey = "dgHands";
        private static readonly Color[] rings = { Color.red, Color.green, Color.black, new Color(0.5f, 0f, 1f), Color.white, new Color(0.36f, 0.19f, 0.07f), new Color(1f, 0.72f, 0.08f), new Color(0.1f, 0.5f, 1f), new Color(1f, 0.25f, 0.62f), new Color(1f, 0.38f, 0.02f) };
        // the colour in the number everyone gets: 0 to 7, and 256 more for each one after that
        private static int Ring(int v) => (v & 7) + (v >> 8 & 7);
        private static readonly string[] called = { "", "brown", "golden", "blue", "pink", "orange" }, comer = { "", "Beast Titan", "Attack Titan", "Jaw Titan", "Colossal Titan", "one of the three giants" };
        private static readonly System.Reflection.FieldInfo fColour = Safe.Field(typeof(NetworkFlareGun), "currentColour"), fRing = Safe.Field(typeof(NetworkFlareGun), "flareGunRing");

        internal static void Init(Harmony h)
        {
            Safe.Patch(h, AccessTools.Method(typeof(PhotonNetwork), "Instantiate", new[] { typeof(string), typeof(Vector3), typeof(Quaternion), typeof(byte), typeof(object[]) }),
                prefix: Safe.Hook(typeof(Flares), nameof(Making)), postfix: Safe.Hook(typeof(Flares), nameof(Made)));
            Safe.Patch(h, AccessTools.Method(typeof(PhotonNetwork), "NetworkInstantiate", new[] { typeof(InstantiateParameters), typeof(bool), typeof(bool) }), postfix: Safe.Hook(typeof(Flares), nameof(Came)));
            var first = Safe.Hook(typeof(Flares), nameof(GunAfter)); first.priority = Priority.First;
            foreach (var g in new[] { typeof(NetworkFlareGun), typeof(FireFlare) }) Safe.Patch(h, Safe.Method(g, "Update"), prefix: Safe.Hook(typeof(Flares), nameof(GunBefore)), postfix: first);
        }

        internal static void Clear() { comesAt = 0f; expected.Clear(); others.Clear(); flying.Clear(); }

        // ---- my own gun ----

        private static NetworkFlareGun gun;
        private static float nextGun, comesAt;
        private static int colour, comes;

        // ---- which of ours are in my gun: the ticks in the settings ----
        internal static readonly string[] Titles = { "Brown flare", "Golden flare", "Blue flare", "Pink flare", "Orange flare" };
        internal static string Calls(int k) => k == 4 ? "Rod Reiss Titan, Ymir or Eren: choose on the page Bosses" : comer[k + 1];
        private static int Which(int kind) => kind == 5 ? Kit.GiantNow : Frost.BeastTitan + kind - 1;
        /// <summary>One bit for each colour that is not ticked, so a new one is always there.</summary>
        internal static bool Ticked(int k) => (Progress.Get("set_noflares") >> k & 1) == 0;
        internal static void Tick(int k, bool on) { int v = Progress.Get("set_noflares"); Progress.Put("set_noflares", on ? v & ~(1 << k) : v | 1 << k); }
        /// <summary>The flares of the others can kill me: my own switch.</summary>
        /// <summary>Version 2.3.1: this, the better bosses and the better titans start on, also for who has the mod already. Once: who switches one off after that keeps it off.</summary>
        internal static void StartsOn()
        {
            if (Progress.Get("did_on_core") == 1) return;
            Kill = true;
            foreach (var w in new[] { ("Bosses", "BetterBosses"), ("Titans", "BetterTitans") }) if (Plugin.Cfg.TryGetEntry(w.Item1, w.Item2, out BepInEx.Configuration.ConfigEntry<bool> e)) e.Value = true;
            Progress.Put("did_on_core", 1);
        }
        internal static bool Kill { get => Progress.Get("set_flaredie") == 1; set => Progress.Put("set_flaredie", value ? 1 : 0); }
        private static int Mine() { int n = 0; for (int k = 0; k < Ours; k++) if (Ticked(k)) n++; return Parts.Here(Parts.Bosses) ? n : 0; }
        /// <summary>The place in the gun, and which colour is there.</summary>
        private static int Real(int place)
        {
            if (place <= White) return place;
            if (!Parts.Here(Parts.Bosses)) return White;
            for (int k = 0, at = White; k < Ours; k++) if (Ticked(k) && ++at == place) return Brown + k;
            return White;
        }

        private static void MyGun()
        {
            float t = Time.time;
            if (gun == null)
            {
                if (t < nextGun) return;
                nextGun = t + 1f;
                foreach (var g in Resources.FindObjectsOfTypeAll<NetworkFlareGun>())
                    if (g != null && g.gameObject.scene.IsValid() && g.photonView != null && g.photonView.IsMine) { gun = g; break; }
                if (gun == null) return;
            }
            var all = gun.flareColours;
            int n = White + 1 + Mine();                          // the game's five, and those of ours that are ticked
            if (all != null && all.Length > White && all.Length <= Last + 1 && all.Length != n)
            {
                var more = new GameObject[n];
                for (int i = 0; i < n; i++) more[i] = all[Mathf.Min(i, White)];
                gun.flareColours = more;
                if (Safe.Get<int>(gun, fColour) >= n) { fColour?.SetValue(gun, 0); var first = Safe.Get<Material>(gun, fRing); if (first != null) first.color = rings[0]; }
            }
            int now = Real(Safe.Get<int>(gun, fColour));
            if (now != colour)
            {
                colour = now;
                if (now >= Brown && now <= Last) { var ring = Safe.Get<Material>(gun, fRing); if (ring != null) ring.color = rings[now]; Plugin.Show(now > Pink ? "Orange flare: the " + OwnMenu.BossName(Kit.GiantNow) : now == Pink ? "Pink flare: the Colossal Titan" : now == Blue ? "Blue flare: the Jaw Titan, " + Jaw.Who[Jaw.Picked] : now == Gold ? "Golden flare: the Attack Titan" : "Brown flare: the Beast Titan"); }
            }
            if (comesAt > 0f && t > comesAt) { comesAt = 0f; if (Games.Host && !Frost.Taken(comes)) Frost.Summon(comes); }
        }

        /// <summary>A brown or a golden flare of mine is about to be made: the word for it goes along with it.</summary>
        private static void Making(string __0, ref object[] __4)
        {
            try { if (gun != null && colour >= Brown && colour <= Last && __4 == null && !Rebels.Here && __0 != null && __0.StartsWith("WhiteFlare", StringComparison.Ordinal)) __4 = new object[] { Mark, colour - Brown + 1 }; }
            catch (Exception e) { Safe.WarnOnce("flare1", "flare: " + e); }
        }

        private static int KindOf(object[] data) => data != null && data.Length > 1 && data[0] is string s && s == Mark && data[1] is int k && k > 0 && k <= Ours ? k : 0;

        /// <summary>A flare of mine has just left the gun, however it was fired: other mods load the gun again at once, so the gun itself does not tell.</summary>
        private static void Made(string __0, object[] __4, GameObject __result)
        {
            try
            {
                int kind = KindOf(__4);
                if (gun == null || __result == null || __0 == null || !__0.Contains("Flare") || Rebels.Here || __4 != null && __4.Length > 0 && kind == 0) return;
                if (kind > 0)
                {
                    Safe.Log?.LogInfo("a " + called[kind] + " flare");
                    if (kind < 3) Link.SendOwn("ape", 5, kind);                // for older versions, which don't look at the flare itself
                    if (!Games.Host) Plugin.Show(kind == 5 ? "Only the host's orange flare calls a giant" : $"Only the host's {called[kind]} flare calls the {comer[kind]}");
                    else if (!Frost.Taken(Which(kind))) { if (comesAt > 0f && comes != Which(kind)) Frost.Summon(comes); comes = Which(kind); if (comesAt <= 0f) comesAt = Time.time + 0.8f; }
                    else Plugin.Show(Frost.Alone ? "There is a boss here who wants to be alone" : "He is here already");
                }
                else if (colour == Green && Games.Host && (Kit.Many > 0 || Kit.AnyComes) && __0.StartsWith("GreenFlare", StringComparison.Ordinal)) Frost.Dismiss();
            }
            catch (Exception e) { Safe.WarnOnce("flare2", "flare: " + e); }
        }

        // ---- every flare here, mine and the others' ----

        /// <summary>Something was made for the whole server, by me or by somebody else.</summary>
        private static void Came(GameObject __result)
        {
            try
            {
                if (__result == null) return;
                string name = __result.name;
                Lists.Made(name);
                if (!name.Contains("Flare-Network")) return;
                var v = __result.GetComponent<PhotonView>();
                if (v == null) return;
                int kind = KindOf(v.InstantiationData);
                if (kind > 0) Trails(__result, kind);
                else if (!v.IsMine && name.StartsWith("WhiteFlare", StringComparison.Ordinal))
                    for (int i = 0; i < expected.Count; i++) if (expected[i].Actor == v.OwnerActorNr) { Trails(__result, expected[i].Gold ? 2 : 1); expected.RemoveAt(i); break; }
                var body = v.IsMine ? null : __result.GetComponent<Rigidbody>();
                if (v.IsMine && gun != null) Shot_(gun.barrelEnd);
                if (Kill && flying.Count < Most) NewShot(__result.transform, v.IsMine, v.Owner != null ? v.Owner.NickName : "somebody");
                if (body != null) body.isKinematic = true;       // it goes where its owner's one goes, and nowhere else
            }
            catch (Exception e) { Safe.WarnOnce("flare3", "flare: " + e); }
        }

        // those that fly just now, for who wants to die from them
        private sealed class Shot { internal Transform O; internal string From; internal float Born, Near, Went; internal Vector3 At, Way, Eye, Start; internal bool Mine, Moved, Turned; }      // Way: where it went last, Eye: where my head was when I shot, Near: how far it was from me then
        private static readonly List<Shot> flying = new List<Shot>();
        private static float flareSafe, nextAlone, nextTag;
        private const int Most = 32;
        private const float Lives = 30f, OwnAfter = 0.25f, OwnWide = 0.9f, OwnFall = 1.5f, Touches = 0.85f;      // the same as in flares.c
        /// <summary>How far a place is from my head, neck and chest. Not further down: the hand with the gun is there, and who leans forward has no legs under his head.</summary>
        private static float FromTop(Vector3 p, Vector3 eye) => Vector3.Distance(p, new Vector3(eye.x, Mathf.Clamp(p.y, eye.y - 0.55f, eye.y + 0.1f), eye.z));
        private static void NewShot(Transform o, bool mine, string from)
        {
            var pm = PlayerManager.instance;
            var eye = pm != null && pm.centerEyeAnchor != null ? pm.centerEyeAnchor.transform.position : new Vector3(0f, -999f, 0f);
            flying.Add(new Shot { O = o, Mine = mine, From = from, Born = Time.time, Went = Time.time, At = o.position, Start = o.position, Eye = eye, Near = FromTop(o.position, eye) });
        }
        /// <summary>My own flare starts in my hand, so being near it says nothing. It gets me when I shoot at myself, and when it comes back: off the ground or a wall, or down from the sky.
        /// It is so fast that it is through me within one picture, so the whole way is looked at.</summary>
        private static bool OwnHits(Shot f, Vector3 was, Vector3 at, Vector3 head, float age)
        {
            var way = at - was; float far = way.magnitude;
            if (!f.Turned && f.Moved && Vector3.Distance(was, f.Start) > 0.45f)      // it has touched something, and not just my hand. Not every picture has a step of it, so standing still takes a moment
                f.Turned = far > 0.02f ? Vector3.Dot(way, f.Way) < 0.9f * far * f.Way.magnitude : f.Born + age - f.Went > 0.08f;
            if (far > 0.02f) { f.Way = way; f.Moved = true; f.Went = f.Born + age; }
            if (!f.Turned && age < OwnAfter) return false;       // it leaves the gun. Whether I shot at myself is looked at with the gun: see Shot_
            float wide = age > 1f && way.y < -0.05f ? OwnFall : OwnWide;
            for (int k = 0; k <= 8; k++)
            {
                var p = Vector3.Lerp(was, at, k / 8f);
                if (Vector3.Distance(p, new Vector3(head.x, Mathf.Clamp(p.y, head.y - 1.7f, head.y + 0.15f), head.z)) <= wide) return true;
            }
            return false;
        }
        /// <summary>Alone the game makes its flares without the server: those are found here, ten times a second, while the switch is on.</summary>
        private static void Alone()
        {
            if (Kill && Time.time > nextAlone)
            {
                nextAlone = Time.time + 0.1f;
                foreach (var d in UnityEngine.Object.FindObjectsOfType<DestroyFlare>())
                {
                    var t = d.transform; bool known = false;
                    foreach (var f in flying) known |= f.O == t;
                    if (!known && flying.Count < Most) NewShot(t, true, "you");
                }
            }
            if (flying.Count > 0) HitsMe();
        }
        /// <summary>The game's own death by another player: blood for everyone, the red around your eyes, and you come back.</summary>
        private static void LikeTheGame(string words)
        {
            var pm = PlayerManager.instance;
            Plugin.Show(words);
            try
            {
                var a = PhotonNetwork.InRoom && pm.networkPlayer != null ? pm.networkPlayer.GetComponent<NetworkAssign>() : null;
                if (a != null && a.photonView != null && a.photonView.IsMine) a.KilledByPvP();
                if (pm.options != null) pm.options.HitByFlare();
            }
            catch (Exception e) { Safe.WarnOnce("flaregot", "a flare got you: " + e.Message); }
            if (pm.loadCurrentScene != null) pm.loadCurrentScene.ResetPlayer();
        }
        /// <summary>Every flare in a server has the game's own tag "PvP", so the game is asked for all of them, whoever shot them and with whatever mod. Those that were seen leaving a gun are known already.</summary>
        private static void LookFor()
        {
            if (!Kill || Time.time < nextTag) return;
            nextTag = Time.time + 0.033f;
            foreach (var o in GameObject.FindGameObjectsWithTag("PvP"))
            {
                if (flying.Count >= Most) break;
                var t = o.transform; bool known = false;
                foreach (var f in flying) known |= f.O == t;
                if (known || !o.name.Contains("Flare")) continue;
                var v = o.GetComponent<PhotonView>();
                NewShot(t, v != null && v.IsMine, v != null && v.Owner != null ? v.Owner.NickName : "somebody");
            }
        }
        /// <summary>Did I hold the gun at my head, neck or chest. tip: where its barrel really ends, way: where it points.</summary>
        private static bool AtMyself(Vector3 tip, Vector3 way, Vector3 eye)
        {
            var to = eye + Vector3.up * 0.02f - tip; float ahead = Vector3.Dot(to, way), off = to.magnitude;
            if (off < 0.13f || ahead > 0f && ahead < 3f && Mathf.Sqrt(Mathf.Max(0f, off * off - ahead * ahead)) < 0.19f) return true;
            float first = FromTop(tip, eye);
            for (int k = 1; k <= 60; k++) { float d = FromTop(tip + way * (k * 0.025f), eye); if (d < 0.19f && d < first - 0.05f) return true; }
            return false;
        }
        private const float Barrel = 0.85f;
        private static float lastShot = -9f;
        /// <summary>My gun has shot just now. The game does not let the flare start at the end of the barrel but 85 cm before it: who holds the gun at his head has it behind his head, and who holds it
        /// at the ground below it. So not the flare is looked at but the gun: the way from its real end to me, and to the ground or the wall right beside me.</summary>
        private static void Shot_(GameObject barrelEnd)
        {
            var pm = PlayerManager.instance;
            if (!Kill || barrelEnd == null || Time.time - lastShot < 0.2f || Rebels.Here || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed || Time.time < flareSafe || pm == null || pm.centerEyeAnchor == null) return;
            lastShot = Time.time;
            var eye = pm.centerEyeAnchor.transform.position; var way = -barrelEnd.transform.right; var tip = barrelEnd.transform.position - way * Barrel;
            bool got = AtMyself(tip, way, eye);
            if (!got && Physics.Raycast(tip, way, out var hit, 3f, 1, QueryTriggerInteraction.Ignore) && (new Vector2(hit.point.x - eye.x, hit.point.z - eye.z).magnitude > 0.4f || hit.normal.y > 0.7f && way.y < -0.3f))      // not my own gear from the side: that hangs at my hips. Right under me only a floor counts
                got = Vector3.Distance(hit.point, new Vector3(eye.x, Mathf.Clamp(hit.point.y, eye.y - 1.8f, eye.y + 0.15f), eye.z)) <= OwnWide;
            if (!got) return;
            flareSafe = Time.time + 8f;
            LikeTheGame("Your own flare got you");
        }
        private static readonly FieldInfo canNet = Safe.Field(typeof(NetworkFlareGun), "canFire"), canAlone = Safe.Field(typeof(FireFlare), "canFire");
        private static bool Loaded(object g) => g is NetworkFlareGun n ? Safe.Get(n, canNet, false) : g is FireFlare f && Safe.Get(f, canAlone, false);
        private static void GunBefore(object __instance, out bool __state) => __state = Loaded(__instance);
        /// <summary>It was loaded before and is not after: it has shot just now. First of all, since other mods load it again at once.</summary>
        private static void GunAfter(object __instance, bool __state)
        {
            try { if (__state && !Loaded(__instance)) Shot_(__instance is NetworkFlareGun n ? n.barrelEnd : ((FireFlare)__instance).barrelEnd); }
            catch (Exception e) { Safe.WarnOnce("flareshot", "flare gun: " + e.Message); }
        }
        private static void HitsMe()
        {
            var pm = PlayerManager.instance;
            bool have = Kill && pm != null && pm.centerEyeAnchor != null && !Gym.Inside && !StaticVariables.killed && !StaticVariables.grabbed && Time.time > flareSafe;
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var f = flying[i];
                if (f.O == null || Time.time - f.Born > Lives) { flying.RemoveAt(i); continue; }
                Vector3 was = f.At, at = f.At = f.O.position; float far = Vector3.Distance(was, at);
                if (far > 25f) continue;
                bool got = false;
                var head = have ? pm.centerEyeAnchor.transform.position : f.Eye;
                if (f.Mine) got = OwnHits(f, was, at, head, Time.time - f.Born);
                else if (have) for (int k = 0; k <= 8 && !got; k++)      // the way is looked at in short steps, so a fast one is not missed. One that burns on the ground counts too
                {
                    var p = Vector3.Lerp(was, at, k / 8f);
                    got = Vector3.Distance(p, new Vector3(head.x, Mathf.Clamp(p.y, head.y - 1.5f, head.y + 0.15f), head.z)) <= Touches;
                }
                if (!got || !have) continue;
                have = false; flareSafe = Time.time + 8f; flying.RemoveAt(i);
                LikeTheGame(f.Mine ? "Your own flare got you" : "A flare from " + f.From + " got you");
            }
        }

        private static readonly Material[] smoke = new Material[Ours];
        /// <summary>The flare keeps the game's own smoke, only brown, golden, blue or pink. Its shader takes no colour, so the soft puff itself has it.</summary>
        private static void Trails(GameObject flare, int kind)
        {
            foreach (var p in flare.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                ref var m = ref smoke[kind - 1];
                if (m == null)
                {
                    const int n = 64;
                    var puff = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
                    var c = new Color[n * n];
                    for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    {
                        float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31f, a = r < 1f ? (1f - r) * (1f - r) : 0f;
                        c[y * n + x] = kind == 5 ? new Color(a, 0.36f * a, 0.02f * a, a) : kind == 4 ? new Color(a, 0.22f * a, 0.58f * a, a) : kind == 3 ? new Color(0.08f * a, 0.42f * a, a, a) : kind == 2 ? new Color(a, 0.7f * a, 0.06f * a, a) : new Color(0.5f * a, 0.25f * a, 0f, a);
                    }
                    puff.SetPixels(c);
                    puff.Apply(true, true);
                    if (p.sharedMaterial == null) return;
                    m = new Material(p.sharedMaterial) { mainTexture = puff, hideFlags = HideFlags.DontUnloadUnusedAsset };
                }
                p.sharedMaterial = m;
                p.gameObject.name = "BrownFlareParticles";
            }
        }

        // Versions before 1.88 say it in a message of its own, and that one can be here before or after the flare.
        private struct Awaited { internal int Actor; internal bool Gold; internal float Until; }
        private static readonly List<Awaited> expected = new List<Awaited>();

        internal static void Told(int actor, bool gold)
        {
            PhotonView best = null;
            foreach (var v in Object.FindObjectsOfType<PhotonView>())
            {
                if (v.OwnerActorNr != actor || !v.name.StartsWith("WhiteFlare", StringComparison.Ordinal)) continue;
                if (best == null || v.ViewID > best.ViewID) best = v;
            }
            if (best != null && best.transform.Find("BrownFlareParticles") == null) Trails(best.gameObject, gold ? 2 : 1);
            else if (best == null && expected.Count < 16) expected.Add(new Awaited { Actor = actor, Gold = gold, Until = Time.time + 3f });
        }

        // ---- what everyone holds ----

        private sealed class Hands { internal NetworkFlareGun Gun; internal NetworkAssign Who; internal float Wrong; }
        private static readonly Dictionary<int, Hands> others = new Dictionary<int, Hands>();
        private static float nextHands, nextLook;
        private static int told = -1, toldNew;

        private static int Blade(GameObject whole, GameObject stub) => whole != null && whole.activeSelf ? 0 : stub != null && stub.activeSelf ? 1 : 2;

        private static int Held(NetworkAssign a, int ring, GameObject flareGun) =>
            (ring > 7 ? 7 + (ring - 7) * 256 : ring) + (flareGun != null && flareGun.activeSelf ? Out : 0) + Blade(a.leftBlade, a.leftBladeStub) * 16 + Blade(a.rightBlade, a.rightBladeStub) * 64;

        private static void HandsTick()
        {
            if (Time.unscaledTime < nextHands) return;
            nextHands = Time.unscaledTime + 0.5f;
            var pm = PlayerManager.instance;
            var mine = gun != null && pm != null && pm.networkPlayer != null ? pm.networkPlayer.GetComponent<NetworkAssign>() : null;
            if (mine != null)
            {
                int now = Held(mine, Mathf.Clamp(colour, 0, Last), gun.flareGun);
                if (now == toldNew && now != told && (now != 0 || PhotonNetwork.LocalPlayer.CustomProperties.ContainsKey(HandsKey))) { told = now; Link.Publish(HandsKey, now); }
                toldNew = now;                                   // only what stays that way for a moment
            }
            foreach (var p in PhotonNetwork.PlayerListOthers)
            {
                if (!(p.CustomProperties != null && p.CustomProperties.ContainsKey(HandsKey) && p.CustomProperties[HandsKey] is int v) || v < 0 || v > 2047 || Ring(v) > Last) continue;
                if (!others.TryGetValue(p.ActorNumber, out var o)) others[p.ActorNumber] = o = new Hands();
                if (o.Gun == null || o.Who == null)
                {
                    if (Time.unscaledTime < nextLook) continue;
                    foreach (var g in Lists.Of<NetworkFlareGun>(2f)) if (g.photonView != null && g.photonView.OwnerActorNr == p.ActorNumber) o.Gun = g;
                    foreach (var a in Lists.Of<NetworkAssign>(2f)) if (a.photonView != null && a.photonView.OwnerActorNr == p.ActorNumber) o.Who = a;
                    if (o.Gun == null || o.Who == null) { nextLook = Time.unscaledTime + 2f; continue; }
                }
                var ring = Safe.Get<Material>(o.Gun, fRing);
                if (ring != null && ring.color != rings[Ring(v)]) ring.color = rings[Ring(v)];
                if (Held(o.Who, Ring(v), o.Gun.flareGun) == v) { o.Wrong = 0f; continue; }
                if (o.Wrong <= 0f) { o.Wrong = Time.unscaledTime; continue; }                     // the game's own message may still be on its way
                if (Time.unscaledTime < o.Wrong + 1.4f) continue;
                o.Wrong = 0f;
                bool shoots = (v & Out) != 0;
                Show(o.Gun.flareGun, shoots); Show(o.Who.rightSword, !shoots);
                Show(o.Who.leftBlade, (v >> 4 & 3) == 0); Show(o.Who.leftBladeStub, (v >> 4 & 3) == 1);
                Show(o.Who.rightBlade, (v >> 6 & 3) == 0); Show(o.Who.rightBladeStub, (v >> 6 & 3) == 1);
            }
        }

        private static void Show(GameObject o, bool on) { if (o != null && o.activeSelf != on) o.SetActive(on); }

        // ---- every frame ----

        internal static void Tick()
        {
            if (!PhotonNetwork.InRoom) { if (others.Count > 0) others.Clear(); told = -1; Alone(); return; }
            MyGun();
            LookFor();
            if (flying.Count > 0) HitsMe();
            for (int i = expected.Count - 1; i >= 0; i--) if (Time.time > expected[i].Until) expected.RemoveAt(i);
            HandsTick();
        }
    }
}
