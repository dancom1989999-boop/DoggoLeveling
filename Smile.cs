// The Smiling Titan: no boss, but one of the game's own titans that looks and acts differently, and very rarely. The host's game makes a titan as always; about one of 150 may be her, by a rule everybody
// can work out from its number and the room. The host says which one really is (never two at once, ten minutes between them) in the room's "dgSmile", so everybody with the mod sees the same one, also who
// comes later. Without the mod she is a normal titan. Her skeleton, hits, nape and moves are the game's own: only her skin, her speed and her timing are ours.
// Made from "Aot Smiling Titan rig" by Prime Slayer3D (Sketchfab, CC BY 4.0), changed. The same as smile.c of the Quest version: same numbers.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

namespace DoggoLeveling
{
    internal static class Smile
    {
        internal const string Credit = "Smiling Titan: from \"Aot Smiling Titan rig\" by Prime Slayer3D (CC BY 4.0), changed";
        private const string Key = "dgSmile", OffKey = "dgNoSmile", Hum = "smilehum";
        private const int OneOf = 150, Bones = 63, Corners = 3894, Parts = 3, Drawn = 3;                  // Corners: of the game's own body, so that nothing else is ever dressed
        private const float Between = 600f, Calm = 3.2f, Quick = 14f, Natural = 5.5f,                      // metres a second; Natural: how fast the game's steps are at "Multiplier" 1
            Near = 12f, StillFor = 0.9f, QuickFor = 1.7f, RestFor = 5f, HumFar = 60f, HumFor = 3f;
        internal const int Times = 5;                          // she pays so many times what a normal titan does

        internal static ConfigEntry<bool> On;
        private static bool Theirs => PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient;
        internal static bool OnNow => Theirs ? !(Link.Room(OffKey) is bool b && b) : On == null || On.Value;

        // the game's own things in a titan: 0 in a server, 1 alone
        private sealed class Kind { internal FieldInfo Agent, Skin, Anim, Quarry, Ground, Walk, Run, Turn, Attack, Walks, Over; internal FieldInfo[] Busy; }
        private static readonly Kind[] kinds = new Kind[2];
        private static bool canGain;

        internal static void Init()
        {
            On = Plugin.Cfg.Bind("Titans", "SmilingTitan", true, "Very rarely one of the game's titans is the Smiling Titan. Counts in the servers you host, and alone.");
            for (int i = 0; i < 2; i++)
            {
                var t = i == 0 ? typeof(TitanAI_Multi) : typeof(TitanAI);
                kinds[i] = new Kind
                {
                    Agent = Safe.Field(t, "agent"), Skin = Safe.Field(t, "titanMesh"), Anim = Safe.Field(t, "anim"), Quarry = i == 0 ? Safe.Field(t, "playerPosTarget") : null, Ground = i == 0 ? Safe.Field(t, "groundPosTarget") : null,
                    Walk = Safe.Field(t, "walkSpeed"), Run = Safe.Field(t, "runSpeed"), Turn = Safe.Field(t, "turnSpeed"), Attack = Safe.Field(t, "attacking"), Walks = Safe.Field(t, "walkAnimationClip"), Over = Safe.Field(t, "animatorOverrideController"),
                    Busy = Array.ConvertAll(new[] { "pickingUp", "kneeling", "eyesHit", "leftGrab", "rightGrab" }, n => Safe.Field(t, n))
                };
            }
            var m = Safe.Method(typeof(TitanAI_Multi), "TargetDetected_RPC");
            canGain = m != null && m.IsDefined(typeof(PunRPC), true) && m.GetParameters().Length == 2;
        }

        // ---- which one it is ----

        private static int chosen;                             // her number, 0 = there is none
        private static float next, nextLook, missing;          // next: the host makes no other one before that
        private static bool ruled;                             // I decide here
        private static readonly HashSet<int> looked = new HashSet<int>(), drawn = new HashSet<int>();

        private static int NumberOf(Component t)
        {
            var pv = t is TitanAI_Multi ? t.GetComponentInParent<PhotonView>() : null;
            return pv != null ? pv.ViewID : t is TitanAI ? Mathf.Abs(t.GetInstanceID() % 1000000) + 1 : 0;
        }

