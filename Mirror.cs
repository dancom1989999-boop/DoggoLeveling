// The mirror of the customize menu: bigger, in a frame, and also in the servers, near where you start. The game has it only alone in the forest.
// So a copy of it, and of the head that you see in it, is kept from there; on a map for more players that copy is put up on a free piece of ground.
// Everybody has his own: nobody else sees it, and it stops nobody. The same as mirror.c of the Quest version.
using System;
using System.Collections.Generic;
using System.Reflection;
using AoQShared;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Mirror
    {
        private const float Big = 1.7f, High = 1.45f;
        internal const int Unseen = 7;                                    // a layer that your own eyes do not draw, but the mirror does
        /// <summary>In the game's own numbers, under "Cutomizer": the middle of the whole, the way it looks, and the middle of the glass.</summary>
        private static readonly Vector3 middle = new Vector3(-32.549f, 3.484f, -0.377f), front = new Vector3(0.743f, 0f, -0.669f), glass = new Vector3(-32.892f, 3.484f, -0.753f);
        /// <summary>Where he put it himself, in Blender (Mirror places): the floor under its middle, and the way it looks in degrees. In the forest one for the lodge of the better
        /// maps and one for the small cabin; these two also for who plays alone.</summary>
        private static readonly (string Map, Vector3 At, float Yaw)[] spots =
        {
            ("TitanForest", new Vector3(-24.896f, 1.268f, 3.407f), 180f), ("TitanForest", new Vector3(-33.363f, 0.049f, -0.108f), -47.42f), ("Training", new Vector3(75.012f, 0f, -68.05f), -0.83f),
            ("Shiganshina", new Vector3(-16.03f, 91.15f, 453.31f), 91.77f), ("UtgardKeep", new Vector3(38.212f, 65.056f, 182.31f), 180f), ("CrystalCaves", new Vector3(31.894f, 21.027f, 862.42f), 177.55f)
        };
        private static readonly Quaternion turn = Quaternion.Euler(0f, 132f, 0f);

        private static readonly Type A = typeof(AvatarCustomization);
        private static readonly string[] links = { "_leftHook", "_rightHook", "_laserPointer", "_reticle", "_nonInteractMenu", "_player" },
            where = { "GrappleHook Left/Hook", "GrappleHook Right/Hook", "UIHelpers/LaserPointer", "OVRCameraRig/TrackingSpace/CenterEyeAnchor/VRCameraUI/Reticle", "OVRCameraRig/TrackingSpace/LeftHandAnchor/NonInteractMenu", "DeathTrigger" };
        private static readonly FieldInfo fMirror = Safe.Field(A, "_mirror"), fHead = Safe.Field(A, "_animeHead"), fPlayer = Safe.Field(A, "_player"), fNoGas1 = Safe.Field(typeof(StaticVariables), "outOfLeftGas"), fNoGas2 = Safe.Field(typeof(StaticVariables), "outOfRightGas");
        private static readonly MethodInfo enter = Safe.Method(A, "OnTriggerEnter"), leave = Safe.Method(A, "OnTriggerExit");

        private static GameObject kept;                                   // the copy, asleep, in every level
        private static GameObject stand;                                  // the one that is up now
        private static AvatarCustomization on;
        private static Transform eye, menuPart, openPart, headCopy;
        private static Vector3 start, at, look;
        private static int kind; private static float size = 1f;              // 1: on free ground, from 2 on: one of his spots
        private static bool near, started, woken, hasStart;
        private static float began, nextLook, lastMove;
        private static Vector3 wasAt;

        internal static void Clear() { if (open) { open = false; fNoGas1?.SetValue(null, gas1); fNoGas2?.SetValue(null, gas2); } stand = null; on = null; eye = menuPart = openPart = headCopy = null; near = started = woken = hasStart = false; kind = homeKind = 0; began = Time.unscaledTime; }
        private static bool Server => PhotonNetwork.InRoom && Plugin.Map.StartsWith("Multi_", StringComparison.Ordinal);

        /// <summary>Before anything of ours is on it.</summary>
        internal static void Keep(AvatarCustomization m)
        {
            if (kept != null || m == on) return;
            var root = m.transform.parent; var head = Safe.Get<SkinnedMeshRenderer>(m, fHead);
            if (root == null || root.parent != null || head == null || head.transform.parent == null) return;
            var h = head.transform.parent; var was = h.parent; int place = h.GetSiblingIndex();
            if (was == null || h.IsChildOf(root)) return;
            // together under one: then the copy of the menu knows the copy of the head
            var both = new GameObject("DoggoLeveling_Mirror");
            try { root.SetParent(both.transform, false); h.SetParent(both.transform, false); var p0 = root.position; var q0 = root.rotation; root.SetPositionAndRotation(new Vector3(-28.73f, 0f, -30.92f), Quaternion.Euler(0f, 90f, 0f)); kept = Object.Instantiate(both); root.SetPositionAndRotation(p0, q0); kept.SetActive(false); }
            finally { h.SetParent(was, false); h.SetSiblingIndex(place); root.SetParent(null, false); Object.Destroy(both); }
            kept.name = "DoggoLeveling_MirrorKept"; Object.DontDestroyOnLoad(kept); Safe.Log?.LogInfo("the mirror: kept for the servers");
        }

        /// <summary>Its buttons and the glass grow from the middle, and the glass gets its frame.</summary>
        internal static void Grow(AvatarCustomization m, Mesh frame, Mesh feet, Material wood)
        {
            var root = m.transform.parent;
            if (root == null) return;
            var to = middle * (1f - Big);
            foreach (var n in new[] { "CustomizeMenu", "AcitvateCanvas" }) { var t = root.Find(n); if (t != null) { t.localScale = Vector3.one * Big; t.localPosition = to; } }
            var sign = root.Find("AcitvateCanvas/Canvas/TopBar");
            if (sign != null) sign.localPosition = glass + front * 0.02f;
            for (int i = 0; i < 2; i++)
            {
                var g = new GameObject(i == 0 ? "DoggoLeveling_Frame" : "DoggoLeveling_Feet"); g.transform.SetParent(root, false);
                g.transform.localPosition = to + glass * Big; g.transform.localRotation = turn; g.transform.localScale = Vector3.one * Big;
                g.AddComponent<MeshFilter>().sharedMesh = i == 0 ? frame : feet; g.AddComponent<MeshRenderer>().sharedMaterial = wood;
            }
            var mir = Safe.Get<Transform>(m, fMirror); var cam = mir != null && mir.childCount > 0 ? mir.GetChild(0).GetComponent<Camera>() : null;
            var r = mir != null ? mir.GetComponent<MeshRenderer>() : null;
            if (cam == null || r == null || cam.targetTexture == null || cam.targetTexture.width >= 2048) return;
            var old = cam.targetTexture;                                   // it is bigger: more dots too
            var fine = new RenderTexture(2048, 2048, 24, old.format) { name = "DoggoLeveling_MirrorPicture", antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave };
            if (!fine.Create()) { Object.Destroy(fine); return; }
            var mat = r.material; cam.targetTexture = fine;
            foreach (var n in new[] { "_MainTex", "_EmissionMap" }) if (mat.HasProperty(n) && mat.GetTexture(n) == old) mat.SetTexture(n, fine);
        }
        /// <summary>From behind: the camera stands four metres from you, not four times its size.</summary>
        internal static void Rear(AvatarCustomization m)
        {
            var mir = Safe.Get<Transform>(m, fMirror);
            if (mir != null && mir.childCount > 0) mir.GetChild(0).localPosition = new Vector3(0f, 0f, -4f / Big);
        }
        /// <summary>I stand at it in a server: my own body shows what I try on, the others see it after CONFIRM.</summary>
        internal static bool Choosing => stand != null && near;

        // ---- a place for it ----

        private static bool Ray(Vector3 from, Vector3 way, float far, out RaycastHit hit) => Physics.Raycast(from, way, out hit, far, 1 | 1 << 8, QueryTriggerInteraction.Ignore);
        private static bool Shut(Vector3 a, Vector3 b) { var d = b - a; return Ray(a, d.normalized, d.magnitude, out _) || Ray(b, -d.normalized, d.magnitude, out _); }

        /// <summary>Flat ground and nothing in the way: for the mirror, which is 3.4 metres wide, and for who stands before it.</summary>
        private static bool Free(Vector3 p, Vector3 f)
        {
            var s = new Vector3(f.z, 0f, -f.x) * size;
            foreach (var q in new[] { p - s * 1.7f, p, p + s * 1.7f, p + f * 1.3f - s, p + f * 1.3f + s, p + f * 2.6f })
                if (!Ray(q + Vector3.up * 2.2f, Vector3.down, 3f, out var g) || Mathf.Abs(g.point.y - p.y) > 0.28f) return false;
            foreach (float h in new[] { 0.5f, 1.4f, 2.6f * size })
            {
                var u = Vector3.up * h;
                if (Shut(p - s * 1.8f + u, p + s * 1.8f + u) || h < 2f && (Shut(p + f * 1.3f - s * 1.2f + u, p + f * 1.3f + s * 1.2f + u) || Shut(p + f * 0.1f + u, p + f * 3f + u))) return false;
            }
            return true;
        }
        /// <summary>Not in the way, but where you see it: a wall behind it is good, and five or six metres from where you start.</summary>
        private static bool Look(Vector3 from, out Vector3 p, out Vector3 f)
        {
            float best = float.MaxValue; p = f = Vector3.zero; RaycastHit me = default; bool floor = false;
            for (int i = 0; i < 4 && !floor; i++) { if (!Ray(from, Vector3.down, 6f, out me)) return false; floor = me.distance > 0.6f || i > 0 && me.point.y < eye.position.y - 0.9f; from = me.point + Vector3.down * 0.05f; }      // not the top of my own body
            if (!floor) return false;
            for (int r = 0; r < 7; r++) for (int a = 0; a < 20; a++) for (int b = 0; b < 5; b++)
            {
                float dist = 4f + r * 1.5f, an = a * 18f * Mathf.Deg2Rad; float aside = b == 0 ? 0f : (b + 1) / 2 * 0.8f * (b % 2 == 0 ? 1f : -1f), cost = Mathf.Abs(dist - 5.5f) + Mathf.Abs(aside) * 0.6f;
                if (cost >= best) continue;
                var d = new Vector3(Mathf.Sin(an), 0f, Mathf.Cos(an));
                if (!Ray(me.point + d * dist + new Vector3(d.z, 0f, -d.x) * aside + Vector3.up * 2f, Vector3.down, 4f, out var g)) continue;
                if (Mathf.Abs(g.point.y - me.point.y) > 1.5f) continue;
                var eyes = me.point + Vector3.up * 1.6f;
                if (!Free(g.point, -d) || Ray(eyes, g.point + Vector3.up * 1.5f - eyes, dist - 0.2f, out _)) continue;
                if (!Ray(g.point + Vector3.up * 1.4f, d, 1.6f, out _)) cost += 3f;
                if (cost < best) { best = cost; p = g.point; f = -d; }
            }
            return best < float.MaxValue;
        }
        private static void Put()
        {
            // the middle comes over that place, and it looks at where you start
            var root = on.transform.parent;
            root.localScale = Vector3.one * size;
            var q = Turn(); root.SetPositionAndRotation(Seat(q), q);
        }
        private static Quaternion Turn() => Quaternion.LookRotation(look) * Quaternion.Inverse(Quaternion.LookRotation(front));
        private static Vector3 Seat(Quaternion q) => at + (Vector3.up * High - q * middle) * size;
        /// <summary>His spot for this map: 2 and more, 0 = there is none. The lodge is there when its back wall is.</summary>
        private static int Spot()
        {
            string map = Plugin.Map.Replace("Multi_", "");
            for (int i = 0; i < spots.Length; i++)
            {
                if (spots[i].Map != map) continue;
                if (map == "TitanForest" && !(Ray(new Vector3(-25.5f, 2.9f, -9.4f), Vector3.forward, 3f, out var h) && Mathf.Abs(h.point.z + 7.55f) < 0.1f)) return 3;
                return i + 2;
            }
            return 0;
        }
        private static void Stand(int which)
        {
            var s = spots[which - 2]; at = s.At; look = Quaternion.Euler(0f, s.Yaw, 0f) * Vector3.forward; size = 1f;
            if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out var g, 2.2f, 1 | 1 << 2 | 1 << 8, QueryTriggerInteraction.Ignore)) at.y = g.point.y;      // the floor of the game's own map can be a bit higher or lower
        }
        /// <summary>Alone in the forest it is the game's own, with the box that opens it: that is as big as the place before it now, so that you can use your gear beside it.</summary>
        private static void Home(AvatarCustomization m)
        {
            int k = Spot(); var root = m.transform.parent;
            if (k < 2 || root == null) return;
            Stand(k);
            var q = Turn(); var p = Seat(q);
            if (k == homeKind && (root.position - p).sqrMagnitude < 1e-4f) return;
            homeKind = k;
            root.SetPositionAndRotation(p, q);
            m.transform.localScale = new Vector3(3.6f, 5f, 3.6f); m.transform.localPosition = middle + front * 1.9f;
            if (Inside(m) is bool inside && inside || !(Safe.Get<Object>(m, Safe.Field(A, "_leftHook")) != null)) return;
            try { leave?.Invoke(m, new object[] { Safe.Get<Collider>(m, fPlayer) }); } catch (Exception e) { Safe.WarnOnce("mirror3", "the mirror: " + e); }      // I am not at it any more
        }
        private static object Inside(AvatarCustomization m) { var pm = PlayerManager.instance; if (pm == null || pm.centerEyeAnchor == null) return null; var d = m.transform.InverseTransformPoint(pm.centerEyeAnchor.transform.position); return Mathf.Abs(d.x) < 0.5f && Mathf.Abs(d.y) < 0.5f && Mathf.Abs(d.z) < 0.5f; }
        private static int homeKind;
        private static bool Place()
        {
            kind = Spot();
            if (kind > 1) { Stand(kind); return true; }
            kind = 1;
            for (size = 1f; size > 0.5f; size -= 0.3f) if (Look(start, out at, out look) || Look(eye.position, out at, out look)) return true;
            size = 1f; kind = 0;
            return false;
        }
        private static void Away() { if (headCopy != null) Object.Destroy(headCopy.gameObject); if (stand != null) { if (near) Near(false); Object.Destroy(stand); } stand = null; on = null; near = started = woken = false; }

        // ---- in a server ----

        /// <summary>Once a second.</summary>
        internal static void Tick(Cosmetics rig, AvatarCustomization there)
        {
            if (there != null && there != on) { Home(there); return; }      // this level has the game's own
            if (!Server || kept == null || rig == null) { if (stand != null && !Server) { Away(); Clear(); } return; }
            var pm = PlayerManager.instance;
            if (eye == null && pm != null && pm.centerEyeAnchor != null) eye = pm.centerEyeAnchor.transform;
            if (eye == null || Time.unscaledTime - began < 4f) return;
            bool still = (eye.position - wasAt).sqrMagnitude < 1f; wasAt = eye.position;
            if (!still) lastMove = Time.unscaledTime;
            if (stand == null)
            {
                if (Time.unscaledTime < nextLook || !still) return;
                nextLook = Time.unscaledTime + 3f;
                if (!hasStart) { start = eye.position; hasStart = true; }
                if (Place()) Make(rig);
                return;
            }
            if (!started) { if (!woken) { woken = true; return; } started = true; Call(leave); }      // when it wakes it thinks you stand at it, like in the forest
            var d = eye.position - at; d.y = 0f; float far = d.magnitude; bool side = Vector3.Dot(d, look) > 0.2f && Mathf.Abs(eye.position.y - at.y) < 3f;
            if (!near)
            {
                if (far < 3.2f && side && Time.unscaledTime - lastMove > 0.9f && Vector3.Dot(eye.forward, -look) > 0.3f) Near(true);      // not while you swing past it
                else if (Time.unscaledTime > nextLook) { nextLook = Time.unscaledTime + 5f; if (far > 5f && (kind > 1 ? Spot() != kind : !Free(at, look))) { Away(); nextLook = 0f; return; } }      // the map has changed since
            }
            else if (far > 3.9f || !side) Near(false);
            if (headCopy != null && headCopy.gameObject.activeSelf != (near && menuPart != null && menuPart.gameObject.activeSelf)) headCopy.gameObject.SetActive(!headCopy.gameObject.activeSelf);
        }
        private static void Make(Cosmetics rig)
        {
            stand = Object.Instantiate(kept); stand.name = "DoggoLeveling_Mirror"; woken = started = near = false;
            on = stand.GetComponentInChildren<AvatarCustomization>(true);
            var head = on != null ? Safe.Get<SkinnedMeshRenderer>(on, fHead) : null;
            if (on == null || head == null) { Object.Destroy(stand); stand = null; Object.Destroy(kept); kept = null; Safe.WarnOnce("mirror", "the mirror in a server: another version of the game"); return; }
            for (int i = 0; i < links.Length; i++)
            {
                var f = Safe.Field(A, links[i]); var t = eye.root.Find(where[i]);
                if (f == null || t == null) continue;
                Safe.Set(on, f, f.FieldType == typeof(GameObject) ? (object)t.gameObject : t.GetComponent(f.FieldType));
            }
            foreach (var c in on.GetComponents<Collider>()) c.enabled = false;      // the game's box for it would fill up your gas
            var root = on.transform.parent; menuPart = root.Find("CustomizeMenu"); openPart = root.Find("AcitvateCanvas");
            if (menuPart != null) menuPart.gameObject.SetActive(false);
            if (openPart != null) openPart.gameObject.SetActive(true);
            var cam = eye.GetComponent<Camera>();
            foreach (var c in root.GetComponentsInChildren<Canvas>(true)) c.worldCamera = cam;
            Cloaks_(root, rig);
            headCopy = head.transform.parent; headCopy.SetParent(eye, false); headCopy.gameObject.SetActive(false);
            foreach (var t in headCopy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Unseen;
            stand.SetActive(true); Put();
            Safe.Log?.LogInfo("the mirror in a server: it stands at " + at.ToString("F1") + ", " + Vector3.Distance(at, eye.position).ToString("F0") + " metres from you");
        }
        /// <summary>The buttons of the cloaks call the player of the forest: now the one of this level.</summary>
        private static void Cloaks_(Transform root, Cosmetics rig)
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            Safe.Set(rig, Safe.Field(typeof(Cosmetics), "_avatarCustomization"), on);
            foreach (var b in root.GetComponentsInChildren<Button>(true))
            {
                var g = typeof(UnityEngine.Events.UnityEventBase).GetField("m_PersistentCalls", F)?.GetValue(b.onClick); var l = g?.GetType().GetField("m_Calls", F)?.GetValue(g) as System.Collections.IList;
                if (l == null) continue;
                bool changed = false;
                foreach (var c in l) if (c.GetType().GetField("m_MethodName", F)?.GetValue(c) as string == "OnPress_SelectCloak") { c.GetType().GetField("m_Target", F)?.SetValue(c, rig); changed = true; }
                if (changed) typeof(UnityEngine.Events.UnityEventBase).GetField("m_CallsDirty", F)?.SetValue(b.onClick, true);
            }
        }
        private static object gas1, gas2; private static bool open;
        /// <summary>The game's own way to open and close it: the pointer, and no hooks while you choose. Afterwards your gas is as it was.</summary>
        private static void Call(MethodInfo m)
        {
            if (m == enter || !open) { gas1 = fNoGas1?.GetValue(null); gas2 = fNoGas2?.GetValue(null); }
            try { m?.Invoke(on, new object[] { Safe.Get<Collider>(on, fPlayer) }); } catch (Exception e) { Safe.WarnOnce("mirror2", "the mirror: " + e); }
            open = m == enter;
            if (!open) { fNoGas1?.SetValue(null, gas1); fNoGas2?.SetValue(null, gas2); }      // the hooks of the servers only stay in when there is no gas
        }
        private static void Near(bool yes)
        {
            near = yes; Call(yes ? enter : leave);
            if (yes) return;
            if (menuPart != null && menuPart.gameObject.activeSelf) { menuPart.gameObject.SetActive(false); if (openPart != null) openPart.gameObject.SetActive(true); Avatar.Undo(); }
        }
        /// <summary>After CONFIRM: what the game tells the others when you join, once more.</summary>
        internal static void Tell()
        {
            if (!Server) return;
            foreach (var nc in Lists.Of<NetworkCosmetics>(2f))
            {
                var pv = nc.photonView;
                if (pv == null || !pv.IsMine) continue;
                pv.RPC("EditAvatar_RPC", RpcTarget.AllBuffered, PlayerPrefs.GetInt("HairStyle", 1), PlayerPrefs.GetInt("EyeStyle", 0), PlayerPrefs.GetInt("Accessory", 0), (float)PlayerPrefs.GetInt("HairH", 20), (float)PlayerPrefs.GetInt("HairS", 30), (float)PlayerPrefs.GetInt("HairV", 30), (float)PlayerPrefs.GetInt("EyeH", 130));
                int cloak = PlayerPrefs.GetInt("Cloak", 2);
                if (cloak > 0) pv.RPC("EditCloak_RPC", RpcTarget.AllBuffered, cloak);
                break;
            }
        }
        internal static string State => (kept != null ? "kept " : "") + (stand != null ? "up " + at.ToString("F2") + " " + look.ToString("F2") + (near ? " near" : "") : "none");
    }
}