        private static string roomWas; private static uint roomIs;
        private static uint RoomNumber()
        {
            string name = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name ?? "" : "";
            if (name == roomWas) return roomIs;
            uint h = 2166136261;
            foreach (char c in name) h = unchecked((h ^ c) * 16777619u);
            roomWas = name;
            return roomIs = h;
        }

        /// <summary>The rule: about one of 150 may be her. The same for everybody in the room.</summary>
        private static bool Rule(int id)
        {
            if (id == 0) return false;
            uint n = unchecked((uint)id ^ RoomNumber());
            for (int i = 0; i < 2; i++) { n ^= n >> 16; n = unchecked(n * 0x45D9F3Bu); }
            n ^= n >> 16;
            return n % OneOf == 7;
        }

        /// <summary>It may be her, so it is no Super Abnormal and no abnormal.</summary>
        internal static bool Could(Component t) => OnNow && (t is TitanAI_Multi m && !Mountain.Is(m) || t is TitanAI) && Rule(NumberOf(t));
        internal static bool Is(Component t) => t != null && her != null && her.T == t;

        private static void Publish(int id)
        {
            chosen = id;
            if (Games.Host) PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { Key, id } });
        }

        private static void Look(float now)
        {
            bool rules = !Theirs;
            int told = Link.Room(Key) is int k ? k : 0;
            if (!rules) { chosen = told != 0 && Rule(told) ? told : 0; ruled = false; }
            else if (!ruled)                                   // from now on it is me: the one that is there stays
            {
                ruled = true;
                if (PhotonNetwork.InRoom) { chosen = told; if (told != 0) next = Mathf.Max(next, now + Between); }
            }
            if (Games.Host)
            {
                bool off = Link.Room(OffKey) is bool b && b;
                if (off == OnNow) PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { OffKey, !OnNow } });
            }
            Component found = null;
            var all = Plugin.Alive();
            foreach (var t in all)
            {
                if (!(t is TitanAI_Multi) && !(t is TitanAI)) continue;
                bool fresh = looked.Add(t.GetInstanceID());
                if (rules && fresh && chosen == 0 && now >= next && Could(t)) { Publish(NumberOf(t)); next = now + Between; }
                if (chosen != 0 && NumberOf(t) == chosen && !(t is TitanAI_Multi m && Mountain.Is(m))) found = t;
            }
            if (looked.Count > 600) { looked.Clear(); foreach (var t in all) looked.Add(t.GetInstanceID()); }
            if (found == null)
            {
                Leave();
                if (chosen == 0) missing = now; else if (rules && now > missing + 2f) Publish(0);          // dead or gone. Her number may come again, so it is taken back
                return;
            }
            missing = now;
            if (her != null && her.T == found) return;
            Leave();
            her = new Her { T = found, K = kinds[found is TitanAI_Multi ? 0 : 1], Born = now, NextHum = now + 8f };
            drawn.Clear();
            Safe.Log?.LogInfo("the Smiling Titan is here: titan " + chosen);
        }

        // ---- her body: our skin on the game's bones ----

        private static Mesh mesh; private static bool broken;
        private static readonly Material[] looks = new Material[Parts];
        private static readonly string[] Pictures = { "smile_body", "smile_face", "smile_hair" };

        private static bool Unpack()
        {
            if (mesh != null) return true;
            var b = broken ? null : Forest.Bytes("smile_pc.pak");
            if (b == null || b.Length < 12 || b[0] != 'S' || b[1] != 'M' || b[2] != 'L' || b[3] != '1') { broken = true; return false; }
            using (var r = new BinaryReader(new MemoryStream(b)))
            {
                r.ReadInt32();
                int bones = r.ReadInt32(), n = r.ReadInt32();
                if (bones != Bones) { broken = true; return false; }
                var bind = new Matrix4x4[bones];
                for (int i = 0; i < bones; i++) { var m = Matrix4x4.identity; for (int a = 0; a < 3; a++) for (int c = 0; c < 4; c++) m[a, c] = r.ReadSingle(); bind[i] = m; }
                var v = new Vector3[n]; var no = new Vector3[n]; var ta = new Vector4[n]; var u = new Vector2[n]; var w = new BoneWeight[n];
                for (int i = 0; i < n; i++)
                {
                    v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    no[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()).normalized; r.ReadSByte();
                    var t = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()).normalized; ta[i] = new Vector4(t.x, t.y, t.z, r.ReadSByte() < 0 ? -1f : 1f);
                    u[i] = new Vector2(r.ReadUInt16() / 65535f, r.ReadUInt16() / 65535f);
                    var x = new BoneWeight { boneIndex0 = r.ReadByte(), boneIndex1 = r.ReadByte(), boneIndex2 = r.ReadByte(), boneIndex3 = r.ReadByte() };
                    x.weight0 = r.ReadByte() / 255f; x.weight1 = r.ReadByte() / 255f; x.weight2 = r.ReadByte() / 255f; x.weight3 = r.ReadByte() / 255f; Weights.Sort(ref x);
                    w[i] = x;
                }
                // it stays readable: from this body the game makes the shapes that hooks and feet land on
                var made = new Mesh { name = "DoggoLeveling_Smile", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = u, tangents = ta, boneWeights = w, bindposes = bind, subMeshCount = Parts };
                for (int k = 0; k < Parts; k++) { var t = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadUInt16(); if (t.Length % 2 == 1) r.ReadUInt16(); made.SetTriangles(t, k); }
                made.RecalculateBounds();
                mesh = made;
            }
            return true;
        }

        /// <summary>One picture at a time, so the game never stops for them. False = not all of them yet.</summary>
        private static bool Painted()
        {
            for (int i = 0; i < Parts; i++)
            {
                if (looks[i] != null) continue;
                var t = Forest.Picture(Pictures[i] + ".jpg");
                var sh = Shader.Find("Standard");
                if (t == null || sh == null) { broken = true; return false; }
                var m = new Material(sh) { name = "DoggoLeveling_" + Pictures[i], hideFlags = HideFlags.HideAndDontSave, mainTexture = t, color = Color.white };
                if (i == 0) { var b = Forest.Picture("smile_body_n.jpg"); if (b != null) { m.SetTexture("_BumpMap", b); m.EnableKeyword("_NORMALMAP"); } }
                m.SetFloat("_Glossiness", i == 2 ? 0.38f : 0.3f); m.SetFloat("_Metallic", 0f);
                looks[i] = m;
                return i == Parts - 1;
            }
            return true;
        }

        private static void Dress(Her h)
        {
            if (broken) { h.Dressed = true; return; }
            var r = Safe.Get<SkinnedMeshRenderer>(h.T, h.K.Skin);
            if (r == null || r.sharedMesh == null) return;
            if (r.sharedMesh.vertexCount != Corners || r.bones.Length != Bones) { h.Dressed = true; Safe.WarnOnce("smile", $"titans are built differently in this version ({r.sharedMesh.vertexCount} corners, {r.bones.Length} bones): the Smiling Titan looks like the others"); return; }
            if (!Unpack() || !Painted()) return;
            var box = r.localBounds;
            r.sharedMesh = mesh; r.sharedMaterials = (Material[])looks.Clone(); r.localBounds = box;
            h.Dressed = true;
            // abnormals run wildly: she walks also when the game made her one
            var over = h.K.Over != null ? h.K.Over.GetValue(h.T) as AnimatorOverrideController : null;
            var walks = h.K.Walks != null ? h.K.Walks.GetValue(h.T) as AnimationClip[] : null;
            if (over != null && walks != null && walks.Length > 0) over["Run_Normal"] = walks[Mathf.Abs(chosen) % walks.Length];
        }

        // ---- how she acts ----

        private const int Walks = 0, Still = 1, Grabs = 2, Rests = 3;
        private sealed class Her
        {
            internal Component T; internal Kind K; internal float Born, NextTry, NextCall, NextHum, NextSee, PhaseAt, SetTo, Steps = -1f; internal int Phase;
            internal bool Dressed, Slow, Turned, Stopped; internal AudioSource Voice;
        }
        private static Her her;
        private static bool told;                              // this round

        private static void Leave()
        {
            if (her == null) return;
            if (her.Voice != null) Sfx.Stop(her.Voice, Hum);
            var an = her.T != null ? Safe.Get<Animator>(her.T, her.K.Anim) : null;
            if (an != null) an.speed = 1f;                     // she falls as fast as the others
            her = null;
        }
        internal static void Clear() { Leave(); chosen = 0; ruled = told = false; looked.Clear(); drawn.Clear(); missing = 0f; nextLook = 0f; }

        private static bool MyHead(out Vector3 at, out Vector3 way)
        {
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null;
            at = have ? pm.centerEyeAnchor.transform.position : Vector3.zero;
            way = have ? pm.centerEyeAnchor.transform.forward : Vector3.forward;
            return have;
        }
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static Transform Quarry(Her h) => h.K.Quarry != null ? Safe.Get<Transform>(h.T, h.K.Quarry) : null;
        private static bool Busy(Her h) { foreach (var f in h.K.Busy) if (Safe.Get(h.T, f, false)) return true; return false; }      // it reaches down, holds somebody, kneels or can't see: that is the game's

        /// <summary>Everybody works it out by himself from where the player is that she is after; the host moves her.</summary>
        private static void Act(Her h, float now, bool have, Vector3 head)
        {
            if (now - h.Born < 9f) return;                     // she is still arriving
            var at = h.T.transform.position;
            var q = Quarry(h);
            bool after = q != null || h.K.Quarry == null && have && Safe.Get(h.T, h.K.Attack, false), busy = Busy(h);
            var goal = q != null ? q.position : head;
            float far = after ? Flat(goal, at) : 1e9f, since = now - h.PhaseAt;
            if (h.Phase == Walks && after && !busy && far < Near && Mathf.Abs(goal.y - at.y) < 25f) Phase(h, Still, now);
            else if (h.Phase == Still && since > StillFor) Phase(h, Grabs, now);
            else if (h.Phase == Grabs && since > QuickFor) Phase(h, Rests, now);
            else if (h.Phase == Rests && since > RestFor) Phase(h, Walks, now);
            float want = h.Phase == Still ? 0f : h.Phase == Grabs ? Quick : Calm;
            Pace(h, want / Natural);
            if (!Theirs) Move(h, want, busy);
        }

        private static void Phase(Her h, int to, float now) { h.Phase = to; h.PhaseAt = now; }

        /// <summary>"Multiplier" is how fast her steps are, and only them. The whole animator is quicker while she grabs, so her hands are too.</summary>
        private static void Pace(Her h, float steps)
        {
            var an = Safe.Get<Animator>(h.T, h.K.Anim);
            if (an == null) return;
            float all = h.Phase == Grabs ? 1.7f : 1f;
            if (an.speed != all) an.speed = all;
            steps = Mathf.Clamp(steps / all, 0.02f, 1.5f);
            if (h.Steps == steps) return;
            h.Steps = steps;
            an.SetFloat("Multiplier", steps);
        }

        private static void Move(Her h, float want, bool busy)
        {
            var a = Safe.Get<NavMeshAgent>(h.T, h.K.Agent);
            if (a == null || !a.isActiveAndEnabled || !a.isOnNavMesh) return;
            if (!h.Slow)                                       // whatever the game tells her from now on, she walks
            {
                h.Slow = true;
                Safe.Set(h.T, h.K.Walk, Calm); Safe.Set(h.T, h.K.Run, Calm);
                a.acceleration = Mathf.Max(a.acceleration, 40f);
            }
            if (h.Stopped && (busy || h.Phase != Still)) { a.isStopped = false; h.Stopped = false; }
            bool quick = h.Phase == Grabs && !busy;
            if (h.Turned && !quick)
            {
                h.Turned = false;
                if (a.angularSpeed > 1f) a.angularSpeed = Safe.Get(h.T, h.K.Turn, 50f);        // 0 = the game holds her
            }
            if (busy || a.speed <= 1.5f && Mathf.Abs(a.speed - h.SetTo) > 0.001f) { h.SetTo = -1f; return; }      // the game stands her still
            if (h.Phase == Still) { if (!h.Stopped) { a.isStopped = true; a.velocity = Vector3.zero; h.Stopped = true; } return; }
            if (quick && !h.Turned && a.angularSpeed > 1f) { h.Turned = true; a.angularSpeed = 240f; }
            if (a.speed != want) a.speed = want;
            h.SetTo = want;
        }

        /// <summary>For the host: up to three normal titans that are after nobody go where she goes.</summary>
        private static void Call(Her h)
        {
            var q = Quarry(h);
            var g = h.K.Ground != null ? Safe.Get<Transform>(h.T, h.K.Ground) : null;
            if (!canGain || q == null || g == null || drawn.Count >= Drawn) return;
            foreach (var t in Plugin.Alive())
            {
                if (!(t is TitanAI_Multi m) || t == h.T || Mountain.Is(m) || Titans.IsSuper(t) || drawn.Contains(t.GetInstanceID()) || Safe.Get<Transform>(t, h.K.Quarry) != null || Flat(t.transform.position, h.T.transform.position) > 45f) continue;
                var skin = Safe.Get<SkinnedMeshRenderer>(t, h.K.Skin);
                var pv = t.GetComponentInParent<PhotonView>();
                if (pv == null || skin == null || !skin.enabled) continue;                                 // not before it has come
                drawn.Add(t.GetInstanceID());
                pv.RPC("TargetDetected_RPC", RpcTarget.All, g.name, q.name);                               // the game's own message: it has seen him
                if (drawn.Count >= Drawn) return;
            }
        }

        // ---- what you hear and what you are told ----

        private static Vector3 Face(Her h) => h.T.transform.position + Vector3.up * (7.1f * h.T.transform.lossyScale.y);

        private static bool InSight(Her h, Vector3 head, Vector3 way)
        {
            var to = Face(h) - head;
            float far = to.magnitude;
            if (far > 90f || Vector3.Dot(way, to / Mathf.Max(far, 0.01f)) < 0.8f) return false;
            var skin = Safe.Get<SkinnedMeshRenderer>(h.T, h.K.Skin);
            if (skin == null || !skin.enabled) return false;
            return !Physics.Raycast(head + way * 1.2f, to, out var hit, Mathf.Max(far - 4f, 0.1f), ~0, QueryTriggerInteraction.Ignore) || hit.transform.root == h.T.transform.root;
        }

        internal static void Tick()
        {
            float now = Time.time;
            if (now > nextLook) { nextLook = now + 0.5f; Look(now); }
            var h = her;
            if (h == null) return;
            if (h.T == null || Plugin.Dead(h.T)) { Leave(); return; }
            if (!h.Dressed && now - h.Born > 0.8f && now > h.NextTry) { h.NextTry = now + 0.25f; Dress(h); }
            bool have = MyHead(out var head, out var way);
            Act(h, now, have, head);
            if (Games.Host && now > h.NextCall) { h.NextCall = now + 2f; Call(h); }
            if (!have || Titans.Hidden) { if (h.Voice != null) { Sfx.Stop(h.Voice, Hum); h.Voice = null; } return; }
            float far = Vector3.Distance(head, Face(h));
            if (h.Voice != null) Sfx.Follow(h.Voice, Hum, Face(h));
            if (far < HumFar && now > h.NextHum)
            {
                float pitch = UnityEngine.Random.Range(0.96f, 1.03f);
                h.NextHum = now + HumFor / pitch + UnityEngine.Random.Range(0.3f, 1.6f);
                h.Voice = Sfx.Play(Hum, Face(h), 0.15f + 0.5f * (1f - far / HumFar), 12f, pitch);
            }
            if (told || now < h.NextSee) return;
            h.NextSee = now + 0.3f;
            if (!InSight(h, head, way)) return;
            told = true;
            Plugin.Show("The Smiling Titan is here", true);
        }
    }
}
